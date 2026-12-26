using UnityEngine;

namespace AnimatedEntities.Devourer
{
    // The devourer: one long muscle round a stomach. It pulls itself along on two long arms with its body snaking behind, leaps
    // stretched out with its mouth torn open, and lies heavy once it has swallowed somebody, who can be seen struggling in there.
    public sealed partial class Motion
    {
        public const float Scale = 1.0f, HalfWidth = 0.8f, HalfDeep = 1.3f, Tall = 1.5f, StumpSize = 0.14f, WoundSize = 1.7f, Shadow = 2.5f;
        public static readonly int[] Shooters = { };
        public static readonly bool Topples = false, Fixed = false;
        private const float WalkReach = 0.24f, RunReach = 0.40f, WalkDuty = 0.64f, RunDuty = 0.50f, WalkLift = 0.12f, RunLift = 0.22f;
        private readonly int[] tail = new int[4];
        private int[] held;
        private Vector3[] outward;
        private bool loaded;        // the body with somebody in it
        private int chest, neck, head, jawU, jawL, belly;

        partial void Setup()
        {
            chest = model.Bone("chest"); neck = model.Bone("neck"); head = model.Bone("head"); jawU = model.Bone("jawU"); jawL = model.Bone("jawL"); belly = model.Bone("belly");
            for (int i = 0; i < 4; i++) { tail[i] = model.Bone("t" + (i + 1)); }
            loaded = model.names.Contains("vic3");
            held = new int[loaded ? 6 : 3];
            outward = new Vector3[held.Length];
            for (int i = 0; i < held.Length; i++)
            {
                held[i] = model.Bone("vic" + i);
                outward[i] = loaded ? (model.joints[held[i]] - model.joints[belly]).normalized : Vector3.left;
            }
            float[] at = { 0f, 0.5f, 0.42f, 0.92f };
            for (int i = 0; i < legs.Length; i++) { legs[i].at = at[i]; }
            float[] fat = { 0.36f, 0.22f, 0.12f, 0.05f };
            for (int i = 0; i < 3; i++) { end[tail[i]] = model.joints[tail[i + 1]]; thick[tail[i]] = fat[i + 1]; }
            end[tail[3]] = new Vector3(0.74f, 0.11f, -1.36f); thick[tail[3]] = 0.05f;
        }

        private static bool LegLost(in State s, int leg)
        {
            return leg == 0 && s.noLegL || leg == 1 && s.noLegR;
        }

        public static string[] WoundBones(int area)
        {
            switch (area)
            {
                case State.Head: return new[] { "neck", "head", "jawU" };
                case State.LegL: return new[] { "leg0" };
                case State.LegR: return new[] { "leg1" };
            }
            return new[] { "body", "chest", "t1", "t2", "belly" };
        }

        public static string StumpBone(int area)
        {
            return area == State.LegL ? "leg0low" : area == State.LegR ? "leg1low" : null;
        }

