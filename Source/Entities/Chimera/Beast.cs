using UnityEngine;

namespace AnimatedEntities.Chimera
{
    // The chimera: a starved, lopsided bear that is not only a bear. It stalks with its belly low and its shoulders rolling, roars,
    // and comes. The wolf in its shoulder snaps at whatever it likes; the arm in its ribs gropes about.
    public sealed partial class Motion
    {
        public const float Scale = 0.95f, HalfWidth = 0.5f, HalfDeep = 0.95f, Tall = 1.6f, StumpSize = 0.16f, WoundSize = 1.35f, Shadow = 1.7f;
        public static readonly int[] Shooters = { };
        public static readonly bool Topples = false, Fixed = false, Stalks = true;
        private const float WalkReach = 0.20f, RunReach = 0.37f, WalkDuty = 0.66f, RunDuty = 0.46f, WalkLift = 0.11f, RunLift = 0.17f, LowFoot = 0.09f;
        private int headBone, hips, chest, neck, jaw, wolf, wolfJaw, stub, stubHand;
        private readonly int[] tail = new int[3];

        partial void Setup()
        {
            hips = model.Bone("hips"); chest = model.Bone("chest"); neck = model.Bone("neck"); headBone = model.Bone("head"); jaw = model.Bone("jaw"); wolf = model.Bone("wolf"); wolfJaw = model.Bone("wjaw"); stub = model.Bone("stub0"); stubHand = model.Bone("stub1");
            for (int i = 0; i < 3; i++) { tail[i] = model.Bone("tail" + i); }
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
                default: return new[] { "body", "chest", "hips" };
            }
        }

