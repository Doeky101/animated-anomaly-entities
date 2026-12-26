using UnityEngine;

namespace AnimatedEntities.Bulbfreak
{
    // The bulbfreak: a mountain of bodies that heaves itself along. Its front tentacles haul, its stubs paddle, its bulbs swell
    // and sink, each to its own breath.
    public sealed partial class Motion
    {
        public const float Scale = 0.78f, HalfWidth = 0.8f, HalfDeep = 0.75f, Tall = 1.4f, StumpSize = 0.18f, WoundSize = 1.5f, Shadow = 2.0f;
        public static readonly int[] Shooters = { };
        public static readonly bool Topples = false, Fixed = false;
        private const float WalkReach = 0.15f, RunReach = 0.21f, WalkDuty = 0.64f, RunDuty = 0.52f, WalkLift = 0.07f, RunLift = 0.12f;
        private readonly int[] lump = new int[12], stub = new int[9], sole = new int[9], tent = new int[20];
        private int crown, jaw;

        private static readonly Vector3[] Lain =
        {
            new Vector3(19f, 24f, -122f), new Vector3(-12f, 24f, -40f), new Vector3(-12f, -3f, -20f), new Vector3(-12f, -19f, -30f),
            new Vector3(31f, -29f, 111f), new Vector3(-4f, -13f, 18f), new Vector3(-31f, 9f, -5f), new Vector3(-71f, 23f, -14f),
            new Vector3(16f, 72f, -33f), new Vector3(-46f, -28f, 44f), new Vector3(9f, -38f, -16f), new Vector3(1f, -16f, -3f),
            new Vector3(25f, -31f, 27f), new Vector3(-40f, -4f, -56f), new Vector3(-19f, 24f, 13f), new Vector3(-6f, 20f, 12f),
            new Vector3(115f, -40f, 13f), new Vector3(-35f, 14f, -11f), new Vector3(-26f, 6f, 1f), new Vector3(-14f, 1f, -4f)
        };

        partial void Setup()
        {
            crown = model.Bone("crown"); jaw = model.Bone("jaw");
            for (int i = 0; i < 12; i++) { lump[i] = model.Bone("lump" + i); }
            for (int i = 0; i < 9; i++) { stub[i] = model.Bone("stub" + i); sole[i] = model.Bone("sole" + i); }
            for (int i = 0; i < 20; i++) { tent[i] = model.Bone("t" + i / 4 + "_" + i % 4); }
            float[] radius = { 0.115f, 0.09f, 0.07f, 0.035f };
            for (int i = 0; i < 20; i++)
            {
                int k = i % 4;
                Vector3 j = model.joints[tent[i]], way = k < 3 ? model.joints[tent[i + 1]] - j : j - model.joints[tent[i - 1]];
                end[tent[i]] = k < 3 ? j + way : j + way * 0.45f + way.normalized * 0.22f;
                thick[tent[i]] = radius[k];
            }
        }

        private static bool LegLost(in State s, int leg)
        {
            return false;
        }

        public static string[] WoundBones(int area)
        {
            if (area >= State.Tentacle && area < State.Tentacle + 5)
            {
                return new[] { "t" + (area - State.Tentacle) + "_" };
            }
            return area == State.Head ? new[] { "crown", "jaw" } : new[] { "body", "lump", "crown" };
        }

        public static string StumpBone(int area)
        {
            return area >= State.Tentacle && area < State.Tentacle + 5 ? "t" + (area - State.Tentacle) + "_1" : null;
        }

