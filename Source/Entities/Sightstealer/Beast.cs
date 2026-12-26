using UnityEngine;

namespace AnimatedEntities.Sightstealer
{
    // The sightstealer: starved, stooped, all arms. It prowls without a sound, its claws never still, then runs and rakes.
    public sealed partial class Motion
    {
        public const string LostHand = "hand";
        public const float Scale = 1.10f, HalfWidth = 0.42f, Tall = 1.36f, StumpSize = 0.08f, WoundSize = 0.5f;
        public const float HalfDeep = 0.35f, Shadow = 1f;
        public static readonly int[] Shooters = {  };
        private const float WalkReach = 0.20f, RunReach = 0.33f, WalkDuty = 0.62f, RunDuty = 0.40f, WalkLift = 0.12f, RunLift = 0.20f, StepWidth = 0.55f, StepAt = 0.0f;
        private const float KneelHigh = 0.40f, ProneHigh = 0.125f, HeldHigh = 0.13f, LowFoot = 0.05f, LooseAnkle = 94f, HeldAnkle = 25f;
        private static readonly Vector3 KneelFoot = new Vector3(0f, 0.075f, -0.44f), ProneFoot = new Vector3(0f, -0.07f, 0.0f), HeldFoot = new Vector3(0f, 0.10f, 0.02f);
        private static readonly DollPlan Plan = new DollPlan
        {
            tipL = new Vector3(0f, -0.13f, 0.17f), tipR = new Vector3(-0.02f, -0.13f, 0.17f), crown = new Vector3(0f, 0.11f, 0.02f), chin = new Vector3(0f, -0.01f, 0.10f),
            loose =
            {
                { "jaw", new Vector3(13f, 0f, 0f) }, { "clL0", new Vector3(14f, 9f, 0f) }, { "clL1", new Vector3(21f, 3f, 0f) }, { "clL2", new Vector3(28f, -3f, 0f) }, { "clL3", new Vector3(35f, -9f, 0f) },
                { "clR0", new Vector3(14f, -9f, 0f) }, { "clR1", new Vector3(21f, -3f, 0f) }, { "clR2", new Vector3(28f, 3f, 0f) }, { "clR3", new Vector3(35f, 9f, 0f) }
            },
            ends =
            {
                { "clL0", new Vector3(0.06f, -0.19f, 0.19f) }, { "clL1", new Vector3(0.02f, -0.19f, 0.19f) }, { "clL2", new Vector3(-0.02f, -0.19f, 0.19f) }, { "clL3", new Vector3(-0.06f, -0.19f, 0.19f) },
                { "clR0", new Vector3(-0.06f, -0.19f, 0.19f) }, { "clR1", new Vector3(-0.02f, -0.19f, 0.19f) }, { "clR2", new Vector3(0.02f, -0.19f, 0.19f) }, { "clR3", new Vector3(0.06f, -0.19f, 0.19f) }
            }
        };
        private int lostL, lostR;
        private readonly int[] claws = new int[8];

        partial void Setup()
        {
            lostL = hand[0]; lostR = hand[1];
            for (int i = 0; i < 8; i++)
            {
                claws[i] = model.Bone("cl" + (i < 4 ? "L" : "R") + (i & 3));
            }
        }

