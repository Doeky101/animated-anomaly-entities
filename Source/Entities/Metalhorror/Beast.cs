using UnityEngine;

namespace AnimatedEntities.Metalhorror
{
    // The metalhorror: wires, knives and instruments that never settle on a shape. Two halves of it keep sliding past each other
    // round the same dark middle, and swellings run along it from the tail to the throat. It has three ages, each with a model of
    // its own (For): a rope of wire that hauls itself along on hooked hanks, a small wave on two blades, and the full grown one.
    public sealed partial class Motion
    {
        public const float Scale = 0.82f, StumpSize = 0.11f, WoundSize = 1.25f;
        public static float HalfWidth = 0.6f, HalfDeep = 0.7f, Tall = 1.6f, Shadow = 1.5f;
        public static readonly int[] Shooters = { };
        public static readonly bool Topples = false, Fixed = false;
        private static float WalkReach = 0.20f, RunReach = 0.36f, WalkDuty = 0.66f, RunDuty = 0.50f, WalkLift = 0.13f, RunLift = 0.20f;

        private static readonly string[] Main = { "b3", "b2", "b1", "body", "f1", "f2", "f3", "throat" };
        private readonly int[] main = new int[8], slideA = new int[8], slideB = new int[8], petal = new int[8], crest = new int[4];
        private readonly int[] armL = { -1, -1, -1 }, armR = { -1, -1, -1 };
        private readonly Vector3[] along = new Vector3[8];
        private int fray, age;      // 0 larva, 1 juvenile, 2 mature

        // Sizes and gait of the age that is drawn next.
        public static void For(int age)
        {
            HalfWidth = age == 0 ? 0.35f : age == 1 ? 0.45f : 0.6f;
            HalfDeep = age == 0 ? 0.6f : age == 1 ? 0.65f : 0.8f;
            Tall = age == 0 ? 0.45f : age == 1 ? 1.2f : 1.8f;
            Shadow = age == 0 ? 0.75f : age == 1 ? 1.1f : 1.6f;
            WalkReach = age == 0 ? 0.11f : age == 1 ? 0.16f : 0.21f;
            RunReach = age == 0 ? 0.17f : age == 1 ? 0.25f : 0.34f;
            WalkLift = age == 0 ? 0.06f : age == 1 ? 0.10f : 0.13f;
            RunLift = age == 0 ? 0.10f : age == 1 ? 0.16f : 0.22f;
        }

        partial void Setup()
        {
            age = legs.Length == 6 ? 0 : legs.Length == 3 ? 1 : 2;
            float[][] steps = { new[] { 0f, 0.5f, 0.36f, 0.86f, 0.70f, 0.20f }, new[] { 0f, 0.5f, 0.27f }, new[] { 0f, 0.5f, 0.58f, 0.08f } };
            for (int i = 0; i < legs.Length; i++)
            {
                legs[i].at = steps[age][i];
            }
            for (int i = 0; i < 8; i++)
            {
                main[i] = model.Bone(Main[i]);
                slideA[i] = model.Bone("vA" + i);
                slideB[i] = model.Bone("vB" + i);
                petal[i] = model.Bone("pet" + i);
            }
            for (int i = 0; i < 8; i++)
            {
                along[i] = (model.joints[slideA[Mathf.Min(7, i + 1)]] - model.joints[slideA[Mathf.Max(0, i - 1)]]).normalized;
            }
            for (int i = 0; i < 4; i++) { crest[i] = model.Bone("crest" + i); }
            fray = model.Bone("fray");
            for (int i = 0; i < 3; i++)
            {
                armL[i] = model.names.IndexOf("aL" + i);
                armR[i] = model.names.IndexOf("aR" + i);
            }
            // What must not go through the ground when it goes down: the front of it, and its arms.
            float fat = age == 0 ? 0.07f : age == 1 ? 0.13f : 0.20f;
            for (int i = 4; i < 7; i++) { Keep(main[i], model.joints[main[i + 1]], fat); }
            Keep(main[7], model.joints[main[7]] + (age == 0 ? 0.14f : age == 1 ? 0.24f : 0.36f) * new Vector3(0f, -0.2f, 1f), age == 0 ? 0.07f : age == 1 ? 0.13f : 0.19f);
            for (int i = 0; i < 3; i++) { Keep(main[i], i > 0 ? model.joints[main[i - 1]] : model.joints[fray], fat * (0.35f + 0.25f * i)); }
            Keep(fray, model.joints[fray] + new Vector3(0f, 0.012f - model.joints[fray].y, age == 0 ? -0.25f : -0.40f), 0.012f);
            foreach (int[] arm in new[] { armL, armR })
            {
                if (arm[0] < 0) { continue; }
                Keep(arm[0], model.joints[arm[1]], 0.06f);
                Keep(arm[1], model.joints[arm[2]], 0.06f);
                Vector3 j = model.joints[arm[2]];
                Keep(arm[2], j + (arm == armR ? new Vector3(0f, -0.20f, 0.33f) : age == 1 ? new Vector3(0.04f, -0.22f, 0.16f) : new Vector3(0.14f, -0.86f, 0.62f)), 0.03f);
            }
        }

