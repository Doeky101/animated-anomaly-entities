using UnityEngine;

namespace AnimatedEntities.Revenant
{
    // The revenant: impossibly tall and dried out, without a mouth. It walks as if it were carried, hardly moving, but for spasms
    // that seize its head. When it has someone its forehead opens on one great eye, its hand comes up, and nothing else moves.
    public sealed partial class Motion
    {
        public const string LostHand = "hand";
        public const float Scale = 0.90f, HalfWidth = 0.40f, HalfDeep = 0.35f, Tall = 1.95f, StumpSize = 0.07f, WoundSize = 0.55f, Shadow = 0.95f;
        public static readonly int[] Shooters = { };
        private const float WalkReach = 0.24f, RunReach = 0.42f, WalkDuty = 0.64f, RunDuty = 0.46f, WalkLift = 0.07f, RunLift = 0.17f, StepWidth = 0.75f, StepAt = -0.01f;
        private const float KneelHigh = 0.58f, ProneHigh = 0.12f, HeldHigh = 0.14f, LowFoot = 0.05f, LooseAnkle = 98f, HeldAnkle = 28f;
        private static readonly Vector3 KneelFoot = new Vector3(0f, 0.07f, -0.60f), ProneFoot = new Vector3(0f, 0.0f, 0f), HeldFoot = new Vector3(0f, 0.12f, 0.02f);
        private static readonly DollPlan Plan = new DollPlan
        {
            tipL = new Vector3(0f, -0.10f, 0.04f), tipR = new Vector3(0f, -0.09f, 0.06f), crown = new Vector3(0f, 0.22f, 0.0f), chin = new Vector3(0f, 0.02f, 0.11f),
            waist = new Vector3(0.09f, 0.11f, 0.08f), shoulders = new Vector3(0.07f, 0.09f, 0.07f), hips = new Vector3(0.10f, 0.11f, 0.12f), skull = 0.12f, face = 0.08f, slack = "ra", lying = 0.27f, push = 0.95f,
            loose =
            {
                { "jaw", new Vector3(10f, 0f, 0f) }, { "faL0", new Vector3(9f, 0f, 0f) }, { "fbL0", new Vector3(22f, 0f, 0f) }, { "faL1", new Vector3(27f, 0f, 0f) }, { "fbL1", new Vector3(14f, 0f, 0f) }, { "faL2", new Vector3(21f, 0f, 0f) }, { "fbL2", new Vector3(38f, 0f, 0f) }, { "faL3", new Vector3(15f, 0f, 0f) }, { "fbL3", new Vector3(30f, 0f, 0f) },
                { "faR0", new Vector3(9f, 0f, 0f) }, { "fbR0", new Vector3(22f, 0f, 0f) }, { "faR1", new Vector3(27f, 0f, 0f) }, { "fbR1", new Vector3(14f, 0f, 0f) }, { "faR2", new Vector3(21f, 0f, 0f) }, { "fbR2", new Vector3(38f, 0f, 0f) }, { "faR3", new Vector3(15f, 0f, 0f) }, { "fbR3", new Vector3(30f, 0f, 0f) }
            },
            ends =
            {
                { "faL0", new Vector3(-0.06f, -0.12f, 0.06f) }, { "fbL0", new Vector3(-0.08f, -0.19f, 0.05f) }, { "faL1", new Vector3(-0.02f, -0.12f, 0.06f) }, { "fbL1", new Vector3(-0.03f, -0.19f, 0.05f) }, { "faL2", new Vector3(0.02f, -0.12f, 0.06f) }, { "fbL2", new Vector3(0.02f, -0.19f, 0.05f) }, { "faL3", new Vector3(0.06f, -0.12f, 0.06f) }, { "fbL3", new Vector3(0.07f, -0.19f, 0.05f) },
                { "faR0", new Vector3(-0.06f, -0.12f, 0.06f) }, { "fbR0", new Vector3(-0.08f, -0.19f, 0.05f) }, { "faR1", new Vector3(-0.02f, -0.12f, 0.06f) }, { "fbR1", new Vector3(-0.03f, -0.19f, 0.05f) }, { "faR2", new Vector3(0.02f, -0.12f, 0.06f) }, { "fbR2", new Vector3(0.02f, -0.19f, 0.05f) }, { "faR3", new Vector3(0.06f, -0.12f, 0.06f) }, { "fbR3", new Vector3(0.07f, -0.19f, 0.05f) },
                { "rag0", new Vector3(0.02f, -0.34f, 0.02f) }, { "rah0", new Vector3(0f, -0.55f, 0f) }, { "rag1", new Vector3(0.02f, -0.34f, 0.02f) }, { "rah1", new Vector3(0f, -0.55f, 0f) }, { "rag2", new Vector3(0.02f, -0.34f, 0.02f) }, { "rah2", new Vector3(0f, -0.55f, 0f) }, { "rag3", new Vector3(0.02f, -0.34f, 0.02f) }, { "rah3", new Vector3(0f, -0.55f, 0f) }, { "rag4", new Vector3(0.02f, -0.34f, 0.02f) }, { "rah4", new Vector3(0f, -0.55f, 0f) }, { "rag5", new Vector3(0.02f, -0.34f, 0.02f) }, { "rah5", new Vector3(0f, -0.55f, 0f) }, { "rag6", new Vector3(0.02f, -0.34f, 0.02f) }, { "rah6", new Vector3(0f, -0.55f, 0f) }, { "rag7", new Vector3(0.02f, -0.34f, 0.02f) }, { "rah7", new Vector3(0f, -0.55f, 0f) }
            }
        };
        private int lostL, lostR, ball;
        private readonly int[] lid = new int[2], thumb = new int[2], near = new int[8], tip = new int[8], rag = new int[8], hem = new int[8];
        private int[] tatter;
        private Vector3 eye;

