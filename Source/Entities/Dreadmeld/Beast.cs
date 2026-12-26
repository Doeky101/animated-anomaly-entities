using UnityEngine;

namespace AnimatedEntities.Dreadmeld
{
    // The dreadmeld: dozens of fleshbeasts grown into one. Two arms dig in ahead and drag the whole of it along; the legs of the
    // others only keep up. Every body in it still breathes and struggles for itself.
    public sealed partial class Motion
    {
        public const float Scale = 1.02f, HalfWidth = 1.2f, HalfDeep = 1.3f, Tall = 1.9f, StumpSize = 0.15f, WoundSize = 2.2f, Shadow = 3.6f;
        public static readonly int[] Shooters = { };
        public static readonly bool Topples = false, Fixed = false;
        private const float WalkReach = 0.24f, RunReach = 0.30f, WalkDuty = 0.68f, RunDuty = 0.60f, WalkLift = 0.13f, RunLift = 0.18f;
        private readonly int[] body = new int[9], spikeL = new int[3], spikeR = new int[3];
        private readonly int[][] arm = { new int[3], new int[3], new int[3] };
        private int front, bulbs, jaw;

        partial void Setup()
        {
            front = model.Bone("front"); bulbs = model.Bone("bulbs"); jaw = model.Bone("jaw");
            for (int i = 0; i < 9; i++) { body[i] = model.Bone("bd" + i); }
            for (int i = 0; i < 3; i++)
            {
                spikeL[i] = model.Bone("spL_" + i); spikeR[i] = model.Bone("spR_" + i);
                for (int k = 0; k < 3; k++) { arm[k][i] = model.Bone("t" + k + "_" + i); }
            }
            float[] at = { 0f, 0.5f, 0.10f, 0.62f, 0.36f, 0.86f, 0.74f, 0.22f, 0.48f };
            for (int i = 0; i < legs.Length; i++) { legs[i].at = at[i]; }
        }

        private static bool LegLost(in State s, int leg)
        {
            return false;
        }

        public static string[] WoundBones(int area)
        {
            switch (area)
            {
                case State.ArmL: return new[] { "spL" };
                case State.ArmR: return new[] { "spR" };
                case State.Head: return new[] { "front", "bd0", "bd8", "leg0up", "leg1up" };
                case State.Tentacle: case State.Tentacle + 1: case State.Tentacle + 2: return new[] { "t" + (area - State.Tentacle) + "_" };
            }
            return new[] { "body", "bd", "front", "leg0", "leg1" };
        }

        public static string StumpBone(int area)
        {
            switch (area)
            {
                case State.ArmL: case State.HandL: return "spL_1";
                case State.ArmR: case State.HandR: return "spR_1";
                case State.Tentacle: case State.Tentacle + 1: case State.Tentacle + 2: return "t" + (area - State.Tentacle) + "_1";
            }
            return null;
        }

