using System;
using System.Collections.Generic;
using UnityEngine;

namespace AnimatedEntities
{
    // What a doll needs to know of a kind of creature, all in the model's cells: which bones are which, how thick it is, how heavy.
    internal sealed class DollPlan
    {
        public string[] arm = { "armL", "armR" }, fore = { "foreL", "foreR" }, hand = { "handL", "handR" };
        public string[] up = { "legLup", "legRup" }, low = { "legLlow", "legRlow" }, foot = { "legLfoot", "legRfoot" }, toe = { "legLtoe", "legRtoe" };    // toe: null for none
        public Vector3 tipL, tipR;              // from the last joint of an arm to where it ends
        public Vector3 sole;                    // without a toe: from the ankle to the ball of the foot
        public Vector3 crown, chin;             // from the head's joint to the top of the skull and to its face
        // How far the flesh reaches from the trunk's joints: to the side, to the front, to the back.
        public Vector3 hips = new Vector3(0.10f, 0.10f, 0.10f), waist = new Vector3(0.08f, 0.08f, 0.08f), shoulders = new Vector3(0.08f, 0.08f, 0.08f);
        public float skull = 0.075f, face = 0.05f, elbow = 0.035f, wrist = 0.03f, tip = 0.015f, knee = 0.045f, ankle = 0.045f, ball = 0.025f;
        public float lying = 0.24f;             // lower than this its hips and knees lie, higher they kneel
        public float push = 1f;                 // how far a blow throws it, of the usual
        // Bones the doll has no point for: degrees they hang from the one they are on; and where they end, from their joint, for those
        // that would go into the ground.
        public string slack;                    // those whose names start so have no hold at all (they need an end)
        public readonly Dictionary<string, Vector3> loose = new Dictionary<string, Vector3>(), ends = new Dictionary<string, Vector3>();
    }

    // Where a two-legged model's joints are at rest, and how far apart its joints may come.
    internal sealed class DollFrame
    {
        // The points of a doll. Left ones are odd, the right one follows.
        public const int Hips = 0, HipL = 1, HipR = 2, ShoulderL = 3, ShoulderR = 4, ElbowL = 5, ElbowR = 6, WristL = 7, WristR = 8, TipL = 9, TipR = 10,
            KneeL = 11, KneeR = 12, AnkleL = 13, AnkleR = 14, ToeL = 15, ToeR = 16, Waist = 17, Neck = 18, Crown = 19, Chin = 20, Count = 21;

        public struct Link
        {
            public int a, b;
            public float least, most;
        }

        public readonly DollPlan plan;
        public readonly List<Vector3> joints;
        public readonly List<int> parents;
        public readonly Vector3[] rest = new Vector3[Count];
        public readonly float[] radius = new float[Count], light = new float[Count];      // light: how easily it is moved; a limb can't prop up the trunk
        public readonly Vector3[] reach = new Vector3[Count];       // of the trunk's points: DollPlan.hips, waist, shoulders
        public readonly Link[] links;
        public readonly int pelvis, spine, chest, neck, head;
        public readonly int[] arm = new int[2], fore = new int[2], hand = new int[2], up = new int[2], low = new int[2], foot = new int[2], toe = new int[2];
        public readonly int[] bone = new int[Count];      // the bone each point is moved by when a doll is started from a pose
        public readonly bool[] own;                       // by bone: placed by the doll's points; the others hang from their parents
        public readonly Quaternion[] loose;
        public readonly Vector3[] ends;                   // zero: none
        public readonly bool[] slack;
        public readonly float tall;                       // of a trunk like the sightstealer's

