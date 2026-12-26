using UnityEngine;

namespace AnimatedEntities.FleshmassNucleus
{
    // The fleshmass nucleus: three cages of dark metal turning slowly through each other round a glowing core, and the meat that
    // grows on them. The meat grows with its activity: scraps at first, at last bursting through the metal.
    public sealed partial class Motion
    {
        public const float Scale = 0.92f, HalfWidth = 0.6f, HalfDeep = 0.6f, Tall = 1.2f, StumpSize = 0.1f, WoundSize = 0.9f, Shadow = 1.35f;
        public static readonly int[] Shooters = { };
        public static readonly bool Topples = false, Fixed = true;      // it always faces the same way and never lies down
        private const float WalkReach = 0.1f, RunReach = 0.1f, WalkDuty = 0.6f, RunDuty = 0.6f, WalkLift = 0f, RunLift = 0f;
        private readonly int[] cage = new int[3], lump = new int[17], stem = new int[6], sole = new int[6];
        private int core;

        partial void Setup()
        {
            core = model.Bone("core");
            for (int i = 0; i < 3; i++) { cage[i] = model.Bone("cage" + i); }
            for (int i = 0; i < 17; i++) { lump[i] = model.Bone("lump" + i); }
            for (int i = 0; i < 6; i++) { stem[i] = model.Bone("root" + i); sole[i] = model.Bone("sole" + i); }
        }

        private static bool LegLost(in State s, int leg)
        {
            return false;
        }

        public static string[] WoundBones(int area)
        {
            return new[] { "lump", "meat", "root" };
        }

        public static string StumpBone(int area)
        {
            return null;
        }

        private void Act(in State s, Build build, float t, float g, float up, float fit)
        {
            float a = Mathf.Clamp01(s.activity), pace = Mathf.Lerp(1.9f, 4.2f, a);
            // A heart's double beat; faster the more alive it is.
            float beat = Beat(t * pace / (2f * Mathf.PI) * 1.4f) * s.live;

            // The metal twists and bends under its own power, now and then with a jerk.
            float jerk = 9f * Snap(t * 0.31f, s.seed + 1);
            turn[cage[0]] = new Vector3(12f * Mathf.Sin(t * 0.21f), Mathf.Repeat(t * 7.0f + jerk, 360f), 9f * Mathf.Sin(t * 0.17f + 1f));
            turn[cage[1]] = new Vector3(Mathf.Repeat(-t * 5.3f + 8f * Snap(t * 0.27f, s.seed + 2), 360f), 14f * Mathf.Sin(t * 0.19f), 10f * Mathf.Sin(t * 0.23f));
            turn[cage[2]] = new Vector3(11f * Mathf.Sin(t * 0.16f), 12f * Mathf.Sin(t * 0.22f + 2f), Mathf.Repeat(t * 6.1f, 360f));
            for (int i = 0; i < 3; i++)
            {
                stretch[cage[i]] = new Vector3(1f + 0.035f * Mathf.Sin(t * 0.7f + i * 2f), 1f + 0.035f * Mathf.Sin(t * 0.6f + i * 2f + 2f), 1f + 0.035f * Mathf.Sin(t * 0.8f + i * 2f + 4f)) * (1f - 0.03f * s.flinch);
            }
            stretch[core] = Vector3.one * (0.85f + 0.25f * a + 0.10f * beat);

            // The meat: bigger with every bit of activity, each lump in its own time; it beats, and once in a while one wells up and
            // sinks back.
            for (int i = 0; i < 17; i++)
            {
                float full = Mathf.SmoothStep(0f, 1f, a * 1.55f - 0.55f * Random(10 + i, s.seed)), size = Mathf.Lerp(0.42f, 1.14f, full);
                float n = t * 0.23f + Random(30 + i, s.seed) * 9f, u = n - Mathf.Floor(n), well = Random((int)Mathf.Floor(n) + i * 131, s.seed) < 0.22f + 0.35f * a ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 3f)) : 0f;
                stretch[lump[i]] = Vector3.one * (size * (1f + 0.05f * beat + 0.03f * Mathf.Sin(t * 1.3f + i) + (0.18f + 0.14f * a) * well * well + 0.10f * s.flinch));
                shift[lump[i]].y = 0.02f * well;
            }
            for (int i = 0; i < 6; i++)
            {
                stretch[stem[i]] = Vector3.one * Mathf.Lerp(0.93f, 1.03f, a);
                turn[stem[i]] += new Vector3(2.5f * Mathf.Sin(t * 0.9f + i), 5f * Mathf.Sin(t * 0.5f + i * 1.7f), 0f);
                turn[sole[i]] += new Vector3(0f, 14f * Mathf.Sin(t * 0.7f - 1f + i * 1.7f), 0f);
            }
            tilt += new Vector3(1.5f * Mathf.Sin(t * 0.43f), 0f, 1.5f * Mathf.Sin(t * 0.37f)) + new Vector3(2f * Mathf.Sin(t * 37f), 0f, 2f * Mathf.Sin(t * 41f)) * s.flinch;
        }

        // 0..1: two quick beats, then a rest.
        private static float Beat(float turns)
        {
            float u = Mathf.Repeat(turns, 1f), b = u - 0.24f;
            return Mathf.Exp(-u * u * 220f) + Mathf.Exp(-(u - 1f) * (u - 1f) * 220f) + 0.6f * Mathf.Exp(-b * b * 260f);
        }
    }
}
