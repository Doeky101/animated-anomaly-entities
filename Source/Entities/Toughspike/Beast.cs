using UnityEngine;

namespace AnimatedEntities.Toughspike
{
    // The toughspike: a heavy carapace on two bent legs, two spears held up before it. It stalks in jerks, stops dead, and stabs.
    public sealed partial class Motion
    {
        public const string LostHand = "spike";
        public const float Scale = 0.95f, HalfWidth = 0.62f, Tall = 1.5f, StumpSize = 0.14f, WoundSize = 0.9f;
        public const float HalfDeep = 0.35f, Shadow = 1f;
        public static readonly int[] Shooters = { 0, 1 };
        private const float WalkReach = 0.185f, RunReach = 0.27f, WalkDuty = 0.62f, RunDuty = 0.48f, WalkLift = 0.11f, RunLift = 0.16f, StepWidth = 0.85f, StepAt = 0.0f;
        private const float KneelHigh = 0.40f, ProneHigh = 0.40f, HeldHigh = 0.36f, LowFoot = 0.13f, LooseAnkle = 118f, HeldAnkle = 10f;
        private static readonly Vector3 KneelFoot = new Vector3(0f, 0.15f, -0.46f), ProneFoot = new Vector3(0f, -0.16f, 0.06f), HeldFoot = new Vector3(0f, 0.10f, -0.05f);
        private static readonly DollPlan Plan = new DollPlan
        {
            tipL = new Vector3(0.27f, -0.60f, 0.62f), tipR = new Vector3(-0.30f, -0.42f, 0.74f), crown = new Vector3(0f, 0.05f, 0.04f), chin = new Vector3(0f, -0.04f, 0.14f),
            hips = new Vector3(0.17f, 0.18f, 0.27f), waist = new Vector3(0.28f, 0.22f, 0.27f), shoulders = new Vector3(0.12f, 0.14f, 0.24f),
            skull = 0.09f, face = 0.10f, elbow = 0.10f, wrist = 0.08f, tip = 0.012f, knee = 0.10f, ankle = 0.09f, ball = 0.05f, lying = 0.42f, push = 0.7f,
            loose = { { "jaw", new Vector3(12f, 0f, 0f) }, { "sg0", new Vector3(18f, 0f, 0f) }, { "sg1", new Vector3(26f, 0f, 0f) }, { "sg2", new Vector3(12f, 0f, 0f) }, { "sg3", new Vector3(22f, 0f, 0f) } },
            ends =
            {
                { "legLtoe", new Vector3(0f, -0.04f, 0.21f) }, { "legRtoe", new Vector3(0f, -0.04f, 0.21f) },
                { "sf0", new Vector3(-0.16f, -0.05f, 0.16f) }, { "sf1", new Vector3(0.16f, -0.05f, 0.16f) }, { "sf2", new Vector3(-0.09f, -0.03f, 0.18f) }, { "sf3", new Vector3(0.09f, -0.03f, 0.18f) },
                { "sg0", new Vector3(0.05f, -0.22f, 0.06f) }, { "sg1", new Vector3(-0.05f, -0.22f, 0.06f) }, { "sg2", new Vector3(0.03f, -0.18f, 0.06f) }, { "sg3", new Vector3(-0.03f, -0.18f, 0.06f) }
            }
        };
        private int lostL, lostR;
        private readonly int[] small = new int[4], tips = new int[4];

        partial void Setup()
        {
            lostL = model.Bone("spikeL"); lostR = model.Bone("spikeR");
            for (int i = 0; i < 4; i++)
            {
                small[i] = model.Bone("sf" + i); tips[i] = model.Bone("sg" + i);
            }
        }

