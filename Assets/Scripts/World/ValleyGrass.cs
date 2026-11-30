using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GnomesDay.World
{
    // Grass and flower clumps around the camera, drawn with GPU instancing (Graphics.RenderMeshInstanced) and the
    // Gnomes Day Foliage material, so they sway in the wind. Placement is deterministic per 24 m chunk: random points
    // (seeded by the chunk) kept where the terrain is gently sloped and its splat map is grass (layers 0 and 1), flowers in
    // noise patches. Chunks are built on demand within `radius` of the camera and cached.
    // (Unity's terrain detail meshes did not draw reliably with these meshes in URP player builds.)
    public sealed class ValleyGrass : MonoBehaviour
    {
        public Mesh[] grassMeshes, flowerMeshes;
        public Material grassMaterial, flowerMaterial;
        public float[] grassHeights, flowerHeights;      // mesh bounds heights
        public float radius = 60f, chunk = 24f, grassDensity = .9f, flowerDensity = .08f;
        public float grassSize = .55f, flowerSize = .42f;  // target heights in metres
        public int seed = 2026;

        private struct Batch { public Mesh mesh; public Material material; public Matrix4x4[] matrices; }
        private readonly Dictionary<Vector2Int, List<Batch>> cache = new();
        private Terrain[] terrains;
        private float[][,,] splats;
        private RenderParams grassParams, flowerParams;
        public int DrawnInstances { get; private set; }

        private void Start()
        {
            terrains = Terrain.activeTerrains;
            splats = new float[terrains.Length][,,];
            for (int i = 0; i < terrains.Length; i++)
            {
                var d = terrains[i].terrainData;
                splats[i] = d.GetAlphamaps(0, 0, d.alphamapWidth, d.alphamapHeight);
            }
            grassParams = new RenderParams(grassMaterial) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = gameObject.layer };
            flowerParams = new RenderParams(flowerMaterial ? flowerMaterial : grassMaterial) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = gameObject.layer };
        }

        private void Update()
        {
            var cam = Camera.main;
            if (!cam || terrains == null || !grassMaterial) return;
            Vector3 c = cam.transform.position;
            int reach = Mathf.CeilToInt(radius / chunk);
            var centre = new Vector2Int(Mathf.FloorToInt(c.x / chunk), Mathf.FloorToInt(c.z / chunk));
            int drawn = 0;
            for (int dz = -reach; dz <= reach; dz++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    var key = new Vector2Int(centre.x + dx, centre.y + dz);
                    float cx = (key.x + .5f) * chunk - c.x, cz = (key.y + .5f) * chunk - c.z;
                    if (cx * cx + cz * cz > (radius + chunk * .71f) * (radius + chunk * .71f)) continue;
                    if (!cache.TryGetValue(key, out var batches)) cache[key] = batches = Build(key);
                    foreach (var b in batches)
                    {
                        var rp = b.material == grassMaterial ? grassParams : flowerParams;
                        Graphics.RenderMeshInstanced(rp, b.mesh, 0, b.matrices);
                        drawn += b.matrices.Length;
                    }
                }
            DrawnInstances = drawn;
        }

        private List<Batch> Build(Vector2Int key)
        {
            var rnd = new System.Random(seed ^ (key.x * 73856093) ^ (key.y * 19349663));
            float R() => (float)rnd.NextDouble();
            var grass = new List<Matrix4x4>[grassMeshes.Length];
            var flowers = new List<Matrix4x4>[flowerMeshes.Length];
            for (int i = 0; i < grass.Length; i++) grass[i] = new List<Matrix4x4>();
            for (int i = 0; i < flowers.Length; i++) flowers[i] = new List<Matrix4x4>();
            int tries = Mathf.RoundToInt(chunk * chunk * (grassDensity + flowerDensity));
            for (int k = 0; k < tries; k++)
            {
                float x = (key.x + R()) * chunk, z = (key.y + R()) * chunk;
                if (!Sample(x, z, out float y, out Vector3 n, out float grassy)) continue;
                if (n.y < .86f || R() > grassy) continue;
                bool flower = R() < flowerDensity / (grassDensity + flowerDensity) * (Mathf.PerlinNoise(x * .05f + 11, z * .05f + 3) > .5f ? 3f : .4f);
                var rot = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, n, .5f)) * Quaternion.Euler(0, R() * 360f, 0);
                if (flower && flowerMeshes.Length > 0)
                {
                    int m = rnd.Next(flowerMeshes.Length);
                    float s = flowerSize / Mathf.Max(.01f, flowerHeights[m]) * Mathf.Lerp(.8f, 1.3f, R());
                    flowers[m].Add(Matrix4x4.TRS(new Vector3(x, y - .02f, z), rot, Vector3.one * s));
                }
                else
                {
                    int m = rnd.Next(grassMeshes.Length);
                    float s = grassSize / Mathf.Max(.01f, grassHeights[m]) * Mathf.Lerp(.75f, 1.35f, R());
                    grass[m].Add(Matrix4x4.TRS(new Vector3(x, y - .03f, z), rot, Vector3.one * s));
                }
            }
            var list = new List<Batch>();
            void Add(Mesh mesh, Material mat, List<Matrix4x4> m)
            {
                for (int i = 0; i < m.Count; i += 1023)
                    list.Add(new Batch { mesh = mesh, material = mat, matrices = m.GetRange(i, Mathf.Min(1023, m.Count - i)).ToArray() });
            }
            for (int i = 0; i < grass.Length; i++) Add(grassMeshes[i], grassMaterial, grass[i]);
            for (int i = 0; i < flowers.Length; i++) Add(flowerMeshes[i], flowerMaterial ? flowerMaterial : grassMaterial, flowers[i]);
            return list;
        }

        // height, normal and "how grassy" (splat layers 0 + 1) at a world point
        private bool Sample(float x, float z, out float y, out Vector3 n, out float grassy)
        {
            y = 0; n = Vector3.up; grassy = 0;
            for (int i = 0; i < terrains.Length; i++)
            {
                var t = terrains[i];
                var d = t.terrainData;
                Vector3 p = t.transform.position;
                float u = (x - p.x) / d.size.x, v = (z - p.z) / d.size.z;
                if (u < 0 || v < 0 || u > 1 || v > 1) continue;
                y = d.GetInterpolatedHeight(u, v) + p.y;
                n = d.GetInterpolatedNormal(u, v);
                var a = splats[i];
                int ax = Mathf.Clamp((int)(u * d.alphamapWidth), 0, d.alphamapWidth - 1);
                int az = Mathf.Clamp((int)(v * d.alphamapHeight), 0, d.alphamapHeight - 1);
                grassy = a[az, ax, 0] + (a.GetLength(2) > 1 ? a[az, ax, 1] : 0);
                return true;
            }
            return false;
        }
    }
}