        private void Act(in State s, Build build, float t, float g, float up, float fit)
        {
            float p = s.phase, wake = 1f - s.huddle, wet = s.live * (1f - 0.6f * s.kneel), still = s.live * (1f - g) * up, full = s.full, fly = s.jump;
            float breath = Mathf.Sin(t * Mathf.Lerp(1.3f, 2.6f, s.rage)) * s.live, any = Mathf.Max(s.hitL, s.hitR), ready = Mathf.Max(s.backL, s.backR);

            // Swallowed: it lies low over its load and rocks with it.
            float heavy = full * up;
            move.y += (0.02f * breath + 0.035f * Mathf.Sin(2f * p) * g - 0.03f * g * s.run + 0.05f * ready - 0.05f * Mathf.Max(any, s.butt)) * up - 0.02f * heavy - 0.05f * s.huddle * up;
            move.z += (0.05f * Mathf.Sin(2f * p - 0.4f) * g + 0.16f * s.butt + 0.05f * any) * up;
            tilt += new Vector3(2f * Mathf.Sin(2f * p) * g, 4f * Mathf.Sin(p) * g, 4f * Mathf.Sin(p + 0.4f) * g) + new Vector3(0f, 0f, 2.6f * Mathf.Sin(t * 2.4f) + 1.3f * Mathf.Sin(t * 5.1f)) * (heavy * s.live);

            // Its body swims after its arms.
            turn[chest] += new Vector3(1.5f * breath, 5f * Mathf.Sin(p - 0.3f) * g + 2f * Mathf.Sin(t * 0.6f) * still, 0f);
            turn[neck] += new Vector3(2f * Mathf.Sin(t * 0.8f) * still - 5f * s.rage * up, 6f * Mathf.Sin(p + 0.4f) * g + 3f * Mathf.Sin(t * 0.52f + 1f) * still + s.look * 0.35f, 0f);
            turn[head] += new Vector3(2f * Mathf.Sin(2f * p - 0.6f) * g + 5f * Snap(t * 0.55f, s.seed + 3) * still * wake, s.look * 0.35f + 7f * Snap(t * 0.7f, s.seed + 4) * still * wake, 5f * Mathf.Sin(t * 0.47f) * still);
            for (int i = 0; i < 4; i++)
            {
                turn[tail[i]].y += (5f + 3f * i) * Mathf.Sin(p - 0.9f - 0.7f * i) * g + (2f + 2.5f * i) * Mathf.Sin(t * 0.7f - 0.6f * i) * wet * Mathf.Lerp(0.4f, 1f, wake) + 7f * s.rage * Mathf.Sin(t * 3.1f - 0.8f * i) * (i > 1 ? wet : 0f);
            }

            // The mouth: never quite shut; gaping when it smells somebody, torn wide in the leap, shut altogether on what it swallowed.
            float open = 0.42f + 0.05f * breath + 0.10f * Mathf.Max(0f, Mathf.Sin(t * 0.9f)) * s.live + 0.34f * s.rage * (0.7f + 0.3f * Mathf.Sin(t * 2.2f)) + 0.5f * s.back[2] - 0.55f * s.butt + 0.25f * s.flinch + 0.2f * fit;
            open = Mathf.Lerp(open, 0.18f, s.huddle);
            open = Mathf.Lerp(open, 0f, full);
            open = Mathf.Lerp(open, 1.15f, fly * (1f - full));
            open = Mathf.Lerp(open, 0.5f * (1f - full), s.kneel);
            float shut = 1f - open;                        // the model at rest has it wide open
            turn[jawU].x += Mathf.Lerp(30f, 42f, full) * shut;      // lip on lip with somebody in its stomach, else its teeth just meet
            turn[jawL].x += Mathf.Lerp(-33f, -45f, full) * shut;
            turn[jawU].z += 2f * Mathf.Sin(t * 13f) * s.rage * s.live * (1f - full);
            turn[jawL].y += (4f * Mathf.Sin(t * 1.7f) * (0.4f + s.rage) * (1f - full) + 1.2f * Mathf.Sin(t * 4.8f) * full) * s.live;

            // Its stomach: slack, or stretched round somebody who has not given up.
            float squirm = full * s.live, kick = Mathf.Max(0f, Snap(t * 1.9f, s.seed + 20));
if (!loaded)
            {
                // Nobody in there: it hangs slack.
                stretch[belly] = Vector3.one * (0.90f + 0.02f * breath);
                for (int i = 0; i < held.Length; i++)
                {
                    stretch[held[i]] = Vector3.one * 0.10f;
                    shift[held[i]].x += 0.17f;
                }
            }
            else
            {
                // It swells up when it has swallowed and empties again after; in between it is kicked from inside.
                float round = full * full * (3f - 2f * full);
                round += 0.10f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(full)) * s.live;
                stretch[belly] = Vector3.one * Mathf.Lerp(0.66f, 1f, round) + new Vector3(0.016f * Mathf.Sin(t * 5.3f) + 0.03f * kick, 0.014f * breath, 0.016f * Mathf.Sin(t * 4.1f + 1f)) * squirm;
                turn[belly] += new Vector3(2.5f * Mathf.Sin(t * 2.9f), 0f, 3.5f * Mathf.Sin(t * 3.7f)) * squirm;
                for (int i = 0; i < held.Length; i++)
                {
                    float push = Mathf.Max(0f, Snap(t * (1.2f + 0.22f * i), s.seed + 40 + i)) * squirm;
                    stretch[held[i]] = Vector3.one * Mathf.Lerp(0.35f, 1f + 0.08f * push, round);
                    shift[held[i]] += outward[i] * (0.055f * push - 0.03f * squirm - 0.10f * (1f - round)) + new Vector3(0.03f * Mathf.Sin(t * 1.5f + i * 1.3f), 0.025f * Mathf.Sin(t * 1.7f + i * 2f), 0.035f * Mathf.Sin(t * 1.3f + i)) * squirm;
                    turn[held[i]] += new Vector3(7f * Mathf.Sin(t * 2.1f + i), 6f * Mathf.Sin(t * 1.6f + i), 8f * Mathf.Sin(t * 1.9f + i * 2f)) * squirm;
                }
            }