        public DollFrame(List<string> names, List<Vector3> joints, List<int> parents, DollPlan plan)
        {
            this.plan = plan;
            this.joints = joints;
            this.parents = parents;
            Func<string, int> find = name =>
            {
                int k = names.IndexOf(name);
                return k >= 0 ? k : throw new System.IO.InvalidDataException("The model has no bone " + name);
            };
            pelvis = find("pelvis"); spine = find("spine"); chest = find("chest"); neck = find("neck"); head = find("head");
            own = new bool[names.Count];
            loose = new Quaternion[names.Count];
            ends = new Vector3[names.Count];
            slack = new bool[names.Count];
            for (int i = 0; i < loose.Length; i++)
            {
                Vector3 v;
                loose[i] = plan.loose.TryGetValue(names[i], out v) ? Quaternion.Euler(v) : Quaternion.identity;
                ends[i] = plan.ends.TryGetValue(names[i], out v) ? v : Vector3.zero;
                slack[i] = plan.slack != null && names[i].StartsWith(plan.slack);
            }
            for (int i = 0; i < 2; i++)
            {
                arm[i] = find(plan.arm[i]); fore[i] = find(plan.fore[i]); hand[i] = find(plan.hand[i]);
                up[i] = find(plan.up[i]); low[i] = find(plan.low[i]); foot[i] = find(plan.foot[i]); toe[i] = plan.toe != null ? find(plan.toe[i]) : -1;
                Trunk(HipL + i, up[i], pelvis, plan.hips);
                Trunk(ShoulderL + i, arm[i], chest, plan.shoulders);
                At(ElbowL + i, fore[i], arm[i], plan.elbow);
                At(WristL + i, hand[i], fore[i], plan.wrist);
                At(KneeL + i, low[i], up[i], plan.knee);
                At(AnkleL + i, foot[i], low[i], plan.ankle);
                Out(TipL + i, hand[i], i == 0 ? plan.tipL : plan.tipR, plan.tip);
                if (toe[i] >= 0)
                {
                    At(ToeL + i, toe[i], foot[i], plan.ball);
                }
                else
                {
                    Out(ToeL + i, foot[i], plan.sole, plan.ball);
                }
            }
            Trunk(Hips, pelvis, pelvis, plan.hips);
            Trunk(Waist, chest, chest, plan.waist);
            Trunk(Neck, neck, chest, plan.shoulders);
            Out(Crown, head, plan.crown, plan.skull);
            Out(Chin, head, plan.chin, plan.face);
            for (int i = 0; i < Count; i++)
            {
                light[i] = Heavy(i) ? 1f : i == Crown || i == Chin ? 1.6f : i == KneeL || i == KneeR || i == ElbowL || i == ElbowR ? 4f : 7f;
            }
            foreach (int b in new[] { pelvis, spine, chest, neck, head, arm[0], arm[1], fore[0], fore[1], hand[0], hand[1], up[0], up[1], low[0], low[1], foot[0], foot[1] })
            {
                own[b] = true;
            }
            for (int i = 0; i < 2; i++)
            {
                if (toe[i] >= 0)
                {
                    own[toe[i]] = true;
                }
            }
            tall = (rest[Neck] - rest[Hips]).magnitude / 0.46f;

            List<Link> all = new List<Link>();
            // The trunk: two stiff pieces that bend and twist a little against each other.
            Stiff(all, Hips, HipL, HipR, Waist);
            Stiff(all, Waist, Neck, ShoulderL, ShoulderR);
            float arms = plan.waist.x + 2f * plan.elbow + 0.02f, wrists = plan.waist.x + 2f * plan.wrist + 0.02f;
            for (int i = 0; i < 2; i++)
            {
                for (int k = 0; k < 2; k++)
                {
                    Range(all, HipL + i, ShoulderL + k, 0.74f, 1.05f);
                }
                Range(all, Hips, Neck, 0.72f, 1.03f);
                Range(all, ShoulderL + i, ElbowL + i, 1f, 1f);
                Range(all, ElbowL + i, WristL + i, 1f, 1f);
                Range(all, WristL + i, TipL + i, 1f, 1f);
                Bend(all, ShoulderL + i, ElbowL + i, WristL + i, 0.42f, 0.985f);
                Bend(all, ElbowL + i, WristL + i, TipL + i, 0.72f, 1f);
                Range(all, HipL + i, KneeL + i, 1f, 1f);
                Range(all, KneeL + i, AnkleL + i, 1f, 1f);
                Range(all, AnkleL + i, ToeL + i, 1f, 1f);
                Bend(all, HipL + i, KneeL + i, AnkleL + i, 0.45f, 0.985f);
                Bend(all, KneeL + i, AnkleL + i, ToeL + i, 0.80f, 0.98f);
                Apart(all, KneeL + i, Neck, 0.36f * tall);
                Apart(all, ElbowL + i, Waist, arms);
                Apart(all, WristL + i, Waist, wrists);
                Apart(all, WristL + i, Hips, wrists);
                Range(all, Crown, ShoulderL + i, 0.78f, 1.22f);
                Range(all, Chin, ShoulderL + i, 0.72f, 1.25f);
            }
            Stiff(all, Neck, Crown, Chin);
            Range(all, Waist, Crown, 0.86f, 1.02f);
            Apart(all, KneeL, KneeR, 2f * plan.knee + 0.02f);
            Apart(all, AnkleL, AnkleR, 2f * plan.ankle);
            links = all.ToArray();
        }

