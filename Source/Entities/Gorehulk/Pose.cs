using UnityEngine;

namespace AnimatedEntities.Gorehulk
{
    // How one gorehulk differs from the next: the same skeleton and skin, but no two swollen alike.
    public sealed class HulkBuild
    {
        public bool mirrored;
        public readonly float[] lumps = new float[5], fingers = new float[5];
        public float hand, clubL, clubR, belly, head;

        public static HulkBuild Of(int seed)
        {
            HulkBuild b = new HulkBuild { mirrored = HulkPose.Random(1, seed) < 0.5f };
            for (int i = 0; i < 5; i++)
            {
                b.lumps[i] = Mathf.Lerp(0.72f, 1.30f, HulkPose.Random(10 + i, seed));
            }
            b.hand = HulkPose.Random(20, seed) < 0.30f ? 0.05f : Mathf.Lerp(0.85f, 1.25f, HulkPose.Random(21, seed));
            float flank = HulkPose.Random(22, seed) < 0.35f ? 0.05f : Mathf.Lerp(0.85f, 1.3f, HulkPose.Random(23, seed));
            float hump = HulkPose.Random(24, seed) < 0.35f ? 0.05f : Mathf.Lerp(0.85f, 1.4f, HulkPose.Random(25, seed));
            for (int i = 0; i < 5; i++)
            {
                b.fingers[i] = i < 3 ? flank : hump;
            }
            b.clubL = Mathf.Lerp(0.88f, 1.18f, HulkPose.Random(26, seed));
            b.clubR = Mathf.Lerp(0.85f, 1.30f, HulkPose.Random(27, seed));
            b.belly = Mathf.Lerp(0.94f, 1.10f, HulkPose.Random(28, seed));
            b.head = Mathf.Lerp(0.92f, 1.08f, HulkPose.Random(29, seed));
            return b;
        }
    }

    // What the gorehulk is doing now; each 0..1 unless said otherwise. Left and right are the model's (before mirroring).
    public struct HulkState
    {
        public float phase, gait;    // radians, one turn a stride, by the ground covered; standing .. walking
        public float rage;           // an enemy near
        public float aim;            // hunched, spines on end, about to shoot
        public float shot;           // seconds since it shot; big: long ago
        public float backL, backR, hitL, hitR;   // a club drawn back; driven home
        public float flinch;
        public float kneel;          // down on its knees
        public float pitch;          // degrees fallen forward from there
        public float hang;           // carried: arms, legs and head hang down
        public float held;           // chained down on its back
        public float look;           // degrees it turns its head to the right
        public float live, time;
        public int seed;
        internal Doll doll;              // gone limp: how it lies; null: it holds itself up
        public float limp;               // how much of the doll shows, the rest being its own pose: 1 .. 0 as it gets up
        public bool noClubL, noClubR, noArmL, noArmR, noLegL, noLegR, noHead;
    }

    // Works out every bone's move from rest. It is heavy: every movement starts late, goes too far and has to be stopped.
    // Turns are in degrees: x forward and down, y to the right, z over to its left.
    public sealed class HulkPose
    {
        private struct Leg
        {
            public int up, low, foot;
            public Vector3 a, b, c;
            public float side, at;
            public bool lame;            // dragged along
        }

        private readonly HulkModel model;
        private readonly Vector3[] turn, shift;
        private readonly float[] size;
        private readonly Leg[] legs = new Leg[2];
        private readonly int pelvis, belly, spine, chest, neck, head, jaw, hand, firstLeg;
        private readonly int[] arm = new int[2], fore = new int[2], club = new int[2], fing = new int[2], lump = new int[5], hf = new int[5], xf = new int[5];
        public readonly Matrix4x4[] bones;

        public HulkPose(HulkModel m)
        {
            model = m;
            int n = m.names.Count;
            turn = new Vector3[n];
            shift = new Vector3[n];
            size = new float[n];
            bones = new Matrix4x4[n];
            pelvis = m.Bone("pelvis"); belly = m.Bone("belly"); spine = m.Bone("spine"); chest = m.Bone("chest"); neck = m.Bone("neck"); head = m.Bone("head"); jaw = m.Bone("jaw"); hand = m.Bone("hand");
            for (int i = 0; i < 2; i++)
            {
                string s = i == 0 ? "L" : "R";
                arm[i] = m.Bone("arm" + s); fore[i] = m.Bone("fore" + s); club[i] = m.Bone("club" + s); fing[i] = m.Bone("fing" + s);
                Leg l = new Leg { up = m.Bone("leg" + s + "up"), low = m.Bone("leg" + s + "low"), foot = m.Bone("leg" + s + "foot"), side = i == 0 ? -1f : 1f, at = i == 0 ? 0f : 0.54f, lame = i == 1 };
                l.a = m.joints[l.up]; l.b = m.joints[l.low]; l.c = m.joints[l.foot];
                legs[i] = l;
            }
            for (int i = 0; i < 5; i++)
            {
                lump[i] = m.Bone("lump" + i); hf[i] = m.Bone("hf" + i); xf[i] = m.Bone("xf" + i);
            }
            firstLeg = legs[0].up;
        }

