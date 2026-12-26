using UnityEngine;

namespace AnimatedEntities.Revenant
{
    // Works out every bone's move from rest, for a creature on two legs; how this one moves is in Act (Beast.cs).
    // Turns are in degrees: x forward and down, y to the right, z over to its left. Feet on the ground stay where they are.
    public sealed partial class Motion
    {
        private struct Leg
        {
            public int up, low, foot, toe;
            public Vector3 a, b, c, d;     // hip, knee, ankle, ball of the foot, at rest
            public float side, at;
        }

        private readonly FigureModel model;
        private readonly Vector3[] turn, shift;
        private readonly float[] size;
        private readonly Leg[] legs = new Leg[2];
        private readonly int pelvis, spine, chest, neck, head, jaw, firstLeg;
        private readonly int[] arm = new int[2], fore = new int[2], hand = new int[2];
        private Vector3 move, tilt;       // of the whole body
        private readonly bool[] plumb;    // bones that hang straight down however the one they hang from turns
        public Vector3 mark;              // a place on it that something is shown at, as last posed (Act or After sets it)
        public readonly Matrix4x4[] bones;

        public Motion(FigureModel m)
        {
            model = m;
            int n = m.names.Count;
            turn = new Vector3[n];
            shift = new Vector3[n];
            size = new float[n];
            plumb = new bool[n];
            bones = new Matrix4x4[n];
            pelvis = m.Bone("pelvis"); spine = m.Bone("spine"); chest = m.Bone("chest"); neck = m.Bone("neck"); head = m.Bone("head"); jaw = m.Bone("jaw");
            for (int i = 0; i < 2; i++)
            {
                string s = i == 0 ? "L" : "R";
                arm[i] = m.Bone("arm" + s); fore[i] = m.Bone("fore" + s); hand[i] = m.Bone("hand" + s);
                Leg l = new Leg { up = m.Bone("leg" + s + "up"), low = m.Bone("leg" + s + "low"), foot = m.Bone("leg" + s + "foot"), toe = m.Bone("leg" + s + "toe"), side = i == 0 ? -1f : 1f, at = i == 0 ? 0f : 0.5f };
                l.a = m.joints[l.up]; l.b = m.joints[l.low]; l.c = m.joints[l.foot]; l.d = m.joints[l.toe];
                legs[i] = l;
            }
            firstLeg = legs[0].up;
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

        // The ends of its trunk as last posed.
        internal void Trunk(out Vector3 low, out Vector3 high)
        {
            low = bones[pelvis].MultiplyPoint3x4(model.joints[pelvis]);
            high = bones[neck].MultiplyPoint3x4(model.joints[neck]);
        }

        // Lying as its doll does, or partly (getting up).
        private void Lie(in State s, Build build)
        {
            const float Lost = 0.06f;
            if (sizes == null)
            {
                sizes = new float[bones.Length];
                System.Array.Fill(sizes, 1f);
            }
            sizes[head] = s.noHead ? Lost : build.head;
            sizes[hand[0]] = build.handL;
            sizes[hand[1]] = build.handR;
            sizes[lostL] = (lostL == hand[0] ? build.handL : 1f) * (s.noHandL ? Lost : Mathf.Max(Lost, s.grown[0]));
            sizes[lostR] = (lostR == hand[1] ? build.handR : 1f) * (s.noHandR ? Lost : Mathf.Max(Lost, s.grown[1]));
            sizes[arm[0]] = s.noArmL ? Lost : 1f;
            sizes[arm[1]] = s.noArmR ? Lost : 1f;
            sizes[legs[0].low] = s.noLegL ? Lost : 1f;
            sizes[legs[1].low] = s.noLegR ? Lost : 1f;
            s.doll.Lie(bones, sizes, s.limp, s.live > 0f ? Mathf.Sin(s.time * 1.9f) : 0f);
            After(s);
        }

        public static readonly bool Topples = true, Fixed = false;

        // The bones a wound in an area may be put on, and where one that is gone was joined.
        public static string[] WoundBones(int area)
        {
            switch (area)
            {
                case State.Head: return new[] { "head", "neck", "jaw" };
                case State.ArmL: return new[] { "armL", "foreL", "handL" };
                case State.ArmR: return new[] { "armR", "foreR", "handR" };
                case State.LegL: return new[] { "legL" };
                case State.LegR: return new[] { "legR" };
                default: return new[] { "spine", "chest", "pelvis" };
            }
        }

        public static string StumpBone(int area)
        {
            switch (area)
            {
                case State.Head: return "neck";
                case State.ArmL: return "armL";
                case State.ArmR: return "armR";
                case State.HandL: return LostHand + "L";
                case State.HandR: return LostHand + "R";
                case State.LegL: return "legLlow";
                case State.LegR: return "legRlow";
                default: return null;
            }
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
                turn[i] = Vector3.zero;
                shift[i] = Vector3.zero;
                size[i] = 1f;
            }
            move = tilt = Vector3.zero;
            if (s.doll != null && s.limp >= 1f)
            {
                Lie(s, build);
                return;
            }
            float t = s.time + (s.seed & 1023) * 1.73f;
            float fallen = Mathf.Clamp01(s.pitch / 88f), down = Mathf.Max(fallen, s.kneel), up = (1f - down) * (1f - s.held), g = s.gait * up;
            float fit = s.held * s.live * Mathf.Clamp01(1.7f * Mathf.Sin(t * 0.8f + 1.4f * Mathf.Sin(t * 0.31f)) - 0.4f);     // heaving against its chains, now and then
            size[head] = build.head;
            size[hand[0]] = build.handL;
            size[hand[1]] = build.handR;
            Act(s, build, t, g, up, fallen, fit);
            const float Lost = 0.06f;
            size[lostL] *= Mathf.Max(Lost, s.grown[0]);
            size[lostR] *= Mathf.Max(Lost, s.grown[1]);
            if (s.noHead) { size[head] = Lost; }
            if (s.noArmL) { size[arm[0]] = Lost; }
            if (s.noArmR) { size[arm[1]] = Lost; }
            if (s.noHandL) { size[lostL] = Lost; }
            if (s.noHandR) { size[lostR] = Lost; }

            Vector3 hips = model.joints[pelvis];
            float high = Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(hips.y, KneelHigh, s.kneel), ProneHigh, fallen), HeldHigh, s.held);
            Vector3 at = new Vector3(0f, high, Mathf.Lerp(hips.z, -0.28f, Mathf.Max(fallen, s.held))) + move;
            float lean = s.pitch * (1f - s.held) - 90f * s.held + tilt.x * (1f - fallen);
            Matrix4x4 root = Matrix4x4.Translate(at + new Vector3(0f, 0f, 0.42f * s.held)) * Matrix4x4.Rotate(Quaternion.AngleAxis(tilt.y, Vector3.up) * Quaternion.AngleAxis(lean, Vector3.right) * Quaternion.AngleAxis(tilt.z, Vector3.forward)) * Matrix4x4.Translate(-hips);
            for (int i = 0; i < firstLeg; i++)
            {
                int parent = model.parents[i];
                Vector3 j = model.joints[i], r = turn[i];
                Matrix4x4 m = Matrix4x4.Translate(j + shift[i]) * Matrix4x4.Rotate(Quaternion.AngleAxis(r.y, Vector3.up) * Quaternion.AngleAxis(r.x, Vector3.right) * Quaternion.AngleAxis(r.z, Vector3.forward));
                if (size[i] != 1f)
                {
                    m = m * Matrix4x4.Scale(new Vector3(size[i], size[i], size[i]));
                }
                bones[i] = (parent < 0 ? root : bones[parent]) * m * Matrix4x4.Translate(-j);
                float down1 = plumb[i] ? 1f - Mathf.Max(s.held, fallen * (1f - s.hang)) : 0f;
                if (down1 > 0f)
                {
                    Quaternion level = Quaternion.AngleAxis(tilt.y, Vector3.up) * Quaternion.AngleAxis(r.x, Vector3.right) * Quaternion.AngleAxis(r.z, Vector3.forward);
                    bones[i] = Matrix4x4.Translate(bones[parent].MultiplyPoint3x4(j)) * Matrix4x4.Rotate(Quaternion.Slerp(bones[i].rotation, level, down1)) * Matrix4x4.Scale(new Vector3(size[i], size[i], size[i])) * Matrix4x4.Translate(-j);
                }
            }
            After(s);
            Place(legs[0], s, g, fallen, fit, t, s.noLegL);
            Place(legs[1], s, g, fallen, fit, t, s.noLegR);
            if (s.doll != null && s.limp > 0f)
            {
                Lie(s, build);
            }
        }

        private void Place(in Leg l, in State s, float g, float fallen, float fit, float t, bool gone)
        {
            Matrix4x4 parent = bones[pelvis];
            Vector3 ball = l.d;           // where the ball of the foot goes
            float tip = 0f, toe = 0f;     // degrees the heel is up; and the toes bent back down from there
            if (g > 0f)
            {
                float at = Mathf.Repeat(s.phase / (2f * Mathf.PI) - l.at, 1f), floor = Mathf.Lerp(WalkDuty, RunDuty, s.run), reach = Mathf.Lerp(WalkReach, RunReach, s.run), ahead, lift, heel;
                if (at < floor)
                {
                    float u = at / floor;
                    ahead = Mathf.Lerp(reach, -reach, u);
                    lift = 0f;
                    heel = Mathf.Lerp(26f, 48f, s.run) * Mathf.SmoothStep(0f, 1f, (u - 0.5f) / 0.5f);
                    toe = -heel;
                }
                else
                {
                    float u = (at - floor) / (1f - floor), a = Mathf.SmoothStep(0f, 1f, u);
                    ahead = Mathf.Lerp(-reach, reach, a);
                    lift = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.8f)) * Mathf.Lerp(WalkLift, RunLift, s.run);
                    heel = Mathf.Lerp(Mathf.Lerp(26f, 48f, s.run), -8f, a);
                    toe = Mathf.Lerp(-heel, 14f, Mathf.Sin(Mathf.PI * u)) * (1f - 0.5f * u);
                }
                Vector3 step = new Vector3(l.d.x * StepWidth, l.d.y + lift, StepAt + ahead);
                ball = Vector3.Lerp(ball, step, g);
                tip = heel * g;
                toe *= g;
            }
            ball.z += (l.side < 0f ? 0.05f : -0.05f) * s.rage * (1f - g) + 0.09f * (l.side < 0f ? s.hitR : s.hitL) + 0.06f * s.butt * l.side;
            // Its ankle, over the ball of the foot.
            Quaternion flat = Quaternion.AngleAxis(l.side * 5f, Vector3.up) * Quaternion.AngleAxis(tip, Vector3.right);
            Vector3 foot = ball + flat * (l.c - l.d);
            // On its knees the feet lie behind it; fallen, the legs trail along the ground; on its back they kick.
            float kneel = s.kneel * (1f - s.held);
            foot = Vector3.Lerp(foot, new Vector3(l.c.x * 1.05f, KneelFoot.y, KneelFoot.z), kneel);
            Vector3 trail = parent.MultiplyPoint3x4(new Vector3(l.c.x * (l.side < 0f ? 1.1f : 1.4f), ProneFoot.y + (l.side < 0f ? 0f : 0.05f), ProneFoot.z));
            trail = Vector3.Lerp(trail, parent.MultiplyPoint3x4(new Vector3(l.c.x * 1.1f, ProneFoot.y + 0.13f, 0.32f + l.side * 0.03f)), s.hang);
            foot = Vector3.Lerp(foot, trail, fallen);
            foot.y = Mathf.Max(foot.y, Mathf.Lerp(LowFoot, -2f, Mathf.Max(s.hang * fallen, s.held)));
            float kick = fit * Mathf.Max(0f, Mathf.Sin(t * 5.2f + (l.side < 0f ? 0f : 2.2f)));
            Vector3 laid = parent.MultiplyPoint3x4(new Vector3(l.c.x * 1.25f, HeldFoot.y + 0.10f * kick, HeldFoot.z + 0.12f * kick));
            foot = Vector3.Lerp(foot, laid, s.held);

            Quaternion body = parent.rotation;
            Vector3 hip = parent.MultiplyPoint3x4(l.a), to = foot - hip, pole = body * new Vector3(l.side * 0.3f, 0f, 1f);
            float one = (l.b - l.a).magnitude, two = (l.c - l.b).magnitude, d = Mathf.Clamp(to.magnitude, Mathf.Abs(one - two) + 0.02f, (one + two) * 0.995f);
            Vector3 dir = to.normalized, bend = (pole - dir * Vector3.Dot(pole, dir)).normalized;
            float along = (one * one + d * d - two * two) / (2f * d);
            Vector3 knee = hip + dir * along + bend * Mathf.Sqrt(Mathf.Max(0f, one * one - along * along)), end = hip + dir * d;
            Quaternion a1 = Quaternion.FromToRotation(body * (l.b - l.a), knee - hip) * body, b1 = Quaternion.FromToRotation(a1 * (l.c - l.b), end - knee) * a1;
            float lie = Mathf.Max(Mathf.Max(fallen, s.held), kneel);
            Quaternion loose = b1 * Quaternion.AngleAxis(s.held > 0.5f ? HeldAnkle : LooseAnkle, Vector3.right), foot1 = lie > 0f ? Quaternion.Slerp(flat, loose, lie) : flat;
            bones[l.up] = Move(hip, a1, l.a, 1f);
            bones[l.low] = Move(knee, b1, l.b, gone ? 0.06f : 1f);
            bones[l.foot] = gone ? bones[l.low] : Move(end, foot1, l.c, 1f);
            bones[l.toe] = gone ? bones[l.low] : bones[l.foot] * Move(l.d, Quaternion.AngleAxis(toe * (1f - lie), Vector3.right), l.d, 1f);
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