        private void Act(in State s, Build build, float t, float g, float up, float fit)
        {
            float wake = 1f - s.huddle, still = s.live * (1f - g) * up, p = s.phase, wet = s.live * (1f - 0.6f * s.kneel);
            float breath = Mathf.Sin(t * Mathf.Lerp(1.5f, 2.9f, s.rage)) * s.live, after = Mathf.Sin(t * Mathf.Lerp(1.5f, 2.9f, s.rage) - 0.9f) * s.live;

            // The whole mass: gathered up, thrown forward, and flattened as it lands. What it rests on stays on the ground.
            float heave = Mathf.Sin(2f * p) * g, late = Mathf.Sin(2f * p - 0.9f) * g;
            float tall = 1f + 0.018f * breath * up + 0.055f * heave + 0.05f * Max(s.back) - 0.05f * Max(s.hit) - 0.07f * s.flinch;
            tall *= Mathf.Lerp(1f, 0.90f, s.huddle * up) * Mathf.Lerp(1f, 0.93f, s.held);
            // Fallen, it spreads like dough, and quakes once.
            float quake = Mathf.Sin(s.kneel * Mathf.PI * 3f) * (1f - s.kneel) * 0.10f;
            tall *= Mathf.Lerp(1f, 0.74f, s.kneel) + quake;
            float wide = Mathf.Pow(Mathf.Max(0.3f, tall), -0.36f);
            stretch[0] = new Vector3(wide, tall, wide);
            tilt += new Vector3(4.5f * late + 3f * g * s.run, 4f * Mathf.Sin(p) * g, 5f * Mathf.Sin(p + 0.4f) * g) + new Vector3(1.2f * after, 2.5f * Mathf.Sin(t * 0.37f), 1.8f * Mathf.Sin(t * 0.53f)) * (still * wake);
            move.z += 0.05f * Mathf.Sin(2f * p - 0.5f) * g;
            turn[crown] += new Vector3(6f * late + 2.5f * after - 5f * s.rage * up, s.look * 0.30f, 5f * Mathf.Sin(p - 0.6f) * g + 3f * Mathf.Sin(t * 0.61f) * wet);
            stretch[crown] = Vector3.one * (1f + 0.030f * after);

            // The great maw: chewing at nothing, roaring with prey near.
            float roar = s.rage * Mathf.Max(0f, Mathf.Sin(t * 1.3f + Mathf.Sin(t * 0.47f) * 2f));
            turn[jaw].x += (3f + 3f * breath + 4f * Mathf.Max(0f, Mathf.Sin(t * 0.83f))) * s.live + 12f * roar + 13f * s.butt + 7f * Max(s.hit) + 9f * s.flinch + 10f * fit + 5f * s.kneel;

            // The bulbs: some swell while others sink; now and then one jumps, as if what is in it wanted out.
            for (int i = 0; i < 12; i++)
            {
                float own = Mathf.Sin(t * (0.9f + 0.11f * i) + i * 2.1f), kick = Mathf.Max(0f, Snap(t * 1.4f, s.seed + 20 + i) - 0.80f) * 5f;
                float swell = 1f + (0.055f * own + 0.10f * kick * Mathf.Abs(Mathf.Sin(t * 13f + i)) + 0.05f * s.rage * Mathf.Sin(t * 3.1f + i)) * wet + 0.04f * Mathf.Sin(2f * p - 1.2f - i * 0.5f) * g + 0.10f * s.flinch;
                stretch[lump[i]] = Vector3.one * swell * Mathf.Lerp(0.90f, 1.12f, Random(40 + i, s.seed));
            }

            // The stubs paddle, never all at once; the tentacles in front reach out in turn, dig in and haul.
            for (int i = 0; i < 9; i++)
            {
                Vector3 step = Step(s, i * 0.37f) * g;
                shift[sole[i]] += step + new Vector3(0f, 0.03f * Mathf.Max(0f, Snap(t * 1.1f, s.seed + 60 + i) - 0.5f) * still, 0f);
                turn[sole[i]].x += step.y * 170f;
                shift[sole[i]] += new Vector3(0f, 0.04f * Mathf.Max(0f, Mathf.Sin(t * 5f + i * 1.7f)), 0f) * fit;
            }
            for (int i = 0; i < 5; i++)
            {
                int j = i * 4, limb = 4 + i;
                float o = (i & 1) == 0 ? 1f : -1f, back = s.back[limb], hit = s.hit[limb], calm = wet * (1f - 0.7f * back) * (1f - 0.7f * hit) * Mathf.Lerp(1f, 0.35f, s.huddle);
                if (i == 4) { o = 0f; }
                bool low = i == 2 || i == 3;
                float haul = p - (i == 3 ? Mathf.PI : 0f);
                for (int k = 0; k < 4; k++)
                {
                    float reach = (low ? 2.2f : 5f) + 2.5f * k;
                    turn[tent[j + k]] += new Vector3(reach * Mathf.Sin(t * 1.15f - k * 0.8f + i * 1.9f), 0.8f * reach * Mathf.Sin(t * 0.83f - k * 0.8f + i * 2.7f), (low ? 0.3f : 0.7f) * reach * Mathf.Sin(t * 0.97f - k * 0.7f + i)) * calm;
                    turn[tent[j + k]].x += (low ? 0f : 4f * Mathf.Sin(2f * p - k * 0.8f - i)) * g + (6f * s.rage * Mathf.Sin(t * 3.3f - k * 0.9f + i)) * calm;
                }
                if (low)
                {
                    turn[tent[j]] += new Vector3(-13f * Mathf.Max(0f, Mathf.Sin(haul)), -o * 15f * Mathf.Cos(haul), 0f) * g;
                    turn[tent[j + 1]] += new Vector3(9f * Mathf.Max(0f, Mathf.Sin(haul)), -o * 9f * Mathf.Cos(haul), 0f) * g;
                }
                // A blow: reared up and back, then flung down over its whole length, the tip last.
                turn[tent[j]] += new Vector3(-38f * back + (low ? 6f : 30f) * hit, -o * 14f * hit, o * 16f * back);
                turn[tent[j + 1]].x += -30f * back + 16f * hit;
                turn[tent[j + 2]].x += -16f * back + 6f * hit - 16f * hit * (1f - hit) * 4f;
                turn[tent[j + 3]].x += 20f * back - 16f * hit;
                tilt += new Vector3(-3f * back + 6f * hit, o * 5f * back - o * 8f * hit, 0f) * up;
                move.z += (0.10f * hit - 0.03f * back) * up;

                float fall = Mathf.SmoothStep(0f, 1f, s.kneel * 1.4f - 0.09f * i) * (1f - s.hang);
                for (int k = 0; k < 4; k++)
                {
                    turn[tent[j + k]] += Lain[j + k] * fall;
                    turn[tent[j + k]] += new Vector3(9f * Mathf.Sin(t * (4.6f + 0.3f * i) - k), 0f, 9f * Mathf.Sin(t * 5.2f - k + i)) * fit;
                }
                turn[tent[j]] += new Vector3(i == 4 ? 105f : 20f, 0f, -o * 62f) * (s.hang * s.kneel); turn[tent[j + 1]].x += 14f * s.hang * s.kneel;
                if (s.Gone(State.Tentacle + i))
                {
                    stretch[tent[j + 1]] = Vector3.one * 0.06f;
                }
            }
            tilt.x += 7f * s.butt * up; move.z += 0.13f * s.butt * up;
            tilt += new Vector3(-3f, 0f, 4f * Mathf.Sin(t * 23f)) * (s.flinch * up);
            tilt += new Vector3(3f * Mathf.Sin(t * 5.1f), 5f * Mathf.Sin(t * 3.7f), 4f * Mathf.Sin(t * 4.3f)) * fit;
        }

        private static float Max(float[] all)
        {
            float m = 0f;
            for (int i = 4; i < 9; i++)
            {
                m = Mathf.Max(m, all[i]);
            }
            return m;
        }
    }
}