        // ---- gone limp (Doll)
        private DollFrame frame;
        private float[] sizes;

        // A doll that starts from how it stands now.
        internal Doll GoLimp(in HulkState s, HulkBuild build, Vector3 going)
        {
            HulkState from = s;
            from.doll = null;
            Pose(from, build);
            return new Doll(frame ?? (frame = new DollFrame(model.names, model.joints, model.parents, Plan)), bones, going);
        }

        // Lying as its doll does, or partly (getting up).
        private void Lie(in HulkState s, HulkBuild build)
        {
            const float Lost = 0.3f;
            if (sizes == null)
            {
                sizes = new float[bones.Length];
                System.Array.Fill(sizes, 1f);
            }
            sizes[head] = s.noHead ? Lost : build.head;
            sizes[club[0]] = s.noClubL ? Lost : build.clubL;
            sizes[club[1]] = s.noClubR ? Lost : build.clubR;
            sizes[arm[0]] = s.noArmL ? Lost : 1f;
            sizes[arm[1]] = s.noArmR ? Lost : 1f;
            sizes[legs[0].low] = s.noLegL ? Lost : 1f;
            sizes[legs[1].low] = s.noLegR ? Lost : 1f;
            sizes[belly] = build.belly;
            sizes[hand] = build.hand;
            for (int i = 0; i < 5; i++)
            {
                sizes[xf[i]] = build.fingers[i];
                sizes[lump[i]] = build.lumps[i];
            }
            s.doll.Lie(bones, sizes, s.limp, s.live > 0f ? 0.8f * Mathf.Sin(s.time * 1.6f) : 0f);
        }

        private static readonly DollPlan Plan = new DollPlan
        {
            hand = new[] { "clubL", "clubR" }, toe = null, sole = new Vector3(0f, -0.05f, 0.17f),
            tipL = new Vector3(0f, -0.44f, 0.18f), tipR = new Vector3(0f, -0.38f, 0.22f), crown = new Vector3(0f, 0.26f, -0.04f), chin = new Vector3(0f, 0.02f, 0.14f),
            hips = new Vector3(0.20f, 0.22f, 0.22f), waist = new Vector3(0.33f, 0.42f, 0.29f), shoulders = new Vector3(0.24f, 0.20f, 0.27f),
            skull = 0.13f, face = 0.10f, elbow = 0.17f, wrist = 0.17f, tip = 0.10f, knee = 0.13f, ankle = 0.10f, ball = 0.05f, lying = 0.50f, push = 0.6f,
            loose = { { "jaw", new Vector3(9f, 0f, 0f) }, { "belly", new Vector3(4f, 0f, 0f) } }
        };

        // Cells covered in one stride.
        public const float Stride = 1.02f;

