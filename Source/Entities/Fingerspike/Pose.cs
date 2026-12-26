using UnityEngine;

namespace AnimatedEntities.Fingerspike
{
    // What the fingerspike is doing now; each 0..1 unless said otherwise.
    public struct SpikeState
    {
        public float phase;     // radians, one turn a stride, by the ground covered
        public float gait, run;
        public float huddle;    // dormant: drawn together, the limb coiled over it
        public float limp;      // the legs gone slack
        public float roll;      // degrees rolled onto its side (its sign: which side)
        public float hang;      // carried: what is slack hangs down
        public float held;      // chained down on a holding platform
        public float rage;      // an enemy near
        public float wind;      // the limb drawn back for a shot or a blow
        public float shot;      // seconds since the spike was shot; big: long ago
        public float regrow;    // the spike's size as it grows back
        public float stab, butt;   // the blow: 1 with the spike (or the head) driven home
        public float flinch;    // just hit
        public bool stump;      // the limb torn off
        public float live, time;
        public int seed;
    }

    // Works out every bone's move from rest. It moves in jerks: it snaps from one posture to the next and freezes there.
    // Feet on the ground are held there; each leg is two bones reaching for its foot, the knuckle up and out.
    // Turns are in degrees: x nose (or tip) forward and down, y to the right, z rolled over to its left.
    public sealed class SpikePose
    {
        private struct Leg
        {
            public int up, low, tip, parent;
            public Vector3 a, b, c;       // hip, knuckle, last joint, at rest
            public float side, along, at;    // -1 left, 1 right; -1 rear .. 1 front; where in the stride it steps
        }

        private readonly SpikeModel model;
        private readonly Vector3[] turn;
        private readonly Leg[] legs = new Leg[6];
        private readonly int rear, mid, head, jaw, wrist, spike, firstLeg;
        private readonly int[] limb = new int[4], stub = new int[3];
        public readonly Matrix4x4[] bones;

        public SpikePose(SpikeModel m)
        {
            model = m;
            turn = new Vector3[m.names.Count];
            bones = new Matrix4x4[turn.Length];
            rear = m.Bone("rear"); mid = m.Bone("mid"); head = m.Bone("head"); jaw = m.Bone("jaw"); wrist = m.Bone("wrist"); spike = m.Bone("spike");
            for (int i = 0; i < 4; i++)
            {
                limb[i] = m.Bone("limb" + (i + 1));
            }
            for (int i = 0; i < 3; i++)
            {
                stub[i] = m.Bone("stub" + i);
            }
            firstLeg = m.Bone("leg0up");
            for (int i = 0; i < 6; i++)
            {
                Leg l = new Leg { up = m.Bone("leg" + i + "up"), low = m.Bone("leg" + i + "low"), tip = m.Bone("leg" + i + "tip"), side = (i & 1) == 0 ? -1f : 1f, along = 1f - i / 2 };
                l.parent = m.parents[l.up];
                l.a = m.joints[l.up]; l.b = m.joints[l.low]; l.c = m.joints[l.tip];
                // Two sets of three legs in turn, each leg a little early or late so it scuttles rather than marches.
                l.at = ((i / 2 + i) % 2 == 0 ? 0f : 0.5f) + new[] { 0f, 0.05f, -0.07f, 0.03f, 0.08f, -0.05f }[i];
                legs[i] = l;
            }
        }

        // Cells covered in one stride (at size 1).
        public static float Stride(float run)
        {
            return Mathf.Lerp(0.42f, 0.78f, run);
        }