        private void Act(in State s, Build build, float t, float g, float up, float fallen, float fit)
        {
            float still = s.live * (1f - g) * (1f - s.huddle), p = s.phase, breath = Mathf.Sin(t * Mathf.Lerp(1.5f, 3.6f, s.rage)) * s.live;
            float r = s.run, prowl = g * (1f - r), rush = g * r;
            turn[spine].x += build.stoop * up;

            // Prowling: long, slow, level steps, the shoulders rolling like a cat's. Running: bent double, arms trailing, then reaching.
            tilt.x += (9f + 1.5f * Mathf.Sin(2f * p)) * prowl + (27f + 5f * Mathf.Sin(2f * p + 0.5f)) * rush;
            tilt.z += 4f * Mathf.Sin(p + 0.3f) * g; tilt.y -= 9f * Mathf.Cos(p) * g;
            move.y += (-0.075f + 0.010f * Mathf.Cos(2f * p - 3.3f)) * prowl + (-0.065f + 0.045f * Mathf.Cos(2f * p - 2.2f)) * rush;
            move.x -= 0.022f * Mathf.Sin(p + 0.3f) * prowl;
            turn[spine].x += 5f * prowl - 3f * rush; turn[chest] += new Vector3(3f * Mathf.Sin(2f * p) * r, 15f * Mathf.Cos(p), -5f * Mathf.Sin(p)) * g;
            turn[neck].x += -9f * prowl - 23f * rush; turn[neck].y -= 6f * Mathf.Cos(p) * g; turn[head].x -= 5f * rush;

            // Standing: sways on bent knees, breathing with its whole back.
            float sway = Mathf.Sin(t * 0.71f) * still * up;
            move += new Vector3(-0.02f * sway, -0.035f - 0.05f * s.rage - 0.005f * breath, 0f) * (still * up); tilt.z += 2.5f * sway; tilt.x += 8f * s.rage * still * up;
            turn[spine].x -= 1.8f * breath; turn[chest].x -= 2.4f * breath; turn[neck].x += 3f * breath - 7f * s.rage * still;

            // The head: slow, tilted too far, then a snap to somewhere else; at times a shiver too fast to follow.
            float shiver = Snap(t * 0.55f, s.seed + 3) > 0.72f ? s.live * (1f - fallen) * (1f - s.huddle) : 0f;
            turn[neck] += new Vector3(4f * Mathf.Sin(t * 0.43f), s.look * 0.5f, 0f) * s.live;
            turn[head] += new Vector3(6f * Snap(t * 0.7f, s.seed + 5), s.look * 0.5f + 8f * Snap(t * 0.8f, s.seed + 6), 21f * Snap(t * 0.45f, s.seed + 7)) * (s.live * (1f - 0.6f * g));
            turn[head] += new Vector3(4f * Mathf.Sin(t * 83f), 13f * Mathf.Sin(t * 71f), 6f * Mathf.Sin(t * 97f)) * shiver;
            turn[jaw].x += (3f + 2f * breath) * s.live + 15f * s.rage * (0.7f + 0.3f * breath) + 12f * shiver + 15f * Mathf.Max(s.butt, Mathf.Max(s.hitL, s.hitR)) + 14f * s.flinch + 9f * (1f - s.live);

            for (int i = 0; i < 2; i++)
            {
                float o = i == 0 ? -1f : 1f, sw = Mathf.Cos(p + (i == 0 ? Mathf.PI : 0f));   // against the leg on its side
                turn[arm[i]] += new Vector3(-13f * sw - 8f, 0f, o * 5f) * prowl + new Vector3(34f - 20f * sw, 0f, o * 17f) * rush;
                turn[fore[i]].x += (-6f - 8f * Mathf.Sin(p + i * Mathf.PI)) * prowl + (14f - 12f * sw) * rush;
                turn[hand[i]].x += 9f * Mathf.Sin(p + i * Mathf.PI) * prowl - 12f * rush;
                turn[arm[i]] += new Vector3(2.5f * Mathf.Sin(t * 0.83f + i * 2.1f) - 15f * s.rage, 0f, o * (2f * breath + 13f * s.rage)) * (still * up);
                turn[fore[i]].x -= 17f * s.rage * still * up;
                turn[hand[i]] += new Vector3(6f * Mathf.Sin(t * 1.1f + i * 1.7f) - 20f * s.rage, 0f, 5f * Mathf.Sin(t * 0.9f + i)) * (still * up);
            }
            // The claws ripple one after the other, and spread with prey near.
            for (int i = 0; i < 8; i++)
            {
                int k = i & 3;
                float o = i < 4 ? -1f : 1f, hit = i < 4 ? s.hitL : s.hitR, back = i < 4 ? s.backL : s.backR;
                turn[claws[i]].x += (13f * Mathf.Sin(t * 2.3f - k * 0.75f + (i < 4 ? 0f : 1.9f)) + 7f * s.rage * Mathf.Sin(t * 6.1f - k * 1.1f)) * s.live * (1f - 0.6f * fallen) - 24f * back + 20f * hit + 16f * rush;
                turn[claws[i]].y += o * (k - 1.5f) * (7f * s.rage * s.live + 9f * back);
            }

            Rake(0, s.backL, s.hitL, up); Rake(1, s.backR, s.hitR, up);
            tilt.x += 14f * s.butt * up; move.z += 0.15f * s.butt * up; turn[neck].x += 14f * s.butt;
            tilt.x -= 9f * s.flinch * up; move.z -= 0.06f * s.flinch * up; turn[spine] += new Vector3(-8f, 13f, 0f) * s.flinch; turn[neck].x -= 9f * s.flinch;

            // Out of nothing: crouched and spread wide, a scream, then it comes on.
            float seen = s.appear < 2.5f ? Mathf.Clamp01(1.5f - s.appear * 1.05f) * up * s.live : 0f;
            if (seen > 0f)
            {
                seen = Mathf.SmoothStep(0f, 1f, seen);
                float shake = Mathf.Sin(t * 58f) * seen;
                move.y -= 0.10f * seen * (1f - g); tilt.x += 7f * seen; turn[chest].x -= 15f * seen; turn[neck].x -= 17f * seen; turn[head].x += -11f * seen + 2.5f * shake; turn[jaw].x += 26f * seen;
                for (int i = 0; i < 2; i++)
                {
                    float o = i == 0 ? -1f : 1f;
                    turn[arm[i]] += new Vector3(-26f, 0f, o * 52f) * seen; turn[fore[i]] += new Vector3(-26f, 0f, o * 8f) * seen; turn[hand[i]].x -= 24f * seen;
                }
                for (int i = 0; i < 8; i++)
                {
                    turn[claws[i]] += new Vector3(-16f, (i < 4 ? -1f : 1f) * ((i & 3) - 1.5f) * 15f, 0f) * seen;
                }
            }

            float h = s.huddle * up;
            turn[arm[0]].z -= 22f * h; turn[arm[1]].z += 14f * h; turn[fore[0]].x -= 26f * h; turn[fore[1]].x -= 26f * h;
            move.y -= 0.27f * h; turn[spine].x += 17f * h; turn[chest].x += 12f * h; turn[neck].x += 18f * h;
            for (int i = 0; i < 2; i++) { turn[arm[i]].x -= 10f * h; turn[fore[i]].x += 6f * h; }

            // Down on its knees, then on its face, one arm under it.
            float slump = s.kneel * (1f - fallen) * (1f - s.held), crawl = Mathf.Max(0f, Mathf.Sin(t * 0.9f)) * s.live * fallen * (1f - s.hang);
            turn[spine].x += 6f * slump; turn[chest].x += 9f * slump; turn[neck].x += 22f * slump;
            turn[spine].x -= 7f * fallen; turn[chest].x -= 6f * fallen; turn[neck] += new Vector3(-13f, 30f, 0f) * fallen; turn[head] += new Vector3(-4f, 34f, 4f) * fallen;
            float lain = fallen * (1f - s.hang);
            turn[arm[0]] += new Vector3(7f, 26f, -109f - 9f * crawl) * lain; turn[fore[0]] += new Vector3(-7f, -58f, -43f + 14f * crawl) * lain; turn[hand[0]] += new Vector3(17f, 57f, -31f) * lain;
            turn[arm[1]] += new Vector3(38f, -12f, 4f) * lain; turn[fore[1]] += new Vector3(39f, -9f, -5f) * lain; turn[hand[1]] += new Vector3(-4f, 13f, -15f) * lain;

            float hang = s.hang * fallen, swing = 5f * Mathf.Sin(t * 2.6f);
            turn[arm[0]] += new Vector3(-84f + swing, 0f, 10f) * hang; turn[fore[0]].x -= 26f * hang;
            turn[arm[1]] += new Vector3(-76f - swing, 0f, -12f) * hang; turn[fore[1]].x -= 14f * hang;
            turn[neck] += new Vector3(34f, -26f, 0f) * hang; turn[head] += new Vector3(16f, -26f, 0f) * hang; turn[chest].x += 14f * hang; turn[spine].x += 14f * hang;

            // Chained down on its back: it arches and claws at the air in fits.
            turn[arm[0]] += new Vector3(22f, 0f, -40f) * s.held + new Vector3(-34f * Mathf.Abs(Mathf.Sin(t * 5.1f)), 0f, 14f * Mathf.Sin(t * 5.3f)) * fit;
            turn[arm[1]] += new Vector3(22f, 0f, 40f) * s.held + new Vector3(-34f * Mathf.Abs(Mathf.Sin(t * 4.7f + 1f)), 0f, 14f * Mathf.Sin(t * 5.9f)) * fit;
            for (int i = 0; i < 2; i++) { turn[fore[i]].x += 24f * s.held - 34f * fit * Mathf.Abs(Mathf.Sin(t * 5.6f + i)); }
            turn[spine].x -= 11f * Mathf.Abs(Mathf.Sin(t * 2.9f)) * fit; turn[neck].x -= 10f * s.held; turn[head] += new Vector3(12f * Mathf.Sin(t * 5.1f), 28f * Mathf.Sin(t * 4.1f), 0f) * fit; turn[jaw].x += 20f * fit;
        }

        // A claw: up and out behind the shoulder, then raked down across.
        private void Rake(int i, float back, float hit, float up)
        {
            if (back <= 0f && hit <= 0f)
            {
                return;
            }
            float o = i == 0 ? -1f : 1f;
            tilt.y += (o * 16f * back - o * 26f * hit) * up;
            tilt.x += (-5f * back + 18f * hit) * up;
            move += new Vector3(0f, -0.02f * back - 0.05f * hit, 0.17f * hit - 0.06f * back) * up;
            turn[chest].y += o * 22f * back - o * 28f * hit;
            turn[neck].y -= o * 19f * back - o * 26f * hit; turn[neck].x -= 9f * hit;
            turn[arm[i]] += new Vector3(-78f, 0f, o * 56f) * back + new Vector3(-58f, 0f, -o * 10f) * hit;
            turn[fore[i]].x += -34f * back + 12f * hit;
            turn[hand[i]].x += -26f * back + 16f * hit;
            turn[arm[1 - i]] += new Vector3(16f * hit, 0f, -o * 14f * hit);
        }
    }
}