        private void Keep(int bone, Vector3 to, float radius)
        {
            end[bone] = to;
            thick[bone] = radius;
        }

        private static bool LegLost(in State s, int leg)
        {
            return leg == 0 && s.noLegL || leg == 1 && s.noLegR;
        }

        public static string[] WoundBones(int area)
        {
            switch (area)
            {
                case State.Head: return new[] { "vA6", "vB6", "vA7", "vB7" };
                case State.ArmL: case State.HandL: return new[] { "aL", "vA5" };
                case State.ArmR: case State.HandR: return new[] { "aR", "vB5" };
                case State.LegL: return new[] { "leg0up", "leg0low", "leg2up" };
                case State.LegR: return new[] { "leg1up", "leg1low" };
            }
            return new[] { "vA", "vB" };
        }

        public static string StumpBone(int area)
        {
            switch (area)
            {
                case State.ArmL: return "aL1";
                case State.ArmR: return "aR1";
                case State.HandL: return "aL2";
                case State.HandR: return "aR2";
                case State.LegL: return "leg0low";
                case State.LegR: return "leg1low";
            }
            return null;
        }

        private void Act(in State s, Build build, float t, float g, float up, float fit)
        {
            float small = age == 0 ? 0.45f : age == 1 ? 0.8f : 1f, wake = 1f - s.huddle, calm = s.live * (1f - 0.75f * s.huddle), p = s.phase, still = s.live * wake * up * (1f - g);
            float down = s.kneel, angry = Mathf.Max(s.rage, fit);
            // Just out of its host, or just grown: it gathers itself, shuddering, and springs into shape.
            float born = Mathf.Clamp01(1f - s.appear / 1.1f) * up;

            // It never settles: the two halves slide round one another, faster when roused, and now and then one lets go and slips.
            float slip = Snap(t * 0.9f, s.seed + 3) * 7f + Snap(t * 1.7f, s.seed + 4) * 5f * angry;
            for (int i = 0; i < 8; i++)
            {
                float run = t * Mathf.Lerp(1.7f, 3.4f, angry) - i * 0.85f, turnBy = (13f * Mathf.Sin(t * 0.62f - i * 0.38f) + slip * Mathf.Sin(i * 0.9f + t * 0.4f)) * calm + 16f * Mathf.Sin(p - i * 0.7f) * g * 0.5f;
                float low = age == 0 && i < 6 || i < 2 ? 0.35f : 1f;      // along the ground there is no room to turn
                turn[slideA[i]] = along[i] * (turnBy * low);
                turn[slideB[i]] = along[i] * (-turnBy * low * 0.8f);
                float wave = Mathf.Max(0f, Mathf.Sin(run)), other = Mathf.Max(0f, Mathf.Sin(run + 2.3f));
                float breath = 0.05f * calm, tight = 1f - 0.10f * s.huddle - 0.16f * down * (1f - s.hang) + 0.10f * s.flinch - 0.30f * born * Mathf.Abs(Mathf.Sin(s.appear * 21f + i));
                stretch[slideA[i]] = Vector3.one * (tight + breath * (wave * wave * 2f - 0.6f) + 0.05f * angry * Mathf.Sin(t * 23f + i * 2f) * 0.4f);
                stretch[slideB[i]] = Vector3.one * (tight + breath * (other * other * 2f - 0.6f) + 0.05f * angry * Mathf.Sin(t * 19f + i * 3f) * 0.4f);
            }

            // The wave of it: it sways, rears before it strikes and breaks forward.
            float lunge = s.butt, back2 = s.back[2], any = Mathf.Max(s.hitL, s.hitR), ready = Mathf.Max(s.backL, s.backR);
            float bob = Mathf.Sin(2f * p) * g;
            move.y += (0.020f * Mathf.Sin(t * 1.1f) * still + 0.030f * bob - 0.05f * g * s.run + 0.03f * back2 * up - 0.05f * lunge * up) * small;
            move.z += (0.10f * lunge + 0.07f * any - 0.05f * Mathf.Max(back2, ready)) * up * small;
            move.x += 0.02f * Mathf.Sin(p) * g * small;
            tilt += new Vector3(3f * g * s.run, 3.5f * Mathf.Sin(p) * g, 2.5f * Mathf.Sin(p + 0.5f) * g) * (age == 0 ? 0.6f : 1f);
            for (int i = 4; i < 8; i++)
            {
                float k = i - 3f, lag = k * 0.55f;
                turn[main[i]] += new Vector3(1.6f * Mathf.Sin(t * 0.9f - lag), 2.6f * Mathf.Sin(t * 0.53f - lag), 1.8f * Mathf.Sin(t * 0.71f - lag)) * (calm * up);
                turn[main[i]] += new Vector3(2.5f * Mathf.Sin(2f * p - lag), 3f * Mathf.Sin(p - lag), 0f) * g;
                turn[main[i]].x += (-7f * back2 + 9f * lunge - 3f * ready + 3.5f * any + 5f * s.flinch * (i == 5 ? -1.6f : 1f) - 4f * s.run * g * (i == 4 ? -1.5f : 0.5f)) * up * (age == 0 ? 1.4f : 1f);
                turn[main[i]].y += s.look * 0.22f * up + (s.hitL - s.hitR) * 4f * up;
            }
            // Its throat looks about in jerks, and shivers when it has found something.
            turn[main[7]] += new Vector3(6f * Snap(t * 0.8f, s.seed + 8), 13f * Snap(t * 1.05f, s.seed + 9), 14f * Snap(t * 0.6f, s.seed + 10)) * (calm * up * (1f - 0.5f * angry));
            turn[main[7]] += new Vector3(1.3f * Mathf.Sin(t * 41f), 1.5f * Mathf.Sin(t * 37f), 0f) * (angry * s.live);

            // The knives round it open and close, one after the other; wide open to bite.
            float gape = 5f + 5f * Mathf.Sin(t * 1.3f) * calm + 13f * angry + 22f * back2 + 16f * s.flinch - 16f * lunge - 13f * s.huddle + 10f * down * s.live - 22f * born;
            for (int i = 0; i < 8; i++)
            {
                float a = Mathf.PI * 2f * i / 8f, own = gape + (6f * Mathf.Sin(t * 2.3f - i * 0.79f) + 7f * Mathf.Max(0f, Snap(t * 1.6f, s.seed + 30 + i))) * calm;
                turn[petal[i]] = new Vector3(-Mathf.Sin(a) * own, Mathf.Cos(a) * own, 0f);
            }
            for (int i = 0; i < 4; i++)
            {
                turn[crest[i]].x += (7f * Mathf.Sin(t * 1.4f - i * 0.9f) * calm + 12f * angry * (0.6f + 0.4f * Mathf.Sin(t * 2.7f - i * 1.1f)) + 10f * s.flinch - 14f * s.huddle - 8f * down) * -0.6f;
            }

            // What trails behind: it writhes over the ground, late.
            float drag = age == 0 ? 1.6f : 1f;
            turn[main[2]].y += (3f * Mathf.Sin(t * 0.7f) * calm + 5f * Mathf.Sin(p - 1f) * g) * drag;
            turn[main[1]].y += (4f * Mathf.Sin(t * 0.7f - 0.8f) * calm + 7f * Mathf.Sin(p - 1.8f) * g) * drag;
            turn[main[0]].y += (6f * Mathf.Sin(t * 0.7f - 1.6f) * calm + 9f * Mathf.Sin(p - 2.6f) * g) * drag;
            turn[fray].y += 7f * Mathf.Sin(t * 0.9f - 2.2f) * calm + 8f * Mathf.Sin(p - 3.4f) * g;

            Arms(s, t, g, up, calm, angry, fit, Mathf.Max(down, s.held));

            // Its legs: they scratch at nothing while it stands, and one of them strikes if it has no arm to do it with.
            for (int i = 0; i < legs.Length; i++)
            {
                foot[i] += new Vector3(0f, 0.05f * small * Mathf.Max(0f, Snap(t * 0.8f, s.seed + 50 + i) - 0.55f) * 2f, 0.02f * small * Snap(t * 0.8f, s.seed + 60 + i)) * still;
                float outward = Mathf.Sign(legs[i].c.x);
                foot[i] += new Vector3(outward * 0.10f * small * Mathf.Sin(t * 4.7f + i * 2f), 0.10f * small * Mathf.Max(0f, Mathf.Sin(t * 5.3f + i * 1.7f)), 0f) * fit;
                slack[i] = Mathf.Max(down, 0.9f * s.held);
                foot[i] += new Vector3(outward * 0.10f * small * s.huddle * -1f, 0f, -0.03f * small * s.huddle);
            }
            if (age == 1) { Slash(1, s.backR, s.hitR, up, 1f); }
            if (age == 0) { Slash(4, s.backL, s.hitL, up, 0.5f); Slash(5, s.backR, s.hitR, up, 0.5f); }

            // Asleep it sinks together; downed the wave falls over and lies there, still trying.
            float sink = age == 0 ? 0.02f : age == 1 ? 0.16f : 0.26f;
            move.y -= sink * s.huddle * up;
            for (int i = 4; i < 8; i++)
            {
                turn[main[i]].x += (age == 0 ? 3f : i == 5 ? 13f : 5f) * s.huddle * up;
            }
            float raised = move.y;
            float flat = down * down * (3f - 2f * down) * (1f - s.hang), lie = Mathf.Max(flat, s.held);
            move.y -= (age == 0 ? 0.03f : age == 1 ? 0.52f : 0.74f) * lie;
            float[] fall = age == 0 ? new[] { 5f, -16f, -12f, 12f } : age == 1 ? new[] { 42f, 6f, -22f, -16f } : new[] { 48f, 6f, -26f, -14f };
            for (int i = 4; i < 8; i++)
            {
                turn[main[i]] += new Vector3(fall[i - 4], (i == 4 ? 9f : 5f) * (1f - s.held), 0f) * lie;
                turn[main[i]] += new Vector3(-7f * Mathf.Max(0f, Mathf.Sin(t * 3.1f - i * 0.6f)), 7f * Mathf.Sin(t * 4.1f - i * 0.8f), 0f) * fit;
                turn[main[i]].x += -4f * Mathf.Max(0f, Snap(t * 0.7f, s.seed + 70)) * lie * s.live;
            }
            if (age > 0)
            {
                // The part behind lies down with it.
                turn[main[2]].x += (age == 1 ? 60f : 56f) * lie; turn[main[1]].x -= (age == 1 ? 13f : 9f) * lie; turn[main[0]].x -= (age == 1 ? 15f : 10f) * lie; turn[fray].x -= (age == 1 ? 30f : 36f) * lie;
            }
            for (int i = 0; i < legs.Length; i++)
            {
                float o = Mathf.Sign(legs[i].c.x);
                foot[i] += new Vector3(o * (age == 0 ? 0.03f : 0.20f), 0f, age == 0 ? 0f : 0.06f) * lie;
                if (age > 0) { foot[i].y -= (legs[i].c.y - (age == 1 ? 0.17f : 0.23f)) * lie; }
                foot[i].x += o * 0.03f * Mathf.Sin(t * 2.9f + i * 2f) * lie * s.live;
            }
            for (int i = 4; i < 8; i++) { turn[main[i]].x += (age == 0 ? 10f : 16f) * s.hang * down; }
            tilt += new Vector3(-3f, 0f, 4f * Mathf.Sin(t * 23f)) * (s.flinch * up);
            // However high or low the rest is held, what trails stays on the ground.
            float even = (1f - s.hang) * (1f - s.held);
            for (int i = 0; i < 3; i++) { shift[main[i]].y -= raised * 0.33f * even; }
        }