        public void Pose(in SpikeState s)
        {
            for (int i = 0; i < turn.Length; i++)
            {
                turn[i] = Vector3.zero;
            }
            float t = s.time + (s.seed & 1023) * 1.73f;
            float up = 1f - s.limp;
            float g = s.gait * up * (1f - s.held);
            float calm = 1f - s.huddle;
            float wild = s.live * calm * Mathf.Lerp(1f, 0.35f, s.limp);     // how much it twitches
            float te = Frozen(t, s.seed);
            float breath = Mathf.Sin(t * Mathf.Lerp(5.5f, 1.6f, s.huddle)) * s.live;
            float p = s.phase + 0.32f * Mathf.Sin(2f * s.phase);          // surges and checks within each stride
            Vector3 move = Vector3.zero, tilt = Vector3.zero;

            // The body: low, jerked about; bouncing and rocking as it scuttles.
            float still = wild * (1f - g) * (1f - s.held);
            move.y += -0.018f + 0.022f * Snap(te * 2.3f, s.seed + 1) * still - 0.03f * s.rage * up;
            tilt += new Vector3(6f * Snap(te * 1.9f, s.seed + 2), 9f * Snap(te * 1.6f, s.seed + 3), 6f * Snap(te * 2.1f, s.seed + 4)) * still;
            move.y += (0.020f * Mathf.Abs(Mathf.Sin(p)) + 0.012f * Snap(t * 7f, s.seed + 5)) * g;
            tilt += new Vector3(4f * Mathf.Sin(2f * p + 0.6f), 5f * Mathf.Sin(p), 6f * Mathf.Sin(p + 0.8f)) * g;
            tilt += new Vector3(3f, 5f * Snap(t * 6f, s.seed + 6), 5f * Snap(t * 5.3f, s.seed + 7)) * (g * s.run);
            turn[mid].x -= 1.6f * breath;
            turn[rear].x += 1.2f * breath;
            turn[mid].y += -6f * Mathf.Sin(p) * g + 7f * Snap(te * 1.7f, s.seed + 8) * still;

            // Head and jaw: glances like a bird's; the teeth chatter when something is near.
            turn[head] += new Vector3(12f * Snap(te * 2.7f, s.seed + 9), 26f * Snap(te * 2.2f, s.seed + 10), 16f * Snap(te * 1.8f, s.seed + 11)) * (wild * Mathf.Lerp(1f, 0.45f, g));
            float chatter = Mathf.Abs(Mathf.Sin(t * 23f)) * (Snap(t * 1.3f, s.seed + 12) > 0f ? 1f : 0.25f);
            turn[jaw].x += (5f + 4f * breath) * calm + 20f * s.rage * chatter * s.live + 30f * Mathf.Max(s.butt, s.stab * 0.7f) + 20f * s.flinch + 9f * s.limp;

            // The limb: spasms run up it. It is drawn back before a shot or a blow, quivering; then it whips.
            for (int i = 0; i < 4; i++)
            {
                float reach = 4f + 3.2f * i;
                turn[limb[i]] += new Vector3(reach * Snap(te * 3.1f - i * 0.11f, s.seed + 20 + i), 0.55f * reach * Snap(te * 2.6f - i * 0.11f, s.seed + 30 + i),
                    0.8f * reach * Snap(te * 2.9f - i * 0.11f, s.seed + 40 + i)) * (wild * (1f - 0.6f * s.wind) * (1f - 0.5f * s.stab));
                turn[limb[i]].x += 3.5f * Mathf.Sin(2f * p - i * 0.7f) * g;
                turn[limb[i]].z += 4.5f * Mathf.Sin(p - i * 0.7f) * g;
            }
            turn[limb[0]].x += 6f * g * s.run;
            float quiver = Mathf.Sin(t * 61f) * s.wind * 2.2f;
            turn[limb[0]].x += -26f * s.wind + quiver;
            turn[limb[1]].x += -17f * s.wind;
            turn[limb[2]].x += -4f * s.wind - quiver;
            turn[limb[3]].x += 9f * s.wind;
            tilt.x -= 9f * s.wind * up;
            move.z -= 0.035f * s.wind * up;

            // Shot: the limb cracks forward and swings out; the stump it left is empty until the next spike is grown.
            float whip = s.shot < 2f ? Mathf.Exp(-4.2f * s.shot) * Mathf.Cos(15f * s.shot) : 0f;
            turn[limb[0]].x += 24f * whip; turn[limb[1]].x += 20f * whip; turn[limb[2]].x += 14f * whip; turn[limb[3]].x -= 22f * whip;
            tilt.x -= 7f * whip * up;
            move.z -= 0.05f * Mathf.Max(0f, whip) * up;

            // The blow with the spike: the whole body thrown in behind it, the limb straightened over the head.
            turn[limb[0]].x += 38f * s.stab; turn[limb[1]].x += 21f * s.stab; turn[limb[2]].x += -10f * s.stab; turn[limb[3]].x -= 26f * s.stab; turn[wrist].x -= 14f * s.stab;
            tilt.x += 11f * s.stab * up;
            move += new Vector3(0f, -0.015f, 0.10f) * (s.stab * up);
            // The blow with the head.
            tilt.x += 9f * s.butt * up;
            turn[head].x += -16f * s.butt;
            move += new Vector3(0f, 0.02f, 0.17f) * (s.butt * up);
            turn[limb[0]].x -= 14f * s.butt;
            // Hit: it buckles.
            move.y -= 0.045f * s.flinch * up;
            tilt += new Vector3(-7f, 11f * Sign(s.seed), 10f * Snap(t * 3f, s.seed + 13)) * s.flinch;
            turn[limb[0]].x -= 16f * s.flinch; turn[limb[1]].x += 20f * s.flinch;

            // Dormant: down on its belly, the limb wound over it, only breathing.
            float h = s.huddle * up;
            move.y -= (0.122f - 0.004f * breath) * h;
            turn[head] += new Vector3(16f, 12f * Sign(s.seed), 0f) * h;
            turn[limb[0]].x += (8f + breath) * h; turn[limb[1]].x += 24f * h; turn[limb[2]].x += 26f * h; turn[limb[3]].x += 8f * h; turn[wrist].x -= 6f * h;
            turn[limb[0]].z += 20f * Sign(s.seed) * h; turn[limb[1]].z += 16f * Sign(s.seed) * h; turn[limb[3]].y += 26f * Sign(s.seed) * h;

            // Chained down: flat on the deck, straining in bursts.
            float strain = s.held * s.live * Mathf.Clamp01(1.6f * Snap(t * 0.55f, s.seed + 14) + 0.25f);
            move.y -= 0.105f * s.held * up;
            tilt += new Vector3(7f * Snap(t * 6f, s.seed + 15), 9f * Snap(t * 5f, s.seed + 16), 9f * Snap(t * 5.5f, s.seed + 17)) * strain;
            for (int i = 0; i < 4; i++)
            {
                turn[limb[i]] += new Vector3(17f * Snap(t * 4.6f - i * 0.2f, s.seed + 50 + i), 6f * Snap(t * 4f - i * 0.2f, s.seed + 55 + i), 15f * Snap(t * 4.3f - i * 0.2f, s.seed + 60 + i)) * strain;
            }
            turn[head] += new Vector3(14f * Snap(t * 5f, s.seed + 65), 24f * Snap(t * 4.4f, s.seed + 66), 0f) * strain;
            turn[jaw].x += 24f * strain;

            // Down: the limb falls straight and slack.
            turn[limb[0]].x += 12f * s.limp; turn[limb[1]].x += 20f * s.limp; turn[limb[2]].x -= 24f * s.limp; turn[limb[3]].x -= 26f * s.limp; turn[wrist].x += 12f * s.limp;
            turn[head] += new Vector3(-10f, 0f, -Sign(s.roll) * 12f) * s.limp;

            for (int i = 0; i < 4; i++)
            {
                turn[limb[i]].z += Sign(s.roll) * (24f - 3f * i + 3f * Mathf.Sin(t * 3.1f - i)) * s.hang * s.limp;
            }

            // The useless fingers on its back.
            for (int i = 0; i < 3; i++)
            {
                turn[stub[i]] += new Vector3(28f * Snap(te * 3.3f, s.seed + 70 + i), 0f, 24f * Snap(te * 2.9f, s.seed + 75 + i)) * (wild * 0.9f);
            }

            // Rolled about its belly's middle, which then lies on the ground.
            float rolled = Mathf.Clamp01(Mathf.Abs(s.roll) / 95f);
            Vector3 middle = new Vector3(0f, 0.27f, 0f);
            Matrix4x4 root = Matrix4x4.Translate(middle + move * (1f - rolled) + new Vector3(0f, (Mathf.Lerp(0.27f, 0.198f, Mathf.SmoothStep(0f, 1f, rolled)) - 0.27f), 0f))
                * Matrix4x4.Rotate(Quaternion.AngleAxis(s.roll, Vector3.forward) * Quaternion.AngleAxis(tilt.y * (1f - rolled), Vector3.up) * Quaternion.AngleAxis(tilt.x * (1f - rolled), Vector3.right)
                    * Quaternion.AngleAxis(tilt.z * (1f - rolled), Vector3.forward)) * Matrix4x4.Translate(-middle);

            for (int i = 0; i < firstLeg; i++)
            {
                int parent = model.parents[i];
                Vector3 j = model.joints[i], r = turn[i];
                Matrix4x4 m = Matrix4x4.Translate(j) * Matrix4x4.Rotate(Quaternion.AngleAxis(r.y, Vector3.up) * Quaternion.AngleAxis(r.x, Vector3.right) * Quaternion.AngleAxis(r.z, Vector3.forward));
                float size = i == spike ? Mathf.Clamp(s.regrow, 0.02f, 1f) : i == limb[2] && s.stump ? 0.04f : 1f;
                if (size < 1f)
                {
                    m = m * Matrix4x4.Scale(new Vector3(size, size, size));
                }
                bones[i] = (parent < 0 ? root : bones[parent]) * m * Matrix4x4.Translate(-j);
            }
            for (int i = 0; i < 6; i++)
            {
                Place(legs[i], i, s, p, g, t, te, still, strain);
            }
        }

