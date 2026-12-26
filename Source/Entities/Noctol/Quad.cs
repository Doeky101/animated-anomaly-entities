using UnityEngine;

namespace AnimatedEntities.Noctol
{
    // Works out every bone's move from rest, for a creature on four limbs, or on two of them; how this one moves is in Act
    // (Beast.cs). Turns are in degrees: x forward and down, y to the right, z over to its left. A planted foot stays where it is.
    public sealed partial class Motion
    {
        private struct Limb
        {
            public int up, low, tip, toe;           // toe: -1 for none
            public Vector3 a, b, c, d, bend;        // hip, knee, ankle, ball of the foot at rest; which way the knee points
            public float side, at;                  // -1 left, 1 right; where in the stride it steps
        }

        private readonly FigureModel model;
        private readonly Vector3[] turn, shift, stretch;
        // Its limbs: front left, front right, rear left, rear right. How each is held now:
        private readonly Limb[] limbs = new Limb[4];
        private readonly float[] plant = new float[4];      // 1 on the ground .. 0 as its turns say
        private readonly float[] pace = new float[4];       // how much it steps
        private readonly Vector3[] stand = new Vector3[4];  // where the ball of its foot stands
        private readonly Vector3[] ankle = new Vector3[4];  // the ankle from there
        private readonly float[] level = new float[4];      // degrees the foot is turned from rest to stand flat
        private readonly float[] slack = new float[4];      // 1: limp or held, at ...
        private readonly Vector3[] laid = new Vector3[4];   // ... this place (its ankle), in the resting body's space,
        private readonly float[] rise = new float[4];       // how far its heel lifts, of the usual
        private readonly float[] loose = new float[4];      // the foot turned so far from the shin
        private Vector3 move, tilt;                         // of the whole body
        public Vector3 mark;                                // a place on it that something is shown at
        public Quaternion markTurn = Quaternion.identity;
        public readonly Matrix4x4[] bones;

        public Motion(FigureModel m)
        {
            model = m;
            int n = m.names.Count;
            turn = new Vector3[n];
            shift = new Vector3[n];
            stretch = new Vector3[n];
            bones = new Matrix4x4[n];
            for (int i = 0; i < 4; i++)
            {
                string s = "leg" + i;
                Limb l = new Limb { up = m.Bone(s + "up"), low = m.Bone(s + "low"), tip = m.Bone(s + "tip"), toe = m.names.IndexOf(s + "toe"), side = (i & 1) == 0 ? -1f : 1f };
                l.a = m.joints[l.up]; l.b = m.joints[l.low]; l.c = m.joints[l.tip]; l.d = l.toe >= 0 ? m.joints[l.toe] : l.c;
                Vector3 line = (l.c - l.a).normalized;
                l.bend = (l.b - l.a - line * Vector3.Dot(l.b - l.a, line)).normalized;
                limbs[i] = l;
            }
            Setup();
        }

        partial void Setup();

        partial void After(in State s);

        // ---- gone limp (Doll)
        private DollFrame frame;
        private float[] sizes;

        // A doll that starts from how it stands now.
        internal Doll GoLimp(in State s, Build build, Vector3 going)
        {
            State from = s;
            from.doll = null;
            Pose(from, build);
            return new Doll(frame ?? (frame = new DollFrame(model.names, model.joints, model.parents, Plan)), bones, going);
        }

        // Lying as its doll does, or partly (getting up).
        private void LieLimp(in State s)
        {
            const float Lost = 0.06f;
            if (sizes == null)
            {
                sizes = new float[bones.Length];
                System.Array.Fill(sizes, 1f);
            }
            sizes[headBone] = s.noHead ? Lost : 1f;
            sizes[limbs[0].low] = s.noArmL ? Lost : 1f;
            sizes[limbs[1].low] = s.noArmR ? Lost : 1f;
            sizes[limbs[0].tip] = s.noHandL ? Lost : 1f;
            sizes[limbs[1].tip] = s.noHandR ? Lost : 1f;
            sizes[limbs[2].low] = s.noLegL ? Lost : 1f;
            sizes[limbs[3].low] = s.noLegR ? Lost : 1f;
            s.doll.Lie(bones, sizes, s.limp, s.live > 0f ? Mathf.Sin(s.time * 1.9f) : 0f);
            After(s);
        }