        public static bool Heavy(int point)
        {
            return point <= ShoulderR || point == Waist || point == Neck;
        }

        private void At(int point, int joint, int by, float r)
        {
            rest[point] = joints[joint];
            bone[point] = by;
            radius[point] = r;
        }

        private void Out(int point, int by, Vector3 from, float r)
        {
            rest[point] = joints[by] + from;
            bone[point] = by;
            radius[point] = r;
        }

        private void Trunk(int point, int joint, int by, Vector3 r)
        {
            At(point, joint, by, Mathf.Min(r.x, Mathf.Min(r.y, r.z)));
            reach[point] = r;
        }

        private void Range(List<Link> all, int a, int b, float least, float most)
        {
            float d = (rest[a] - rest[b]).magnitude;
            all.Add(new Link { a = a, b = b, least = d * least, most = d * most });
        }

        // How far a limb folds and stretches, of its two parts' whole length.
        private void Bend(List<Link> all, int a, int mid, int b, float least, float most)
        {
            float d = (rest[a] - rest[mid]).magnitude + (rest[mid] - rest[b]).magnitude;
            all.Add(new Link { a = a, b = b, least = d * least, most = d * most });
        }

        private static void Apart(List<Link> all, int a, int b, float least)
        {
            all.Add(new Link { a = a, b = b, least = least, most = 1000f });
        }

        private void Stiff(List<Link> all, params int[] points)
        {
            for (int i = 0; i < points.Length; i++)
            {
                for (int k = i + 1; k < points.Length; k++)
                {
                    Range(all, points[i], points[k], 1f, 1f);
                }
            }
        }
    }

    // A body that has gone limp: twenty points with links between them, dropped from the pose it was in and pushed by the blow that
    // felled it, in the model's own space (before mirroring) turned the way it faced. Only drawn: the game is told nothing of where
    // it comes to lie, so it stays near its cell. When nothing moves any more it sleeps, and costs nothing.
    internal sealed class Doll
    {
        private const float Step = 1f / 60f, Gravity = 10f, Slide = 0.30f, LimbSlide = 0.10f, Bounce = 0.22f;
        private const float Tip = 5f, Slip = 16f;     // how hard an upright trunk is tipped over, and how fast knees slide from under it
        private const int Passes = 10, Calm = 24, Longest = 420, Pushed = 170;

        private readonly DollFrame frame;
        private readonly Vector3[] at = new Vector3[DollFrame.Count], was = new Vector3[DollFrame.Count];
        private readonly float[] off = new float[DollFrame.Count];      // how high each point lies when it touches the ground, as it is turned now
        private float left;
        private int calm, steps;

        public bool Asleep { get; private set; }
        public float yaw;               // the way it faced
        public float farthest = 1f;     // cells its middle may go from where it stood
        public int hitTick = -100000;   // the last blow it was pushed by

        // pose: every bone's move from rest, as Motion works it out. going: cells a second it was moving at.
        public Doll(DollFrame frame, Matrix4x4[] pose, Vector3 going)
        {
            this.frame = frame;
            for (int i = 0; i < at.Length; i++)
            {
                at[i] = pose[frame.bone[i]].MultiplyPoint3x4(frame.rest[i]);
            }
            Offs();
            float low = 0f;
            for (int i = 0; i < at.Length; i++)
            {
                low = Mathf.Min(low, at[i].y - off[i]);
            }
            for (int i = 0; i < at.Length; i++)
            {
                at[i].y -= low;         // (hanging from somebody's arms it reaches lower than the ground)
                was[i] = at[i] - going * Step;
            }
        }

        // Where its middle is over the ground, from where it stood.
        public Vector3 Middle
        {
            get { return new Vector3((at[DollFrame.Hips].x + at[DollFrame.Waist].x) * 0.5f, 0f, (at[DollFrame.Hips].z + at[DollFrame.Waist].z) * 0.5f); }
        }

