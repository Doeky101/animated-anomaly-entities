using UnityEngine;

namespace AnimatedEntities.Revenant
{
    // A dead revenant's flesh runs off its spine: limbs first, each flattening to a dark film, which then creeps back in under the
    // spine and is gone. All in the model's space, on meshes that are posed already.
    internal static class Melt
    {
        private const float Film = 0.010f;      // how high the film stands

        // The colour of all of it at once, in few enough steps for a material each.
        internal static Color Dark(float done)
        {
            return Color.Lerp(Color.white, new Color(0.34f, 0.16f, 0.18f), Mathf.Round(Mathf.SmoothStep(0f, 1f, (done - 0.12f) / 0.5f) * 12f) / 12f);
        }

        // done: 0 whole .. 1 gone. low, high: the ends of its trunk as it lies; to: how far these have been carried off by now.
        internal static void Apply(float done, Vector3[] rest, int count, int[] extra, Vector3[] at, Vector3[] normal, Vector3[] shell, Color32[] colours, Vector3 low, Vector3 high, Vector3 to, float time)
        {
            low.y = high.y = 0f;
            Vector3 along = high - low;
            float length = Mathf.Max(1e-4f, along.sqrMagnitude);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = at[i], r = rest[i];
                float on = Mathf.Clamp01(((p.x - low.x) * along.x + (p.z - low.z) * along.z) / length);
                Vector3 axis = low + along * on, off = new Vector3(p.x - axis.x, 0f, p.z - axis.z);
                float far = Mathf.Clamp01(off.magnitude / 0.75f);
                float patch = 0.5f + 0.25f * (Mathf.Sin(r.x * 23f + r.y * 9f) + Mathf.Sin(r.y * 17f - r.z * 21f + 1.7f));
                float runs = Mathf.SmoothStep(0f, 1f, (done - 0.24f * (1f - far) - 0.18f * patch) / 0.32f);
                float drawn = Mathf.SmoothStep(0f, 1f, (done - 0.50f - 0.12f * patch) / 0.36f);
                if (runs <= 0f)
                {
                    continue;
                }
                float heaves = runs * (1f - runs) * 0.05f * Mathf.Sin(time * 7f + r.y * 15f + r.x * 11f);
                Vector3 q = axis + off * ((1f + 0.22f * runs) * (1f - 0.93f * drawn)) + to * drawn;
                q.y = Mathf.Max(0.002f, Mathf.Lerp(p.y, Film + 0.04f * p.y, runs) * (1f - 0.7f * drawn) + heaves * p.y * 4f);
                Vector3 line = (shell[i] - p) * (1f - 0.75f * runs);
                at[i] = q;
                shell[i] = q + line;
                normal[i] = Vector3.Lerp(normal[i], Vector3.up, runs * 0.8f).normalized;
                Color32 c = colours[i];
                colours[i] = new Color32((byte)(c.r * (1f - 0.66f * runs)), (byte)(c.g * (1f - 0.84f * runs)), (byte)(c.b * (1f - 0.82f * runs)), c.a);
            }
            for (int i = 0; extra != null && i < extra.Length; i++)
            {
                int v = extra[i];
                Color32 c = colours[count + i];
                float dark = shell[v] == at[v] ? 1f : Mathf.Clamp01(done * 1.5f);
                at[count + i] = at[v];
                normal[count + i] = normal[v];
                colours[count + i] = new Color32((byte)(c.r * (1f - 0.66f * dark)), (byte)(c.g * (1f - 0.84f * dark)), (byte)(c.b * (1f - 0.82f * dark)), c.a);
            }
        }
    }
}
