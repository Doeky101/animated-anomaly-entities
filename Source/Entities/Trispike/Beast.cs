using UnityEngine;

namespace AnimatedEntities.Trispike
{
    // The trispike: three beasts grown together, on six finger legs, three spikes over it. It scuttles in jerks like the
    // fingerspike, only heavier, and its three heads do not agree.
    public sealed partial class Motion
    {
        public const float Scale = 0.86f, HalfWidth = 0.62f, HalfDeep = 0.6f, Tall = 1.25f, StumpSize = 0.12f, WoundSize = 0.8f, Shadow = 1.35f;
        public static readonly int[] Shooters = { 0, 1, 3 };
        public static readonly bool Topples = false, Fixed = false;
        private const float WalkReach = 0.13f, RunReach = 0.20f, WalkDuty = 0.60f, RunDuty = 0.47f, WalkLift = 0.09f, RunLift = 0.13f;
        private static readonly int[] Limb = { 0, 1, 3 };          // State's limbs, in the order of the arrays below
        private readonly int[] arm = new int[3], fore = new int[3], hand = new int[3], spike = new int[3], head = new int[3], jaw = new int[3];

        // How each spike's limb lies when slack: its four joints.
        private static readonly Vector3[][] Lain =
        {
            new[] { new Vector3(-37f, -13f, 68f), new Vector3(-3f, -63f, -31f), new Vector3(-8f, 18f, 8f), new Vector3(-1f, 12f, 4f) },
            new[] { new Vector3(-45f, 43f, -70f), new Vector3(28f, 22f, 12f), new Vector3(20f, 9f, 14f), new Vector3(-18f, 8f, -17f) },
            new[] { new Vector3(-12f, -26f, -71f), new Vector3(15f, 20f, -33f), new Vector3(-5f, 3f, -28f), new Vector3(-42f, -32f, 37f) }
        };

        partial void Setup()
        {
            for (int i = 0; i < 3; i++)
            {
                string q = i == 0 ? "L" : i == 1 ? "R" : "M";
                arm[i] = model.Bone("arm" + q); fore[i] = model.Bone("fore" + q); hand[i] = model.Bone("hand" + q); spike[i] = model.Bone("spike" + q);
                head[i] = model.Bone("head" + i); jaw[i] = model.Bone("jaw" + i);
            }
            for (int i = 0; i < 3; i++)
            {
                end[arm[i]] = model.joints[fore[i]]; end[fore[i]] = model.joints[hand[i]]; end[hand[i]] = model.joints[spike[i]];
                thick[arm[i]] = 0.10f; thick[fore[i]] = 0.085f; thick[hand[i]] = 0.07f;
            }
            float[] early = { 0f, 0.05f, -0.07f, 0.04f, 0.07f, -0.04f };
            for (int i = 0; i < legs.Length; i++)
            {
                legs[i].at = ((i & 1) == 0 ? 0f : 0.5f) + early[i];
            }
        }

        // Its left legs are 0, 4 and 5; losing the left leg costs it the middle one there.
        private static bool LegLost(in State s, int leg)
        {
            return leg == 5 && s.noLegL || leg == 2 && s.noLegR;
        }

        public static string[] WoundBones(int area)
        {
            switch (area)
            {
                case State.Head: return new[] { "head0" };
                case State.ArmL: return new[] { "armL", "foreL", "handL" };
                case State.ArmR: return new[] { "armR", "foreR", "handR" };
                case State.Middle: return new[] { "armM", "foreM", "handM" };
                case State.LegL: return new[] { "leg0up", "leg4up", "leg0low", "leg4low" };
                case State.LegR: return new[] { "leg1up", "leg3up", "leg1low", "leg3low" };
                default: return new[] { "body", "head1", "head2" };
            }
        }

        public static string StumpBone(int area)
        {
            switch (area)
            {
                case State.Head: return "head0";
                case State.ArmL: return "armL";
                case State.ArmR: return "armR";
                case State.HandL: return "spikeL";
                case State.HandR: return "spikeR";
                case State.Middle: return "spikeM";
                case State.LegL: return "leg5low";
                case State.LegR: return "leg2low";
                default: return null;
            }
        }