        partial void Setup()
        {
            lostL = hand[0]; lostR = hand[1];
            ball = model.Bone("ball"); lid[0] = model.Bone("lidL"); lid[1] = model.Bone("lidR"); thumb[0] = model.Bone("thL"); thumb[1] = model.Bone("thR");
            for (int i = 0; i < 8; i++)
            {
                string q = (i < 4 ? "L" : "R") + (i & 3);
                near[i] = model.Bone("fa" + q); tip[i] = model.Bone("fb" + q);
                rag[i] = model.Bone("rag" + i); hem[i] = model.Bone("rah" + i);
            }
            int n = 0;
            while (model.names.Contains("tat" + n)) { n++; }
            tatter = new int[n];
            for (int i = 0; i < n; i++)
            {
                tatter[i] = model.Bone("tat" + i);
                plumb[tatter[i]] = true;
            }
            eye = model.joints[ball] + new Vector3(0f, 0f, 0.05f);
        }

        // Where the light of its eye is.
        partial void After(in State s)
        {
            mark = bones[ball].MultiplyPoint3x4(eye);
        }

        private void Act(in State s, Build build, float t, float g, float up, float fallen, float fit)
        {
            float p = s.phase, r = s.run, walk = g * (1f - r), rush = g * r, gaze = Mathf.SmoothStep(0f, 1f, s.gaze) * up, still = s.live * (1f - g);
            float breath = Mathf.Sin(t * 0.9f) * s.live, calm = s.live * (1f - gaze);
            turn[spine].x += build.stoop * 0.5f * up;

            // Walking: level as a thing drawn on a string, the legs alone at work. Fleeing: thrown forward, the arms left behind.
            tilt.x += 3f * walk + 21f * rush; tilt.z += 1.6f * Mathf.Sin(p + 0.3f) * walk + 4f * Mathf.Sin(p + 0.3f) * rush; tilt.y -= 4f * Mathf.Cos(p) * walk + 9f * Mathf.Cos(p) * rush;
            move.y += (-0.050f + 0.005f * Mathf.Cos(2f * p - 3.2f)) * walk + (-0.105f + 0.035f * Mathf.Cos(2f * p - 2.3f)) * rush;
            turn[chest].y += 5f * Mathf.Cos(p) * walk + 13f * Mathf.Cos(p) * rush; turn[neck].x -= 2f * walk + 15f * rush; turn[spine].x += 4f * rush;

            // Standing: it leans a little, much too slowly.
            move.y -= 0.012f * still * up; tilt += new Vector3(1.5f * Mathf.Sin(t * 0.23f), 0f, 2.0f * Mathf.Sin(t * 0.31f)) * (still * up * (1f - 0.7f * gaze));
            turn[spine].x -= 1.0f * breath; turn[chest].x -= 1.4f * breath;

            // The head: bowed to one side and quite still; then a spasm throws it about too fast to follow, and it is still again.
            float window = t * 0.42f, u = window - Mathf.Floor(window), long1 = 0.10f + 0.24f * Random((int)Mathf.Floor(window) & 0xFFFFF, s.seed), spasm = u < long1 && Random((int)Mathf.Floor(window) & 0xFFFFF, s.seed + 9) < 0.72f ? calm * (1f - 0.7f * fallen) : 0f;
            float side = 13f * Snap(t * 0.17f, s.seed + 1);
            turn[neck] += new Vector3(4f, s.look * 0.45f, side * 0.4f) * calm; turn[head] += new Vector3(3f * Snap(t * 0.21f, s.seed + 2), s.look * 0.5f, side * 0.6f) * calm;
            turn[head] += new Vector3(15f * Snap(t * 15f, s.seed + 3), 34f * Snap(t * 17f, s.seed + 4), 24f * Snap(t * 14f, s.seed + 5)) * spasm;
            turn[neck] += new Vector3(6f * Snap(t * 13f, s.seed + 6), 0f, 9f * Snap(t * 12f, s.seed + 7)) * spasm;
            // Something behind the grown-over mouth strains to open.
            turn[jaw].x += (3f + 3f * Mathf.Max(0f, Mathf.Sin(t * 0.7f)) + 8f * spasm + 7f * gaze * (0.6f + 0.4f * Mathf.Sin(t * 6.3f)) + 9f * s.flinch + 9f * fit) * s.live;

            // The arms hang like wet rope; the fingers stir.
            for (int i = 0; i < 2; i++)
            {
                float o = i == 0 ? -1f : 1f, sw = Mathf.Cos(p + (i == 0 ? Mathf.PI : 0f));
                turn[arm[i]] += new Vector3(-5f * sw, 0f, 0f) * walk + new Vector3(42f - 9f * sw, 0f, o * 13f) * rush; turn[fore[i]].x += 4f * sw * walk + 17f * rush; turn[hand[i]].x += 13f * rush;
                turn[arm[i]] += new Vector3(1.8f * Mathf.Sin(t * 0.41f + i * 2f), 0f, o * (1.2f * breath - 2f)) * (still * up); turn[hand[i]].x += 5f * Mathf.Sin(t * 0.53f + i * 1.3f) * calm;
                turn[arm[i]] += new Vector3(6f * Snap(t * 14f, s.seed + 20 + i), 0f, 0f) * spasm; turn[hand[i]].x += 14f * Snap(t * 16f, s.seed + 22 + i) * spasm;
                turn[thumb[i]].x += 7f * Mathf.Sin(t * 0.6f + i) * calm;
            }
            for (int i = 0; i < 8; i++)
            {
                int k = i & 3;
                float stir = Mathf.Sin(t * 1.1f - k * 0.7f + (i < 4 ? 0f : 2f));
                turn[near[i]].x += (-7f + 7f * stir) * calm * (1f - 0.8f * fallen) - 16f * spasm; turn[tip[i]].x += (-13f + 11f * Mathf.Sin(t * 1.1f - k * 0.7f - 0.8f + (i < 4 ? 0f : 2f))) * calm * (1f - 0.8f * fallen) - 24f * spasm - 12f * (1f - s.live) * (1f - fallen);
            }

            // The eye: shut to a slit of wet red; it twitches in a spasm. Open, the lids are drawn round into the skull.
            float open = Mathf.Max(gaze, s.appear < 1.4f ? 0.85f * Mathf.Clamp01(1.4f - s.appear) * up * s.live : 0f);
            open = Mathf.Max(open, Mathf.Max(0.16f * spasm * Mathf.Abs(Snap(t * 9f, s.seed + 30)), 0.75f * fit * Mathf.Max(0f, Mathf.Sin(t * 1.9f))));
            open = Mathf.Max(open, 0.10f * (1f - s.live));
            turn[lid[0]].y -= 74f * open; turn[lid[1]].y += 74f * open;
            turn[ball] += new Vector3(1.5f * Snap(t * 9f, s.seed + 31), s.look * 0.2f * calm + 2.5f * Snap(t * 11f, s.seed + 32), 0f) * s.live + new Vector3(9f * Mathf.Sin(t * 4.1f), 16f * Mathf.Sin(t * 5.3f), 0f) * fit;
            float swell = 1f + 0.05f * gaze * Mathf.Sin(t * 12.6f);
            size[ball] *= swell;

            // Holding someone: it bends to them, one hand lifted, its fingers wide: be still. Only the fingers go on moving.
            if (gaze > 0f)
            {
                float o = 1f, hum = Mathf.Sin(t * 38f) * gaze;
                tilt.x += 5f * gaze; turn[spine].x += 5f * gaze; turn[neck].x += 9f * gaze; turn[head].x += -11f * gaze + 0.7f * hum; move.z += 0.04f * gaze;
                turn[arm[1]] += new Vector3(-30f, 0f, o * 32f) * gaze; turn[fore[1]] += new Vector3(-90f, 0f, o * 6f) * gaze; turn[hand[1]] += new Vector3(-22f + 0.8f * hum, 0f, 0f) * gaze;
                turn[arm[0]] += new Vector3(8f, 0f, -9f) * gaze; turn[hand[0]].x -= 12f * gaze;
                for (int i = 0; i < 8; i++)
                {
                    int k = i & 3;
                    float fan = (k - 1.5f) * (i < 4 ? 5f : 9f);
                    turn[near[i]] += new Vector3((i < 4 ? -9f : 7f) + 6f * Mathf.Sin(t * 1.7f - k * 0.9f), 0f, fan) * gaze; turn[tip[i]].x += ((i < 4 ? -16f : -13f) + 9f * Mathf.Sin(t * 1.7f - k * 0.9f - 0.9f)) * gaze;
                }
            }

            // Its rags: heavy, late, never at rest; they trail when it moves.
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 4f, front = Mathf.Cos(a), left = Mathf.Sin(a);
                float knee = Mathf.Max(0f, front) * Mathf.Max(0f, Mathf.Sin(p + (left < 0f ? 0f : Mathf.PI)));
                float lag = (7f + 3f * Mathf.Sin(2f * p - 1f)) * walk + (27f + 6f * Mathf.Sin(2f * p - 1f)) * rush, drift = Mathf.Sin(t * 0.8f + i * 1.3f) * s.live * (1f - fallen) * (1f - s.held);
                turn[rag[i]].x += lag * (0.6f + 0.4f * (1f - front)) - 14f * knee * g - tilt.x * 0.7f * (1f - fallen) + 1.5f * drift;
                turn[hem[i]].x += lag * 0.7f - 6f * knee * g + 4f * Mathf.Sin(t * 0.8f + i * 1.3f - 0.9f) * s.live * (1f - fallen) + 5f * Snap(t * 15f, s.seed + 40 + i) * spasm;
                turn[hem[i]].z += 3.5f * Mathf.Sin(t * 0.61f + i * 2.1f) * s.live * (1f - fallen) + 5f * Mathf.Sin(p - 0.8f) * g;
            }
            for (int i = 0; i < tatter.Length; i++)
            {
                turn[tatter[i]] += new Vector3(14f * walk + 48f * rush + 4f * Mathf.Sin(t * 1.0f + i * 1.7f) * s.live, 0f, 4f * Mathf.Sin(t * 0.7f + i * 2.3f) * s.live);
            }

