using System.Collections.Generic;
using UnityEngine;

namespace GnomesDay.World
{
    // Small procedural mesh kit for the generated world (prototype shapes, vertex-coloured for the Clay shader).
    public static class WMesh
    {
        public sealed class Builder
        {
            public readonly List<Vector3> v = new();
            public readonly List<Color> c = new();
            public readonly List<int> t = new();

            public int Add(Vector3 p, Color col) { v.Add(p); c.Add(col); return v.Count - 1; }
            public void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }
            public void Quad(int a, int b, int d, int e) { Tri(a, b, d); Tri(a, d, e); }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
                m.RecalculateNormals(); m.RecalculateBounds();
                return m;
            }
        }

        // Tapered tube along points (trunks, stems, roots, posts). Rings of `seg` vertices, closed ends.
        public static void Tube(Builder b, IList<Vector3> pts, IList<float> radii, Color col, int seg = 8, float wobble = 0f, int seed = 0)
        {
            int start = b.v.Count;
            Vector3 up = Vector3.up;
            Vector3 n0 = Vector3.right;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 dir = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 n = Vector3.ProjectOnPlane(n0, dir);
                if (n.sqrMagnitude < 1e-4f) n = Vector3.ProjectOnPlane(Vector3.forward, dir);
                n.Normalize(); n0 = n;
                Vector3 bn = Vector3.Cross(dir, n);
                for (int k = 0; k < seg; k++)
                {
                    float a = k * Mathf.PI * 2 / seg;
                    float r = radii[i] * (1 + wobble * (Mathf.PerlinNoise(seed + k * .7f, i * .9f) - .5f));
                    b.Add(pts[i] + (n * Mathf.Cos(a) + bn * Mathf.Sin(a)) * r, col);
                }
            }
            for (int i = 0; i < pts.Count - 1; i++)
                for (int k = 0; k < seg; k++)
                {
                    int k2 = (k + 1) % seg;
                    b.Quad(start + i * seg + k, start + (i + 1) * seg + k, start + (i + 1) * seg + k2, start + i * seg + k2);
                }
            int c0 = b.Add(pts[0], col), c1 = b.Add(pts[pts.Count - 1], col);
            int last = start + (pts.Count - 1) * seg;
            for (int k = 0; k < seg; k++)
            {
                int k2 = (k + 1) % seg;
                b.Tri(c0, start + k2, start + k);
                b.Tri(c1, last + k, last + k2);
            }
        }

        // Lumpy ball (canopy clumps, bushes, boulders): a subdivided octahedron pushed out by noise.
        public static void Blob(Builder b, Vector3 center, Vector3 radius, Color col, Color col2, float lump, int seed, int detail = 3)
        {
            var dirs = new List<Vector3> { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            var faces = new List<int[]> { new[] { 2, 0, 4 }, new[] { 2, 4, 1 }, new[] { 2, 1, 5 }, new[] { 2, 5, 0 }, new[] { 3, 4, 0 }, new[] { 3, 1, 4 }, new[] { 3, 5, 1 }, new[] { 3, 0, 5 } };
            var cache = new Dictionary<long, int>();
            for (int d = 0; d < detail; d++)
            {
                var nf = new List<int[]>();
                foreach (var f in faces)
                {
                    int Mid(int a, int c)
                    {
                        long key = a < c ? ((long)a << 32) | (uint)c : ((long)c << 32) | (uint)a;
                        if (cache.TryGetValue(key, out int m)) return m;
                        dirs.Add((dirs[a] + dirs[c]).normalized);
                        cache[key] = dirs.Count - 1;
                        return dirs.Count - 1;
                    }
                    int ab = Mid(f[0], f[1]), bc = Mid(f[1], f[2]), ca = Mid(f[2], f[0]);
                    nf.Add(new[] { f[0], ab, ca }); nf.Add(new[] { ab, f[1], bc }); nf.Add(new[] { ca, bc, f[2] }); nf.Add(new[] { ab, bc, ca });
                }
                faces = nf;
            }
            int start = b.v.Count;
            foreach (var dd in dirs)
            {
                float n = Mathf.PerlinNoise(seed * .37f + dd.x * 1.7f + 10, dd.z * 1.7f + dd.y * 1.3f + 10);
                float n2 = Mathf.PerlinNoise(seed * .11f + dd.x * 4f + 30, dd.y * 4f + dd.z * 3f + 30);
                float s = 1 + lump * (n - .5f) + lump * .4f * (n2 - .5f);
                Vector3 p = center + Vector3.Scale(dd * s, radius);
                b.Add(p, Color.Lerp(col, col2, Mathf.Clamp01(dd.y * .5f + .5f + (n2 - .5f) * .5f)));
            }
            foreach (var f in faces) b.Tri(start + f[0], start + f[1], start + f[2]);
        }

        // Rounded box (planks, posts): 8 corners, flat sides; good enough for prototype props.
        public static void Box(Builder b, Matrix4x4 m, Vector3 size, Color col)
        {
            Vector3 h = size * .5f;
            Vector3[] p =
            {
                new(-h.x, -h.y, -h.z), new(h.x, -h.y, -h.z), new(h.x, h.y, -h.z), new(-h.x, h.y, -h.z),
                new(-h.x, -h.y, h.z), new(h.x, -h.y, h.z), new(h.x, h.y, h.z), new(-h.x, h.y, h.z),
            };
            int[][] f = { new[] { 0, 3, 2, 1 }, new[] { 4, 5, 6, 7 }, new[] { 0, 4, 7, 3 }, new[] { 1, 2, 6, 5 }, new[] { 3, 7, 6, 2 }, new[] { 0, 1, 5, 4 } };
            foreach (var q in f)
            {
                int s = b.v.Count;
                for (int i = 0; i < 4; i++) b.Add(m.MultiplyPoint3x4(p[q[i]]), col);
                b.Quad(s, s + 1, s + 2, s + 3);
            }
        }

        // Mushroom cap / island top: domed disk with a rim; `under` adds the gill side.
        public static void Cap(Builder b, Vector3 center, float r, float dome, float thick, Color top, Color rim, Color under, int seed, int seg = 20)
        {
            int rings = 5;
            int start = b.v.Count;
            int apex = b.Add(center + Vector3.up * dome, top);
            for (int i = 1; i <= rings; i++)
            {
                float t = i / (float)rings;
                for (int k = 0; k < seg; k++)
                {
                    float a = k * Mathf.PI * 2 / seg;
                    float rr = r * t * (1 + .06f * (Mathf.PerlinNoise(seed + k * .5f, i) - .5f));
                    float y = dome * (1 - t * t);
                    b.Add(center + new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), Color.Lerp(top, rim, t * t));
                }
            }
            for (int k = 0; k < seg; k++) b.Tri(apex, start + 1 + (k + 1) % seg, start + 1 + k);
            for (int i = 0; i < rings - 1; i++)
                for (int k = 0; k < seg; k++)
                {
                    int a0 = start + 1 + i * seg + k, a1 = start + 1 + i * seg + (k + 1) % seg;
                    int b0 = a0 + seg, b1 = a1 + seg;
                    b.Quad(a0, a1, b1, b0);
                }
            // underside
            int rimStart = start + 1 + (rings - 1) * seg;
            int us = b.v.Count;
            for (int k = 0; k < seg; k++)
            {
                float a = k * Mathf.PI * 2 / seg;
                b.Add(center + new Vector3(Mathf.Cos(a) * r * .97f, -thick, Mathf.Sin(a) * r * .97f), under);
            }
            int uc = b.Add(center + Vector3.down * thick * 1.3f, under);
            for (int k = 0; k < seg; k++)
            {
                int k2 = (k + 1) % seg;
                b.Quad(rimStart + k, rimStart + k2, us + k2, us + k);
                b.Tri(uc, us + k, us + k2);
            }
        }

        public static GameObject Object(string name, Mesh mesh, Material mat, Transform parent, bool collide, bool convex = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collide)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.convex = convex;
                mc.sharedMesh = mesh;
            }
            return go;
        }
    }
}
