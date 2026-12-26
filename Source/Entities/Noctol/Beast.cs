using UnityEngine;

namespace AnimatedEntities.Noctol
{
    // The noctol: it creeps upright, drawn together, its long claws ready; when it runs it falls forward onto them and gallops,
    // its spined back whipping, and to strike it rears up again. Light hurts it: it cowers and shields its eyes.
    public sealed partial class Motion
    {
        public const float Scale = 1.0f, HalfWidth = 0.45f, HalfDeep = 0.5f, Tall = 1.5f, StumpSize = 0.09f, WoundSize = 0.75f, Shadow = 1.15f;
        public static readonly int[] Shooters = { };
        public static readonly bool Topples = false, Fixed = false, Stalks = false;
        private const float WalkReach = 0.21f, RunReach = 0.43f, WalkDuty = 0.64f, RunDuty = 0.38f, WalkLift = 0.13f, RunLift = 0.17f, LowFoot = 0.05f;
        private static readonly DollPlan Plan = new DollPlan
        {
            arm = new[] { "leg0up", "leg1up" }, fore = new[] { "leg0low", "leg1low" }, hand = new[] { "leg0tip", "leg1tip" },
            up = new[] { "leg2up", "leg3up" }, low = new[] { "leg2low", "leg3low" }, foot = new[] { "leg2tip", "leg3tip" }, toe = new[] { "leg2toe", "leg3toe" },
            tipL = new Vector3(0f, -0.13f, 0.11f), tipR = new Vector3(0f, -0.11f, 0.13f), crown = new Vector3(0f, 0.05f, 0.06f), chin = new Vector3(0f, -0.02f, 0.26f),
            hips = new Vector3(0.12f, 0.13f, 0.15f), waist = new Vector3(0.15f, 0.18f, 0.17f), shoulders = new Vector3(0.09f, 0.12f, 0.16f),
            skull = 0.08f, face = 0.08f, slack = "tail", elbow = 0.055f, wrist = 0.045f, knee = 0.07f, ankle = 0.05f, ball = 0.035f, lying = 0.32f, push = 0.9f,
            loose =
            {
                { "jaw", new Vector3(12f, 0f, 0f) }, { "tail0", new Vector3(0f, 9f, 0f) }, { "tail1", new Vector3(-6f, 17f, 0f) }, { "tail2", new Vector3(4f, 22f, 0f) },
                { "cl00", new Vector3(12f, 0f, 0f) }, { "cl01", new Vector3(33f, 0f, 0f) }, { "cl02", new Vector3(26f, 0f, 0f) }, { "cl03", new Vector3(19f, 0f, 0f) }, { "cl10", new Vector3(19f, 0f, 0f) }, { "cl11", new Vector3(12f, 0f, 0f) }, { "cl12", new Vector3(33f, 0f, 0f) }, { "cl13", new Vector3(26f, 0f, 0f) }
            },
            ends =
            {
                { "leg2toe", new Vector3(0f, -0.03f, 0.21f) }, { "leg3toe", new Vector3(0f, -0.03f, 0.21f) },
                { "tail0", new Vector3(0f, -0.12f, -0.30f) }, { "tail1", new Vector3(0.04f, 0.03f, -0.31f) }, { "tail2", new Vector3(0f, 0.12f, -0.18f) },
                { "cl00", new Vector3(0.07f, -0.25f, 0.17f) }, { "cl01", new Vector3(0.03f, -0.25f, 0.17f) }, { "cl02", new Vector3(-0.03f, -0.25f, 0.17f) }, { "cl03", new Vector3(-0.07f, -0.25f, 0.17f) },
                { "cl10", new Vector3(-0.07f, -0.25f, 0.17f) }, { "cl11", new Vector3(-0.03f, -0.25f, 0.17f) }, { "cl12", new Vector3(0.03f, -0.25f, 0.17f) }, { "cl13", new Vector3(0.07f, -0.25f, 0.17f) }
            }
        };
        private int headBone, pelvis, spine, chest, neck, jaw;
        private readonly int[] tail = new int[3], claw = new int[8];

        partial void Setup()
        {
            pelvis = model.Bone("pelvis"); spine = model.Bone("spine"); chest = model.Bone("chest"); neck = model.Bone("neck"); headBone = model.Bone("head"); jaw = model.Bone("jaw");
            for (int i = 0; i < 3; i++) { tail[i] = model.Bone("tail" + i); }
            for (int i = 0; i < 8; i++) { claw[i] = model.Bone("cl" + i / 4 + i % 4); }
        }

