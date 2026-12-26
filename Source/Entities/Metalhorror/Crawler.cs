using UnityEngine;

namespace AnimatedEntities.Metalhorror
{
    // Works out every bone's move from rest, for a creature on any number of legs or on none; how this one moves is in Act
    // (Beast.cs). Turns are in degrees: x forward and down, y to the right, z over to its left. Feet on the ground stay there.
    public sealed partial class Motion
    {
        private struct Leg
        {
            public int up, low, tip, parent;
            public Vector3 a, b, c, outward;      // hip, knuckle, last joint at rest; away from the body
            public float at { get; set; }         // where in the stride it steps
        }

        private readonly FigureModel model;
        private readonly Vector3[] turn, shift, stretch;
        private readonly Leg[] legs;
        private readonly Vector3[] foot;          // moves each foot from where it would be
        private readonly float[] slack;           // each leg 0 standing .. 1 limp
        private readonly bool[] placed;           // a leg's bone, placed by its foot
        private readonly Vector3[] end;           // where the piece of a limb on a bone ends at rest,
        private readonly float[] thick;           // and its thickness there: it stays on top of the ground (0: not looked at)
        private Vector3 move, tilt;               // of the whole body
        public static readonly bool Stalks = false;
        public Vector3 mark;                      // a place on it that something is shown at
        public Quaternion markTurn = Quaternion.identity;
        public readonly Matrix4x4[] bones;

        public Motion(FigureModel m)
        {
            model = m;
            int n = m.names.Count, count = 0;
            turn = new Vector3[n];
            shift = new Vector3[n];
            stretch = new Vector3[n];
            bones = new Matrix4x4[n];
            end = new Vector3[n];
            thick = new float[n];
            placed = new bool[n];
            while (m.names.Contains("leg" + count + "up"))
            {
                count++;
            }
            legs = new Leg[count];
            foot = new Vector3[count];
            slack = new float[count];
            for (int i = 0; i < count; i++)
            {
                Leg l = new Leg { up = m.Bone("leg" + i + "up"), low = m.Bone("leg" + i + "low"), tip = m.Bone("leg" + i + "tip") };
                l.parent = m.parents[l.up];
                l.a = m.joints[l.up]; l.b = m.joints[l.low]; l.c = m.joints[l.tip];
                l.outward = new Vector3(l.c.x - l.a.x, 0f, l.c.z - l.a.z).normalized;
                placed[l.up] = placed[l.low] = placed[l.tip] = true;
                legs[i] = l;
            }
            Setup();
        }

        partial void Setup();

        // Cells covered in one stride (at size 1): what the feet push back while on the ground.
        public static float Stride(float run)
        {
            return 2f * Mathf.Lerp(WalkReach, RunReach, run) / Mathf.Lerp(WalkDuty, RunDuty, run);
        }

