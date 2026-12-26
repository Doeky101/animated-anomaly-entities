using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace AnimatedEntities.Fingerspike
{
    // Draws fingerspikes in place of IsoRim's model (Api.AddFigureDrawer), in IsoRim's own materials. Two models: a detailed one
    // with a texture close by, and one of a few hundred faces from a distance or in a swarm, posed less often. If anything here
    // throws, IsoRim drops this drawer and draws its own fingerspike again.
    public static class SpikeFigure
    {
        internal static EntityLook Look;            // what the settings say of it

        private const float Scale = 0.78f;              // the model's cells to the game's
        private const float NearPixels = 62f;           // pixels a cell from which the detailed model is drawn
        private const float DownAngle = 95f;            // degrees rolled over when it lies on its side
        private const int ForgetFrames = 900;

        // One model's meshes for one pawn.
        private sealed class Body
        {
            public Mesh solid, line;
            public int stamp = -1;      // the wounds they were made with
            public bool textured, smooth;
            public Vector3[] from;      // rest places, dented by wounds
            public int[] extra;         // corners drawn again for the wounds' skin
            public Vector3[] at, normal;
            public int posedFrame = -1000;
            public float age = 1000f;   // seconds since it was posed
        }

        private struct Wound
        {
            public Vector3 at;
            public float radius, depth;
        }

        private sealed class Spike
        {
            public SpikeState state;
            public readonly Body near = new Body(), far = new Body();
            public bool detailed, was;          // drawn with the detailed model; drawn at all before
            public int frame = -1000;
            public Stance blow;                 // the melee blow being struck, when, and with what
            public int blowTick = -100000, shotTick = -100000, warmLeft = -1;
            public bool withSpike;
            public bool carried;                // in someone's arms, and which way round
            public float heldYaw;
            public float spin;                  // degrees a second it is rolling over
            public CompCanBeDormant dormant;
            public readonly List<Wound> wounds = new List<Wound>();
            public int woundStamp, woundHash, woundFrame = -1000;
        }

        private static SpikeModel near, far;
        private static SpikePose nearPose, farPose;
        private static Vector3[] nearShell, farShell;
        private static List<int> headSpots, limbSpots, bodySpots;    // vertices of the detailed model a wound may be put at
        private static readonly Dictionary<int, Spike> spikes = new Dictionary<int, Spike>();
        private static readonly List<int> stale = new List<int>();
        private static int swept, countFrame, count, crowd;

        private static ModelHandle sample;      // one textured triangle, only to be given IsoRim's materials
        private static readonly List<FigureMeshPart> parts = new List<FigureMeshPart>();
        private static Material plain, skin, outline;
        private static int materialFrame = -1;

        public static void Start(string folder)
        {
            near = SpikeModel.Load(Path.Combine(folder, "near.txt"));
            far = SpikeModel.Load(Path.Combine(folder, "far.txt"));
            nearPose = new SpikePose(near);
            farPose = new SpikePose(far);
            nearShell = new Vector3[near.rest.Length];
            farShell = new Vector3[far.rest.Length];
            headSpots = Spots("head");
            limbSpots = Spots("limb");
            bodySpots = Spots("rear", "mid", "leg");
        }

        private static List<int> Spots(params string[] starts)
        {
            List<int> found = new List<int>();
            for (int i = 0; i < near.rest.Length; i++)
            {
                string bone = near.names[near.bones[i * SpikeModel.PerVertex]];
                // Where it can be seen: not underneath, not on a foot, not in the mouth.
                if (!near.outlined[i] || near.normals[i].y < -0.25f || bone.EndsWith("tip") || bone == "head" && near.rest[i].z > 0.33f)
                {
                    continue;
                }
                for (int k = 0; k < starts.Length; k++)
                {
                    if (bone.StartsWith(starts[k]))
                    {
                        found.Add(i);
                        break;
                    }
                }
            }
            return found;
        }

        public static bool Draw(FigureDrawContext ctx)
        {
            return Draw(ctx.Pawn, ctx.DrawLoc, ctx.Flash, ctx);
        }

        // ctx: null for one carried by a figure another mod draws (CarriedHook).
        internal static bool Draw(Pawn pawn, Vector3 loc, float flash, FigureDrawContext ctx)
        {
            if (pawn == null || pawn.def.defName != "Fingerspike" || !Materials())
            {
                return false;
            }
            Spike me;
            if (!spikes.TryGetValue(pawn.thingIDNumber, out me))
            {
                me = new Spike { dormant = pawn.TryGetComp<CompCanBeDormant>() };
                spikes[pawn.thingIDNumber] = me;
            }
            int frame = Time.frameCount;
            bool first = me.frame != frame, fresh = frame - me.frame > 3;
            Pawn carrier = CarriedHook.Carrier(pawn);
            bool dead = pawn.Dead, limp = dead || pawn.Downed || carrier != null;
            Building_HoldingPlatform platform = pawn.ParentHolder as Building_HoldingPlatform;
            bool dormant = platform == null && !limp && (me.dormant != null && !me.dormant.Awake || pawn.GetPosture() != PawnPosture.Standing);
            float size = Scale * Look.size;
            float lift = platform != null ? Api.SurfaceHeight(platform) : Carried.LiftOf(pawn, ref loc) + Corpses.RestHeight(pawn);

            Stance_Busy busy = !limp && platform == null && pawn.stances != null ? pawn.stances.curStance as Stance_Busy : null;
            float yaw, phase = 0f, gait = 0f;
            if (platform != null)
            {
                yaw = platform.Rotation.AsAngle + 180f;
                float sway;
                Vector3 shift;
                if (HoldingChains.Sway(pawn, out sway, out shift))
                {
                    yaw += sway;
                    loc += shift;
                }
            }
            else if (dead)
            {
                yaw = pawn.Rotation.AsAngle;
            }
            else
            {
                // Standing to strike or shoot, it turns to what it aims at.
                float? face = null;
                if (busy != null && busy.focusTarg.IsValid)
                {
                    Vector3 to = Floors.Toward(pawn, busy.focusTarg);
                    if (to.x * to.x + to.z * to.z > 0.01f)
                    {
                        face = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    }
                }
                Animals.Track(pawn, loc, limp || dormant, SpikePose.Stride(me.state.run) * size, out yaw, out phase, out gait, face);
            }

            if (carrier != null)
            {
                // Across the arms of whoever carries it, turning with them.
                float across = carrier.Rotation.AsAngle + 90f;
                yaw = fresh || !me.carried ? across : Mathf.MoveTowardsAngle(me.heldYaw, across, 420f * Mathf.Min(Time.deltaTime, 0.1f));
                me.heldYaw = yaw;
            }
            me.carried = carrier != null;
            if (first)
            {
                Advance(me, pawn, busy, phase, gait, limp, dead, dormant, platform != null, flash, fresh);
                me.frame = frame;
            }

            Vector3 position = new Vector3(loc.x, lift, loc.z);
            Matrix4x4 place = Matrix4x4.Translate(position) * Matrix4x4.Rotate(Quaternion.AngleAxis(yaw, Vector3.up)) * Matrix4x4.Scale(new Vector3(size, size, size));
            ctx?.NoteSelectionBox(position, yaw, platform != null ? lift : 0f, new Vector3(-0.38f, 0f, -0.42f) * size, new Vector3(0.38f, 0.75f, 0.42f) * size);
            if (Api.FigureVisible(new Bounds(new Vector3(0f, 0.45f, 0f), new Vector3(2.4f, 2.2f, 2.4f)), place))
            {
                float pixels = PixelsPerCell(position);
                if (first)
                {
                    Choose(me, pixels);
                    Injuries(me, pawn, frame, fresh);
                }
                Body body = me.detailed ? me.near : me.far;
                SpikeModel model = me.detailed ? near : far;
                Make(body, model, me);
                Pose(body, model, me.detailed ? nearPose : farPose, me, pawn.thingIDNumber, me.detailed);
                Api.SubmitFigureMesh(body.solid, body.textured ? skin : plain, place, null, FigureMeshFlags.LightPass | FigureMeshFlags.NoCull, 0, flash);
                if (outline != null && (me.detailed || pixels > 24f))
                {
                    Api.SubmitFigureMesh(body.line, outline, place, null, FigureMeshFlags.Outline | FigureMeshFlags.NoCull, 0, 0f);
                }
                if (lift <= 0f && (ctx == null || !ctx.Measuring))
                {
                    GroundShadows.Blob(position, yaw, 0.40f * size, 0.46f * size);
                }
            }
            Sweep(frame);
            return true;
        }

        // ---- what it is doing

        private static void Advance(Spike me, Pawn pawn, Stance_Busy busy, float phase, float gait, bool limp, bool dead, bool dormant, bool held, float flash, bool fresh)
        {
            SpikeState s = me.state;
            float dt = Find.TickManager.Paused ? 0f : Mathf.Min(Time.deltaTime, 0.1f);
            int now = Find.TickManager.TicksGame;
            bool moving = !limp && !dormant && !held && pawn.pather != null && pawn.pather.Moving;

            // Shooting (its ability's warmup), and the moment the shot goes: the warmup run out rather than broken off.
            Stance_Warmup warm = busy as Stance_Warmup;
            bool aiming = warm != null && warm.verb != null && !warm.verb.IsMeleeAttack;
            if (aiming)
            {
                me.warmLeft = warm.ticksLeft;
            }
            else
            {
                if (me.warmLeft >= 0 && me.warmLeft <= 12 && !limp && !fresh)
                {
                    me.shotTick = now;
                }
                me.warmLeft = -1;
            }

            // A melee blow lands as its cooldown starts; toward the cooldown's end it draws back for the next.
            Stance_Cooldown cool = busy as Stance_Cooldown;
            bool striking = cool != null && cool.verb != null && cool.verb.IsMeleeAttack;
            float ready = 0f;
            if (striking)
            {
                if (!ReferenceEquals(me.blow, cool))
                {
                    me.blow = cool;
                    me.blowTick = fresh ? now - 100 : now;
                    Tool tool = cool.verb.tool;
                    me.withSpike = tool != null && tool.linkedBodyPartsGroup != null && tool.linkedBodyPartsGroup.defName == "MiddleSpike";
                }
                ready = Mathf.Clamp01(1f - cool.ticksLeft / 24f) * 0.8f;
            }
            float since = (now - me.blowTick) / 60f;
            float blow = since < 0f || since > 0.7f || limp ? 0f : since < 0.06f ? Mathf.Max(0.35f, since / 0.06f) : since < 0.15f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (since - 0.15f) / 0.5f);

            s.phase = phase;
            s.gait = gait;
            s.time += dt;
            s.seed = pawn.thingIDNumber;
            s.live = dead ? 0f : 1f;
            Ease(ref s.run, moving ? Mathf.InverseLerp(1.8f, 4.5f, SpeedOf(pawn)) : 0f, 5f, dt, fresh);
            Ease(ref s.huddle, dormant ? 1f : 0f, dormant ? 1.2f : 6f, dt, fresh);      // wakes with a start
            Ease(ref s.limp, limp ? 1f : 0f, limp ? 3.2f : 2f, dt, fresh);
            Ease(ref s.held, held ? 1f : 0f, 4f, dt, fresh);
            bool angry = !limp && !dormant && (busy != null && busy.verb != null || pawn.InAggroMentalState || pawn.mindState != null && pawn.mindState.enemyTarget != null);
            Ease(ref s.rage, angry ? 1f : 0f, 4f, dt, fresh);
            Ease(ref s.wind, aiming ? 1f : ready, aiming ? 5f : 7f, dt, fresh);
            if (now == me.shotTick || blow > 0.3f)
            {
                s.wind = 0f;
            }
            Ease(ref s.flinch, flash > 0.35f && !limp ? 1f : 0f, flash > 0.35f ? 22f : 5f, dt, fresh);
            s.stab = me.withSpike ? blow : 0f;
            s.butt = me.withSpike ? 0f : blow;
            s.shot = Mathf.Max(0f, (now - me.shotTick) / 60f);
            s.regrow = Mathf.SmoothStep(0f, 1f, (s.shot - 0.35f) / 1.55f);
            Ease(ref s.hang, me.carried ? 1f : 0f, 4f, dt, fresh);
            Fall(me, ref s, limp, dt, fresh);
            me.state = s;
            me.near.age += dt;
            me.far.age += dt;

            if (countFrame != Time.frameCount)
            {
                countFrame = Time.frameCount;
                crowd = count;
                count = 0;
            }
            count++;
        }

        // Going down it topples: rolled over by its own weight, faster and faster, and bounces off the ground once or twice.
        private static void Fall(Spike me, ref SpikeState s, bool limp, float dt, bool fresh)
        {
            float side = (s.seed & 2) == 0 ? 1f : -1f;
            if (fresh)
            {
                s.roll = limp ? DownAngle * side : 0f;
                me.spin = 0f;
                return;
            }
            if (!limp)
            {
                me.spin = 0f;
                s.roll = Mathf.MoveTowards(s.roll, 0f, 210f * dt);
                return;
            }
            float roll = Mathf.Abs(s.roll);
            if (roll >= DownAngle && me.spin == 0f)
            {
                return;
            }
            for (float left = dt; left > 0f; left -= 0.01f)
            {
                float step = Mathf.Min(left, 0.01f);
                me.spin += (120f + 1500f * Mathf.Sin(Mathf.Clamp(roll, 0f, 90f) * Mathf.Deg2Rad)) * step;
                roll += me.spin * step;
                if (roll > DownAngle)
                {
                    roll = DownAngle;
                    me.spin = me.spin > 60f ? -0.3f * me.spin : 0f;
                }
                else if (roll < 0f)
                {
                    roll = 0f;
                    me.spin = 0f;
                }
            }
            s.roll = roll * side;
        }

        private static void Ease(ref float value, float to, float speed, float dt, bool now)
        {
            value = now ? to : Mathf.MoveTowards(value, to, speed * dt);
        }

        // Cells a second at normal game speed.
        private static float SpeedOf(Pawn pawn)
        {
            Pawn_PathFollower pather = pawn.pather;
            if (pather == null || !pather.Moving || pather.nextCellCostTotal <= 0f)
            {
                return 0f;
            }
            IntVec3 a = pawn.Position, b = pather.nextCell;
            return (a.x != b.x && a.z != b.z ? 1.4142f : 1f) * 60f / pather.nextCellCostTotal;
        }

        // ---- wounds

        // Each injury gets a place on the part it is on, always the same; looked over a few times a second.
        private static void Injuries(Spike me, Pawn pawn, int frame, bool fresh)
        {
            if (!fresh && frame - me.woundFrame < 15 || pawn.health == null)
            {
                return;
            }
            me.woundFrame = frame;
            List<Hediff> all = pawn.health.hediffSet.hediffs;
            bool stump = false;
            int hash = EntitiesMod.Settings.wounds ? 17 : 18;
            for (int i = 0; i < all.Count; i++)
            {
                Hediff h = all[i];
                if (h is Hediff_MissingPart && h.Part != null && h.Part.def.defName == "FleshbeastSpike")
                {
                    stump = true;
                }
                if (h is Hediff_Injury)
                {
                    unchecked { hash = (hash * 31 + h.loadID) * 31 + Mathf.CeilToInt(h.Severity / 2f); }
                }
            }
            hash = unchecked(hash * 31 + (stump ? 1 : 0));
            if (hash == me.woundHash && me.was)
            {
                return;
            }
            me.was = true;
            me.woundHash = hash;
            me.woundStamp++;
            me.state.stump = stump;
            me.wounds.Clear();
            if (stump)
            {
                me.wounds.Add(new Wound { at = near.joints[near.Bone("limb3")], radius = 0.10f, depth = 0f });
            }
            for (int i = 0; i < all.Count && me.wounds.Count < 14 && EntitiesMod.Settings.wounds; i++)
            {
                Hediff_Injury h = all[i] as Hediff_Injury;
                if (h == null || h.Severity < 0.5f)
                {
                    continue;
                }
                string part = h.Part != null ? h.Part.def.defName : "";
                List<int> spots = part == "FleshbeastSpike" ? limbSpots : part == "FleshbeastHead" || part == "Skull" || part == "Brain" || part == "Neck" ? headSpots : bodySpots;
                if (spots.Count == 0)
                {
                    continue;
                }
                int spot = spots[Mathf.Min(spots.Count - 1, (int)(SpikePose.Random(h.loadID, 91) * spots.Count))];
                float bad = Mathf.Clamp01(h.Severity / 14f);
                me.wounds.Add(new Wound { at = near.rest[spot], radius = 0.030f + 0.050f * bad, depth = 0.006f + 0.010f * bad });
            }
        }

        // ---- meshes

        // The detailed model up close; the light one from a distance, and sooner the more of them there are.
        private static void Choose(Spike me, float pixels)
        {
            if (!EntitiesMod.Settings.farModels)
            {
                me.detailed = true;
                return;
            }
            float from = NearPixels / Mathf.Max(0.1f, Look.detail) * (crowd > 30 ? 2.6f : crowd > 14 ? 1.6f : 1f);
            me.detailed = pixels > (me.detailed ? from * 0.9f : from * 1.1f);
        }

        private static float PixelsPerCell(Vector3 p)
        {
            Vector2 o = Api.WorldToScreen(p);
            return Mathf.Max((Api.WorldToScreen(p + new Vector3(1f, 0f, 0f)) - o).magnitude, (Api.WorldToScreen(p + new Vector3(0f, 0f, 1f)) - o).magnitude);
        }

        // The pawn's own meshes: made once, and again when its wounds or IsoRim's options change.
        private static void Make(Body b, SpikeModel model, Spike me)
        {
            bool textured = model == near && skin != null, smooth = SmoothFigures.AnimalsOn;
            if (b.solid != null && b.stamp == me.woundStamp && b.textured == textured && b.smooth == smooth)
            {
                return;
            }
            Release(b);
            b.stamp = me.woundStamp;
            b.textured = textured;
            b.smooth = smooth;
            b.age = 1000f;
            int n = model.rest.Length;
            Vector3 tag = Api.MovingMeshTag, lit = tag;
            if (smooth)
            {
                lit.z += SmoothFigures.Bit;
            }

            // How wounded each vertex is: 0 whole, up to 1 round a wound, above 1 in it. The flesh is pressed in there.
            float[] hurt = new float[n];
            b.from = model.rest;
            if (me.wounds.Count > 0)
            {
                b.from = (Vector3[])model.rest.Clone();
                for (int k = 0; k < me.wounds.Count; k++)
                {
                    Wound w = me.wounds[k];
                    float wide = w.radius * 1.7f;
                    for (int i = 0; i < n; i++)
                    {
                        if (!model.outlined[i])
                        {
                            continue;
                        }
                        float d = (model.rest[i] - w.at).magnitude;
                        if (d < wide)
                        {
                            hurt[i] = Mathf.Max(hurt[i], d < w.radius ? 2f - d / w.radius : (wide - d) / (wide - w.radius));
                            if (d < w.radius)
                            {
                                b.from[i] -= model.normals[i] * (w.depth * (1f - d * d / (w.radius * w.radius)));
                            }
                        }
                    }
                }
            }

            List<Color32> colours = new List<Color32>(n), dark = new List<Color32>(n);
            List<Vector2> uv = new List<Vector2>(n), none = new List<Vector2>(n);
            List<Vector3> tags = new List<Vector3>(n), lineTags = new List<Vector3>(n);
            List<int> tris = new List<int>(model.triangles), lines = new List<int>(tris.Count), extra = new List<int>();
            for (int i = 0; i < n; i++)
            {
                Color c = model.colours[i];
                if (hurt[i] > 0f)
                {
                    c = Color.Lerp(c, new Color(0.30f, 0.07f, 0.06f), Mathf.Clamp01(hurt[i]) * 0.85f);
                }
                colours.Add(textured ? new Color32(255, 255, 255, 255) : Shade(c, 1f));
                dark.Add(Shade(c, 0.25f));
                uv.Add(model.uvs[i]);
                none.Add(Vector2.zero);
                tags.Add(lit);
                lineTags.Add(tag);
            }
            // The texture holds the skin three times: whole, inflamed beside it, raw above it. A wounded face moves over to its own
            // corners there.
            if (textured && me.wounds.Count > 0)
            {
                Dictionary<long, int> made = new Dictionary<long, int>();
                for (int i = 0; i < tris.Count; i += 3)
                {
                    float h = (hurt[tris[i]] + hurt[tris[i + 1]] + hurt[tris[i + 2]]) / 3f;
                    if (h < 0.18f)
                    {
                        continue;
                    }
                    bool raw = h > 0.95f;
                    for (int k = i; k < i + 3; k++)
                    {
                        int v = tris[k], corner;
                        long key = v * 2L + (raw ? 1 : 0);
                        if (!made.TryGetValue(key, out corner))
                        {
                            corner = n + extra.Count;
                            made[key] = corner;
                            extra.Add(v);
                            colours.Add(new Color32(255, 255, 255, 255));
                            uv.Add(model.uvs[v] + (raw ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0f)));
                            tags.Add(lit);
                        }
                        tris[k] = corner;
                    }
                }
            }
            for (int i = 0; i < model.triangles.Length; i += 3)
            {
                if (model.outlined[model.triangles[i]])
                {
                    lines.Add(model.triangles[i]); lines.Add(model.triangles[i + 1]); lines.Add(model.triangles[i + 2]);
                }
            }
            b.extra = extra.Count > 0 ? extra.ToArray() : null;
            b.at = new Vector3[n + extra.Count];
            b.normal = new Vector3[b.at.Length];
            for (int i = 0; i < b.at.Length; i++)
            {
                int v = i < n ? i : extra[i - n];
                b.at[i] = b.from[v];
                b.normal[i] = model.normals[v];
            }
            b.solid = new Mesh { name = "Fingerspike" };
            b.solid.SetVertices(b.at);
            b.solid.SetNormals(b.normal);
            b.solid.SetColors(colours);
            b.solid.SetUVs(0, uv);
            b.solid.SetUVs(1, tags);
            b.solid.SetTriangles(tris, 0);
            b.solid.MarkDynamic();
            b.line = new Mesh { name = "FingerspikeOutline" };
            b.line.SetVertices((Vector3[])model.rest.Clone());
            b.line.SetColors(dark);
            b.line.SetUVs(0, none);
            b.line.SetUVs(1, lineTags);
            b.line.SetTriangles(lines, 0);
            b.line.MarkDynamic();
        }

        private static Color32 Shade(Color c, float by)
        {
            return new Color32((byte)Mathf.Clamp(c.r * by * 255f, 0f, 255f), (byte)Mathf.Clamp(c.g * by * 255f, 0f, 255f), (byte)Mathf.Clamp(c.b * by * 255f, 0f, 255f), 255);
        }

        // Poses the meshes when it is their turn: up close every frame, from a distance every second to fourth, not all in the same one.
        private static void Pose(Body b, SpikeModel model, SpikePose pose, Spike me, int id, bool close)
        {
            int frame = Time.frameCount;
            if (b.posedFrame == frame || b.age <= 0f)
            {
                return;                                   // done, or the game is paused
            }
            if (b.age < 0.5f && frame - b.posedFrame < 8)
            {
                int every = close ? (crowd > 14 ? 2 : 1) : crowd > 45 ? 4 : crowd > 20 ? 3 : 2;
                bool asleep = me.state.huddle >= 1f || me.state.limp >= 1f && me.spin == 0f;
                if ((frame + id) % every != 0 || asleep && b.age < 0.05f)
                {
                    return;
                }
            }
            pose.Pose(me.state);
            Vector3[] shell = close ? nearShell : farShell;
            model.Skin(pose.bones, Api.OutlineWidth * (close ? 0.6f : 0.9f), b.from, b.extra, b.at, b.normal, shell);
            b.solid.SetVertices(b.at);
            b.solid.SetNormals(b.normal);
            b.line.SetVertices(shell);
            b.posedFrame = frame;
            b.age = 0f;
        }

        private static bool Materials()
        {
            if (materialFrame == Time.frameCount)
            {
                return plain != null;
            }
            materialFrame = Time.frameCount;
            if (sample == null)
            {
                Texture2D texture = ContentFinder<Texture2D>.Get("AnimatedEntities/Fingerspike", false);
                ModelData data = new ModelData { Positions = new[] { Vector3.zero, new Vector3(0f, 0.1f, 0f), new Vector3(0.1f, 0f, 0f) } };
                if (texture != null)
                {
                    data.UVs = new Vector2[3];
                    data.Material = new int[3];
                    data.Materials = new[] { new ModelDataMaterial { Name = "fingerspike_skin", Texture = texture } };
                }
                sample = Api.CreateModel(data);
            }
            // In the order IsoRim makes them: the plain faces, the outline, the textured faces (none with its textured models off).
            Api.ModelParts(sample, Color.white, null, parts);
            plain = skin = outline = null;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].Outline)
                {
                    outline = parts[i].Material;
                }
                else if (plain == null)
                {
                    plain = parts[i].Material;
                }
                else
                {
                    skin = parts[i].Material;
                }
            }
            return plain != null;
        }

        private static void Release(Body b)
        {
            if (b.solid != null)
            {
                Api.RetireMesh(b.solid);
                Api.RetireMesh(b.line);
                b.solid = b.line = null;
            }
        }

        // Lets go of the meshes of those not drawn for a while, and of detailed ones long out of use.
        private static void Sweep(int frame)
        {
            if (frame - swept < 300)
            {
                return;
            }
            swept = frame;
            stale.Clear();
            foreach (KeyValuePair<int, Spike> pair in spikes)
            {
                bool gone = frame - pair.Value.frame > ForgetFrames;
                if (gone || !pair.Value.detailed && frame - pair.Value.near.posedFrame > ForgetFrames)
                {
                    Release(pair.Value.near);
                }
                if (gone)
                {
                    Release(pair.Value.far);
                    stale.Add(pair.Key);
                }
            }
            for (int i = 0; i < stale.Count; i++)
            {
                spikes.Remove(stale[i]);
            }
        }
    }
}