        // Cells covered in one stride (at size 1): what the feet push back while on the ground.
        public static float Stride(float run)
        {
            return 2f * Mathf.Lerp(WalkReach, RunReach, run) / Mathf.Lerp(WalkDuty, RunDuty, run);
        }

        public void Pose(in State s, Build build)
        {
            for (int i = 0; i < turn.Length; i++)
            {
                turn[i] = shift[i] = Vector3.zero;
                stretch[i] = Vector3.one;
            }
            move = tilt = Vector3.zero;
            if (s.doll != null && s.limp >= 1f)
            {
                LieLimp(s);
                return;
            }
            float t = s.time + (s.seed & 1023) * 1.73f, up = (1f - s.kneel) * (1f - s.held);
            float fit = s.held * s.live * Mathf.Clamp01(1.7f * Mathf.Sin(t * 0.8f + 1.4f * Mathf.Sin(t * 0.31f)) - 0.4f);     // heaving against its chains, now and then
            for (int i = 0; i < 4; i++)
            {
                plant[i] = 1f;
                pace[i] = s.gait * up;
                stand[i] = limbs[i].d;
                ankle[i] = limbs[i].c - limbs[i].d;
                level[i] = slack[i] = 0f;
                loose[i] = 20f;
                rise[i] = 1f;
                laid[i] = limbs[i].c;
            }
            Act(s, build, t, s.gait * up, up, fit);
            const float Lost = 0.05f;
            if (s.noHead) { stretch[headBone] = Vector3.one * Lost; }

            Vector3 middle = model.joints[0];
            Matrix4x4 root = Matrix4x4.Translate(middle + move) * Matrix4x4.Rotate(Quaternion.AngleAxis(tilt.y, Vector3.up) * Quaternion.AngleAxis(tilt.x, Vector3.right) * Quaternion.AngleAxis(tilt.z, Vector3.forward)) * Matrix4x4.Translate(-middle);
            for (int i = 0; i < turn.Length; i++)
            {
                int limb = -1;
                for (int k = 0; k < 4; k++)
                {
                    if (i == limbs[k].low || i == limbs[k].tip || i == limbs[k].toe)
                    {
                        limb = 9;           // placed with its hip
                    }
                    else if (i == limbs[k].up)
                    {
                        limb = k;
                    }
                }
                if (limb == 9)
                {
                    continue;
                }
                if (limb >= 0)
                {
                    bool whole = limb == 0 ? s.noArmL : limb == 1 ? s.noArmR : limb == 2 ? s.noLegL : s.noLegR, end = limb == 0 ? s.noHandL : limb == 1 && s.noHandR;
                    Place(limbs[limb], limb, s, whole ? Lost : 1f, end ? Lost : 1f);
                    continue;
                }
                int parent = model.parents[i];
                Vector3 j = model.joints[i];
                Matrix4x4 m = Matrix4x4.Translate(j + shift[i]) * Matrix4x4.Rotate(Turned(turn[i]));
                if (stretch[i] != Vector3.one)
                {
                    m = m * Matrix4x4.Scale(stretch[i]);
                }
                bones[i] = (parent < 0 ? root : bones[parent]) * m * Matrix4x4.Translate(-j);
            }
            After(s);
            if (s.doll != null && s.limp > 0f)
            {
                LieLimp(s);
            }
        }

        private static Quaternion Turned(Vector3 r)
        {
            return Quaternion.AngleAxis(r.y, Vector3.up) * Quaternion.AngleAxis(r.x, Vector3.right) * Quaternion.AngleAxis(r.z, Vector3.forward);
        }