        // A leg drawn up and driven out in front.
        private void Slash(int leg, float back, float hit, float up, float by)
        {
            foot[leg] += (new Vector3(0f, 0.42f, -0.02f) * back + new Vector3(-0.12f * Mathf.Sign(legs[leg].c.x), 0.30f * (1f - 0.5f * hit), 0.42f) * hit) * (up * by);
        }

        private void Arms(in State s, float t, float g, float up, float calm, float angry, float fit, float down)
        {
            float p = s.phase;
            if (armL[0] >= 0)
            {
                // The scythe hangs waiting, is lifted high and comes down over its whole length.
                float back = s.backL, hit = s.hitL, by = age == 1 ? 0.75f : 1f;
                turn[armL[0]] += new Vector3(3f * Mathf.Sin(t * 0.8f), 4f * Mathf.Sin(t * 0.61f), 3f * Mathf.Sin(t * 0.9f)) * calm + new Vector3(5f * Mathf.Sin(p), 0f, 0f) * g;
                turn[armL[0]] += new Vector3(-28f * back - 4f * hit, -8f * back + 16f * hit, -10f * back) * (up * by);
                turn[armL[1]] += new Vector3(-24f * back + 2f * hit, 12f * hit, 0f) * (up * by) + new Vector3(3f * Mathf.Sin(t * 1.1f - 0.7f), 4f * Mathf.Sin(t * 0.7f), 0f) * calm;
                turn[armL[2]] += new Vector3(-22f * back - 14f * hit + 5f * Mathf.Sin(t * 1.1f - 1.5f) * calm - 6f * angry, 6f * Snap(t * 0.9f, s.seed + 12) * calm, 0f) * (1f - down);
                turn[armL[2]].x -= 26f * g * s.run * (1f - hit);        // held clear of the ground as it runs
                turn[armL[0]] += new Vector3(14f * s.huddle, 0f, 0f) * up;
                turn[armL[0]] += new Vector3(28f, 0f, 24f) * down; turn[armL[1]].x += 16f * down; turn[armL[2]] += new Vector3(-60f, 40f, -40f) * down;
                turn[armL[0]] += new Vector3(8f * Mathf.Sin(t * 5.1f), 10f * Mathf.Sin(t * 4.3f), 0f) * fit;
                if (s.noArmL) { stretch[armL[1]] = Vector3.one * 0.05f; }
                else if (s.noHandL) { stretch[armL[2]] = Vector3.one * 0.05f; }
            }
            if (armR[0] >= 0)
            {
                // The one with every tool on it: always busy, turning them over, one jerk at a time.
                float back = s.backR, hit = s.hitR;
                turn[armR[0]] += new Vector3(4f * Mathf.Sin(t * 0.9f + 2f), 5f * Mathf.Sin(t * 0.7f + 1f), 0f) * calm + new Vector3(-5f * Mathf.Sin(p), 0f, 0f) * g;
                turn[armR[0]] += new Vector3(-18f * back - 12f * hit, 26f * back - 20f * hit, 0f) * up;
                turn[armR[1]] += new Vector3(-16f * back + 6f * hit, 20f * back - 22f * hit, 0f) * up + new Vector3(6f * Snap(t * 0.7f, s.seed + 15), 9f * Snap(t * 0.9f, s.seed + 16), 0f) * calm;
                turn[armR[2]] += new Vector3(16f * Snap(t * 1.5f, s.seed + 17), 14f * Snap(t * 1.2f, s.seed + 18), 55f * Snap(t * 1.0f, s.seed + 19)) * (calm * (1f - 0.8f * Mathf.Max(back, hit)));
                turn[armR[0]] += new Vector3(12f * s.huddle, 0f, 0f) * up + new Vector3(24f, 0f, -26f) * down; turn[armR[2]].x -= 45f * down;
                turn[armR[0]] += new Vector3(9f * Mathf.Sin(t * 4.7f), -9f * Mathf.Sin(t * 5.6f), 0f) * fit;
                if (s.noArmR) { stretch[armR[1]] = Vector3.one * 0.05f; }
                else if (s.noHandR) { stretch[armR[2]] = Vector3.one * 0.05f; }
            }
        }
    }
}