        public void Pose(in HulkState s, HulkBuild build)
        {
            for (int i = 0; i < turn.Length; i++)
            {
                turn[i] = Vector3.zero;
                shift[i] = Vector3.zero;
                size[i] = 1f;
            }
            if (s.doll != null && s.limp >= 1f)
            {
                Lie(s, build);
                return;
            }
            float t = s.time + (s.seed & 1023) * 1.73f;
            float fallen = Mathf.Clamp01(s.pitch / 88f), down = Mathf.Max(fallen, s.kneel), up = (1f - down) * (1f - s.held);
            float g = s.gait * up, still = s.live * (1f - g);
            float p = s.phase;
            float slow = Mathf.Lerp(1.9f, 3.4f, s.rage);
            float breath = Mathf.Sin(t * slow) * s.live, after = Mathf.Sin(t * slow - 0.9f) * s.live;
            Vector3 move = Vector3.zero, tilt = Vector3.zero;

            // Walking: it throws its weight onto the good leg and hauls the lame one after it; belly and clubs swing on late.
            float lurch = Mathf.Sin(p + 0.35f), step = Mathf.Max(0f, Mathf.Sin(p - 0.5f));
            tilt.z += (8.5f * lurch + 1.5f) * g;
            tilt.x += (5f + 4.5f * Mathf.Cos(p - 0.3f)) * g;
            tilt.y -= 7f * Mathf.Sin(p + 0.9f) * g;
            move += new Vector3(-0.045f * lurch, 0.030f * step - 0.028f, 0.02f * Mathf.Sin(2f * p)) * g;
            turn[spine].y += 6f * Mathf.Sin(p + 0.5f) * g;
            turn[chest] += new Vector3(3f * Mathf.Sin(2f * p - 0.7f), 7f * Mathf.Sin(p + 0.2f), -5f * Mathf.Sin(p - 0.2f)) * g;
            shift[belly] += new Vector3(-0.022f * Mathf.Sin(p - 0.8f), 0.020f * Mathf.Sin(2f * p - 1.6f), 0f) * g;
            turn[belly].z += 5f * Mathf.Sin(p - 1.0f) * g;

            // Standing: it sways, and heaves for breath.
            float sway = Mathf.Sin(t * 0.63f) * still * up;
            tilt += new Vector3(0f, 0f, 2.2f * sway);
            move.x -= 0.018f * sway;
            turn[spine].x -= 2.0f * breath; turn[chest].x -= 2.4f * breath; turn[neck].x += 2.8f * breath;
            shift[belly].z += 0.012f * after * (1f - fallen);
            size[belly] = build.belly * (1f + 0.018f * after);

            // The head hangs and follows what it hunts, a little late.
            turn[neck] += new Vector3(4f * Mathf.Sin(t * 0.41f), s.look * 0.42f, 3f * Mathf.Sin(t * 0.53f)) * s.live;
            turn[head] += new Vector3(3f * Mathf.Sin(t * 0.77f + 1f), s.look * 0.58f, 5f * Mathf.Sin(t * 0.47f + 2f)) * s.live;
            turn[neck].z -= 4f * lurch * g;
            float moan = Mathf.Max(0f, Mathf.Sin(t * 0.71f + Mathf.Sin(t * 0.29f) * 2f));
            turn[jaw].x += (3f + 8f * moan + 11f * s.rage * (0.6f + 0.4f * breath)) * s.live + 13f * Mathf.Max(s.hitL, s.hitR) + 9f * s.aim + 14f * s.flinch + 5f * (1f - s.live);

            // The arms: dead weight. Each swings behind the step before.
            for (int i = 0; i < 2; i++)
            {
                float o = i == 0 ? -1f : 1f, a = Mathf.Sin(p + (i == 0 ? 0.6f : 0.6f + Mathf.PI)) , late = Mathf.Sin(p - 0.1f + (i == 0 ? 0f : Mathf.PI));
                turn[arm[i]] += new Vector3(15f * a, 0f, o * (4f + 3f * Mathf.Abs(lurch))) * g;
                turn[fore[i]].x += (-7f + 11f * late) * g;
                turn[club[i]].x += 7f * Mathf.Sin(p - 0.8f + i * Mathf.PI) * g;
                turn[arm[i]] += new Vector3(1.6f * Mathf.Sin(t * 0.9f + i * 2f), 0f, o * (1.5f * after + 5f * s.rage * up)) * still;
                turn[fore[i]].x -= 13f * s.rage * still * up;
                turn[fing[i]].x += (9f * Mathf.Sin(t * 1.3f + i) + 14f * s.rage * Mathf.Sin(t * 4.1f + i * 2f)) * s.live;
            }

            // The parts that are not its own move by themselves.
            turn[hand] += new Vector3(9f * Mathf.Sin(t * 0.8f), 8f * Mathf.Sin(t * 0.57f + 1f), 12f * Mathf.Sin(t * 0.66f + 2f)) * s.live;
            for (int i = 0; i < 5; i++)
            {
                float grasp = Mathf.Sin(t * 1.25f - i * 0.55f) + 0.5f * Mathf.Sin(t * 3.1f + i * 1.9f);
                turn[hf[i]].x += (15f * grasp + 18f * s.rage) * s.live;
                turn[xf[i]] += new Vector3(12f * Mathf.Sin(t * 1.05f + i * 1.3f), 10f * Mathf.Sin(t * 0.83f + i * 2.1f), 14f * Mathf.Sin(t * 1.4f - i * 0.8f)) * s.live;
                size[xf[i]] = build.fingers[i];
                size[lump[i]] = build.lumps[i] * (1f + 0.02f * Mathf.Sin(t * 2.3f + i * 1.7f) * s.live);
            }
            size[hand] = build.hand;
            size[head] = s.noHead ? 0.25f : build.head;
            size[club[0]] = s.noClubL ? 0.3f : build.clubL;
            size[club[1]] = s.noClubR ? 0.3f : build.clubR;
            size[arm[0]] = s.noArmL ? 0.3f : 1f;
            size[arm[1]] = s.noArmR ? 0.3f : 1f;

            // Shooting: it folds up round its chest, shuddering, then bursts open and rocks back.
            float tremble = Mathf.Sin(t * 47f) * s.aim;
            tilt.x += 7f * s.aim * up; move += new Vector3(0f, -0.045f, -0.03f) * (s.aim * up);
            turn[spine].x += 13f * s.aim + tremble; turn[chest].x += 11f * s.aim; turn[neck].x -= 13f * s.aim;
            float burst = s.shot < 2.5f ? Mathf.Exp(-3.1f * s.shot) * Mathf.Cos(9f * s.shot) : 0f;
            tilt.x -= 9f * burst * up; move.z -= 0.075f * Mathf.Max(0f, burst) * up;
            turn[spine].x -= 13f * burst; turn[chest].x -= 13f * burst; turn[neck].x += 15f * burst;
            shift[belly].y += 0.022f * Mathf.Sin(s.shot * 13f) * Mathf.Exp(-2.4f * Mathf.Min(s.shot, 9f));
            for (int i = 0; i < 2; i++)
            {
                float o = i == 0 ? -1f : 1f;
                turn[arm[i]] += new Vector3(-24f, 0f, -o * 9f) * s.aim + new Vector3(30f, 0f, o * 25f) * burst;
                turn[fore[i]].x -= 25f * s.aim;
            }

            // A club: hauled back and up, the whole body turned with it, then swung over and across.
            Swing(0, s.backL, s.hitL, up, ref tilt, ref move);
            Swing(1, s.backR, s.hitR, up, ref tilt, ref move);

            // Hit: the flesh gives and shakes.
            turn[spine] += new Vector3(-6f, 0f, 7f * Mathf.Sin(t * 3f)) * s.flinch;
            turn[head].x -= 9f * s.flinch;
            shift[belly].z -= 0.03f * s.flinch;
            tilt.x -= 4f * s.flinch * up;

            // Down: first onto its knees, slumped; then on its face, arms where they fell.
            float slump = s.kneel * (1f - fallen) * (1f - s.held);
            turn[spine].x += 9f * slump; turn[chest].x += 8f * slump; turn[neck].x += 17f * slump; turn[head].x += 8f * slump;
            turn[neck] += new Vector3(-20f, 26f, 0f) * fallen; turn[head] += new Vector3(-10f, 22f, 0f) * fallen;
            turn[arm[0]] += new Vector3(2f, 0f, -58f) * fallen; turn[fore[0]] += new Vector3(-2f, 0f, -38f) * fallen;
            turn[arm[1]] += new Vector3(5f, 0f, 24f) * fallen; turn[fore[1]] += new Vector3(-6f, 0f, 8f) * fallen;
            float crawl = Mathf.Max(0f, Mathf.Sin(t * 0.9f)) * s.live * fallen;
            turn[arm[0]].z -= 9f * crawl; turn[fore[0]].z += 14f * crawl;
            shift[belly].z -= 0.035f * fallen;

            float hang = s.hang * fallen, swing = 4f * Mathf.Sin(t * 2.6f);
            turn[arm[0]] += new Vector3(-62f + swing, 0f, 44f) * hang; turn[fore[0]].z += 34f * hang;
            turn[arm[1]] += new Vector3(-70f - swing, 0f, -18f) * hang;
            turn[neck] += new Vector3(32f, -20f, 0f) * hang; turn[head] += new Vector3(16f, -16f, 0f) * hang;
            turn[chest].x += 13f * hang; turn[spine].x += 9f * hang;

            // Chained down on its back: it heaves against the chains in fits.
            float fit = s.held * s.live * Mathf.Clamp01(1.7f * Mathf.Sin(t * 0.8f + 1.4f * Mathf.Sin(t * 0.31f)) - 0.4f);
            turn[arm[0]] += new Vector3(4f, 0f, -47f) * s.held + new Vector3(-26f * Mathf.Sin(t * 6.1f), 0f, 13f * Mathf.Sin(t * 5.3f)) * fit;
            turn[arm[1]] += new Vector3(4f, 0f, 47f) * s.held + new Vector3(-26f * Mathf.Sin(t * 5.7f + 1f), 0f, 13f * Mathf.Sin(t * 5.9f)) * fit;
            turn[spine].x += -13f * Mathf.Abs(Mathf.Sin(t * 2.9f)) * fit; turn[chest].z += 8f * Mathf.Sin(t * 4.3f) * fit;
            turn[head] += new Vector3(11f * Mathf.Sin(t * 5.1f), 20f * Mathf.Sin(t * 4.1f), 0f) * fit; turn[jaw].x += 12f * fit;
            shift[belly].y += 0.03f * Mathf.Sin(t * 5.8f) * fit;

            Vector3 hips = model.joints[pelvis];
            float high = Mathf.Lerp(Mathf.Lerp(hips.y, 0.415f, s.kneel), 0.365f, fallen);
            high = Mathf.Lerp(high, 0.375f, s.held);
            Vector3 at = new Vector3(0f, high, Mathf.Lerp(hips.z, -0.28f, Mathf.Max(fallen, s.held))) + move;
            float lean = s.pitch * (1f - s.held) - 90f * s.held + tilt.x * (1f - fallen);
            Matrix4x4 root = Matrix4x4.Translate(at) * Matrix4x4.Rotate(Quaternion.AngleAxis(tilt.y, Vector3.up) * Quaternion.AngleAxis(lean, Vector3.right) * Quaternion.AngleAxis(tilt.z, Vector3.forward)) * Matrix4x4.Translate(-hips);
            if (s.held > 0f)
            {
                root = Matrix4x4.Translate(new Vector3(0f, 0f, 0.42f * s.held)) * root;
            }

            for (int i = 0; i < firstLeg; i++)
            {
                int parent = model.parents[i];
                Vector3 j = model.joints[i], r = turn[i];
                Matrix4x4 m = Matrix4x4.Translate(j + shift[i]) * Matrix4x4.Rotate(Quaternion.AngleAxis(r.y, Vector3.up) * Quaternion.AngleAxis(r.x, Vector3.right) * Quaternion.AngleAxis(r.z, Vector3.forward));
                if (size[i] != 1f)
                {
                    m = m * Matrix4x4.Scale(new Vector3(size[i], size[i], size[i]));
                }
                bones[i] = (parent < 0 ? root : bones[parent]) * m * Matrix4x4.Translate(-j);
            }
            Place(legs[0], s, g, fallen, fit, t, s.noLegL);
            Place(legs[1], s, g, fallen, fit, t, s.noLegR);
            if (s.doll != null && s.limp > 0f)
            {
                Lie(s, build);
            }
        }