            // Out of nothing: it is simply there, straightening to its full height.
            float seen = s.appear < 1.6f ? Mathf.Clamp01(1.2f - s.appear * 0.8f) * up * s.live : 0f;
            turn[spine].x += 11f * seen; turn[chest].x += 9f * seen; turn[neck].x -= 26f * seen;
            tilt.x -= 6f * s.flinch * up; move.z -= 0.05f * s.flinch * up; turn[spine] += new Vector3(-7f, 9f, 0f) * s.flinch; turn[head] += new Vector3(-11f, 0f, 13f) * s.flinch;
            Strike(0, s.backL, s.hitL, up); Strike(1, s.backR, s.hitR, up);

            float h = s.huddle * up;
            move.y -= 0.30f * h; turn[spine].x += 14f * h; turn[chest].x += 12f * h; turn[neck].x += 16f * h;

            // Down on its knees, then full length on its face.
            float slump = s.kneel * (1f - fallen) * (1f - s.held), lain = fallen * (1f - s.hang), hang = s.hang * fallen;
            turn[spine].x += 7f * slump; turn[chest].x += 9f * slump; turn[neck].x += 20f * slump;
            turn[neck] += new Vector3(-30f, 26f, 0f) * fallen; turn[head] += new Vector3(-22f, 30f, 4f) * fallen;
            turn[arm[0]] += new Vector3(-20f, 0f, -96f) * lain; turn[fore[0]] += new Vector3(-10f, 0f, -34f) * lain; turn[arm[1]] += new Vector3(4f, 0f, 14f) * lain; turn[fore[1]] += new Vector3(24f, 0f, 4f) * lain;
            float swing = 4f * Mathf.Sin(t * 2.6f);
            turn[arm[0]].x += (-82f + swing) * hang; turn[arm[1]].x += (-78f - swing) * hang; turn[neck] += new Vector3(46f, -20f, 0f) * hang; turn[head] += new Vector3(24f, -20f, 0f) * hang; turn[chest].x += 13f * hang; turn[spine].x += 12f * hang;