        // Where a foot is that steps at this point of the stride: ahead (z) of its place, and off the ground (y).
        private static Vector3 Step(in State s, float at)
        {
            float u = Mathf.Repeat(s.phase / (2f * Mathf.PI) - at, 1f), floor = Mathf.Lerp(WalkDuty, RunDuty, s.run), reach = Mathf.Lerp(WalkReach, RunReach, s.run);
            if (u < floor)
            {
                return new Vector3(0f, 0f, Mathf.Lerp(reach, -reach, u / floor));
            }
            u = (u - floor) / (1f - floor);
            return new Vector3(0f, Mathf.Sin(Mathf.PI * Mathf.Sqrt(u)) * Mathf.Lerp(WalkLift, RunLift, s.run), Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.3f))));
        }

        public void Pose(in State s, Build build)
        {
            for (int i = 0; i < turn.Length; i++)
            {
                turn[i] = shift[i] = Vector3.zero;
                stretch[i] = Vector3.one;
            }
            for (int i = 0; i < legs.Length; i++)
            {
                foot[i] = Vector3.zero;
                slack[i] = 0f;
            }
            move = tilt = Vector3.zero;
            float t = s.time + (s.seed & 1023) * 1.73f, up = (1f - s.kneel) * (1f - s.held);
            float fit = s.held * s.live * Mathf.Clamp01(1.7f * Mathf.Sin(t * 0.8f + 1.4f * Mathf.Sin(t * 0.31f)) - 0.4f);     // heaving against its chains, now and then
            Act(s, build, t, s.gait * up, up, fit);

            Vector3 middle = model.joints[0];
            Matrix4x4 root = Matrix4x4.Translate(middle + move) * Matrix4x4.Rotate(Quaternion.AngleAxis(tilt.y, Vector3.up) * Quaternion.AngleAxis(tilt.x, Vector3.right) * Quaternion.AngleAxis(tilt.z, Vector3.forward)) * Matrix4x4.Translate(-middle);
            for (int i = 0; i < turn.Length; i++)
            {
                if (placed[i])
                {
                    continue;
                }
                int parent = model.parents[i];
                Vector3 j = model.joints[i], r = turn[i];
                Matrix4x4 m = Matrix4x4.Translate(j + shift[i]) * Matrix4x4.Rotate(Quaternion.AngleAxis(r.y, Vector3.up) * Quaternion.AngleAxis(r.x, Vector3.right) * Quaternion.AngleAxis(r.z, Vector3.forward));
                if (stretch[i] != Vector3.one)
                {
                    m = m * Matrix4x4.Scale(stretch[i]);
                }
                bones[i] = (parent < 0 ? root : bones[parent]) * m * Matrix4x4.Translate(-j);
                if (thick[i] > 0f && s.hang <= 0f)
                {
                    Vector3 from = bones[i].MultiplyPoint3x4(j), along = bones[i].MultiplyPoint3x4(end[i]) - from;
                    float low = thick[i] - from.y, length = along.magnitude;
                    if (along.y < low)
                    {
                        Vector3 level = new Vector3(along.x, 0f, along.z).normalized;
                        float rise = Mathf.Clamp(low, -length, length);
                        Quaternion lift = Quaternion.FromToRotation(along, level * Mathf.Sqrt(Mathf.Max(0f, length * length - rise * rise)) + Vector3.up * rise);
                        bones[i] = Matrix4x4.Translate(from) * Matrix4x4.Rotate(lift) * Matrix4x4.Translate(-from) * bones[i];
                    }
                }
            }
            for (int i = 0; i < legs.Length; i++)
            {
                Place(legs[i], i, s, s.gait * up, LegLost(s, i));
            }
        }

        private void Place(in Leg l, int n, in State s, float g, bool gone)
        {
            Matrix4x4 parent = bones[l.parent];
            Vector3 step = Step(s, l.at) * g, at = l.c + step + foot[n];
            float loose = slack[n];
            Vector3 outward = parent.MultiplyVector(l.outward).normalized, pole = Vector3.up * (1.2f - 0.9f * loose) + outward * (0.7f + 0.5f * loose);
            if (s.hang > 0f && loose > 0f)
            {
                // Carried: it hangs from the hip.
                Vector3 hung = parent.MultiplyPoint3x4(l.a) + outward * 0.06f + Vector3.down * ((l.b - l.a).magnitude + (l.c - l.b).magnitude) * 0.97f;
                at = Vector3.Lerp(at, hung, s.hang * loose);
            }
            Vector3 hip = parent.MultiplyPoint3x4(l.a), to = at - hip;
            float one = (l.b - l.a).magnitude, two = (l.c - l.b).magnitude, d = Mathf.Clamp(to.magnitude, Mathf.Abs(one - two) + 0.02f, (one + two) * 0.995f);
            Vector3 dir = to.normalized, bend = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            float along = (one * one + d * d - two * two) / (2f * d);
            Vector3 knee = hip + dir * along + bend * Mathf.Sqrt(Mathf.Max(0f, one * one - along * along)), end = hip + dir * d;
            Quaternion body = Quaternion.LookRotation(parent.MultiplyVector(Vector3.forward), parent.MultiplyVector(Vector3.up));
            Quaternion a = Quaternion.FromToRotation(body * (l.b - l.a), knee - hip) * body, b = Quaternion.FromToRotation(a * (l.c - l.b), end - knee) * a;
            // The last joint stays upright on the ground, and hangs with the leg in the air.
            Vector3 across = Vector3.Cross(Vector3.up, l.outward);
            Quaternion c = Quaternion.Slerp(Quaternion.AngleAxis(step.y * 260f, across), b, Mathf.Max(loose * 0.8f, g * 0.25f));
            bones[l.up] = Move(hip, a, l.a, 1f);
            bones[l.low] = Move(knee, b, l.b, gone ? 0.06f : 1f);
            bones[l.tip] = gone ? bones[l.low] : Move(end, c, l.c, 1f);
        }

        private static Matrix4x4 Move(Vector3 to, Quaternion turned, Vector3 from, float scale)
        {
            Matrix4x4 m = Matrix4x4.Translate(to) * Matrix4x4.Rotate(turned);
            return (scale == 1f ? m : m * Matrix4x4.Scale(new Vector3(scale, scale, scale))) * Matrix4x4.Translate(-from);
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
    }
}