        public static string[] WoundBones(int area)
        {
            switch (area)
            {
                case State.Head: return new[] { "head", "neck" };
                case State.ArmL: return new[] { "leg0up", "leg0low" };
                case State.ArmR: return new[] { "leg1up", "leg1low" };
                case State.LegL: return new[] { "leg2up", "leg2low" };
                case State.LegR: return new[] { "leg3up", "leg3low" };
                default: return new[] { "pelvis", "spine", "chest" };
            }
        }

        private void Act(in State s, Build build, float t, float g, float up, float fit)
        {
            float f = Mathf.SmoothStep(0f, 1f, (s.run - 0.28f) / 0.36f) * up * Mathf.Clamp01(s.gait * 3f), two = (1f - f) * up, p = s.phase, wake = 1f - s.huddle;
            float still = s.live * (1f - g) * wake, breath = Mathf.Sin(t * Mathf.Lerp(1.7f, 3.9f, s.rage)) * s.live, creep = g * (1f - f), run = g * f, sore = s.dazzle * up;
            // Upright its hind legs step in turn; running, the hind pair and the front pair each land nearly together.
            limbs[2].at = 0f; limbs[3].at = Mathf.Lerp(0.5f, 0.13f, f); limbs[0].at = 0.47f; limbs[1].at = 0.60f;
            pace[0] = pace[1] = g * f;

            // On two legs: knees deep, the head sliding along level; it stops dead between steps.
            tilt.x += build.stoop * two;
            move.y += (-0.030f - 0.035f * s.rage) * still * up + (-0.085f + 0.012f * Mathf.Cos(2f * p - 3.3f)) * creep;
            tilt.x += (3f * Mathf.Sin(2f * p) + 6f) * creep; tilt.z += 3.5f * Mathf.Sin(p + 0.3f) * creep; tilt.y -= 7f * Mathf.Cos(p) * creep;
            turn[chest].y += 12f * Mathf.Cos(p) * creep; turn[neck].x -= 6f * creep; turn[spine].x -= 1.8f * breath * two; turn[chest].x -= 2.2f * breath;

            // On all fours: folded forward onto its claws; the back bends and snaps straight with every bound.
            float bound = Mathf.Sin(p - 0.5f), flex = Mathf.Cos(p - 0.2f);
            tilt.x += (27f + 5f * bound) * f; turn[spine].x += (15f + 7f * flex * g) * f; turn[chest].x += (13f + 4f * flex * g) * f;
            turn[neck].x -= (31f + 9f * bound * g) * f; turn[headBone].x -= (17f + 5f * flex * g) * f;
            move += new Vector3(0f, -0.165f + 0.055f * Mathf.Cos(p - 2.4f) * g, -0.10f) * f; tilt.z += 4f * Mathf.Sin(p + 0.8f) * run;
            for (int i = 0; i < 2; i++)
            {
                float o = i == 0 ? -1f : 1f;
                plant[i] = f;
                stand[i] = new Vector3(o * 0.27f, 0.035f, 0.44f); ankle[i] = new Vector3(0f, 0.085f, -0.035f); level[i] = -58f; rise[i] = 0.2f;
                stand[2 + i] = Vector3.Lerp(limbs[2 + i].d + new Vector3(0f, 0f, creep * (0.05f * -o)), new Vector3(o * 0.20f, 0.05f, -0.20f), f);
            }
            stand[2].z = Mathf.Lerp(stand[2].z, -0.10f, creep); stand[3].z = Mathf.Lerp(stand[3].z, -0.10f, creep);

            // The head: held low and quite still, then jerked to somewhere else, chittering.
            float calm = s.live * wake * (1f - 0.75f * f) * (1f - s.kneel * 0.7f), chitter = Mathf.Abs(Mathf.Sin(t * 29f)) * (Snap(t * 0.9f, s.seed + 3) > 0.25f ? 1f : 0.12f);
            turn[neck] += new Vector3(5f * Snap(t * 0.8f, s.seed + 4), s.look * 0.45f + 11f * Snap(t * 0.7f, s.seed + 5), 0f) * calm;
            turn[headBone] += new Vector3(8f * Snap(t * 1.3f, s.seed + 6), s.look * 0.5f + 12f * Snap(t * 1.1f, s.seed + 7), 17f * Snap(t * 0.8f, s.seed + 8)) * calm;
            turn[jaw].x += (3f + 2f * breath + 7f * chitter * wake) * s.live + 11f * s.rage * s.live + 9f * f * s.live + 27f * s.butt + 13f * Mathf.Max(s.hitL, s.hitR) + 12f * s.flinch + 11f * fit + 8f * (1f - s.live);

            // The tail balances: high behind it upright, streaming when it runs.
            for (int i = 0; i < 3; i++)
            {
                turn[tail[i]] += new Vector3((3f + 2f * i) * Mathf.Sin(t * 0.9f - i * 0.8f), (8f + 5f * i) * Mathf.Sin(t * 0.7f - i * 0.9f), 0f) * (s.live * (1f - 0.6f * f) * (1f - 0.6f * s.kneel));
                turn[tail[i]].y += (7f + 4f * i) * Mathf.Sin(p - i * 0.9f) * creep; turn[tail[i]].x += (-7f + (9f + 3f * i) * Mathf.Sin(p - 1.3f - i * 0.8f) * g) * f;
            }

            // The arms, while they are free: drawn up like a mantis's, the claws ticking one after the other.
            for (int i = 0; i < 2; i++)
            {
                int u = limbs[i].up, l = limbs[i].low, h = limbs[i].tip;
                float o = i == 0 ? -1f : 1f, sw = Mathf.Cos(p + (i == 0 ? Mathf.PI : 0f)), ready = two * (0.35f + 0.65f * s.rage) * wake;
                turn[u] += new Vector3(-9f * sw * creep + 2f * Mathf.Sin(t * 0.8f + i * 2f) * still - 17f * ready, 0f, o * (2f * breath + 9f * s.rage * two)); turn[l].x -= 26f * ready + 5f * Mathf.Sin(p + i * Mathf.PI) * creep;
                turn[h] += new Vector3(24f * ready + 6f * Mathf.Sin(t * 1.0f + i * 1.7f) * still, 0f, 0f);
                float reach = 9f * Snap(t * 1.2f, s.seed + 20 + i) * still * (1f - 0.5f * s.kneel);
                turn[u].x += reach; turn[l].x -= reach;
            }
            for (int i = 0; i < 8; i++)
            {
                int k = i & 3;
                float o = i < 4 ? -1f : 1f, hit = i < 4 ? s.hitL : s.hitR, back = i < 4 ? s.backL : s.backR, tick = Mathf.Max(0f, Mathf.Sin(t * 3.4f - k * 0.9f + (i < 4 ? 0f : 2f)));
                turn[claw[i]].x += (12f * tick * tick - 5f) * s.live * (1f - f) - 25f * back + 17f * hit - 7f * f; turn[claw[i]].y += o * (k - 1.5f) * (6f * s.rage + 9f * back + 8f * f);
            }

            Rake(0, s.backL, s.hitL, up); Rake(1, s.backR, s.hitR, up);
            // A bite: thrown forward from the hips, the neck shot out.
            tilt.x += 19f * s.butt * up; move += new Vector3(0f, -0.03f, 0.20f) * (s.butt * up); turn[neck].x += -11f * s.butt; turn[headBone].x -= 9f * s.butt; turn[spine].x += 9f * s.butt;
            tilt.x -= 9f * s.flinch * up; move.z -= 0.07f * s.flinch * up; turn[neck] += new Vector3(-9f, 13f, 0f) * s.flinch;

            // In light: bowed and turned away, a forearm thrown up before its eyes; it shudders.
            if (sore > 0f)
            {
                float shake = Mathf.Sin(t * 31f) * sore * (0.5f + 0.5f * Mathf.Sin(t * 1.3f)), free = sore * (1f - f);
                move.y -= 0.09f * free; tilt += new Vector3(-7f, 11f, 0f) * free; turn[spine].x += 11f * free; turn[chest].x += 9f * free; turn[neck] += new Vector3(9f, 15f, 0f) * free; turn[headBone] += new Vector3(8f + shake, 17f, -9f) * free;
                // (reached for from the chest: across, before its eyes)
                plant[0] = Mathf.Max(plant[0], free); slack[0] = free > 0f ? 1f : slack[0]; laid[0] = new Vector3(0.13f, 1.37f + 0.0006f * shake, 0.45f); loose[0] = 42f;
                turn[limbs[1].up] += new Vector3(-21f, 0f, -13f) * free; turn[limbs[1].low].x -= 22f * free;
            }

            // Dormant: a ball of spines.
            float d = s.huddle * up;
            move.y -= 0.24f * d; turn[spine].x += 21f * d; turn[chest].x += 19f * d; turn[neck].x += 26f * d; turn[headBone].x += 19f * d; turn[tail[0]].y += 38f * d; turn[tail[1]].y += 42f * d; turn[tail[2]].y += 40f * d;
            for (int i = 0; i < 2; i++) { turn[limbs[i].up].x -= 21f * d; turn[limbs[i].low].x -= 40f * d; turn[limbs[i].tip].x += 30f * d; }

            // Down: its legs go, then it lies sprawled on its belly, half over on one side.
            float down = Mathf.SmoothStep(0f, 1f, s.kneel) * (1f - s.held), hang = s.hang * down, lain = down - hang;
            move += new Vector3(0f, -0.545f * lain - 0.30f * hang, 0.02f * down); tilt += new Vector3(41f, 0f, -9f + 10f * Mathf.Sin(s.kneel * Mathf.PI)) * down;
            turn[spine].x += 17f * lain + 9f * hang; turn[chest].x += 9f * down; turn[neck] += new Vector3(-23f + 52f * s.hang, 19f, 0f) * down; turn[headBone] += new Vector3(-13f + 24f * s.hang, 21f, 11f) * down;
            turn[tail[0]] += new Vector3(-27f, 15f, 0f) * down; turn[tail[1]] += new Vector3(-9f, 19f, 0f) * down; turn[tail[2]] += new Vector3(-17f, 13f, 0f) * down;
            float claws = 0.05f * Mathf.Max(0f, Mathf.Sin(t * 0.9f)) * s.live;
            Lie(0, down, new Vector3(-0.58f, 2.05f + claws, 0.10f), new Vector3(-0.27f, 0.50f, 0.22f), s.hang, -62f); Lie(1, down, new Vector3(0.86f, 1.56f - claws, 0.10f), new Vector3(0.27f, 0.55f, 0.24f), s.hang, -72f);
            Lie(2, down, new Vector3(-0.30f, 0.28f, -0.70f), new Vector3(-0.17f, 0.14f, -0.38f), s.hang, 58f); Lie(3, down, new Vector3(0.40f, 0.42f, -0.62f), new Vector3(0.17f, 0.12f, -0.34f), s.hang, 58f);

            // Chained down on its back, spines to the deck: it lies tense, then thrashes.
            float held = s.held;
            move += new Vector3(0f, -0.36f, 0.52f) * held; tilt.x -= 108f * held; turn[neck].x += 27f * held; turn[headBone].x += 9f * held; turn[tail[0]].x -= 62f * held; turn[tail[1]].x -= 8f * held;
            for (int i = 0; i < 2; i++)
            {
                float o = i == 0 ? -1f : 1f, wild = Mathf.Abs(Mathf.Sin(t * 5.3f + i * 1.7f)) * fit;
                Lie(i, held, new Vector3(o * 0.68f, 1.34f - 0.12f * wild, -0.16f + 0.34f * wild), Vector3.zero, 0f, -20f);
                Lie(2 + i, held, new Vector3(o * 0.30f, 0.34f + 0.06f * wild, -0.60f + 0.22f * Mathf.Abs(Mathf.Sin(t * 4.7f + i * 2f)) * fit), Vector3.zero, 0f, 20f);
            }
            turn[spine].x -= 13f * Mathf.Abs(Mathf.Sin(t * 2.9f)) * fit; turn[headBone] += new Vector3(11f * Mathf.Sin(t * 5.1f), 26f * Mathf.Sin(t * 4.1f), 0f) * fit;

        }