        private void Place(in Leg l, int n, in SpikeState s, float p, float g, float t, float te, float still, float strain)
        {
            Matrix4x4 parent = bones[l.parent];
            // Where its last joint goes with the foot on the ground.
            Vector3 foot = l.c;
            float tip = 0f;
            if (g > 0f)
            {
                float at = Mathf.Repeat(p / (2f * Mathf.PI) - l.at, 1f);
                float down = Mathf.Lerp(0.58f, 0.46f, s.run), reach = Mathf.Lerp(0.085f, 0.125f, s.run);
                float ahead, lift = 0f;
                if (at < down)
                {
                    ahead = Mathf.Lerp(reach, -reach, at / down);
                }
                else
                {
                    float u = (at - down) / (1f - down);
                    ahead = Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.5f)));    // thrown forward, then stabbed down
                    lift = Mathf.Sin(Mathf.PI * Mathf.Sqrt(u)) * Mathf.Lerp(0.065f, 0.095f, s.run);
                    tip = 26f * Mathf.Sin(Mathf.PI * u);
                }
                foot += new Vector3(-l.side * 0.015f, lift, ahead) * g;
            }
            // Standing, a leg now and then taps or rakes the ground.
            float tap = Mathf.Max(0f, Snap(te * 2.4f, s.seed + 80 + n) - 0.45f) * still * (1f - s.limp);
            foot += new Vector3(0f, 0.11f, 0.05f * Snap(te * 3f, s.seed + 90 + n)) * tap;
            foot += new Vector3(-l.side * 0.085f, 0f, -l.along * 0.075f) * s.huddle;
            foot += new Vector3(l.side * 0.035f, 0f, l.along * 0.04f) * s.held;
            foot += new Vector3(0f, 0.05f * Mathf.Max(0f, Snap(t * 7f, s.seed + 100 + n)), 0.03f * Snap(t * 6f, s.seed + 110 + n)) * strain;
            foot += new Vector3(0f, l.along > 0f ? 0.05f * s.wind : 0f, 0.03f * s.stab * Mathf.Max(0f, l.along));

            // Slack: drawn in to the belly, as a dead spider's; a shudder now and then.
            float slack = Mathf.Clamp01(s.limp * 1.5f - n * 0.09f);
            Vector3 up = parent.MultiplyVector(Vector3.up), outward = parent.MultiplyVector(new Vector3(l.side, 0f, 0f));
            Vector3 pole = Vector3.up * 1.2f + outward * 0.8f;
            if (slack > 0f)
            {
                float shudder = 0.045f * Snap(t * 3.7f, s.seed + 120 + n) * s.live * Mathf.Max(0f, Snap(t * 0.6f, s.seed + 130));
                Vector3 curled = new Vector3(l.side * 0.115f, 0.115f + shudder, l.a.z + l.along * 0.075f + shudder);
                foot = Vector3.Lerp(foot, parent.MultiplyPoint3x4(curled), slack);
                // On its side the under legs' knuckles go fore and aft, clear of the ground.
                bool under = s.roll * l.side < 0f;
                Vector3 bent = outward * (under ? 0.25f : 0.9f) + parent.MultiplyVector(new Vector3(0f, 0f, l.along == 0f ? 0.5f : l.along)) * (under ? 1.1f : 0.5f) + up * 0.2f;
                pole = Vector3.Lerp(pole, bent, slack);
                tip = Mathf.Lerp(tip, 30f, slack);
            }

            Vector3 hip = parent.MultiplyPoint3x4(l.a), to = foot - hip;
            float one = (l.b - l.a).magnitude, two = (l.c - l.b).magnitude, d = Mathf.Clamp(to.magnitude, Mathf.Abs(one - two) + 0.01f, (one + two) * 0.995f);
            Vector3 dir = to.normalized;
            Vector3 bend = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            float along = (one * one + d * d - two * two) / (2f * d);
            Vector3 knee = hip + dir * along + bend * Mathf.Sqrt(Mathf.Max(0f, one * one - along * along));
            Vector3 end = hip + dir * d;
            Quaternion body = parent.rotation;
            Quaternion a = Quaternion.FromToRotation(body * (l.b - l.a), knee - hip) * body;
            Quaternion b = Quaternion.FromToRotation(a * (l.c - l.b), end - knee) * a;
            // The last joint stays upright on the ground, and hangs with the leg in the air.
            Quaternion c = Quaternion.Slerp(Quaternion.AngleAxis(tip * -l.side, Vector3.forward), b, Mathf.Max(slack, g * 0.25f));
            bones[l.up] = Move(hip, a, l.a);
            bones[l.low] = Move(knee, b, l.b);
            bones[l.tip] = Move(end, c, l.c);
        }

        private static Matrix4x4 Move(Vector3 to, Quaternion turned, Vector3 from)
        {
            return Matrix4x4.Translate(to) * Matrix4x4.Rotate(turned) * Matrix4x4.Translate(-from);
        }

        private static float Sign(float v)
        {
            return v < 0f ? -1f : 1f;
        }

        private static float Sign(int seed)
        {
            return (seed & 1) == 0 ? 1f : -1f;
        }

        internal static float Random(int n, int seed)
        {
            unchecked
            {
                uint h = (uint)(n * 374761393 + seed * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        // -1..1: at one value, then in a tenth of the time at the next, a little past it and back.
        private static float Snap(float t, int seed)
        {
            int n = Mathf.FloorToInt(t);
            float u = t - n, a = Random(n - 1, seed) * 2f - 1f, b = Random(n, seed) * 2f - 1f;
            float k = u < 0.12f ? u / 0.12f * 1.25f : 1f + 0.25f * Mathf.Exp(-(u - 0.12f) * 18f);
            return a + (b - a) * k;
        }

        // Time for its twitching: runs fast for a moment, then stops dead.
        private static float Frozen(float t, int seed)
        {
            const float Every = 1.9f;
            int n = Mathf.FloorToInt(t / Every);
            float u = t / Every - n, busy = 0.35f + 0.5f * Random(n, seed + 200);
            return (n + Mathf.Min(1f, u / busy)) * Every;
        }
    }
}