        private void Swing(int i, float back, float hit, float up, ref Vector3 tilt, ref Vector3 move)
        {
            if (back <= 0f && hit <= 0f)
            {
                return;
            }
            float o = i == 0 ? -1f : 1f;      // the side it is on
            tilt.y += (o * 13f * back - o * 17f * hit) * up;
            tilt.x += (-6f * back + 13f * hit) * up;
            move += new Vector3(0f, -0.03f * hit, 0.13f * hit - 0.05f * back) * up;
            turn[chest].y += o * 20f * back - o * 25f * hit;
            turn[chest].x += 9f * hit;
            turn[neck].y -= o * 16f * back - o * 18f * hit;
            turn[arm[i]] += new Vector3(-72f, 0f, o * 48f) * back + new Vector3(-74f, 0f, -o * 13f) * hit;
            turn[fore[i]].x += -52f * back - 9f * hit;
            turn[club[i]].x += 11f * hit;
            turn[arm[1 - i]] += new Vector3(-15f * back + 23f * hit, 0f, -o * 11f * hit);
        }

        private void Place(in Leg l, in HulkState s, float g, float fallen, float fit, float t, bool gone)
        {
            Matrix4x4 parent = bones[pelvis];
            Vector3 foot = l.c;
            float tip = 0f, toe = l.lame ? 9f : 4f;
            if (g > 0f)
            {
                float at = Mathf.Repeat(s.phase / (2f * Mathf.PI) - l.at, 1f), floor = l.lame ? 0.52f : 0.60f, reach = l.lame ? 0.150f : 0.205f, ahead, lift;
                if (at < floor)
                {
                    float u = at / floor;
                    ahead = Mathf.Lerp(reach, -reach, u);
                    lift = 0f;
                    tip = (l.lame ? 12f : 24f) * Mathf.SmoothStep(0f, 1f, (u - 0.65f) / 0.35f);
                }
                else
                {
                    float u = (at - floor) / (1f - floor);
                    ahead = Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0f, 1f, u));
                    lift = Mathf.Sin(Mathf.PI * u) * (l.lame ? 0.012f : 0.085f);
                    tip = l.lame ? Mathf.Lerp(12f, 0f, u) + 9f * Mathf.Sin(Mathf.PI * u) : Mathf.Lerp(24f, -10f, u) * (1f - u * u);
                }
                foot += new Vector3(0f, lift + 0.0016f * tip, ahead - (l.lame ? 0.035f : 0f)) * g;
                tip *= g;
            }
            foot.z += (l.side < 0f ? 0.05f : -0.03f) * s.rage * (1f - g);
            foot.z += 0.07f * (l.side < 0f ? s.hitR : s.hitL);
            // On its knees the feet lie behind it; fallen, the legs trail along the ground; on its back they kick.
            float kneel = s.kneel * (1f - s.held);
            foot = Vector3.Lerp(foot, new Vector3(l.c.x * 1.05f, 0.115f, -0.255f), kneel);
            tip = Mathf.Lerp(tip, 160f, kneel);
            Vector3 trail = parent.MultiplyPoint3x4(new Vector3(l.c.x * (l.side < 0f ? 1.15f : 1.35f), 0.115f + (l.side < 0f ? 0.02f : 0.05f), 0.185f));
            trail = Vector3.Lerp(trail, parent.MultiplyPoint3x4(new Vector3(l.c.x * 1.1f, 0.25f, 0.40f + l.side * 0.03f)), s.hang);
            foot = Vector3.Lerp(foot, trail, fallen);
            float kick = fit * Mathf.Max(0f, Mathf.Sin(t * 5.2f + (l.side < 0f ? 0f : 2.2f)));
            Vector3 laid = parent.MultiplyPoint3x4(new Vector3(l.c.x * 1.25f, 0.12f + 0.10f * kick, -0.13f + 0.12f * kick));
            foot = Vector3.Lerp(foot, laid, s.held);