        // A blow: which way it drives the body (level, of length 1), how hard and how far up (cells a second). all: all of it at once, as
        // a blast does; otherwise the feet stay behind. No two the same, by seed.
        public void Push(Vector3 way, float speed, float up, bool all, int seed)
        {
            speed *= frame.plan.push;
            up *= frame.plan.push;
            Vector3 across = new Vector3(way.z, 0f, -way.x);
            float twist = Random(1, seed) * 2f - 1f, aside = (Random(2, seed) * 2f - 1f) * 0.35f;
            // A blast turns it over as well.
            Vector3 whirl = all ? across * ((Random(3, seed) < 0.7f ? 1f : -1f) * Mathf.Lerp(3f, 6.5f, Random(4, seed))) + new Vector3(0f, 5f * twist, 0f) : Vector3.zero;
            for (int i = 0; i < at.Length; i++)
            {
                float high = Mathf.Clamp01(at[i].y / (1.1f * frame.tall)), share = all ? 0.85f + 0.35f * high : Mathf.Lerp(0.08f, 1.1f, high * high * (3f - 2f * high));
                float side = Vector3.Dot(at[i] - at[DollFrame.Waist], across);
                Vector3 v = way * (speed * share * (1f + 1.6f * twist * side)) + across * (aside * speed * share);
                v.y = up * (all ? 0.85f + 0.3f * Random(10 + i, seed) : share);
                v += Vector3.Cross(whirl, at[i] - at[DollFrame.Waist]);
                was[i] -= v * Step;
            }
            Wake();
        }

        public void Wake()
        {
            Asleep = false;
            calm = steps = 0;
        }

        // blocked: whether its middle can't be there (model space); null: it may go anywhere.
        public void Advance(float dt, Func<Vector3, bool> blocked)
        {
            if (Asleep)
            {
                return;
            }
            left = Mathf.Min(left + dt, 6f * Step);
            while (left >= Step && !Asleep)
            {
                left -= Step;
                Once(blocked);
            }
        }

        // All of its fall at once: one that lay there already when it was first seen. It ends over the place it is said to be.
        public void Finish()
        {
            for (int i = 0; i < Longest && !Asleep; i++)
            {
                Once(null);
            }
            Vector3 off = Middle;
            for (int i = 0; i < at.Length; i++)
            {
                at[i] -= off;
                was[i] = at[i];
            }
            Asleep = true;
        }