            // Striking with an arm, or with the whole head.
            turn[neck].x += (-14f * s.back[2] + 13f * s.butt) * up; turn[head].x += (-12f * s.back[2] + 8f * s.butt) * up;
            turn[chest].y += (s.hitL - s.hitR) * 9f * up; tilt.z += (s.backR - s.backL) * 5f * up;
            tilt += new Vector3(-2f, 0f, 4f * Mathf.Sin(t * 21f)) * (s.flinch * up);
            turn[neck].x += 12f * s.huddle * up; turn[head].x += 8f * s.huddle * up;

            // Down: it goes over on its side and lies there gaping; chained it bucks.
            float down = s.kneel * s.kneel * (3f - 2f * s.kneel);
            tilt.z += (loaded ? 26f : 52f) * down * (1f - s.hang) + 14f * Mathf.Sin(t * 3.3f) * fit; move.y += (loaded ? 0.12f * full : -0.03f) * down;
            turn[neck] += new Vector3(12f, -10f, 0f) * down; turn[head] += new Vector3(8f, -6f, 0f) * down;
            turn[neck].y += 16f * Mathf.Sin(t * 4.1f) * fit; turn[head].y += 12f * Mathf.Sin(t * 5.3f) * fit;
            for (int i = 0; i < 4; i++) { turn[tail[i]].y += 9f * down + 12f * Mathf.Sin(t * 4.4f - i) * fit; }

            // The leap: stretched to its full length, arms trailing, and gathered in again to land.
            if (fly > 0f)
            {
                tilt.x += -14f * fly; move.y += 0.10f * fly;
                turn[neck].x += -6f * fly; turn[tail[0]].x += -10f * fly; turn[tail[1]].x += -12f * fly; turn[tail[2]].x += -8f * fly;
            }

            for (int i = 0; i < legs.Length; i++)
            {
                float o = Mathf.Sign(legs[i].c.x);
                slack[i] = Mathf.Max(down, 0.8f * s.held);
                if (i < 2)
                {
                    float back = i == 0 ? s.backL : s.backR, hit = i == 0 ? s.hitL : s.hitR;
                    foot[i] += (new Vector3(o * 0.16f, 0.60f, -0.10f) * back + new Vector3(-o * 0.34f, 0.16f + 0.7f * hit * (1f - hit), 0.34f) * hit) * up;
                    foot[i] += new Vector3(o * 0.06f, 0f, -0.12f) * heavy + new Vector3(o * 0.02f, 0f, -0.10f) * (s.huddle * up);
                    foot[i] += new Vector3(0f, 0.05f * Mathf.Max(0f, Snap(t * 0.8f, s.seed + 60 + i) - 0.5f) * 2f, 0f) * still * wake;
                    foot[i] += new Vector3(o * 0.14f, 0.62f, -1.15f) * fly;
                    foot[i] += new Vector3(o * (i == 0 ? 0.02f : 0.12f), 0.02f, 0.10f) * down;
                }
                else
                {
                    foot[i] += new Vector3(0f, 0.34f, -0.42f) * fly;
                }
                foot[i] += new Vector3(o * 0.06f * Mathf.Sin(t * 4.7f + i), 0.13f * Mathf.Max(0f, Mathf.Sin(t * 5.1f + i * 1.7f)), 0f) * fit;
            }
        }
    }
}
