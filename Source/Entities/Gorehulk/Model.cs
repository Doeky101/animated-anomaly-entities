using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace AnimatedEntities.Gorehulk
{
    // One of the gorehulk's models at rest (Models/near.txt and far.txt, written by make_gorehulk.py): the bones, and each
    // vertex's place, normal, colour, texture place and bone weights. Figure space: cells, +y up, +z the way it faces.
    public sealed class HulkModel
    {
        public const int PerVertex = 4;

        public readonly List<string> names = new List<string>();
        public readonly List<int> parents = new List<int>();
        public readonly List<Vector3> joints = new List<Vector3>();
        public Vector3[] rest, normals;
        public Color[] colours;
        public Vector2[] uvs;
        public bool[] outlined;
        public int[] bones;      // PerVertex a vertex, -1 for none; the heaviest first
        public float[] weights;
        public int[] triangles;
        // Its spines: where each is rooted and in which cluster (0 the chest, 1 and 2 the shoulders, 3 elsewhere); and for each
        // vertex the spine it is of (-1: none) and where it is with that spine on end (rest: lying back).
        public readonly List<Vector3> roots = new List<Vector3>();
        public readonly List<int> clusters = new List<int>();
        public int[] spineOf;
        public Vector3[] onEnd;
        public int flesh;          // vertices before the first spine's

        public int Bone(string name)
        {
            int i = names.IndexOf(name);
            if (i < 0)
            {
                throw new InvalidDataException("The gorehulk's model has no bone " + name);
            }
            return i;
        }

        public static HulkModel Load(string path)
        {
            HulkModel m = new HulkModel();
            List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<Vector2> uv = new List<Vector2>();
            List<bool> line = new List<bool>();
            List<int> b = new List<int>(), t = new List<int>();
            List<float> w = new List<float>();
            List<int> spine = new List<int>();
            List<Vector3> end = new List<Vector3>();
            foreach (string text in File.ReadLines(path))
            {
                string[] p = text.Split(' ');
                if (p[0] == "b")
                {
                    m.names.Add(p[1]);
                    m.parents.Add(I(p[2]));
                    m.joints.Add(new Vector3(F(p[3]), F(p[4]), F(p[5])));
                }
                else if (p[0] == "v")
                {
                    v.Add(new Vector3(F(p[1]), F(p[2]), F(p[3])));
                    n.Add(new Vector3(F(p[4]), F(p[5]), F(p[6])));
                    c.Add(new Color(F(p[7]), F(p[8]), F(p[9]), 1f));
                    uv.Add(new Vector2(F(p[10]), F(p[11])));
                    line.Add(p[12] == "1");
                    spine.Add(-1);
                    end.Add(Vector3.zero);
                    for (int k = 0; k < PerVertex; k++)
                    {
                        int at = 13 + 2 * k;
                        b.Add(at + 1 < p.Length ? I(p[at]) : -1);
                        w.Add(at + 1 < p.Length ? F(p[at + 1]) : 0f);
                    }
                }
                else if (p[0] == "s")
                {
                    m.roots.Add(new Vector3(F(p[1]), F(p[2]), F(p[3])));
                    m.clusters.Add(I(p[4]));
                }
                else if (p[0] == "e")
                {
                    spine[spine.Count - 1] = I(p[1]);
                    end[end.Count - 1] = new Vector3(F(p[2]), F(p[3]), F(p[4]));
                }
                else if (p[0] == "t")
                {
                    t.Add(I(p[1])); t.Add(I(p[2])); t.Add(I(p[3]));
                }
            }
            m.rest = v.ToArray(); m.normals = n.ToArray(); m.colours = c.ToArray(); m.uvs = uv.ToArray(); m.outlined = line.ToArray();
            m.bones = b.ToArray(); m.weights = w.ToArray(); m.triangles = t.ToArray();
            m.spineOf = spine.ToArray(); m.onEnd = end.ToArray();
            m.flesh = spine.FindIndex(k => k >= 0);
            if (m.flesh < 0)
            {
                m.flesh = spine.Count;
            }
            return m;
        }

        private static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

        private static int I(string s) { return int.Parse(s, CultureInfo.InvariantCulture); }

        // Sets the spines' vertices in from (rest places): each as long as length says (0..1), raised by raise (0 lying back .. 1 on end).
        public void Bristle(Vector3[] from, float[] length, float raise)
        {
            for (int i = flesh; i < from.Length; i++)
            {
                int k = spineOf[i];
                Vector3 root = roots[k];
                float up = Mathf.Clamp01(raise * (1.25f - 0.5f * ((k * 37 & 63) / 63f))), l = length[k];
                from[i] = root + (rest[i] + (onEnd[i] - rest[i]) * up - root) * l;
            }
        }

        // Moves every vertex by its bones. from: the rest places (a wounded one's are dented). shell: width cells out along the
        // normals, for the outline. extra: vertices drawn a second time (the wounds' own corners), put after the model's.
        // mirrored: left for right (its faces must be wound the other way).
        public void Skin(Matrix4x4[] pose, float width, Vector3[] from, int[] extra, Vector3[] at, Vector3[] normal, Vector3[] shell, bool mirrored)
        {
            int count = rest.Length;
            float side = mirrored ? -1f : 1f;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = from[i], n = normals[i];
                float x = 0f, y = 0f, z = 0f, nx = 0f, ny = 0f, nz = 0f;
                for (int k = i * PerVertex, end = k + PerVertex; k < end && bones[k] >= 0; k++)
                {
                    ref Matrix4x4 m = ref pose[bones[k]];
                    float w = weights[k];
                    x += w * (m.m00 * p.x + m.m01 * p.y + m.m02 * p.z + m.m03);
                    y += w * (m.m10 * p.x + m.m11 * p.y + m.m12 * p.z + m.m13);
                    z += w * (m.m20 * p.x + m.m21 * p.y + m.m22 * p.z + m.m23);
                    nx += w * (m.m00 * n.x + m.m01 * n.y + m.m02 * n.z);
                    ny += w * (m.m10 * n.x + m.m11 * n.y + m.m12 * n.z);
                    nz += w * (m.m20 * n.x + m.m21 * n.y + m.m22 * n.z);
                }
                float l = nx * nx + ny * ny + nz * nz;
                l = l > 1e-12f ? 1f / Mathf.Sqrt(l) : 0f;
                nx *= l * side; ny *= l; nz *= l;
                x *= side;
                at[i] = new Vector3(x, y, z);
                normal[i] = new Vector3(nx, ny, nz);
                shell[i] = new Vector3(x + nx * width, y + ny * width, z + nz * width);
            }
            for (int i = 0; extra != null && i < extra.Length; i++)
            {
                at[count + i] = at[extra[i]];
                normal[count + i] = normal[extra[i]];
            }
        }
    }
}