        private void Act(in State s, Build build, float t, float g, float up, float fit)
        {
            float p = s.phase, wake = 1f - s.huddle, wet = s.live * (1f - 0.55f * s.kneel) * Mathf.Lerp(0.45f, 1f, wake), still = s.live * (1f - g) * up;
            float breath = Mathf.Sin(t * Mathf.Lerp(0.95f, 1.8f, s.rage)) * s.live;

            // Its weight: hauled forward by one arm and then the other, sinking back in between.
            float haul = Mathf.Sin(2f * p) * g, any = Mathf.Max(s.hitL, s.hitR), ready = Mathf.Max(s.backL, s.backR);
            float tall = 1f + 0.014f * breath * up + 0.025f * haul + 0.03f * ready - 0.04f * Mathf.Max(any, s.butt) - 0.05f * s.flinch;
            tall *= Mathf.Lerp(1f, 0.93f, s.huddle * up) * Mathf.Lerp(1f, 0.95f, s.held) * Mathf.Lerp(1f, 0.70f, s.kneel);
            tall += Mathf.Sin(s.kneel * Mathf.PI * 3f) * (1f - s.kneel) * 0.07f;
            float wide = Mathf.Pow(Mathf.Max(0.3f, tall), -0.33f);
            stretch[0] = new Vector3(wide, tall, wide);
            tilt += new Vector3(1.6f * Mathf.Sin(2f * p - 0.7f), 3.2f * Mathf.Sin(p), 2.6f * Mathf.Sin(p + 0.5f)) * g + new Vector3(0.7f * Mathf.Sin(t * 0.6f), 1.2f * Mathf.Sin(t * 0.31f), 1f * Mathf.Sin(t * 0.43f)) * (still * wake);
            tilt += new Vector3(-2.5f * ready + 4f * any + 5f * s.butt, 5f * (s.hitR - s.hitL) * -1f, 0f) * up;
            move.z += (0.05f * Mathf.Sin(2f * p - 0.5f) * g + 0.10f * Mathf.Max(any, s.butt)) * up;
            tilt += new Vector3(-2f, 0f, 2f * Mathf.Sin(t * 19f)) * (s.flinch * up) + new Vector3(2f * Mathf.Sin(t * 3.1f), 3f * Mathf.Sin(t * 2.3f), 3f * Mathf.Sin(t * 2.7f)) * fit;
            turn[front] += new Vector3(1.3f * Mathf.Sin(2f * p - 1.1f) * g + 1.2f * breath, s.look * 0.12f, 0f);

            // The mouth nobody owns: working at nothing, wide open with prey near.
            float roar = s.rage * Mathf.Max(0f, Mathf.Sin(t * 0.9f + 1.7f * Mathf.Sin(t * 0.37f)));
            turn[jaw].x += (2f + 2.5f * breath + 4f * Mathf.Max(0f, Mathf.Sin(t * 0.61f))) * s.live + 10f * roar + 11f * s.butt + 6f * any + 6f * s.flinch + 8f * fit;

            // Each body in it: its own breath, and now and then one tries to get out.
            for (int i = 0; i < 9; i++)
            {
                float own = Mathf.Sin(t * (1.0f + 0.13f * i) + i * 2.4f), n = t * 0.21f + Random(30 + i, s.seed) * 7f, u = n - Mathf.Floor(n);
                float pull = Random((int)Mathf.Floor(n) + i * 131, s.seed) < 0.30f + 0.4f * s.rage ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 2.6f)) : 0f;
                stretch[body[i]] = Vector3.one * (1f + (0.022f * own + 0.05f * pull) * wet + 0.05f * s.flinch) * Mathf.Lerp(0.97f, 1.04f, Random(50 + i, s.seed));
                turn[body[i]] += new Vector3(2f * Mathf.Sin(t * 0.71f + i) + 7f * pull * Mathf.Sin(t * 9f + i), 2f * Mathf.Sin(t * 0.53f + 2f * i) + 6f * pull * Mathf.Sin(t * 7.3f), 1.5f * Mathf.Sin(t * 0.61f + 3f * i)) * wet;
            }
            stretch[bulbs] = Vector3.one * (1f + 0.07f * Mathf.Sin(t * 1.7f) * wet + 0.08f * s.flinch);

            Horned(spikeL, s, 0, -1f, t, wet, up, fit, s.noArmL || s.noHandL);
            Horned(spikeR, s, 1, 1f, t, wet, up, fit, s.noArmR || s.noHandR);
            for (int k = 0; k < 3; k++)
            {
                // The arms that belong to nobody: feeling about, in slow reaches and quick snatches; and together at prey.
                float o = k == 1 ? -1f : 1f, a = 0.7f + 0.17f * k, snatch = 11f * Snap(t * (0.55f + 0.1f * k), s.seed + 11 * k);
                turn[arm[k][0]] += new Vector3(9f * Mathf.Sin(t * a + k * 2f) + snatch, 13f * Mathf.Sin(t * a * 0.8f + k), 8f * Mathf.Sin(t * a * 0.9f + k * 3f)) * wet + new Vector3(10f, 0f, -o * 8f) * (s.rage * wet);
                turn[arm[k][1]] += new Vector3(12f * Mathf.Sin(t * a * 1.3f - 0.8f + k) + 0.8f * snatch, 9f * Mathf.Sin(t * a - 0.7f), 0f) * wet;
                turn[arm[k][2]] += new Vector3(14f * Mathf.Sin(t * a * 1.7f - 1.5f + k) - snatch, 0f, 16f * Mathf.Sin(t * a - 1.4f)) * wet;
                turn[arm[k][0]] += new Vector3(8f * Mathf.Sin(t * 5.3f + k), 0f, 8f * Mathf.Sin(t * 4.7f + k)) * fit;
                turn[arm[k][0]] += (k == 1 ? new Vector3(0f, 0f, 24f) : new Vector3(k == 2 ? -34f : 38f, 0f, 0f)) * s.kneel;
                if (s.Gone(State.Tentacle + k)) { stretch[arm[k][1]] = Vector3.one * 0.06f; }
            }