        private void Act(in State s, Build build, float t, float g, float up, float fit)
        {
            float still = s.live * (1f - g) * (1f - s.huddle) * up, wild = s.live * (1f - s.huddle) * (1f - 0.75f * s.kneel), p = s.phase;
            float te = t * Mathf.Lerp(0.95f, 1.5f, s.rage), breath = Mathf.Sin(t * Mathf.Lerp(3.2f, 1.5f, s.huddle)) * s.live;

            // The body: low, jerked about; it rocks and bounces as it scuttles.
            move.y += (-0.025f + 0.022f * Snap(te * 1.9f, s.seed + 1) - 0.03f * s.rage) * still + 0.005f * breath * up;
            tilt += new Vector3(5f * Snap(te * 1.5f, s.seed + 2), 9f * Snap(te * 1.2f, s.seed + 3), 5f * Snap(te * 1.7f, s.seed + 4)) * still;
            move.y += (-0.03f + 0.024f * Mathf.Abs(Mathf.Sin(p)) + 0.010f * Snap(t * 6f, s.seed + 5)) * g;
            tilt += new Vector3(3f + 4f * Mathf.Sin(2f * p + 0.6f), 7f * Mathf.Sin(p), 6f * Mathf.Sin(p + 0.8f)) * g + new Vector3(3f, 4f * Snap(t * 5f, s.seed + 6), 0f) * (g * s.run);
            stretch[0] = new Vector3(1f + 0.012f * breath, 1f + 0.018f * breath, 1f + 0.012f * breath);

            // Three heads, three minds: each glances where it likes; the first watches its prey. Their teeth chatter in turn.
            for (int i = 0; i < 3; i++)
            {
                float a = i == 0 ? 0f : i == 1 ? 125f : -125f, look = i == 0 ? s.look : 0f;
                Quaternion q = Quaternion.AngleAxis(a, Vector3.up);
                Vector3 nod = q * new Vector3(9f * Snap(te * (1.7f + 0.3f * i), s.seed + 10 + i) + 5f * s.kneel, 0f, 11f * Snap(te * 1.4f, s.seed + 14 + i));
                turn[head[i]] += new Vector3(nod.x, 0f, nod.z) * wild + new Vector3(0f, look * 0.7f + 17f * Snap(te * (1.3f + 0.2f * i), s.seed + 18 + i), 0f) * wild;
                float chatter = Mathf.Abs(Mathf.Sin(t * 21f + i * 2f)) * (Snap(t * 1.2f, s.seed + 22 + i) > 0f ? 1f : 0.2f);
                float open = (5f + 4f * breath) * s.live + 17f * s.rage * chatter * s.live + 24f * (i == 0 ? s.butt : 0f) + 15f * s.flinch + 14f * fit + 7f * (1f - s.live);
                Vector3 gape = q * new Vector3(open, 0f, 0f);
                turn[jaw[i]] += new Vector3(gape.x, 0f, gape.z);
            }
            if (s.noHead) { stretch[head[0]] = Vector3.one * 0.06f; }

            // The spikes: each limb twitches by itself, and rears with prey near.
            for (int i = 0; i < 3; i++)
            {
                int limb = Limb[i];
                float o = i == 0 ? -1f : i == 1 ? 1f : 0f, back = s.back[limb], hit = s.hit[limb], calm = wild * (1f - 0.7f * back) * (1f - 0.6f * hit) * (1f - s.held);
                turn[arm[i]] += new Vector3(7f * Snap(te * 2.1f, s.seed + 30 + i), 6f * Snap(te * 1.8f, s.seed + 34 + i), 6f * Snap(te * 1.6f, s.seed + 38 + i)) * calm;
                turn[fore[i]] += new Vector3(9f * Snap(te * 2.5f - 0.1f, s.seed + 30 + i), 5f * Snap(te * 2.2f, s.seed + 42 + i), 6f * Snap(te * 1.9f, s.seed + 46 + i)) * calm;
                turn[hand[i]] += new Vector3(13f * Snap(te * 2.8f - 0.2f, s.seed + 30 + i), 8f * Snap(te * 2.4f, s.seed + 50 + i), 0f) * calm;
                turn[arm[i]].x += (4f * Mathf.Sin(2f * p - i) + 5f * s.run) * g; turn[fore[i]].z += 4f * Mathf.Sin(p - 0.7f) * g; turn[hand[i]].x += 5f * Mathf.Sin(2f * p - 1.1f) * g;
                turn[arm[i]].x -= 9f * s.rage * up; turn[hand[i]].x -= 6f * s.rage * up;

                // Drawn back, quivering; then the whole body thrown in behind it.
                float quiver = Mathf.Sin(t * 57f + i) * back * 1.6f;
                turn[arm[i]] += new Vector3(-27f * back + 41f * hit + quiver, 0f, o * 7f * back); turn[fore[i]].x += -20f * back + 17f * hit; turn[hand[i]].x += 22f * back - 21f * hit - quiver;
                tilt += new Vector3(-6f * back + 11f * hit, o * 9f * back - o * 14f * hit, 0f) * up;
                move += new Vector3(0f, -0.02f * hit, -0.05f * back + 0.15f * hit) * up;

                turn[arm[i]] += new Vector3(6f * Mathf.Sin(t * 6.1f + i) - 4f, 0f, 9f * Mathf.Sin(t * 5.3f + i * 2f)) * fit * 1.6f; turn[fore[i]].x += 15f * Mathf.Sin(t * 6.7f + i * 2f) * fit; turn[hand[i]].x += 12f * Mathf.Sin(t * 5.9f + i) * fit;
                turn[arm[i]].x += 12f * s.huddle * up; turn[fore[i]].x += 20f * s.huddle * up; turn[hand[i]].x += 20f * s.huddle * up;

                // Slack: each falls over in its own time.
                float fall = Mathf.SmoothStep(0f, 1f, s.kneel * 1.35f - 0.17f * i) * (1f - s.hang), hang = s.hang * s.kneel;
                turn[arm[i]] += Lain[i][0] * fall; turn[fore[i]] += Lain[i][1] * fall; turn[hand[i]] += Lain[i][2] * fall; turn[spike[i]] += Lain[i][3] * fall;
                turn[arm[i]] += new Vector3(i == 2 ? 118f : 40f, 0f, -o * 96f) * hang + new Vector3(4f * Mathf.Sin(t * 2.6f + i), 0f, 0f) * hang; turn[fore[i]].x += 24f * hang; turn[hand[i]].x -= 10f * hang;

                float left = Mathf.Max(0.02f, s.LimbLost(limb) ? 0f : s.grown[limb]);
                stretch[spike[i]] = Vector3.one * left;
            }
            if (s.noArmL) { stretch[arm[0]] = Vector3.one * 0.06f; }
            if (s.noArmR) { stretch[arm[1]] = Vector3.one * 0.06f; }

            tilt.x += 10f * s.butt * up; move += new Vector3(0f, 0.02f, 0.18f) * (s.butt * up);
            move.y -= 0.06f * s.flinch * up; tilt += new Vector3(-7f, 0f, 10f * Snap(t * 3f, s.seed + 60)) * (s.flinch * up);

            // Dormant: down on its belly; chained: flat on the deck, straining; fallen: the legs give out one after the other.
            move.y -= 0.17f * s.huddle * up + 0.15f * s.held * (1f - s.kneel) + (0.19f - 0.008f * breath) * s.kneel * (1f - s.hang);
            tilt += new Vector3(7f * Snap(t * 6f, s.seed + 61), 9f * Snap(t * 5f, s.seed + 62), 9f * Snap(t * 5.5f, s.seed + 63)) * fit;
            tilt += new Vector3(4f, 0f, (s.seed & 1) == 0 ? 5f : -5f) * (Mathf.Sin(s.kneel * Mathf.PI) * 1.6f + 0.35f * s.kneel) * (1f - s.held);
            for (int i = 0; i < legs.Length; i++)
            {
                Vector3 away = legs[i].outward;
                float tap = Mathf.Max(0f, Snap(te * 2.1f, s.seed + 70 + i) - 0.5f) * still;
                foot[i] += new Vector3(0f, 0.12f, 0f) * tap - away * (0.10f * s.huddle * up) + away * (0.05f * s.held + 0.13f * s.kneel);
                foot[i] += new Vector3(0f, 0.05f * Mathf.Max(0f, Snap(t * 7f, s.seed + 80 + i)), 0.03f * Snap(t * 6f, s.seed + 90 + i)) * fit;
                foot[i].y -= 0.08f * Mathf.SmoothStep(0f, 1f, s.kneel);
                foot[i].y += 0.05f * Mathf.Max(0f, Snap(t * 3.1f, s.seed + 100 + i) - 0.4f) * s.kneel * s.live;
                slack[i] = Mathf.Clamp01(s.kneel * 1.5f - i * 0.08f);
            }
        }
    }
}
