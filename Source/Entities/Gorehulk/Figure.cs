using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using IsoRim;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace AnimatedEntities.Gorehulk
{
    // Draws gorehulks in place of IsoRim's model (Api.AddFigureDrawer), in IsoRim's own materials. Two models: a detailed one
    // with a texture close by, and one of a few hundred faces from a distance or in a swarm, posed less often. If anything here
    // throws, IsoRim drops this drawer and draws its own gorehulk again.
    public static class HulkFigure
    {
        internal static EntityLook Look;            // what the settings say of it

        private const float Scale = 1f;                 // the model's cells to the game's
        private const float NearPixels = 44f;           // pixels a cell from which the detailed model is drawn
        private const int Volley = 7;                   // spines shot at once
        private const float GrowFrom = 0.8f, Grown = 11f;    // seconds after a shot in which a spine grows back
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
            public int posedFrame = -1000;
            public float age = 1000f;   // seconds since it was posed
        }

        private struct Wound
        {
            public Vector3 at;
            public float radius, depth;
        }

        private sealed class Hulk
        {
            public HulkState state;
            public readonly Body near = new Body(), far = new Body();
            public bool detailed, was;          // drawn with the detailed model; drawn at all before
            public int frame = -1000;
            public Stance blow;                 // the melee blow being struck, when, and with what
            public int blowTick = -100000, shotTick = -100000, warmLeft = -1;
            public bool left;                   // struck with the model's left club
            public float spin;                  // degrees a second it is falling
            public HulkBuild build;
            public bool carried;                // in someone's arms, and which way round
            public float heldYaw;
            public float? yaw;                  // the way it last faced
            public Limp limp;                   // its body once it can't hold itself up
            public int[] shotAt;                // per spine: the tick it was shot, or null while none was
            public readonly bool[] lost = new bool[4];    // clusters of spines torn away
            public int lookFrame = -1000;
            public Thing prey;                  // what its head follows
            public readonly List<Wound> wounds = new List<Wound>();
            public int woundStamp, woundHash, woundFrame = -1000;
        }

        private static HulkModel near, far;
        private static HulkPose nearPose, farPose;
        private static Vector3[] nearShell, farShell;
        private static float[] lengths;
        private static List<int> headSpots, leftSpots, rightSpots, leftLeg, rightLeg, bodySpots;    // vertices of the detailed model a wound may be put at
        private static readonly Dictionary<int, Hulk> hulks = new Dictionary<int, Hulk>();
        private static readonly List<int> stale = new List<int>();
        private static int swept, countFrame, count, crowd;

        private static ModelHandle sample;      // one textured triangle, only to be given IsoRim's materials
        private static readonly List<FigureMeshPart> parts = new List<FigureMeshPart>();
        private static Material plain, skin, outline;
        private static int materialFrame = -1;

        public static void Start(string folder)
        {
            near = HulkModel.Load(Path.Combine(folder, "near.txt"));
            far = HulkModel.Load(Path.Combine(folder, "far.txt"));
            nearPose = new HulkPose(near);
            farPose = new HulkPose(far);
            nearShell = new Vector3[near.rest.Length];
            farShell = new Vector3[far.rest.Length];
            lengths = new float[near.roots.Count];
            headSpots = Spots("head", "neck", "jaw");
            leftSpots = Spots("armL", "foreL", "clubL");
            rightSpots = Spots("armR", "foreR", "clubR");
            leftLeg = Spots("legL");
            rightLeg = Spots("legR");
            bodySpots = Spots("belly", "spine", "chest", "lump", "pelvis");
        }

        private static List<int> Spots(params string[] starts)
        {
            List<int> found = new List<int>();
            for (int i = 0; i < near.rest.Length; i++)
            {
                string bone = near.names[near.bones[i * HulkModel.PerVertex]];
                // Where it can be seen: not underneath, not on a foot, not in the mouth.
                if (!near.outlined[i] || near.normals[i].y < -0.25f || bone.EndsWith("foot") || i >= near.flesh || bone == "head" && near.rest[i].z > 0.22f)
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
            if (pawn == null || pawn.def.defName != "Gorehulk" || !Materials(Color.white))
            {
                return false;
            }
            Hulk me;
            if (!hulks.TryGetValue(pawn.thingIDNumber, out me))
            {
                me = new Hulk { build = HulkBuild.Of(pawn.thingIDNumber) };
                me.limp = Limp.Of(pawn);
                hulks[pawn.thingIDNumber] = me;
            }
            int frame = Time.frameCount;
            bool first = me.frame != frame, fresh = frame - me.frame > 3;
            Building_HoldingPlatform platform = pawn.ParentHolder as Building_HoldingPlatform;
            bool dead = pawn.Dead, limp = platform == null && (dead || pawn.Downed || CarriedHook.Carrier(pawn) != null);
            Pawn carrier = CarriedHook.Carrier(pawn);
            limp |= platform == null && pawn.GetPosture() != PawnPosture.Standing;
            float size = Scale * Look.size;
            float lift = platform != null ? Api.SurfaceHeight(platform) : Carried.LiftOf(pawn, ref loc) + Corpses.RestHeight(pawn);

            Stance_Busy busy = !limp && platform == null && pawn.stances != null ? pawn.stances.curStance as Stance_Busy : null;
            float yaw, phase = 0f, gait = 0f;
            if (platform != null)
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
                yaw = me.yaw ?? pawn.Rotation.AsAngle + (HulkPose.Random(3, pawn.thingIDNumber) - 0.5f) * 60f;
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
                Animals.Track(pawn, loc, limp, HulkPose.Stride * size, out yaw, out phase, out gait, face);
            }

            if (carrier != null)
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
                me.limp.Update(pawn, loc, yaw, size, limp && platform == null, fresh, me.carried, me.build.mirrored, (standing, going) => nearPose.GoLimp(standing ? Stands(pawn.thingIDNumber) : me.state, me.build, going));
                me.state.doll = me.limp.doll;
                me.state.limp = me.limp.shows;
                Advance(me, pawn, busy, yaw, phase, gait, limp, dead, platform != null, flash, fresh);
                me.frame = frame;
            }

            Vector3 position = new Vector3(loc.x, lift, loc.z);
            Matrix4x4 place = Matrix4x4.Translate(position) * Matrix4x4.Rotate(Quaternion.AngleAxis(yaw, Vector3.up)) * Matrix4x4.Scale(new Vector3(size, size, size));
            Vector3 lies = me.limp.Lies(place, position, me.build.mirrored);
            ctx?.NoteSelectionBox(lies, yaw, platform != null ? lift : 0f, new Vector3(-0.62f, 0f, limp ? -0.8f : -0.35f) * size, new Vector3(0.62f, limp ? 0.7f : 1.65f, limp ? 0.8f : 0.35f) * size);
            if (Api.FigureVisible(new Bounds(new Vector3(0f, 0.9f, 0f), new Vector3(3.2f, 2.6f, 3.2f)), place))
            {
                float pixels = PixelsPerCell(position);
                if (first)
                {
                    Choose(me, pixels);
                    Injuries(me, pawn, frame, fresh);
                }
                Body body = me.detailed ? me.near : me.far;
                HulkModel model = me.detailed ? near : far;
                Color tint = TintOf(pawn);
                Make(body, model, me, tint);
                Pose(body, model, me.detailed ? nearPose : farPose, me, pawn.thingIDNumber, me.detailed);
                Api.SubmitFigureMesh(body.solid, body.textured ? SkinFor(tint) : plain, place, null, FigureMeshFlags.LightPass | FigureMeshFlags.NoCull, 0, flash);
                if (outline != null && (me.detailed || pixels > 24f))
                {
                    Api.SubmitFigureMesh(body.line, outline, place, null, FigureMeshFlags.Outline | FigureMeshFlags.NoCull, 0, 0f);
                }
                if (lift <= 0f && (ctx == null || !ctx.Measuring))
                {
                    GroundShadows.Blob(lies, yaw, (limp ? 0.55f : 0.46f) * size, (limp ? 0.85f : 0.40f) * size);
                }
            }
            Sweep(frame);
            return true;
        }

        // ---- what it is doing

        private static void Advance(Hulk me, Pawn pawn, Stance_Busy busy, float yaw, float phase, float gait, bool limp, bool dead, bool held, float flash, bool fresh)
        {
            HulkState s = me.state;
            float dt = Find.TickManager.Paused ? 0f : Mathf.Min(Time.deltaTime, 0.1f);
            int now = Find.TickManager.TicksGame;

            // Shooting (its ability's warmup), and the moment the spines go: the warmup run out rather than broken off.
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
                    Loose(me, now, pawn.thingIDNumber);
                }
                me.warmLeft = -1;
            }

            // A melee blow lands as its cooldown starts; toward the cooldown's end it hauls the club back for the next.
            Stance_Cooldown cool = busy as Stance_Cooldown;
            bool striking = cool != null && cool.verb != null && cool.verb.IsMeleeAttack;
            float ready = 0f;
            if (striking)
            {
                if (!ReferenceEquals(me.blow, cool))
                {
                    me.blow = cool;
                    me.blowTick = fresh ? now - 100 : now;
                    // (The game's groups are crossed: its left club's body part is in the group named for the right.)
                    Tool tool = cool.verb.tool;
                    bool left = tool != null && tool.linkedBodyPartsGroup != null && tool.linkedBodyPartsGroup.defName == "RightFleshClub";
                    me.left = left != me.build.mirrored;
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
            Ease(ref s.aim, aiming ? 1f : 0f, aiming ? 3.2f : 14f, dt, fresh);
            Ease(ref s.held, held ? 1f : 0f, 3f, dt, fresh);
            Ease(ref s.flinch, flash > 0.35f && !limp ? 1f : 0f, flash > 0.35f ? 16f : 3.5f, dt, fresh);
            Ease(ref s.backL, me.left && blow < 0.3f ? ready : 0f, blow > 0.3f ? 16f : 3.2f, dt, fresh);
            Ease(ref s.backR, !me.left && blow < 0.3f ? ready : 0f, blow > 0.3f ? 16f : 3.2f, dt, fresh);
            s.hitL = me.left ? blow : 0f;
            s.hitR = me.left ? 0f : blow;
            s.shot = Mathf.Max(0f, (now - me.shotTick) / 60f);

            float look = dead || limp ? 0f : LookAt(me, pawn, yaw, fresh);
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

        // How far to turn its head to keep its eyes on what it is after, or else on the nearest colonist.
        private static float LookAt(Hulk me, Pawn pawn, float yaw, bool fresh)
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

        // The spines of a shot: from the chest while it has any left, then from the shoulders.
        private static void Loose(Hulk me, int now, int seed)
        {
            int n = near.roots.Count;
            if (me.shotAt == null)
            {
                me.shotAt = new int[n];
                for (int i = 0; i < n; i++)
                {
                    me.shotAt[i] = -1000000;
                }
            }
            int left = Volley, from = (int)(HulkPose.Random(now, seed) * n);
            for (int pass = 0; pass < 2 && left > 0; pass++)
            {
                for (int i = 0; i < n && left > 0; i++)
                {
                    int k = (from + i * 7) % n;
                    int cluster = near.clusters[k];
                    if ((pass == 0 ? cluster == 0 : cluster == 1 || cluster == 2) && !me.lost[cluster] && now - me.shotAt[k] > Grown * 60f)
                    {
                        me.shotAt[k] = now;
                        left--;
                    }
                }
            }
        }

        // How long each spine is now.
        private static void Lengths(Hulk me, float[] into)
        {
            int now = Find.TickManager.TicksGame;
            for (int i = 0; i < into.Length; i++)
            {
                float length = me.lost[near.clusters[i]] ? 0f : 1f;
                if (length > 0f && me.shotAt != null)
                {
                    length = Mathf.SmoothStep(0f, 1f, ((now - me.shotAt[i]) / 60f - GrowFrom) / (Grown - GrowFrom));
                }
                into[i] = length;
            }
        }

        // How one just standing there is, for a doll of one that went down unseen.
        private static HulkState Stands(int seed)
        {
            return new HulkState { live = 1f, shot = 1000f, seed = seed };
        }

        // Going down: its knees give, then it falls on its face, faster and faster, and the flesh bounces once.
        private static void Fall(Hulk me, ref HulkState s, bool limp, float dt, bool fresh)
        {
            const float Flat = 88f;
            if (s.doll != null && limp)
            {
                s.kneel = 1f;           // (from there it gets up, if it does)
                s.pitch = Flat;
                me.spin = 0f;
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
            s.kneel = Mathf.MoveTowards(s.kneel, 1f, (1.2f + 3.2f * s.kneel) * dt);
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
        private static void Injuries(Hulk me, Pawn pawn, int frame, bool fresh)
        {
            if (!fresh && frame - me.woundFrame < 15 || pawn.health == null)
            {
                return;
            }
            me.woundFrame = frame;
            List<Hediff> all = pawn.health.hediffSet.hediffs;
            Missing gone = default(Missing);
            int hash = EntitiesMod.Settings.wounds ? 17 : 18;
            for (int i = 0; i < all.Count; i++)
            {
                Hediff h = all[i];
                if (h is Hediff_MissingPart && h.Part != null)
                {
                    gone.Add(pawn, h.Part);
                }
                if (h is Hediff_Injury)
                {
                    unchecked { hash = (hash * 31 + h.loadID) * 31 + Mathf.CeilToInt(h.Severity / 2f); }
                }
            }
            hash = unchecked(hash * 31 + gone.Hash);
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
                List<int> spots = SpotsFor(pawn, h.Part, me.build.mirrored);
                if (spots.Count == 0)
                {
                    continue;
                }
                int spot = spots[Mathf.Min(spots.Count - 1, (int)(HulkPose.Random(h.loadID, 91) * spots.Count))];
                float bad = Mathf.Clamp01(h.Severity / 14f);
                me.wounds.Add(new Wound { at = near.rest[spot], radius = 0.045f + 0.075f * bad, depth = 0.008f + 0.016f * bad });
            }
        }

        // Which of its parts are gone, left and right as the game has them.
        private struct Missing
        {
            public bool head, armL, armR, clubL, clubR, legL, legR, spinesC, spinesL, spinesR;

            public int Hash
            {
                get
                {
                    return (head ? 1 : 0) | (armL ? 2 : 0) | (armR ? 4 : 0) | (clubL ? 8 : 0) | (clubR ? 16 : 0) | (legL ? 32 : 0) | (legR ? 64 : 0) | (spinesC ? 128 : 0) | (spinesL ? 256 : 0) | (spinesR ? 512 : 0);
                }
            }

            public void Add(Pawn pawn, BodyPartRecord part)
            {
                bool left = IsLeft(pawn, part);
                switch (part.def.defName)
                {
                    case "Head":
                    case "Neck":
                    case "Skull":
                        head = true;
                        break;
                    case "Shoulder":
                        if (left) { armL = spinesL = true; } else { armR = spinesR = true; }
                        break;
                    case "FleshClub_Gorehulk":
                        if (left) { clubL = true; } else { clubR = true; }
                        break;
                    case "Leg":
                        if (left) { legL = true; } else { legR = true; }
                        break;
                    case "SpineLauncher_Gorehulk":
                        if (Under(part, "Shoulder") == null) { spinesC = true; }
                        else if (left) { spinesL = true; }
                        else { spinesR = true; }
                        break;
                }
            }
        }

        private static BodyPartRecord Under(BodyPartRecord part, string def)
        {
            while (part != null && part.def.defName != def)
            {
                part = part.parent;
            }
            return part;
        }

        // The shoulder or leg it belongs to is the body's first: the left one.
        private static bool IsLeft(Pawn pawn, BodyPartRecord part)
        {
            BodyPartRecord limb = Under(part, "Shoulder") ?? Under(part, "Leg");
            if (limb == null)
            {
                return false;
            }
            List<BodyPartRecord> all = pawn.RaceProps.body.AllParts;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].def == limb.def)
                {
                    return all[i] == limb;
                }
            }
            return false;
        }

        private static List<int> SpotsFor(Pawn pawn, BodyPartRecord part, bool mirrored)
        {
            if (part == null)
            {
                return bodySpots;
            }
            bool left = IsLeft(pawn, part) != mirrored;
            if (Under(part, "Shoulder") != null)
            {
                return left ? leftSpots : rightSpots;
            }
            if (Under(part, "Leg") != null)
            {
                return left ? leftLeg : rightLeg;
            }
            return Under(part, "Neck") != null ? headSpots : bodySpots;
        }

        // Lost parts shrink to a raw stump, and lost clusters of spines are bare.
        private static void Apply(Hulk me, Missing gone)
        {
            bool turned = me.build.mirrored;
            me.state.noHead = gone.head;
            me.state.noArmL = turned ? gone.armR : gone.armL;
            me.state.noArmR = turned ? gone.armL : gone.armR;
            me.state.noClubL = turned ? gone.clubR : gone.clubL;
            me.state.noClubR = turned ? gone.clubL : gone.clubR;
            me.state.noLegL = turned ? gone.legR : gone.legL;
            me.state.noLegR = turned ? gone.legL : gone.legR;
            me.lost[0] = gone.spinesC;
            me.lost[1] = turned ? gone.spinesR : gone.spinesL;
            me.lost[2] = turned ? gone.spinesL : gone.spinesR;
            Stump(me, me.state.noHead, "head", 0.24f);
            Stump(me, me.state.noArmL, "armL", 0.24f);
            Stump(me, me.state.noArmR, "armR", 0.22f);
            Stump(me, me.state.noClubL && !me.state.noArmL, "clubL", 0.22f);
            Stump(me, me.state.noClubR && !me.state.noArmR, "clubR", 0.20f);
            Stump(me, me.state.noLegL, "legLlow", 0.20f);
            Stump(me, me.state.noLegR, "legRlow", 0.20f);
            if (gone.spinesC)
            {
                me.wounds.Add(new Wound { at = new Vector3(0.17f, 1.10f, 0.26f), radius = 0.12f, depth = 0.02f });
            }
        }

        private static void Stump(Hulk me, bool gone, string bone, float radius)
        {
            if (gone)
            {
                me.wounds.Add(new Wound { at = near.joints[near.Bone(bone)], radius = radius, depth = 0f });
            }
        }

        // ---- meshes

        // The detailed model up close; the light one from a distance, and sooner the more of them there are.
        private static void Choose(Hulk me, float pixels)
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
        private static void Make(Body b, HulkModel model, Hulk me, Color tint)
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
            b.from = (Vector3[])model.rest.Clone();    // its own: its spines grow and rise
            if (me.wounds.Count > 0)
            {
                for (int k = 0; k < me.wounds.Count; k++)
                {
                    Wound w = me.wounds[k];
                    float wide = w.radius * 1.7f;
                    for (int i = 0; i < n; i++)
                    {
                        if (!model.outlined[i] || i >= model.flesh)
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
                if (model.outlined[model.triangles[i]])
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
            b.solid = new Mesh { name = "Gorehulk" };
            b.solid.SetVertices(b.at);
            b.solid.SetNormals(b.normal);
            b.solid.SetColors(colours);
            b.solid.SetUVs(0, uv);
            b.solid.SetUVs(1, tags);
            b.solid.SetTriangles(tris, 0);
            b.solid.MarkDynamic();
            b.line = new Mesh { name = "GorehulkOutline" };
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
        private static void Pose(Body b, HulkModel model, HulkPose pose, Hulk me, int id, bool close)
        {
            int frame = Time.frameCount;
            if (b.posedFrame == frame || b.age <= 0f)
            {
                return;                                   // done, or the game is paused
            }
            if (me.state.live <= 0f && (me.state.hang <= 0f || me.state.hang >= 1f) && (me.limp.doll != null ? me.limp.Asleep : me.state.pitch >= 88f && me.spin == 0f) && b.age > 0.5f && b.age < 30f)
            {
                return;                                   // a corpse: nothing moves
            }
            if (b.age < 0.5f && frame - b.posedFrame < 8)
            {
                int every = close ? (crowd > 14 ? 2 : 1) : crowd > 45 ? 4 : crowd > 20 ? 3 : 2;
                bool asleep = me.limp.doll != null ? me.limp.Asleep : me.state.kneel >= 1f && me.state.pitch >= 87f && me.spin == 0f;
                if ((frame + id) % every != 0 || asleep && b.age < (me.state.live > 0f ? 0.05f : 0.45f))
                {
                    return;
                }
            }
            pose.Pose(me.state, me.build);
            Lengths(me, lengths);
            HulkState s = me.state;
            model.Bristle(b.from, lengths, (0.12f + 0.04f * Mathf.Sin(s.time * 1.7f)) * s.live + 0.28f * s.rage + 0.75f * s.aim - 0.2f * s.held);
            Vector3[] shell = close ? nearShell : farShell;
            model.Skin(pose.bones, Api.OutlineWidth * (close ? 0.6f : 0.9f), b.from, b.extra, b.at, b.normal, shell, me.build.mirrored);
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
                Texture2D texture = ContentFinder<Texture2D>.Get("AnimatedEntities/Gorehulk", false);
                ModelData data = new ModelData { Positions = new[] { Vector3.zero, new Vector3(0f, 0.1f, 0f), new Vector3(0.1f, 0f, 0f) } };
                if (texture != null)
                {
                    data.UVs = new Vector2[3];
                    data.Material = new int[3];
                    data.Materials = new[] { new ModelDataMaterial { Name = "gorehulk_skin", Texture = texture, Tinted = true } };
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
            foreach (KeyValuePair<int, Hulk> pair in hulks)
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
                hulks.Remove(stale[i]);
            }
        }
    }
}