            for (int i = 0; i < legs.Length; i++)
            {
                float o = Mathf.Sign(legs[i].c.x);
                slack[i] = Mathf.Max(s.kneel, 0.8f * s.held);
                if (i < 2)
                {
                    // The digging arms: raised high as they reach, and brought down with everything behind them.
                    float back = i == 0 ? s.backL : s.backR, hit = i == 0 ? s.hitL : s.hitR, step = Step(s, legs[i].at).y / Mathf.Lerp(WalkLift, RunLift, s.run) * g;
                    foot[i] += new Vector3(-o * 0.05f * step, 0.16f * step, 0.16f * step);
                    foot[i] += (new Vector3(o * 0.05f, 0.62f, -0.12f) * back + new Vector3(-o * 0.22f, 0.10f + 0.9f * hit * (1f - hit), 0.34f) * hit) * up;
                    foot[i] += new Vector3(0f, 0.05f * Mathf.Max(0f, Snap(t * 0.5f, s.seed + 70 + i) - 0.5f) * 2f, 0f) * still * wake;     // raking at the ground
                    foot[i] += new Vector3(-o * 0.10f, 0f, -0.16f) * (s.huddle * up);
                    foot[i] += new Vector3(o * 0.16f, 0.02f, 0.14f) * s.kneel;
                    slack[i] *= 0.25f;
                }
                else
                {
                    foot[i] += new Vector3(0f, 0.05f * Mathf.Max(0f, Snap(t * 0.7f, s.seed + 80 + i) - 0.6f) * 2f, 0f) * still * wake;
                    foot[i] += new Vector3(o * 0.10f, 0f, 0f) * s.kneel;
                }
                foot[i] += new Vector3(o * 0.05f * Mathf.Sin(t * 3.7f + i), 0.10f * Mathf.Max(0f, Mathf.Sin(t * 4.1f + i * 1.7f)), 0f) * fit;
            }
        }

        // One of the arms that end in a spike: it sways over the back like a scorpion's tail and strikes over the front.
        private void Horned(int[] b, in State s, int limb, float o, float t, float wet, float up, float fit, bool lost)
        {
            float back = s.back[limb], hit = s.hit[limb], calm = wet * (1f - 0.7f * Mathf.Max(back, hit));
            turn[b[0]] += new Vector3(7f * Mathf.Sin(t * 0.83f + o), 9f * Mathf.Sin(t * 0.61f + 2f * o), 6f * Mathf.Sin(t * 0.7f)) * calm;
            turn[b[1]] += new Vector3(9f * Mathf.Sin(t * 0.97f - 0.8f + o), 8f * Mathf.Sin(t * 0.73f), 0f) * calm;
            turn[b[2]] += new Vector3(10f * Mathf.Sin(t * 1.21f - 1.5f + o) + 8f * s.rage * Mathf.Sin(t * 6f), 0f, 0f) * calm;
            turn[b[0]] += new Vector3(-30f * back + 62f * hit, -o * 20f * hit, o * 10f * back) * up;
            turn[b[1]] += new Vector3(-22f * back + 34f * hit, -o * 26f * hit, 0f) * up;
            turn[b[2]] += new Vector3(-18f * back - 22f * hit, 0f, 0f) * up;
            turn[b[0]] += new Vector3(9f * Mathf.Sin(t * 4.9f + o), 0f, 9f * Mathf.Sin(t * 5.7f + o)) * fit + new Vector3(14f, 0f, -o * 40f) * s.kneel;
            if (lost) { stretch[b[1]] = Vector3.one * 0.06f; }
        }
    }
}