            Quaternion body = parent.rotation;
            Vector3 hip = parent.MultiplyPoint3x4(l.a), to = foot - hip, pole = body * new Vector3(l.side * 0.25f, 0f, 1f);
            float one = (l.b - l.a).magnitude, two = (l.c - l.b).magnitude, d = Mathf.Clamp(to.magnitude, Mathf.Abs(one - two) + 0.02f, (one + two) * 0.997f);
            Vector3 dir = to.normalized, bend = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            float along = (one * one + d * d - two * two) / (2f * d);
            Vector3 knee = hip + dir * along + bend * Mathf.Sqrt(Mathf.Max(0f, one * one - along * along)), end = hip + dir * d;
            Quaternion a = Quaternion.FromToRotation(body * (l.b - l.a), knee - hip) * body, b = Quaternion.FromToRotation(a * (l.c - l.b), end - knee) * a;
            Quaternion flat = Quaternion.AngleAxis(l.side * toe, Vector3.up) * Quaternion.AngleAxis(tip, Vector3.right);
            Quaternion loose = b * Quaternion.AngleAxis(fallen > s.held ? 76f : 22f, Vector3.right);
            bones[l.up] = Move(hip, a, l.a, 1f);
            bones[l.low] = Move(knee, b, l.b, gone ? 0.3f : 1f);
            bones[l.foot] = gone ? bones[l.low] : Move(end, Quaternion.Slerp(flat, loose, Mathf.Max(fallen, s.held)), l.c, 1f);
        }

        private static Matrix4x4 Move(Vector3 to, Quaternion turned, Vector3 from, float scale)
        {
            Matrix4x4 m = Matrix4x4.Translate(to) * Matrix4x4.Rotate(turned);
            return (scale == 1f ? m : m * Matrix4x4.Scale(new Vector3(scale, scale, scale))) * Matrix4x4.Translate(-from);
        }

        internal static float Random(int n, int seed)
        {
            unchecked
            {
                uint h = (uint)(n * 374761393 + seed * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }
    }
}