        private void Once(Func<Vector3, bool> blocked)
        {
            Vector3 before = Middle, over = before.normalized;
            float held = before.magnitude / farthest;
            held = Mathf.Clamp01(held * held * held);           // the farther off, the less it goes on
            // Sitting or kneeling is not lying: what still stands up topples the way it leans. (Not for ever, or it might never lie still.)
            Vector3 trunk = at[DollFrame.Neck] - at[DollFrame.Hips];
            float upright = steps < Pushed ? Mathf.Clamp01((trunk.y / trunk.magnitude - 0.28f) * 4f) : 0f;
            Vector3 lean = at[DollFrame.Neck] - at[DollFrame.Hips];
            lean += (at[DollFrame.Neck] - was[DollFrame.Neck]) * (0.3f / Step);      // (or is thrown)
            lean.y = 0f;
            if (lean.sqrMagnitude < 0.0004f)
            {
                lean = at[DollFrame.Neck] - at[DollFrame.Crown];
                lean.y = 0f;
            }
            lean = lean.normalized * (Tip * frame.tall * upright * Step * Step);
            // Its hips still up on its knees: these slide from under it.
            bool kneels = steps < Pushed && (at[DollFrame.HipL].y + at[DollFrame.HipR].y) * 0.5f > frame.plan.lying - 0.08f;
            float keep = steps < 130 ? 0.996f : steps < 240 ? 0.95f : 0.85f;
            for (int i = 0; i < at.Length; i++)
            {
                Vector3 v = (at[i] - was[i]) * keep;
                was[i] = at[i];
                float out1 = v.x * over.x + v.z * over.z;
                if (out1 > 0f)
                {
                    v -= over * (out1 * held);
                }
                v.y -= Gravity * Step * Step;
                if (i == DollFrame.Neck || i == DollFrame.ShoulderL || i == DollFrame.ShoulderR || i == DollFrame.Crown)
                {
                    v += lean;
                }
                else if (kneels && (i == DollFrame.KneeL || i == DollFrame.KneeR) && at[i].y < frame.plan.lying + frame.plan.knee)
                {
                    Vector3 away = at[i] - at[DollFrame.Waist];
                    away.y = 0f;
                    v += away.normalized * (Slip * Step * Step);
                }
                at[i] += v;
            }
            for (int pass = 0; pass < Passes; pass++)
            {
                for (int i = 0; i < frame.links.Length; i++)
                {
                    ref DollFrame.Link l = ref frame.links[i];
                    Vector3 d = at[l.b] - at[l.a];
                    float far = d.magnitude, to = Mathf.Clamp(far, l.least, l.most);
                    if (far == to || far < 1e-5f)
                    {
                        continue;
                    }
                    float a = frame.light[l.a], b = frame.light[l.b];
                    d *= (far - to) / (far * (a + b));
                    at[l.a] += d * a;
                    at[l.b] -= d * b;
                }
                Joints();
                if ((pass & 3) == 0)
                {
                    Offs();
                }
                for (int i = 0; i < at.Length; i++)
                {
                    if (at[i].y < off[i])
                    {
                        at[i].y = off[i];
                    }
                }
            }
            // Limbs that can't agree with their joints would go on trembling: they are quieted.
            float quiet = Mathf.Clamp01((steps - 170f) / 130f) * 0.93f;
            float most = 0f;
            for (int i = 0; i < at.Length; i++)
            {
                at[i] = Vector3.Lerp(at[i], was[i], quiet);
                if (at[i].y <= off[i] + 1e-4f)
                {
                    float down = at[i].y - was[i].y;
                    float slide = frame.light[i] > 2f ? LimbSlide : Slide;
                    was[i].x = Mathf.Lerp(was[i].x, at[i].x, slide);
                    was[i].z = Mathf.Lerp(was[i].z, at[i].z, slide);
                    was[i].y = down < -1.2f * Step ? at[i].y + down * Bounce : at[i].y;
                }
                most = Mathf.Max(most, (at[i] - was[i]).sqrMagnitude);
            }
            Vector3 now = Middle;
            if (blocked != null && blocked(now) && !blocked(before))
            {
                Vector3 back = before - now;
                for (int i = 0; i < at.Length; i++)
                {
                    Vector3 v = at[i] - was[i];
                    at[i] += back;
                    was[i] = at[i] - new Vector3(-0.1f * v.x, v.y, -0.1f * v.z);
                }
            }
            calm = most < 0.05f * Step * 0.05f * Step ? calm + 1 : 0;
            if (calm >= Calm || ++steps >= Longest)
            {
                Asleep = true;
            }
        }

        // The trunk is not as thick to every side: what it lies on now.
        private void Offs()
        {
            Vector3 rightLow = (at[DollFrame.HipR] - at[DollFrame.HipL]).normalized, rightHigh = (at[DollFrame.ShoulderR] - at[DollFrame.ShoulderL]).normalized;
            Vector3 frontLow = Vector3.Cross(rightLow, at[DollFrame.Waist] - at[DollFrame.Hips]).normalized, frontHigh = Vector3.Cross(rightHigh, at[DollFrame.Neck] - at[DollFrame.Waist]).normalized;
            for (int i = 0; i < off.Length; i++)
            {
                off[i] = frame.radius[i];
                if (DollFrame.Heavy(i))
                {
                    Vector3 r = frame.reach[i];
                    bool below = i <= DollFrame.HipR;
                    float side = (below ? rightLow : rightHigh).y * r.x, face = (below ? frontLow : frontHigh).y, deep = face * (face < 0f ? r.y : r.z), rest = Mathf.Sqrt(Mathf.Max(0f, 1f - face * face)) * r.x;
                    off[i] = Mathf.Max(Mathf.Sqrt(side * side + deep * deep), Mathf.Min(rest, frame.radius[i]));
                }
            }
        }