        // Between its eyes.
        partial void After(in State s)
        {
            mark = bones[headBone].MultiplyPoint3x4(new Vector3(0f, 1.372f, 0.33f));
            markTurn = bones[headBone].rotation;
        }

        private void Lie(int i, float how, Vector3 at, Vector3 hanging, float hang, float foot)
        {
            if (how <= 0f)
            {
                return;
            }
            plant[i] = Mathf.Max(plant[i], how);
            slack[i] = Mathf.Max(slack[i], how);
            laid[i] = Vector3.Lerp(at, hanging, hang);
            loose[i] = foot;
        }

        // A claw: reared up over the shoulder, then raked down and across with the whole back behind it.
        private void Rake(int i, float back, float hit, float up)
        {
            if (back <= 0f && hit <= 0f)
            {
                return;
            }
            float o = i == 0 ? -1f : 1f;
            tilt += new Vector3(-9f * back + 17f * hit, o * 15f * back - o * 25f * hit, 0f) * up;
            move += new Vector3(0f, 0.05f * back - 0.05f * hit, 0.19f * hit - 0.06f * back) * up;
            turn[chest].y += o * 17f * back - o * 23f * hit; turn[neck].y -= o * 17f * back - o * 24f * hit;
            turn[limbs[i].up] += new Vector3(-83f, 0f, o * 41f) * back + new Vector3(-57f, 0f, -o * 13f) * hit;
            turn[limbs[i].low].x += -22f * back + 14f * hit;
            turn[limbs[i].tip].x += -30f * back + 14f * hit;
            turn[limbs[1 - i].up] += new Vector3(13f, 0f, -o * 13f) * hit;
        }
    }
}