        private void Act(in State s, Build build, float t, float g, float up, float fit)
        {
            float r = s.run, walk = g * (1f - r), rush = g * r, p = s.phase, wake = 1f - s.huddle, still = s.live * (1f - g) * wake, prowl = s.stalk * up * (1f - r), roar = Mathf.SmoothStep(0f, 1f, s.gaze) * up;
            float breath = Mathf.Sin(t * Mathf.Lerp(1.3f, 2.9f, s.rage)) * s.live;
            // Walking: one foot after another; charging: hind pair, then front pair. One hind leg is always late.
            limbs[2].at = 0f; limbs[0].at = Mathf.Lerp(0.22f, 0.45f, r); limbs[3].at = Mathf.Lerp(0.53f, 0.12f, r); limbs[1].at = Mathf.Lerp(0.73f, 0.57f, r);

            // The body rolls over its shoulders, heavy; it limps.
            move.y += (-0.020f + 0.013f * Mathf.Cos(2f * p - 1.2f)) * walk + (-0.055f + 0.055f * Mathf.Cos(p - 2.5f)) * rush; move.x -= 0.022f * Mathf.Sin(p + 1.6f) * walk;
            tilt += new Vector3(1.5f * Mathf.Sin(2f * p), 2.5f * Mathf.Sin(p + 0.6f), 3.6f * Mathf.Sin(p + 1.6f)) * walk + new Vector3(6.5f * Mathf.Sin(p - 0.4f), 0f, 3f * Mathf.Sin(p)) * rush;
            turn[chest] += new Vector3(0f, 5f * Mathf.Sin(p + 1.4f), 4f * Mathf.Sin(p + 1.2f)) * walk + new Vector3(8f * Mathf.Cos(p - 0.1f), 0f, 0f) * rush; turn[hips] += new Vector3(0f, -5f * Mathf.Sin(p + 0.2f), -5f * Mathf.Sin(p + 0.1f)) * walk + new Vector3(-11f * Mathf.Cos(p - 0.1f), 0f, 0f) * rush;
            turn[neck].x += (3f * Mathf.Sin(2f * p + 0.9f) + 2f) * walk - (6f * Mathf.Sin(p - 0.8f)) * rush;
            stretch[chest] = new Vector3(1f + 0.014f * breath, 1f + 0.018f * breath, 1f + 0.010f * breath);
            move.x += 0.012f * Mathf.Sin(t * 0.47f) * still * up; tilt.z += 1.4f * Mathf.Sin(t * 0.47f) * still * up;

            // Stalking: down between its shoulders, the head hung lower than its back, eyes on you.
            move.y -= 0.115f * prowl; turn[chest].x += 5f * prowl; turn[neck].x += 15f * prowl; turn[headBone].x -= 15f * prowl; turn[chest].z += 3f * Mathf.Sin(p + 1.2f) * prowl * g;
            turn[neck].x -= 4f * s.rage * up;

            // The head swings, slowly; now and then something in the neck jerks it.
            float calm = s.live * wake * (1f - 0.6f * g) * (1f - s.kneel * 0.6f), tic = Snap(t * 0.6f, s.seed + 2) > 0.66f ? calm : 0f;
            turn[neck] += new Vector3(3f * Mathf.Sin(t * 0.53f), s.look * 0.45f + 5f * Mathf.Sin(t * 0.37f), 0f) * calm; turn[headBone] += new Vector3(3f * Mathf.Sin(t * 0.71f + 1f), s.look * 0.5f, 5f * Mathf.Sin(t * 0.43f + 2f)) * calm + new Vector3(4f, 9f * Mathf.Sin(t * 41f), 13f) * tic;
            turn[jaw].x += (-7f + 2.5f * breath) * s.live - 5f * prowl + 9f * s.rage * s.live * (0.7f + 0.3f * breath) + 15f * roar + 17f * s.butt + 9f * Mathf.Max(s.hitL, s.hitR) + 8f * s.flinch + 11f * fit + 4f * (1f - s.live);

            // The wolf has a will of its own: it lies there panting, then snaps.
            float bite = Mathf.Max(0f, Snap(t * 1.6f, s.seed + 5) - 0.35f) * 1.5f * s.live * (0.35f + 0.65f * Mathf.Max(s.rage, roar));
            turn[wolf] += new Vector3(5f * Snap(t * 1.1f, s.seed + 6), 9f * Snap(t * 0.9f, s.seed + 7), 7f * Snap(t * 0.8f, s.seed + 8)) * s.live; turn[wolf].x -= 7f * bite;
            turn[wolfJaw].x += (3f + 3f * Mathf.Sin(t * 7.5f)) * s.live + 19f * bite * Mathf.Abs(Mathf.Sin(t * 13f)) - 6f;
            turn[stub] += new Vector3(12f * Mathf.Sin(t * 0.9f), 13f * Snap(t * 0.8f, s.seed + 9), 9f * Mathf.Sin(t * 0.7f + 1f)) * s.live; turn[stubHand] += new Vector3(-14f + 19f * Mathf.Sin(t * 1.4f), 0f, 11f * Snap(t * 1.3f, s.seed + 10)) * s.live;
            for (int i = 0; i < 3; i++)
            {
                turn[tail[i]] += new Vector3(2f * Mathf.Sin(t * 0.8f - i), (4f + 4f * i) * Mathf.Sin(t * Mathf.Lerp(0.8f, 2.6f, s.rage) - i * 0.8f), 0f) * s.live + new Vector3(-9f * rush, 7f * Mathf.Sin(p - i * 0.8f) * g, 0f); turn[tail[i]].x -= 7f * prowl;
            }

            // The roar: braced on spread forelegs, the head thrown up and shaken, both mouths wide.
            if (roar > 0f)
            {
                float shake = Mathf.Sin(t * 27f) * roar;
                move += new Vector3(0f, -0.03f, -0.07f) * roar; tilt.x -= 6f * roar; turn[chest].x -= 5f * roar; turn[neck].x -= 21f * roar; turn[headBone] += new Vector3(-9f, 3.5f * shake, 6f * Mathf.Sin(t * 6.1f) * roar); turn[headBone].x -= 6f * roar; turn[wolf].x -= 13f * roar; turn[wolfJaw].x += 21f * roar;
                stand[0].x -= 0.09f * roar; stand[1].x += 0.09f * roar; stand[0].z += 0.07f * roar;
            }

            Swipe(0, s.backL, s.hitL, up); Swipe(1, s.backR, s.hitR, up);
            tilt.x += 5f * s.butt * up; move += new Vector3(0f, -0.04f, 0.21f) * (s.butt * up); turn[neck].x += 9f * s.butt; turn[headBone] += new Vector3(-13f, 0f, 15f * Mathf.Sin(t * 19f)) * s.butt;
            move.z -= 0.05f * s.flinch * up; tilt += new Vector3(-3f, 0f, 5f) * (s.flinch * up); turn[neck] += new Vector3(-5f, 13f, 0f) * s.flinch;

            // Dormant: down on its belly, its head on the ground.
            float d = s.huddle * up;
            move.y -= 0.50f * d; turn[neck].x += 21f * d; turn[headBone].x -= 9f * d;
            Lie(0, d, new Vector3(-0.38f, 0.60f, 0.62f), 10f); Lie(1, d, new Vector3(0.40f, 0.60f, 0.62f), 10f); Lie(2, d, new Vector3(-0.42f, 0.68f, -0.42f), 10f); Lie(3, d, new Vector3(0.44f, 0.68f, -0.42f), 10f);

            // Down: the forelegs fold, then it goes over on its side, the wolf uppermost, still at it for a while.
            float k = s.kneel * (1f - s.held), drop = Mathf.SmoothStep(0f, 1f, k * 2f), over = Mathf.SmoothStep(0f, 1f, (k - 0.3f) / 0.7f), hang = s.hang * k;
            move += new Vector3(0.10f * over, -0.30f * drop - 0.25f * over, 0f) * (1f - hang) + new Vector3(0f, -0.42f, 0f) * hang; tilt += new Vector3(7f * drop * (1f - over), 0f, 83f * over * (1f - hang));
            turn[neck] += new Vector3(9f + 21f * s.hang, 0f, -11f * (1f - s.hang)) * k; turn[headBone] += new Vector3(-5f + 16f * s.hang, 0f, -17f * (1f - s.hang)) * k; turn[tail[0]].x += 9f * k; turn[stub].z += 74f * over * (1f - hang);
            float kick = 0.05f * Mathf.Max(0f, Mathf.Sin(t * 1.3f)) * s.live;
            Lie(0, k, Vector3.Lerp(new Vector3(-0.12f, 0.30f, 0.52f), new Vector3(-0.30f, 0.20f, 0.30f), s.hang), 38f); Lie(1, k, Vector3.Lerp(new Vector3(0.20f, 0.26f + kick, 0.68f), new Vector3(0.28f, 0.20f, 0.28f), s.hang), 44f);
            Lie(2, k, Vector3.Lerp(new Vector3(-0.10f, 0.28f, -0.44f), new Vector3(-0.27f, 0.24f, -0.60f), s.hang), 32f); Lie(3, k, Vector3.Lerp(new Vector3(0.15f, 0.24f, -0.28f - kick), new Vector3(0.27f, 0.24f, -0.60f), s.hang), 36f);

            // Chained down: flat on the deck, legs drawn out to the corners; it heaves against them.
            float held = s.held, wild = Mathf.Abs(Mathf.Sin(t * 4.9f)) * fit;
            move.y += (-0.49f + 0.05f * wild) * held; tilt += new Vector3(4f * Mathf.Sin(t * 3.7f), 5f * Mathf.Sin(t * 4.3f), 6f * Mathf.Sin(t * 5.1f)) * fit;
            Lie(0, held, new Vector3(-0.58f, 0.58f + 0.12f * wild, 0.58f), 12f); Lie(1, held, new Vector3(0.58f, 0.58f + 0.10f * Mathf.Abs(Mathf.Sin(t * 5.7f)) * fit, 0.58f), 12f); Lie(2, held, new Vector3(-0.56f, 0.62f, -0.62f), 15f); Lie(3, held, new Vector3(0.56f, 0.62f, -0.62f), 15f);
            turn[neck].x += 9f * held - 23f * wild; turn[headBone] += new Vector3(-7f, 17f * Mathf.Sin(t * 5.3f), 13f * Mathf.Sin(t * 4.1f)) * fit;
        }