        // Knees and elbows bend one way only, and thighs go little further back than straight.
        private void Joints()
        {
            Vector3 front = Front(DollFrame.HipL, DollFrame.HipR, (at[DollFrame.HipL] + at[DollFrame.HipR]) * 0.5f, at[DollFrame.Waist]);
            Vector3 breast = Front(DollFrame.ShoulderL, DollFrame.ShoulderR, at[DollFrame.Waist], at[DollFrame.Neck]);
            for (int i = 0; i < 2; i++)
            {
                Hinge(DollFrame.HipL + i, DollFrame.KneeL + i, DollFrame.AnkleL + i, front, 0.02f);
                Hinge(DollFrame.ShoulderL + i, DollFrame.ElbowL + i, DollFrame.WristL + i, -breast, -0.05f);
                float back = Vector3.Dot(at[DollFrame.KneeL + i] - at[DollFrame.HipL + i], front) + 0.10f;
                if (back < 0f)
                {
                    at[DollFrame.KneeL + i] -= front * (back * 0.3f);
                    at[DollFrame.HipL + i] += front * (back * 0.15f);
                }
            }
        }

        private Vector3 Front(int l, int r, Vector3 low, Vector3 high)
        {
            return Vector3.Cross(at[r] - at[l], high - low).normalized;
        }

        private void Hinge(int a, int mid, int b, Vector3 to, float least)
        {
            float off = Vector3.Dot(at[mid] - (at[a] + at[b]) * 0.5f, to) - least;
            if (off < 0f)
            {
                Vector3 d = to * (off * 0.2f);
                at[mid] -= d;
                at[a] += d * 0.5f;
                at[b] += d * 0.5f;
            }
        }

        // Every bone's move from rest with the body lying so. breath: -1..1, for one still alive.
        private void Apply(Matrix4x4[] bones, float breath)
        {
            Vector3 hips = (at[DollFrame.HipL] + at[DollFrame.HipR]) * 0.5f, rests = (frame.rest[DollFrame.HipL] + frame.rest[DollFrame.HipR]) * 0.5f;
            Quaternion low = Turn(at[DollFrame.HipR] - at[DollFrame.HipL], at[DollFrame.Waist] - hips, frame.rest[DollFrame.HipR] - frame.rest[DollFrame.HipL], frame.rest[DollFrame.Waist] - rests);
            Quaternion high = Turn(at[DollFrame.ShoulderR] - at[DollFrame.ShoulderL], at[DollFrame.Neck] - at[DollFrame.Waist], frame.rest[DollFrame.ShoulderR] - frame.rest[DollFrame.ShoulderL], frame.rest[DollFrame.Neck] - frame.rest[DollFrame.Waist])
                * Quaternion.AngleAxis(1.6f * breath, Vector3.right);
            bones[frame.pelvis] = Move(at[DollFrame.Hips], low, frame.joints[frame.pelvis]);
            bones[frame.spine] = Move(bones[frame.pelvis].MultiplyPoint3x4(frame.joints[frame.spine]), Quaternion.Slerp(low, high, 0.5f), frame.joints[frame.spine]);
            bones[frame.chest] = Move(at[DollFrame.Waist], high, frame.joints[frame.chest]);
            Vector3 face = at[DollFrame.Chin] - at[DollFrame.Neck], faceRest = frame.rest[DollFrame.Chin] - frame.rest[DollFrame.Neck];
            Quaternion skull = Quaternion.LookRotation(face, at[DollFrame.Crown] - at[DollFrame.Neck]) * Quaternion.Inverse(Quaternion.LookRotation(faceRest, frame.rest[DollFrame.Crown] - frame.rest[DollFrame.Neck]));
            bones[frame.neck] = Move(at[DollFrame.Neck], Quaternion.Slerp(high, skull, 0.7f), frame.joints[frame.neck]);
            bones[frame.head] = Move(bones[frame.neck].MultiplyPoint3x4(frame.joints[frame.head]), skull, frame.joints[frame.head]);
            for (int i = 0; i < 2; i++)
            {
                Quaternion q = Limb(bones, frame.arm[i], DollFrame.ShoulderL + i, DollFrame.ElbowL + i, high);
                q = Limb(bones, frame.fore[i], DollFrame.ElbowL + i, DollFrame.WristL + i, q);
                Limb(bones, frame.hand[i], DollFrame.WristL + i, DollFrame.TipL + i, q);
                q = Limb(bones, frame.up[i], DollFrame.HipL + i, DollFrame.KneeL + i, low);
                q = Limb(bones, frame.low[i], DollFrame.KneeL + i, DollFrame.AnkleL + i, q);
                q = Limb(bones, frame.foot[i], DollFrame.AnkleL + i, DollFrame.ToeL + i, q);
                if (frame.toe[i] >= 0)
                {
                    bones[frame.toe[i]] = Move(at[DollFrame.ToeL + i], q, frame.joints[frame.toe[i]]);
                }
            }
            for (int i = 0; i < bones.Length; i++)
            {
                Vector3 j = frame.joints[i];
                if (!frame.own[i])
                {
                    bones[i] = bones[frame.parents[i]] * Move(j, frame.loose[i], j);
                }
                if (frame.ends[i] == Vector3.zero)
                {
                    continue;
                }
                // Not into the ground: laid flat on it instead. What is slack sinks down to it as well.
                Vector3 from = bones[i].MultiplyPoint3x4(j), to = bones[i].MultiplyPoint3x4(j + frame.ends[i]);
                if (to.y < Flat || frame.slack[i])
                {
                    Vector3 way = to - from, level = new Vector3(way.x, 0f, way.z);
                    float far = way.magnitude, drop = Mathf.Clamp(Flat - from.y, -far, far);
                    level = level.sqrMagnitude > 1e-6f ? level.normalized : Vector3.forward;
                    Quaternion turned = Quaternion.FromToRotation(way, level * Mathf.Sqrt(Mathf.Max(0f, far * far - drop * drop)) + new Vector3(0f, drop, 0f));
                    bones[i] = Matrix4x4.Translate(from) * Matrix4x4.Rotate(turned) * Matrix4x4.Translate(-from) * bones[i];
                }
            }
        }

