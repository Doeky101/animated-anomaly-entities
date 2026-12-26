using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace AnimatedEntities.Revenant
{
    // Draws one kind of creature in place of IsoRim's model (Api.AddFigureDrawer), in IsoRim's own materials. Two models: a detailed one
    // with a texture close by, and one of a few hundred faces from a distance or in a crowd, posed less often. If anything here
    // throws, IsoRim drops this drawer and draws its own model again.
    public static partial class Figure
    {
        internal static EntityLook Look;            // what the settings say of it

        private const float Scale = Motion.Scale;                 // the model's cells to the game's
        private const float NearPixels = 44f;           // pixels a cell from which the detailed model is drawn
        private const int ForgetFrames = 900;

        // One model's meshes for one pawn.
        private sealed class Body
        {
            public Mesh solid, line;
            public int stamp = -1;      // the wounds they were made with
            public Color32 tint;        // and the colour laid over it
            public bool textured, smooth;
            public Vector3[] from;      // rest places, dented by wounds
            public int[] extra;         // corners drawn again for the wounds' skin
            public Vector3[] at, normal;
            public Color32[] colours, melting;
            public int posedFrame = -1000;
            public float age = 1000f;   // seconds since it was posed
        }

        private struct Wound
        {
            public Vector3 at;
            public float radius, depth;
        }

        private sealed class One
        {
            public State state;
            public readonly Body near = new Body(), far = new Body();
            public bool detailed, was;          // drawn with the detailed model; drawn at all before
            public int frame = -1000;
            public Stance blow;                 // the melee blow being struck, when, and with what
            public int blowTick = -100000, appearTick = -100000, shotTick = -100000, warmLeft = -1;
            public int limb;                    // what it strikes with, of the model's (State.Limbs)
            public Vector3 mark;                // Motion.mark
            public bool gazing;
            public int shooter = -1;            // the limb whose spike it shoots
            public CompActivity activity;
            public CompCanBeDormant sleep;
            public float spin;                  // degrees a second it is falling
            public Build build;
            public bool carried;                // in someone's arms, and which way round
            public float heldYaw;
            public float? yaw;                  // the way it last faced
            public Limp limp;                   // its body once it can't hold itself up
            public Dying.One dying;             // dead: its flesh melts off its spine
            public Vector3 went;                // how far that has dragged itself, in the model's space
            public int lookFrame = -1000;
            public Thing prey;                  // what its head follows
            public readonly List<Wound> wounds = new List<Wound>();
            public int woundStamp, woundHash, woundFrame = -1000;
        }

        // What else is shown with one (a light at its eye).
        static partial void Extras(Pawn pawn, State s, Matrix4x4 place, Vector3 mark, float size);

        private static FigureModel near, far;
        private static Motion nearPose, farPose;
        private static Vector3[] nearShell, farShell;
        private static readonly List<int>[] spots = new List<int>[State.Areas];    // vertices of the detailed model a wound may be put at, by State's areas
        private static readonly Dictionary<int, One> ones = new Dictionary<int, One>();
        private static readonly List<int> stale = new List<int>();
        private static int swept, countFrame, count, crowd;

        private static ModelHandle sample;      // one textured triangle, only to be given IsoRim's materials
        private static readonly List<FigureMeshPart> parts = new List<FigureMeshPart>();
        private static Material plain, skin, outline;
        private static int materialFrame = -1;

        public static void Start(string folder)
        {
            near = FigureModel.Load(Path.Combine(folder, "near.txt"));
            far = FigureModel.Load(Path.Combine(folder, "far.txt"));
            nearPose = new Motion(near);
            farPose = new Motion(far);
            nearShell = new Vector3[near.rest.Length];
            farShell = new Vector3[far.rest.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                spots[i] = Spots(Motion.WoundBones(i));
            }
        }

        private static List<int> Spots(params string[] starts)
        {
            List<int> found = new List<int>();
            for (int i = 0; i < near.rest.Length; i++)
            {
                string bone = near.names[near.bones[i * FigureModel.PerVertex]];
                // Where it can be seen: not underneath, not on a foot, not in the mouth.
                if (near.outlined[i] != 1 || near.normals[i].y < -0.25f || bone.EndsWith("foot") || bone.EndsWith("toe"))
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

        // Cells a second it goes along its path now.
        private static float SpeedOf(Pawn pawn)
        {
            Pawn_PathFollower path = pawn.pather;
            return path == null || !path.Moving || path.nextCellCostTotal <= 0f ? 0f : (path.nextCell - pawn.Position).LengthHorizontal / (path.nextCellCostTotal / 60f);
        }

        public static bool Draw(FigureDrawContext ctx)
        {
            return Draw(ctx.Pawn, ctx.DrawLoc, ctx.Flash, ctx);
        }

        // ctx: null for one carried by a figure another mod draws (CarriedHook).
        internal static bool Draw(Pawn pawn, Vector3 loc, float flash, FigureDrawContext ctx)
        {
            if (pawn == null || pawn.def.defName != "Revenant" || !Materials(Color.white))
            {
                return false;
            }
            One me;
            if (!ones.TryGetValue(pawn.thingIDNumber, out me))
            {
                me = new One { build = Build.Of(pawn.thingIDNumber), sleep = pawn.TryGetComp<CompCanBeDormant>(), activity = pawn.TryGetComp<CompActivity>() };
                me.state = State.New();
                me.limp = Limp.Of(pawn);
                ones[pawn.thingIDNumber] = me;
            }
            int frame = Time.frameCount;
            bool first = me.frame != frame, fresh = frame - me.frame > 3;
            Building_HoldingPlatform platform = pawn.ParentHolder as Building_HoldingPlatform;
            Dying.One dying = me.dying = Dying.Of(pawn);
            bool dead = pawn.Dead || dying != null, limp = platform == null && (dead || pawn.Downed || CarriedHook.Carrier(pawn) != null);
            Pawn carrier = CarriedHook.Carrier(pawn);
            bool dormant = platform == null && !limp && me.sleep != null && !me.sleep.Awake;
            limp |= platform == null && pawn.GetPosture() != PawnPosture.Standing;
            float size = Scale * Look.size;
            float lift = platform != null ? Api.SurfaceHeight(platform) : Carried.LiftOf(pawn, ref loc) + Corpses.RestHeight(pawn);

            if (Motion.Fixed)
            {
                limp = dormant = false;
            }
            Stance_Busy busy = !limp && platform == null && pawn.stances != null ? pawn.stances.curStance as Stance_Busy : null;
            float yaw, phase = 0f, gait = 0f;
            if (Motion.Fixed)
            {
                yaw = 180f;
            }
            else if (platform != null)
            {
                yaw = platform.Rotation.AsAngle + 180f;    // on its back, its head toward the platform's front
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
                yaw = me.yaw ?? pawn.Rotation.AsAngle + (Motion.Random(3, pawn.thingIDNumber) - 0.5f) * 60f;
            }
            else
            {
                // Standing to strike or shoot, it turns to what it aims at.
                float? face = null;
                me.gazing = !limp && pawn.Drawer != null && pawn.Drawer.renderer != null && pawn.Drawer.renderer.CurAnimation != null && pawn.Drawer.renderer.CurAnimation.defName == "RevenantHypnotise";
                Thing held = me.gazing && pawn.mindState != null ? pawn.mindState.enemyTarget : null;
                if (held != null && held.Spawned)
                {
                    Vector3 to = held.DrawPos - loc;
                    if (to.x * to.x + to.z * to.z > 0.01f)
                    {
                        face = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    }
                }
                if (busy != null && busy.focusTarg.IsValid)
                {
                    Vector3 to = busy.focusTarg.CenterVector3 - pawn.Position.ToVector3Shifted();
                    if (to.x * to.x + to.z * to.z > 0.01f)
                    {
                        face = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    }
                }
                Animals.Track(pawn, loc, limp || dormant, Motion.Stride(me.state.run) * size, out yaw, out phase, out gait, face);
            }

            if (carrier != null && !Motion.Fixed)
            {
                // Across the arms of whoever carries it, turning with them.
                float across = carrier.Rotation.AsAngle + 90f;
                yaw = fresh || !me.carried ? across : Mathf.MoveTowardsAngle(me.heldYaw, across, 420f * Mathf.Min(Time.deltaTime, 0.1f));
                me.heldYaw = yaw;
            }
            me.carried = carrier != null;
            if (me.limp.doll != null && limp && carrier == null)
            {
                yaw = me.limp.doll.yaw;
            }
            me.yaw = platform == null ? yaw : (float?)null;       // a body lies as it fell
            if (first)
            {
                me.limp.Update(pawn, loc, yaw, size, limp && platform == null, fresh, me.carried, me.build.mirrored, (standing, going) => nearPose.GoLimp(standing ? Stands(pawn.thingIDNumber) : me.state, me.build, going), dying != null ? dying.map : null);
                me.state.doll = me.limp.doll;
                me.state.limp = me.limp.shows;
                Advance(me, pawn, busy, yaw, phase, gait, limp, dead, dormant, platform != null, flash, fresh);
                me.frame = frame;
            }

            Vector3 position = new Vector3(loc.x, lift, loc.z);
            Matrix4x4 place = Matrix4x4.Translate(position) * Matrix4x4.Rotate(Quaternion.AngleAxis(yaw, Vector3.up)) * Matrix4x4.Scale(new Vector3(size, size, size));
            Vector3 lies = me.limp.Lies(place, position, me.build.mirrored);
            ctx?.NoteSelectionBox(lies, yaw, platform != null ? lift : 0f, new Vector3(-Motion.HalfWidth, 0f, limp ? -Mathf.Max(0.8f, Motion.HalfDeep) : -Motion.HalfDeep) * size, new Vector3(Motion.HalfWidth, limp ? 0.6f : Motion.Tall, limp ? Mathf.Max(0.8f, Motion.HalfDeep) : Motion.HalfDeep) * size);
            if (dying != null)
            {
                Vector3 low, high;
                nearPose.Pose(me.state, me.build);
                nearPose.Trunk(out low, out high);
                if (me.build.mirrored)
                {
                    low.x = -low.x;
                    high.x = -high.x;
                }
                Vector3 went = Dying.Spine(dying, place.MultiplyPoint3x4(low), place.MultiplyPoint3x4(high), lift);
                me.went = Quaternion.AngleAxis(-yaw, Vector3.up) * went / size;
                lies = dying.lies;
            }
            if (Api.FigureVisible(new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(4f, 3.4f, 4f)), place))
            {
                float pixels = PixelsPerCell(position);
                if (first)
                {
                    Choose(me, pixels);
                    if (dying == null || !me.was)
                    {
                        Injuries(me, pawn, frame, fresh);
                    }
                }
                Body body = me.detailed ? me.near : me.far;
                FigureModel model = me.detailed ? near : far;
                Color tint = TintOf(pawn);
                Make(body, model, me, tint);
                Pose(body, model, me.detailed ? nearPose : farPose, me, pawn.thingIDNumber, me.detailed);
                // (Textured and lit smoothly, IsoRim's material leaves the corners' own colours out: the whole of it darkens then.)
                Color wet = dying != null && body.textured && body.smooth ? tint * Melt.Dark(dying.Done) : tint;
                Api.SubmitFigureMesh(body.solid, body.textured ? SkinFor(wet) : plain, place, null, FigureMeshFlags.LightPass | FigureMeshFlags.NoCull, 0, flash);
                if (outline != null && (me.detailed || pixels > 24f))
                {
                    Api.SubmitFigureMesh(body.line, outline, place, null, FigureMeshFlags.Outline | FigureMeshFlags.NoCull, 0, 0f);
                }
                if (ctx == null || !ctx.Measuring && !ctx.ForOtherMod)
                {
                    Extras(pawn, me.state, place, me.mark, size);
                }
                if (lift <= 0f && (ctx == null || !ctx.Measuring))
                {
                    float left = dying != null ? 1f - 0.75f * dying.Done : 1f;
                    GroundShadows.Blob(lies, yaw, (limp ? 0.50f : 0.40f) * Motion.Shadow * size * left, (limp && Motion.Topples ? 0.80f : 0.38f) * Motion.Shadow * size * left);
                }
            }
            Sweep(frame);
            return true;
        }

        // ---- what it is doing

        private static void Advance(One me, Pawn pawn, Stance_Busy busy, float yaw, float phase, float gait, bool limp, bool dead, bool dormant, bool held, float flash, bool fresh)
        {
            State s = me.state;
            float dt = Find.TickManager.Paused ? 0f : Mathf.Min(Time.deltaTime, 0.1f);
            int now = Find.TickManager.TicksGame;

            // Seen at last: one that hides comes out of nothing.
            if (fresh && !limp && !held)
            {
                HediffComp_Invisibility hides = pawn.GetInvisibilityComp();
                if (hides != null && hides.GetAlpha() < 0.999f)
                {
                    me.appearTick = now;
                }
            }

            // Shooting (its ability's warmup), and the moment the spike goes: the warmup run out rather than broken off.
            Stance_Warmup warm = busy as Stance_Warmup;
            bool aiming = warm != null && warm.verb != null && !warm.verb.IsMeleeAttack && Motion.Shooters.Length > 0;
            if (aiming)
            {
                if (me.warmLeft < 0)
                {
                    me.shooter = Shooter(me, now, pawn.thingIDNumber);
                }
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
                    string with = tool != null && tool.linkedBodyPartsGroup != null ? tool.linkedBodyPartsGroup.defName : "";
                    me.limb = State.LimbOf(with, me.build.mirrored);
                }
                ready = Mathf.Clamp01(1f - cool.ticksLeft / 34f) * 0.85f;
            }
            float since = (now - me.blowTick) / 60f;
            float blow = since < 0f || since > 0.95f || limp ? 0f : since < 0.09f ? Mathf.Max(0.3f, since / 0.09f) : since < 0.22f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (since - 0.22f) / 0.7f);

            s.phase = phase;
            s.gait = gait;
            s.time += dt;
            s.seed = pawn.thingIDNumber;
            s.live = dead ? 0f : 1f;
            bool angry = !limp && (busy != null && busy.verb != null || pawn.InAggroMentalState || pawn.mindState != null && pawn.mindState.enemyTarget != null);
            Ease(ref s.rage, angry ? 1f : 0f, 2.5f, dt, fresh);
            Ease(ref s.run, gait > 0.3f ? Mathf.InverseLerp(1.6f, 4.6f, SpeedOf(pawn)) : 0f, 4f, dt, fresh);
            Ease(ref s.huddle, dormant ? 1f : 0f, 1.6f, dt, fresh);
            Ease(ref s.held, held ? 1f : 0f, 3f, dt, fresh);
            Ease(ref s.flinch, flash > 0.35f && !limp ? 1f : 0f, flash > 0.35f ? 16f : 3.5f, dt, fresh);
            float shot = (now - me.shotTick) / 60f, thrown = shot < 0f || shot > 0.75f || limp ? 0f : shot < 0.18f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (shot - 0.18f) / 0.55f);
            for (int i = 0; i < State.Limbs; i++)
            {
                bool shooting = i == me.shooter && (aiming || thrown > 0f);
                float back = shooting ? (aiming ? 1f : 0f) : i == me.limb && blow < 0.3f ? ready : 0f, now1 = shooting ? thrown : i == me.limb ? blow : 0f;
                Ease(ref s.back[i], back, now1 > 0.3f ? 16f : shooting ? 5f : 3.4f, dt, fresh);
                s.hit[i] = now1;
                s.grown[i] = i == me.shooter ? Mathf.SmoothStep(0f, 1f, (shot - 0.5f) / 1.6f) : 1f;
            }
            Ease(ref s.gaze, me.gazing ? 1f : 0f, me.gazing ? 2.4f : 1.8f, dt, fresh);
            Ease(ref s.activity, me.activity != null ? me.activity.ActivityLevel : 0f, 0.25f, dt, fresh);
            s.appear = Mathf.Max(0f, (now - me.appearTick) / 60f);

            float look = dead || limp || dormant ? 0f : LookAt(me, pawn, yaw, fresh);
            if (me.build.mirrored)
            {
                look = -look;
            }
            s.look = fresh ? look : Mathf.Lerp(s.look, look, 1f - Mathf.Exp(-2.2f * dt));
            Ease(ref s.hang, me.carried ? 1f : 0f, 3f, dt, fresh);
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

        // The next of its spikes to shoot, one after the other, of those it still has.
        private static int Shooter(One me, int now, int seed)
        {
            int n = Motion.Shooters.Length, from = System.Array.IndexOf(Motion.Shooters, me.shooter) + 1;
            for (int i = 0; i < n; i++)
            {
                int limb = Motion.Shooters[(from + i) % n];
                if (!me.state.LimbLost(limb))
                {
                    return limb;
                }
            }
            return -1;
        }

        // How far to turn its head to keep its eyes on what it is after, or else on the nearest colonist.
        private static float LookAt(One me, Pawn pawn, float yaw, bool fresh)
        {
            int frame = Time.frameCount;
            if (fresh || frame - me.lookFrame > 50)
            {
                me.lookFrame = frame;
                me.prey = pawn.mindState != null ? pawn.mindState.enemyTarget : null;
                Map map = pawn.MapHeld;
                if (me.prey == null && map != null)
                {
                    float best = 30f * 30f;
                    List<Pawn> people = map.mapPawns.FreeColonistsSpawned;
                    for (int i = 0; i < people.Count; i++)
                    {
                        float d = (people[i].Position - pawn.PositionHeld).LengthHorizontalSquared;
                        if (d < best)
                        {
                            best = d;
                            me.prey = people[i];
                        }
                    }
                }
            }
            if (me.prey == null || !me.prey.Spawned)
            {
                return 0f;
            }
            Vector3 to = me.prey.DrawPos - pawn.DrawPosHeld.GetValueOrDefault(me.prey.DrawPos);
            if (to.x * to.x + to.z * to.z < 0.01f)
            {
                return 0f;
            }
            return Mathf.Clamp(Mathf.DeltaAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), -42f, 42f);
        }

        // Fallen, and come to rest.
        private static bool Still(One me)
        {
            if (me.limp.doll != null)
            {
                return me.limp.Asleep;
            }
            return me.state.kneel >= 1f && (!Motion.Topples || me.state.pitch >= 87f && me.spin == 0f);
        }

        // How one just standing there is, for a doll of one that went down unseen.
        private static State Stands(int seed)
        {
            State s = State.New();
            s.seed = seed;
            return s;
        }

        // Going down: its knees give, then it falls on its face, faster and faster, and it bounces once.
        private static void Fall(One me, ref State s, bool limp, float dt, bool fresh)
        {
            const float Flat = 88f;
            if (s.doll != null && limp)
            {
                s.kneel = 1f;           // (from there it gets up, if it does)
                s.pitch = Motion.Topples ? Flat : 0f;
                me.spin = 0f;
                return;
            }
            if (!Motion.Topples)
            {
                s.pitch = 0f;
                s.kneel = fresh ? (limp ? 1f : 0f) : Mathf.MoveTowards(s.kneel, limp ? 1f : 0f, limp ? (0.8f + 5f * s.kneel) * dt : 1.1f * dt);
                return;
            }
            if (fresh)
            {
                s.kneel = limp ? 1f : 0f;
                s.pitch = limp ? Flat : 0f;
                me.spin = 0f;
                return;
            }
            if (!limp)
            {
                me.spin = 0f;
                s.pitch = Mathf.MoveTowards(s.pitch, 0f, 75f * dt);
                s.kneel = Mathf.MoveTowards(s.kneel, s.pitch > 25f ? 1f : 0f, 1.4f * dt);
                return;
            }
            s.kneel = Mathf.MoveTowards(s.kneel, 1f, (1.6f + 3.6f * s.kneel) * dt);
            if (s.kneel < 0.9f || s.pitch >= Flat && me.spin == 0f)
            {
                return;
            }
            for (float left = dt; left > 0f; left -= 0.01f)
            {
                float step = Mathf.Min(left, 0.01f);
                me.spin += (45f + 640f * Mathf.Sin(s.pitch * Mathf.Deg2Rad)) * step;
                s.pitch += me.spin * step;
                if (s.pitch > Flat)
                {
                    s.pitch = Flat;
                    me.spin = me.spin > 70f ? -0.16f * me.spin : 0f;
                }
            }
        }

        private static void Ease(ref float value, float to, float speed, float dt, bool now)
        {
            value = now ? to : Mathf.MoveTowards(value, to, speed * dt);
        }

        // ---- wounds

        // Each injury gets a place on the part it is on, always the same; looked over a few times a second.
        private static void Injuries(One me, Pawn pawn, int frame, bool fresh)
        {
            if (!fresh && frame - me.woundFrame < 15 || pawn.health == null)
            {
                return;
            }
            me.woundFrame = frame;
            List<Hediff> all = pawn.health.hediffSet.hediffs;
            int gone = 0;
            int hash = EntitiesMod.Settings.wounds ? 17 : 18;
            for (int i = 0; i < all.Count; i++)
            {
                Hediff h = all[i];
                if (h is Hediff_MissingPart && h.Part != null)
                {
                    gone |= Lost(pawn, h.Part, me.build.mirrored);
                }
                if (h is Hediff_Injury)
                {
                    unchecked { hash = (hash * 31 + h.loadID) * 31 + Mathf.CeilToInt(h.Severity / 2f); }
                }
            }
            hash = unchecked(hash * 31 + gone);
            if (hash == me.woundHash && me.was)
            {
                return;
            }
            me.was = true;
            me.woundHash = hash;
            me.woundStamp++;
            me.wounds.Clear();
            Apply(me, gone);
            for (int i = 0; i < all.Count && me.wounds.Count < 18 && EntitiesMod.Settings.wounds; i++)
            {
                Hediff_Injury h = all[i] as Hediff_Injury;
                if (h == null || h.Severity < 0.5f)
                {
                    continue;
                }
                List<int> places = spots[AreaOf(pawn, h.Part, me.build.mirrored)];
                if (places.Count == 0)
                {
                    continue;
                }
                int spot = places[Mathf.Min(places.Count - 1, (int)(Motion.Random(h.loadID, 91) * places.Count))];
                float bad = Mathf.Clamp01(h.Severity / 14f);
                me.wounds.Add(new Wound { at = near.rest[spot], radius = (0.045f + 0.075f * bad) * Motion.WoundSize, depth = (0.008f + 0.016f * bad) * Motion.WoundSize });
            }
        }

        // The bit (State's areas) of a missing part, left and right as the model has them; 0 for one that is not seen.
        private static int Lost(Pawn pawn, BodyPartRecord part, bool mirrored)
        {
            switch (part.def.defName)
            {
                case "Head":
                case "Neck":
                case "Skull":
                case "FleshbeastHead":
                case "Shoulder":
                case "Arm":
                case "Leg":
                case "FleshbeastLeg":
                case "Tentacle":
                    return 1 << AreaOf(pawn, part, mirrored);
                case "Hand":
                case "FleshbeastSpike":
                    int area = AreaOf(pawn, part, mirrored);
                    return 1 << (area == State.ArmL ? State.HandL : area == State.ArmR ? State.HandR : area);
            }
            return 0;
        }

        // Which area a body part is in: that of the nearest limb or head it belongs to.
        private static int AreaOf(Pawn pawn, BodyPartRecord part, bool mirrored)
        {
            for (BodyPartRecord p = part; p != null; p = p.parent)
            {
                switch (p.def.defName)
                {
                    case "Head":
                    case "Neck":
                    case "FleshbeastHead":
                        return State.Head;
                    case "Shoulder":
                        return IsLeft(pawn, p) != mirrored ? State.ArmL : State.ArmR;
                    case "Leg":
                    case "FleshbeastLeg":
                        return IsLeft(pawn, p) != mirrored ? State.LegL : State.LegR;
                    case "FleshbeastSpike":
                        if (p.groups != null && p.groups.Exists(g => g.defName == "MiddleSpike"))
                        {
                            return State.Middle;
                        }
                        break;
                    case "Tentacle":
                        return State.Tentacle + Mathf.Clamp(Before(pawn, p), 0, 4);
                }
            }
            return State.Trunk;
        }

        // How many parts of its kind the body has before it: the left one of two comes first.
        private static int Before(Pawn pawn, BodyPartRecord part)
        {
            int n = 0;
            List<BodyPartRecord> all = pawn.RaceProps.body.AllParts;
            for (int i = 0; i < all.Count && all[i] != part; i++)
            {
                if (all[i].def == part.def)
                {
                    n++;
                }
            }
            return n;
        }

        private static bool IsLeft(Pawn pawn, BodyPartRecord part)
        {
            return Before(pawn, part) == 0;
        }

        // Lost parts shrink to a raw stump.
        private static void Apply(One me, int gone)
        {
            me.state.lost = gone;
            for (int i = 0; i < State.Areas; i++)
            {
                string bone = (gone & 1 << i) != 0 ? Motion.StumpBone(i) : null;
                if (bone != null)
                {
                    me.wounds.Add(new Wound { at = near.joints[near.Bone(bone)], radius = Motion.StumpSize * (i < State.HandL ? 1.2f : 1f), depth = 0f });
                }
            }
        }

        // ---- meshes

        // The detailed model up close; the light one from a distance, and sooner the more of them there are.
        private static void Choose(One me, float pixels)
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
        private static void Make(Body b, FigureModel model, One me, Color tint)
        {
            bool textured = model == near && skin != null, smooth = SmoothFigures.AnimalsOn;
            Color32 over = tint;
            if (b.solid != null && b.stamp == me.woundStamp && b.tint.r == over.r && b.tint.g == over.g && b.tint.b == over.b && b.textured == textured && b.smooth == smooth)
            {
                return;
            }
            Release(b);
            b.stamp = me.woundStamp;
            b.tint = over;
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
            b.from = (Vector3[])model.rest.Clone();
            if (me.wounds.Count > 0)
            {
                for (int k = 0; k < me.wounds.Count; k++)
                {
                    Wound w = me.wounds[k];
                    float wide = w.radius * 1.7f;
                    for (int i = 0; i < n; i++)
                    {
                        if (model.outlined[i] != 1)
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
                c = new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, 1f);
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
                if (model.outlined[model.triangles[i]] != 0)
                {
                    lines.Add(model.triangles[i]); lines.Add(model.triangles[i + 1]); lines.Add(model.triangles[i + 2]);
                }
            }
            if (me.build.mirrored)
            {
                Turn(tris);
                Turn(lines);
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
            b.solid = new Mesh { name = "Revenant" };
            b.solid.SetVertices(b.at);
            b.solid.SetNormals(b.normal);
            b.colours = colours.ToArray();
            b.melting = null;
            b.solid.SetColors(colours);
            b.solid.SetUVs(0, uv);
            b.solid.SetUVs(1, tags);
            b.solid.SetTriangles(tris, 0);
            b.solid.MarkDynamic();
            b.line = new Mesh { name = "RevenantOutline" };
            b.line.SetVertices((Vector3[])model.rest.Clone());
            b.line.SetColors(dark);
            b.line.SetUVs(0, none);
            b.line.SetUVs(1, lineTags);
            b.line.SetTriangles(lines, 0);
            b.line.MarkDynamic();
        }

        // Winds the faces the other way round.
        private static void Turn(List<int> tris)
        {
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                int a = tris[i + 1];
                tris[i + 1] = tris[i + 2];
                tris[i + 2] = a;
            }
        }

        private static Color32 Shade(Color c, float by)
        {
            return new Color32((byte)Mathf.Clamp(c.r * by * 255f, 0f, 255f), (byte)Mathf.Clamp(c.g * by * 255f, 0f, 255f), (byte)Mathf.Clamp(c.b * by * 255f, 0f, 255f), 255);
        }

        // Poses the meshes when it is their turn: up close every frame, from a distance every second to fourth, not all in the same one.
        private static void Pose(Body b, FigureModel model, Motion pose, One me, int id, bool close)
        {
            int frame = Time.frameCount;
            if (b.posedFrame == frame || b.age <= 0f)
            {
                return;                                   // done, or the game is paused
            }
            float melted = me.dying != null ? me.dying.Done : 0f;
            if (melted <= 0f && me.state.live <= 0f && (me.state.hang <= 0f || me.state.hang >= 1f) && Still(me) && b.age > 0.5f && b.age < 30f)
            {
                return;                                   // a corpse: nothing moves
            }
            if (melted <= 0f && b.age < 0.5f && frame - b.posedFrame < 8)
            {
                int every = close ? (crowd > 14 ? 2 : 1) : crowd > 45 ? 4 : crowd > 20 ? 3 : 2;
                bool asleep = Still(me);
                if ((frame + id) % every != 0 || asleep && b.age < (me.state.live > 0f ? 0.05f : 0.45f))
                {
                    return;
                }
            }
            pose.Pose(me.state, me.build);
            me.mark = me.build.mirrored ? new Vector3(-pose.mark.x, pose.mark.y, pose.mark.z) : pose.mark;
            Vector3[] shell = close ? nearShell : farShell;
            model.Skin(pose.bones, Api.OutlineWidth * (close ? 0.6f : 0.9f), b.from, b.extra, b.at, b.normal, shell, me.build.mirrored);
            if (melted > 0f)
            {
                Vector3 low, high;
                pose.Trunk(out low, out high);
                if (me.build.mirrored)
                {
                    low.x = -low.x;
                    high.x = -high.x;
                }
                b.melting = b.melting ?? new Color32[b.colours.Length];
                System.Array.Copy(b.colours, b.melting, b.colours.Length);
                Melt.Apply(melted, model.rest, model.rest.Length, b.extra, b.at, b.normal, shell, b.melting, low, high, me.went, me.state.time);
                b.solid.SetColors(b.melting);
            }
            b.solid.SetVertices(b.at);
            b.solid.SetNormals(b.normal);
            b.line.SetVertices(shell);
            b.posedFrame = frame;
            b.age = 0f;
        }

        private static bool Materials(Color tint)
        {
            if (materialFrame == Time.frameCount)
            {
                return plain != null;
            }
            materialFrame = Time.frameCount;
            if (sample == null)
            {
                Texture2D texture = ContentFinder<Texture2D>.Get("AnimatedEntities/Revenant", false);
                ModelData data = new ModelData { Positions = new[] { Vector3.zero, new Vector3(0f, 0.1f, 0f), new Vector3(0.1f, 0f, 0f) } };
                if (texture != null)
                {
                    data.UVs = new Vector2[3];
                    data.Material = new int[3];
                    data.Materials = new[] { new ModelDataMaterial { Name = "Revenant_skin", Texture = texture, Tinted = true } };
                }
                sample = Api.CreateModel(data);
            }
            // In the order IsoRim makes them: the plain faces, the outline, the textured faces (none with its textured models off).
            Api.ModelParts(sample, tint, null, parts);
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

        // The textured skin in a colour: rotting and risen ones have their own.
        private static Material SkinFor(Color tint)
        {
            if (tint == Color.white)
            {
                return skin;
            }
            Api.ModelParts(sample, tint, null, parts);
            Material last = null;
            int plains = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                if (!parts[i].Outline && plains++ > 0)
                {
                    last = parts[i].Material;
                }
            }
            return last ?? skin;
        }

        private static Color TintOf(Pawn pawn)
        {
            bool rotting = pawn.IsShambler || pawn.Dead && pawn.Drawer != null && pawn.Drawer.renderer != null && pawn.Drawer.renderer.CurRotDrawMode == RotDrawMode.Rotting;
            if (!rotting)
            {
                return Color.white;
            }
            Color c = PawnRenderUtility.GetRottenColor(Color.white);
            return new Color(c.r, c.g, c.b, 1f);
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
            foreach (KeyValuePair<int, One> pair in ones)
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
                ones.Remove(stale[i]);
            }
        }
    }
}
