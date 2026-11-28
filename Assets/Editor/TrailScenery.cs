using UnityEngine;
using System.Collections.Generic;

namespace GnomesDay.Editor
{
    public static partial class TrailBuilder
    {
        private static void LeafCanopy(Transform parent, Vector3 center, Vector3 size, Material material, int seed)
        {
            const int rings = 14, slices = 34;
            var points = new List<Vector3>();
            var triangles = new List<int>();
            var paints = new List<Color>();
            for (int r = 0; r <= rings; r++)
            {
                float latitude = Mathf.Lerp(-Mathf.PI * .499f, Mathf.PI * .499f, r / (float)rings);
                float h = Mathf.Sin(latitude);
                for (int j = 0; j < slices; j++)
                {
                    float a = j * Mathf.PI * 2 / slices;
                    var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(latitude), h, Mathf.Sin(a) * Mathf.Cos(latitude));
                    float n = Mathf.PerlinNoise(d.x * 4.3f + seed, d.z * 3.86f + d.y * 2.35f);
                    float lobe = .5f + (n - .5f) * .16f + .055f * Mathf.Sin(a * 5 + latitude * 4 + seed) * Mathf.Cos(latitude);
                    points.Add(Vector3.Scale(d * lobe, size));
                    float v = Mathf.Lerp(.68f, 1.12f, Mathf.InverseLerp(-1, 1, h)) + (n - .5f) * .17f;
                    paints.Add(new Color(v, v * .985f, v * .91f, 1));
                    if (r == rings) continue;
                    int i = r * slices + j;
                    int next = r * slices + (j + 1) % slices;
                    triangles.AddRange(new[] { i, i + slices, next, next, i + slices, next + slices });
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(points);
            mesh.SetColors(paints);
            mesh.SetTriangles(triangles, 0);
            MeshObject("Great Oak / layered foliage", parent, center, mesh, material);
        }

        private static void DressForestFloor(Transform parent, bool oak, bool tableau = false)
        {
            Material moss = Clay("Moss blades", "526444", .07f, 33);
            Material fern = Clay("Cool undergrowth", "456151", .11f, 31);
            Material tips = Clay("Harvest tips", "87764C", .07f, 34);
            var random = new System.Random(tableau ? 960 : oak ? 629 : 432);
            float Noise() => (float)random.NextDouble();
            var group = new GameObject("Forest floor / texture and silhouette").transform;
            group.SetParent(parent, false);
            for (int patch = 0; patch < 12; patch++)
            {
                var vertices = new List<Vector3>();
                var color = new List<Color>();
                var faces = new List<int>();
                var highlights = new List<int>();
                for (int i = 0; i < (tableau ? 54 : 92); i++)
                {
                    float x = -10 + Noise() * 20;
                    float z = tableau ? -3.7f + Noise() * 11f : -12f + Noise() * 30f;
                    if (tableau)
                    {
                        x *= .63f;
                        if (Mathf.Abs(x - Mathf.Sin(z * .56f) * .9f) < 1.2f || x > 2.6f && z > 1.8f) continue;
                    }
                    else
                    {
                        if (Mathf.Abs(x - PathCenter(z)) < 1.46f + Noise() * .48f) continue;
                        if (oak && z > 4.3f && z < 8.2f && Mathf.Abs(x) < 8) continue;
                    }
                    float y = tableau ? -.015f : (oak ? HeartwoodHeight(x, z) : Height(x, z)) - .015f;
                    Vector3 center = new Vector3(x, y, z);
                    bool rush = Noise() > .89f;
                    float cluster = (rush ? .24f : .12f) + Noise() * .12f;
                    for (int b = 0; b < (rush ? 7 : 5); b++)
                    {
                        float angle = Noise() * Mathf.PI * 2;
                        Vector3 along = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                        Vector3 across = Vector3.Cross(Vector3.up, along);
                        Vector3 p = center + along * Noise() * cluster;
                        float height = (.12f + Noise() * .21f) * (rush ? 1.54f : 1f);
                        float width = (rush ? .026f : .018f) * (.7f + Noise() * .9f);
                        Vector3 mid = p + Vector3.up * height * .57f + along * height * .19f;
                        int at = vertices.Count;
                        vertices.Add(p - across * width);
                        vertices.Add(p + across * width);
                        vertices.Add(mid - across * width * .65f);
                        vertices.Add(mid + across * width * .65f);
                        vertices.Add(p + Vector3.up * height + along * height * .56f);
                        float tint = .78f + Noise() * .23f;
                        color.Add(new Color(.56f * tint, .54f * tint, .53f * tint, 1));
                        color.Add(color[at]);
                        color.Add(new Color(.86f * tint, .91f * tint, .79f * tint, 1));
                        color.Add(color[at + 2]);
                        color.Add(new Color(1.14f * tint, 1.10f * tint, .92f * tint, 1));
                        (rush && b % 3 == 0 ? highlights : faces).AddRange(new[] { at, at + 1, at + 2, at + 1, at + 3, at + 2, at + 2, at + 3, at + 4 });
                    }
                }
                if (vertices.Count == 0) continue;
                var mesh = new Mesh();
                mesh.SetVertices(vertices);
                mesh.SetColors(color);
                mesh.subMeshCount = 2;
                mesh.SetTriangles(faces, 0);
                mesh.SetTriangles(highlights, 1);
                Transform chunk = MeshObject("Forest floor / batched undergrowth", group, Vector3.zero, mesh,
                    patch % 3 == 0 ? fern : moss, tips);
                var renderer = chunk.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