        private const float Flat = 0.012f;
        private static Matrix4x4[] stands;

        // The bones of one lying so, or partly (some: 1 .. 0 as it gets up; what is in bones is then its own pose). sizes: by bone, how big
        // it and all on it are, of the model's.
        public void Lie(Matrix4x4[] bones, float[] sizes, float some, float breath)
        {
            some = Mathf.Clamp01(some);
            if (some < 1f)
            {
                if (stands == null || stands.Length < bones.Length)
                {
                    stands = new Matrix4x4[bones.Length];
                }
                Array.Copy(bones, stands, bones.Length);
            }
            Apply(bones, breath);
            for (int i = 0; i < bones.Length; i++)
            {
                if (sizes[i] != 1f)
                {
                    Shrink(bones, i, sizes[i]);
                }
            }
            for (int i = 0; some < 1f && i < bones.Length; i++)
            {
                Vector3 j = frame.joints[i];
                float big = Mathf.Lerp(Big(stands[i]), Big(bones[i]), some);
                bones[i] = Matrix4x4.Translate(Vector3.Lerp(stands[i].MultiplyPoint3x4(j), bones[i].MultiplyPoint3x4(j), some)) * Matrix4x4.Rotate(Quaternion.Slerp(stands[i].rotation, bones[i].rotation, some)) * Matrix4x4.Scale(new Vector3(big, big, big)) * Matrix4x4.Translate(-j);
            }
        }

        private static float Big(in Matrix4x4 m)
        {
            return new Vector3(m.m00, m.m10, m.m20).magnitude;
        }

        // A bone and all on it, drawn in about its joint.
        private void Shrink(Matrix4x4[] bones, int bone, float to)
        {
            Vector3 middle = bones[bone].MultiplyPoint3x4(frame.joints[bone]);
            Matrix4x4 m = Matrix4x4.Translate(middle) * Matrix4x4.Scale(new Vector3(to, to, to)) * Matrix4x4.Translate(-middle);
            for (int i = bone; i < bones.Length; i++)
            {
                int on = i;
                while (on > bone)
                {
                    on = frame.parents[on];
                }
                if (on == bone)
                {
                    bones[i] = m * bones[i];
                }
            }
        }

        private Quaternion Limb(Matrix4x4[] bones, int bone, int from, int to, Quaternion on)
        {
            Quaternion q = Quaternion.FromToRotation(on * (frame.rest[to] - frame.rest[from]), at[to] - at[from]) * on;
            bones[bone] = Move(at[from], q, frame.joints[bone]);
            return q;
        }

        private static Quaternion Turn(Vector3 right, Vector3 up, Vector3 rightRest, Vector3 upRest)
        {
            return Quaternion.LookRotation(Vector3.Cross(right, up), up) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.Cross(rightRest, upRest), upRest));
        }

        private static Matrix4x4 Move(Vector3 to, Quaternion turned, Vector3 from)
        {
            return Matrix4x4.Translate(to) * Matrix4x4.Rotate(turned) * Matrix4x4.Translate(-from);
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
    }
}