        private void Act(in State s, Build build, float t, float g, float up, float fallen, float fit)
        {
            float still = s.live * (1f - g) * (1f - s.huddle), p = s.phase, wake = 1f - s.huddle;
            float breath = Mathf.Sin(t * Mathf.Lerp(2.1f, 3.8f, s.rage)) * s.live, wild = s.live * up * wake;
            float te = t * Mathf.Lerp(0.75f, 1.25f, s.rage);
            turn[spine].x += build.stoop * up;

            // Moving: low and forward, thrown from leg to leg; the carapace rocks a little after it.
            tilt.x += Mathf.Lerp(5f, 15f, s.run) * g + 2.5f * Mathf.Sin(2f * p + 0.7f) * g;
            tilt.z += Mathf.Lerp(6f, 4f, s.run) * Mathf.Sin(p + 0.4f) * g;
            tilt.y -= Mathf.Lerp(8f, 11f, s.run) * Mathf.Cos(p) * g;
            move.y += (-0.045f - 0.03f * s.run + Mathf.Lerp(0.018f, 0.035f, s.run) * Mathf.Cos(2f * p - Mathf.Lerp(3.4f, 2.4f, s.run))) * g;
            move.x -= 0.03f * Mathf.Sin(p + 0.4f) * g * (1f - s.run);
            turn[chest].y += 11f * Mathf.Cos(p) * g; turn[spine].x -= 4f * g * s.run;
            turn[neck].x -= Mathf.Lerp(3f, 11f, s.run) * g;

            // Standing: jerks from one posture to the next, sinking deeper with prey near.
            move.y -= (0.030f + 0.030f * s.rage - 0.012f * Snap(te * 0.9f, s.seed + 1)) * still * up + 0.006f * breath * up;
            tilt += new Vector3(3.5f * Snap(te * 0.8f, s.seed + 2) + 5f * s.rage, 7f * Snap(te * 0.7f, s.seed + 3), 3.5f * Snap(te * 0.9f, s.seed + 4)) * (still * up);
            turn[spine].x -= 1.6f * breath; turn[chest].x -= 2.2f * breath;
            turn[neck] += new Vector3(6f * Snap(te * 1.4f, s.seed + 5), s.look * 0.45f + 9f * Snap(te * 1.1f, s.seed + 6), 0f) * (s.live * wake);
            turn[head] += new Vector3(7f * Snap(te * 1.9f, s.seed + 7), s.look * 0.45f + 13f * Snap(te * 1.5f, s.seed + 8), 13f * Snap(te * 1.2f, s.seed + 9)) * (s.live * wake * (1f - 0.5f * g));
            float chatter = Mathf.Abs(Mathf.Sin(t * 21f)) * (Snap(t * 1.3f, s.seed + 12) > 0f ? 1f : 0.2f);
            turn[jaw].x += (4f + 3f * breath) * s.live * wake + 16f * s.rage * chatter * s.live + 20f * Mathf.Max(s.butt, Mathf.Max(s.hitL, s.hitR)) + 16f * s.flinch + 7f * (1f - s.live);

            // The spears: held up like a mantis's, trembling; each jabs at nothing now and then.
            for (int i = 0; i < 2; i++)
            {
                float o = i == 0 ? -1f : 1f, sw = Mathf.Cos(p + i * Mathf.PI);
                turn[arm[i]] += new Vector3(-9f * sw, 0f, o * 3f) * g; turn[fore[i]].x += (7f * Mathf.Sin(p + i * Mathf.PI) - 6f * s.run) * g;
                turn[arm[i]] += new Vector3(5f * Snap(te * 1.6f, s.seed + 20 + i), 5f * Snap(te * 1.3f, s.seed + 24 + i), o * 4f * Snap(te * 1.1f, s.seed + 28 + i)) * (wild * (1f - 0.5f * g));
                turn[fore[i]].x += 9f * Snap(te * 1.9f, s.seed + 32 + i) * wild * (1f - 0.5f * g);
                turn[hand[i]] += new Vector3(12f * Snap(te * 2.3f, s.seed + 36 + i), 9f * Snap(te * 2.0f, s.seed + 40 + i), 0f) * (wild * (1f - 0.5f * g));
                turn[arm[i]].x -= 8f * s.rage * up; turn[hand[i]].x -= 7f * s.rage * up;
            }
            // The fingers left over on its belly clutch at the air.
            for (int i = 0; i < 4; i++)
            {
                turn[small[i]] += new Vector3(16f * Snap(te * 2.4f, s.seed + 50 + i), 14f * Snap(te * 2.1f, s.seed + 55 + i), 0f) * (s.live * Mathf.Lerp(1f, 0.3f, s.huddle));
                turn[tips[i]].x += (20f * Snap(te * 3.0f, s.seed + 60 + i) - 14f * s.rage * Mathf.Abs(Mathf.Sin(t * 5f + i))) * s.live - 25f * (1f - s.live);
            }

            Stab(0, s.backL, s.hitL, up); Stab(1, s.backR, s.hitR, up);
            tilt.x += 13f * s.butt * up; move += new Vector3(0f, -0.03f, 0.17f) * (s.butt * up); turn[neck].x -= 9f * s.butt;
            // Hit: it closes up behind the spears.
            tilt.x -= 6f * s.flinch * up; move.z -= 0.05f * s.flinch * up; turn[spine].x += 9f * s.flinch; turn[neck].x += 12f * s.flinch;
            turn[arm[0]].x += 10f * s.flinch; turn[arm[1]].x += 14f * s.flinch;

            // Dormant: folded down on its haunches under the carapace.
            float h = s.huddle * up;
            move.y -= (0.20f - 0.006f * Mathf.Sin(t * 1.4f)) * h; turn[spine].x += 15f * h; turn[chest].x += 11f * h; turn[neck].x += 15f * h;
            for (int i = 0; i < 2; i++) { turn[arm[i]].x += 9f * h; turn[fore[i]].x += 10f * h; turn[hand[i]].x += 14f * h; }

            // Down: the head sinks, then it lies on its face with the spears thrown out ahead of it.
            float slump = s.kneel * (1f - fallen) * (1f - s.held);
            turn[spine].x += 7f * slump; turn[chest].x += 6f * slump; turn[neck].x += 16f * slump;
            turn[spine].x -= 9f * fallen; turn[chest].x -= 8f * fallen; turn[neck] += new Vector3(-36f, 14f, 0f) * fallen; turn[head] += new Vector3(-32f, 20f, 8f) * fallen;
            float crawl = Mathf.Max(0f, Mathf.Sin(t * 1.1f)) * s.live * fallen * (1f - s.hang);
            float lain = fallen * (1f - s.hang);
            turn[arm[0]] += new Vector3(65f - 9f * crawl, 18f, -30f) * lain; turn[fore[0]] += new Vector3(83f, 55f + 9f * crawl, 2f) * lain; turn[hand[0]] += new Vector3(47f, -12f, -26f) * lain;
            turn[arm[1]] += new Vector3(-52f - 6f * crawl, -57f, -15f) * lain; turn[fore[1]] += new Vector3(-23f, -8f, 17f) * lain; turn[hand[1]] += new Vector3(-6f, 21f, 2f) * lain;
            for (int i = 0; i < 4; i++) { turn[small[i]].x -= 78f * fallen; turn[tips[i]].x -= 48f * fallen; }

            float hang = s.hang * fallen, swing = 4f * Mathf.Sin(t * 2.6f);
            turn[arm[0]].x += (92f + swing) * hang; turn[arm[1]].x += (84f - swing) * hang; turn[fore[0]].x -= 62f * hang; turn[fore[1]].x -= 54f * hang; turn[hand[0]].x -= 14f * hang; turn[hand[1]].x -= 6f * hang;
            turn[neck].x += 30f * hang; turn[head].x += 24f * hang; turn[chest].x += 10f * hang; turn[spine].x += 8f * hang;

            // Chained down on its back: it heaves in fits, the spears flailing.
            turn[arm[0]] += new Vector3(-8f, 0f, -34f) * s.held + new Vector3(-18f * Mathf.Sin(t * 6.1f), 0f, 13f * Mathf.Sin(t * 5.3f)) * fit;
            turn[arm[1]] += new Vector3(-8f, 0f, 34f) * s.held + new Vector3(-18f * Mathf.Sin(t * 5.7f + 1f), 0f, 13f * Mathf.Sin(t * 5.9f)) * fit;
            for (int i = 0; i < 2; i++) { turn[fore[i]].x += -20f * s.held + 17f * Mathf.Sin(t * 6.7f + i * 2f) * fit; turn[hand[i]].x += -20f * s.held; }
            turn[spine].x -= 10f * Mathf.Abs(Mathf.Sin(t * 2.9f)) * fit; turn[chest].z += 7f * Mathf.Sin(t * 4.3f) * fit;
            turn[head] += new Vector3(11f * Mathf.Sin(t * 5.1f), 20f * Mathf.Sin(t * 4.1f), 0f) * fit; turn[jaw].x += 14f * fit;
        }

        // A spear: cocked back over the shoulder, then the whole body thrown in behind it.
        private void Stab(int i, float back, float hit, float up)
        {
            if (back <= 0f && hit <= 0f)
            {
                return;
            }
            float o = i == 0 ? -1f : 1f;      // the side it is on
            tilt.y += (o * 14f * back - o * 20f * hit) * up;
            tilt.x += (-7f * back + 15f * hit) * up;
            move += new Vector3(0f, 0.01f * back - 0.05f * hit, 0.19f * hit - 0.07f * back) * up;
            turn[chest].y += o * 16f * back - o * 22f * hit;
            turn[neck].y -= o * 14f * back - o * 20f * hit;
            turn[arm[i]] += new Vector3(-34f * back + 46f * hit, 0f, o * 8f * back);
            turn[fore[i]].x += -30f * back - 22f * hit;
            turn[hand[i]].x += 26f * back - 20f * hit;
            turn[arm[1 - i]] += new Vector3(-16f * hit, 0f, -o * 8f * hit);
        }
    }
}