        private void Place(in Limb l, int n, in State s, float whole, float last)
        {
            Matrix4x4 parent = bones[model.parents[l.up]];
            Quaternion body = Quaternion.LookRotation(parent.MultiplyVector(Vector3.forward), parent.MultiplyVector(Vector3.up));
            Vector3 hip = parent.MultiplyPoint3x4(l.a + shift[l.up]);

            // As its turns say.
            Quaternion a = body * Turned(turn[l.up]), b = a * Turned(turn[l.low]), c = b * Turned(turn[l.tip]);
            float toe = 0f, on = plant[n];
            if (on > 0f)
            {
                // With its foot on the ground, or where a limp one lies: two bones reaching for the ankle.
                Vector3 ball = stand[n];
                float heel = 0f, g = pace[n];
                if (g > 0f)
                {
                    float at = Mathf.Repeat(s.phase / (2f * Mathf.PI) - l.at, 1f), floor = Mathf.Lerp(WalkDuty, RunDuty, s.run), reach = Mathf.Lerp(WalkReach, RunReach, s.run), high = Mathf.Lerp(30f, 52f, s.run) * rise[n];
                    if (at < floor)
                    {
                        float u = at / floor;
                        ball.z += Mathf.Lerp(reach, -reach, u) * g;
                        heel = high * Mathf.SmoothStep(0f, 1f, (u - 0.55f) / 0.45f) * g;
                        toe = -heel;
                    }
                    else
                    {
                        float u = (at - floor) / (1f - floor), e = Mathf.SmoothStep(0f, 1f, u);
                        ball += new Vector3(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.8f)) * Mathf.Lerp(WalkLift, RunLift, s.run), Mathf.Lerp(-reach, reach, e)) * g;
                        heel = Mathf.Lerp(high, -8f, e) * g;
                        toe = Mathf.Lerp(-heel, 16f * g, Mathf.Sin(Mathf.PI * u)) * (1f - 0.5f * u);
                    }
                }
                Quaternion roll = Quaternion.AngleAxis(l.side * 4f, Vector3.up) * Quaternion.AngleAxis(heel, Vector3.right);
                Vector3 to = ball + roll * ankle[n];
                if (slack[n] > 0f)
                {
                    Vector3 lies = parent.MultiplyPoint3x4(laid[n]);
                    lies.y = Mathf.Max(lies.y, Mathf.Lerp(LowFoot, -3f, Mathf.Max(s.hang, s.held)));
                    to = Vector3.Lerp(to, lies, slack[n]);
                    toe *= 1f - slack[n];
                }
                to -= hip;
                float one = (l.b - l.a).magnitude, two = (l.c - l.b).magnitude, d = Mathf.Clamp(to.magnitude, Mathf.Abs(one - two) + 0.02f, (one + two) * 0.995f);
                Vector3 dir = to.normalized, pole = body * l.bend, bend = (pole - dir * Vector3.Dot(pole, dir)).normalized;
                float along = (one * one + d * d - two * two) / (2f * d);
                Vector3 knee = dir * along + bend * Mathf.Sqrt(Mathf.Max(0f, one * one - along * along)), end = dir * d;
                Quaternion a1 = Quaternion.FromToRotation(body * (l.b - l.a), knee) * body, b1 = Quaternion.FromToRotation(a1 * (l.c - l.b), end - knee) * a1;
                Quaternion c1 = Quaternion.Slerp(roll * Quaternion.AngleAxis(level[n], Vector3.right), b1 * Quaternion.AngleAxis(loose[n], Vector3.right), slack[n]);
                a = Quaternion.Slerp(a, a1, on); b = Quaternion.Slerp(b, b1, on); c = Quaternion.Slerp(c, c1, on);
            }
            Vector3 mid = hip + a * (l.b - l.a), foot = mid + b * (l.c - l.b);
            bones[l.up] = Move(hip, a, l.a, 1f);
            bones[l.low] = Move(mid, b, l.b, whole);
            bones[l.tip] = whole < 1f ? bones[l.low] : Move(foot, c, l.c, last);
            if (l.toe >= 0)
            {
                bones[l.toe] = whole < 1f ? bones[l.low] : bones[l.tip] * Move(l.d, Quaternion.AngleAxis(toe * on, Vector3.right) * Turned(turn[l.toe]), l.d, 1f);
            }
        }

        private static Matrix4x4 Move(Vector3 to, Quaternion turned, Vector3 from, float scale)
        {
            Matrix4x4 m = Matrix4x4.Translate(to) * Matrix4x4.Rotate(turned);
            return (scale == 1f ? m : m * Matrix4x4.Scale(new Vector3(scale, scale, scale))) * Matrix4x4.Translate(-from);
        }

        public static string StumpBone(int area)
        {
            switch (area)
            {
                case State.Head: return "neck";
                case State.ArmL: return "leg0low";
                case State.ArmR: return "leg1low";
                case State.HandL: return "leg0tip";
                case State.HandR: return "leg1tip";
                case State.LegL: return "leg2low";
                case State.LegR: return "leg3low";
                default: return null;
            }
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