            // On its knees the rags pile up round it.
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 4f, pile = slump + 0.6f * h;
                turn[rag[i]] += new Vector3(-Mathf.Cos(a) * 24f, 0f, Mathf.Sin(a) * 24f) * pile; turn[hem[i]] += new Vector3(-Mathf.Cos(a) * 52f, 0f, Mathf.Sin(a) * 52f) * pile;
            }

            // Chained down on its back: motionless, then all of it at once, and the eye opens.
            turn[neck].x += 24f * s.held; turn[head].x += 12f * s.held;
            turn[arm[0]] += new Vector3(8f, 0f, -34f) * s.held + new Vector3(-24f * Mathf.Abs(Mathf.Sin(t * 5.1f)), 0f, 12f * Mathf.Sin(t * 6.3f)) * fit; turn[arm[1]] += new Vector3(8f, 0f, 34f) * s.held + new Vector3(-24f * Mathf.Abs(Mathf.Sin(t * 4.7f + 1f)), 0f, 12f * Mathf.Sin(t * 5.9f)) * fit;
            turn[fore[0]].x += 8f * s.held - 30f * fit * Mathf.Abs(Mathf.Sin(t * 5.6f)); turn[fore[1]].x -= 4f * s.held + 30f * fit * Mathf.Abs(Mathf.Sin(t * 5.2f + 1f));
            turn[spine].x -= 12f * Mathf.Abs(Mathf.Sin(t * 3.1f)) * fit; turn[head] += new Vector3(9f * Snap(t * 14f, s.seed + 50), 24f * Snap(t * 13f, s.seed + 51), 0f) * fit;
        }

        private void Strike(int i, float back, float hit, float up)
        {
            float o = i == 0 ? -1f : 1f;
            tilt.y += (o * 12f * back - o * 18f * hit) * up; tilt.x += 11f * hit * up; move.z += 0.12f * hit * up;
            turn[arm[i]] += new Vector3(-70f, 0f, o * 42f) * back + new Vector3(-62f, 0f, -o * 8f) * hit; turn[fore[i]].x += -34f * back + 6f * hit;
        }
    }
}