        private void Lie(int i, float how, Vector3 at, float foot)
        {
            if (how <= 0f)
            {
                return;
            }
            slack[i] = Mathf.Max(slack[i], how);
            laid[i] = at;
            loose[i] = foot;
        }

        // A paw: the forequarters heave up and back, the leg swings out, then all its weight comes round and down.
        private void Swipe(int i, float back, float hit, float up)
        {
            float how = Mathf.Max(back, hit) * up;
            if (how <= 0f)
            {
                return;
            }
            float o = i == 0 ? -1f : 1f;
            plant[i] = Mathf.Min(plant[i], 1f - Mathf.Clamp01(how * 1.4f));
            tilt += new Vector3(-13f * back + 6f * hit, o * 9f * back - o * 17f * hit, -o * 7f * back + o * 5f * hit) * up;
            move += new Vector3(-o * 0.05f * back, 0.03f * back - 0.02f * hit, 0.17f * hit - 0.06f * back) * up;
            turn[chest] += new Vector3(-7f * back, o * 7f * back - o * 12f * hit, 0f); turn[neck] += new Vector3(9f * back, -o * 9f * back + o * 15f * hit, 0f);
            turn[limbs[i].up] += new Vector3(-47f, 0f, o * 37f) * back + new Vector3(-61f, 0f, -o * 19f) * hit;
            turn[limbs[i].low].x += -52f * back - 14f * hit; turn[limbs[i].tip].x += 21f * back + 9f * hit;
        }
    }
}
