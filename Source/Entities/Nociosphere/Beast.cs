using UnityEngine;

namespace AnimatedEntities.Nociosphere
{
    // The nociosphere: fifteen plates of worn metal shut so tightly round something raw that only the grooves show. As its
    // activity rises the plates begin to work loose; awake it rises off the ground and opens, as far as the game says it has
    // (CompNociosphere.segScale), and what is inside strains at them on its needles.
    public sealed partial class Motion
    {
        public const float Scale = 1.32f, HalfWidth = 0.75f, HalfDeep = 0.75f, Tall = 1.5f, StumpSize = 0.1f, WoundSize = 1.0f, Shadow = 1.5f;
        public static readonly int[] Shooters = { };
        public static readonly bool Topples = false, Fixed = true;      // it always faces the same way and never lies down
        private const float WalkReach = 0.1f, RunReach = 0.1f, WalkDuty = 0.6f, RunDuty = 0.6f, WalkLift = 0f, RunLift = 0f;
        private const int Plates = 15;
        private readonly int[] plate = new int[Plates], needle = new int[4];
        private readonly Vector3[] way = new Vector3[Plates], about = new Vector3[Plates];
        private int core;

        partial void Setup()
        {
            core = model.Bone("core");
            for (int i = 0; i < 4; i++) { needle[i] = model.Bone("needle" + i); }
            for (int i = 0; i < Plates; i++)
            {
                plate[i] = model.Bone("pl" + i);
                way[i] = (model.joints[plate[i]] - model.joints[0]).normalized;
                Vector3 any = new Vector3(Random(3 * i, 7) - 0.5f, Random(3 * i + 1, 7) - 0.5f, Random(3 * i + 2, 7) - 0.5f);
                about[i] = Vector3.Cross(way[i], any).normalized;
            }
        }

        private static bool LegLost(in State s, int leg)
        {
            return false;
        }

        public static string[] WoundBones(int area)
        {
            return new[] { "pl" };
        }

        public static string StumpBone(int area)
        {
            return null;
        }

        private void Act(in State s, Build build, float t, float g, float up, float fit)
        {
            float a = Mathf.Clamp01(s.activity), open = Mathf.Max(0f, s.open), awake = Mathf.SmoothStep(0f, 1f, open * 4f);
            // Shut, it lies on the ground; awake it hangs in the air.
            move.y = -0.355f * (1f - awake) + (0.05f * Mathf.Sin(t * 1.3f) + 0.03f * Mathf.Sin(t * 0.7f) + 0.20f * open) * awake;
            tilt += new Vector3(9f * Mathf.Sin(t * 0.47f), 34f * Mathf.Sin(t * 0.29f), 8f * Mathf.Sin(t * 0.39f)) * awake;
            tilt += new Vector3(2.5f * Mathf.Sin(t * 41f), 0f, 2.5f * Mathf.Sin(t * 37f)) * s.flinch;

            // Not yet awake, it stirs: more and more often one plate or another lifts a little and drops back.
            float restless = Mathf.Clamp01((a - 0.30f) / 0.6f) * (1f - awake) * s.live;
            tilt += new Vector3(1.2f * Mathf.Sin(t * 31f), 0f, 1.2f * Mathf.Sin(t * 27f)) * (restless * restless * Mathf.Max(0f, Snap(t * 0.8f, s.seed + 5)));
            for (int i = 0; i < Plates; i++)
            {
                float n = t * Mathf.Lerp(0.25f, 0.9f, a) + Random(20 + i, s.seed) * 9f, u = n - Mathf.Floor(n);
                float lift = Random((int)Mathf.Floor(n) + i * 131, s.seed) < 0.55f * restless ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 3.2f)) : 0f;
                float own = 0.7f + 0.6f * Random(40 + i, 3), far = open * own * (0.36f + 0.035f * Mathf.Sin(t * 2.1f + i * 1.7f)) + 0.05f * lift + 0.03f * s.flinch * own;
                shift[plate[i]] = way[i] * far;
                float twist = (open * (16f + 15f * Random(60 + i, 3)) + 5f * lift + 5f * open * Mathf.Sin(t * 1.6f + i)) * (Random(80 + i, 3) < 0.5f ? 1f : -1f);
                turn[plate[i]] = about[i] * twist + way[i] * (open * 13f * Mathf.Sin(t * 0.8f + i * 2.1f));
            }

            // What is in there: pulled in while it is shut, swelling and twitching once it is free.
            float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * Mathf.Lerp(2.2f, 5.5f, a))), 3f);
            stretch[core] = Vector3.one * (Mathf.Lerp(0.70f, 1.12f, Mathf.Clamp01(open * 1.4f)) + 0.06f * beat + 0.05f * s.flinch);
            turn[core] = new Vector3(14f * Snap(t * 1.3f, s.seed + 60), 20f * Snap(t * 1.1f, s.seed + 61), 14f * Snap(t * 0.9f, s.seed + 62)) * awake;
            for (int i = 0; i < 4; i++)
            {
                stretch[needle[i]] = Vector3.one * (Mathf.Lerp(0.95f, 1.30f, Mathf.Clamp01(open)) + 0.16f * open * Mathf.Max(0f, Snap(t * (1.7f + 0.3f * i), s.seed + 70 + i)));
            }
        }
    }
}
