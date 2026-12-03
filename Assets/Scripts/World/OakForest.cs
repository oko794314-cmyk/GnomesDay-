using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GnomesDay.World
{
    // GPU-instanced vegetation and rocks of the Sleeping Oak Valley (no GameObject per tree or stone):
    //   instances are stored once (prototype, position, yaw, scale) and bucketed into 32 m cells; every frame the cells in
    //   the camera frustum and within the prototype's draw distance are gathered per prototype and LOD
    //   (by the cell's distance) and drawn with Graphics.RenderMeshInstanced in batches of 1023.
    //   Colliders (trunk capsules, rock hulls) are plain collider-only GameObjects made by the editor placer.
    // The same seed builds the same forest for every player (static, deterministic).
    [DefaultExecutionOrder(100)]
    public sealed class OakForest : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Proto
        {
            public string name;
            public Mesh[] lods;                 // LOD0..n
            public float[] lodEnd;              // camera distance where each LOD ends (last = draw distance)
            public Material[] materials;        // one per submesh
            public bool shadows = true;
            public float shadowLodMax = 1;      // LODs above this index do not cast shadows
        }

        public Proto[] protos = System.Array.Empty<Proto>();
        public int[] proto = System.Array.Empty<int>();
        public Vector3[] position = System.Array.Empty<Vector3>();
        public float[] yaw = System.Array.Empty<float>(), scale = System.Array.Empty<float>();
        public float cell = 32f, size = 1536f, originX, originZ;   // instances live in [origin, origin + size]
        public float distanceScale = 1f;       // quality presets scale the LOD / draw distances
        public int DrawnInstances { get; private set; }

        private Matrix4x4[] matrices;
        private List<int>[] cells;
        private int cellsPerSide;
        private List<Matrix4x4>[][] gather;     // [proto][lod]
        private readonly Plane[] planes = new Plane[6];
        private Bounds[] cellBounds;
        private RenderParams[][] rp;

        private void Start()
        {
            cellsPerSide = Mathf.CeilToInt(size / cell);
            cells = new List<int>[cellsPerSide * cellsPerSide];
            cellBounds = new Bounds[cells.Length];
            var minY = new float[cells.Length]; var maxY = new float[cells.Length];
            for (int i = 0; i < cells.Length; i++) { minY[i] = float.MaxValue; maxY[i] = float.MinValue; }
            matrices = new Matrix4x4[position.Length];
            for (int i = 0; i < position.Length; i++)
            {
                matrices[i] = Matrix4x4.TRS(position[i], Quaternion.Euler(0, yaw[i], 0), Vector3.one * scale[i]);
                int c = Cell(position[i]);
                (cells[c] ??= new List<int>()).Add(i);
                float top = position[i].y + 30f * scale[i];
                minY[c] = Mathf.Min(minY[c], position[i].y - 2); maxY[c] = Mathf.Max(maxY[c], top);
            }
            for (int z = 0; z < cellsPerSide; z++)
                for (int x = 0; x < cellsPerSide; x++)
                {
                    int c = z * cellsPerSide + x;
                    if (cells[c] == null) continue;
                    var b = new Bounds();
                    b.SetMinMax(new Vector3(originX + x * cell - 8, minY[c], originZ + z * cell - 8), new Vector3(originX + (x + 1) * cell + 8, maxY[c], originZ + (z + 1) * cell + 8));
                    cellBounds[c] = b;
                }
            gather = new List<Matrix4x4>[protos.Length][];
            rp = new RenderParams[protos.Length][];
            for (int p = 0; p < protos.Length; p++)
            {
                gather[p] = new List<Matrix4x4>[protos[p].lods.Length];
                for (int l = 0; l < gather[p].Length; l++) gather[p][l] = new List<Matrix4x4>(256);
                rp[p] = new RenderParams[protos[p].lods.Length * Mathf.Max(1, protos[p].materials.Length)];
            }
        }

        private int Cell(Vector3 p) =>
            Mathf.Clamp((int)((p.z - originZ) / cell), 0, cellsPerSide - 1) * cellsPerSide + Mathf.Clamp((int)((p.x - originX) / cell), 0, cellsPerSide - 1);

        private void Update()
        {
            var cam = Camera.main;
            if (!cam || cells == null) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            Vector3 c = cam.transform.position;
            float maxDraw = 0;
            foreach (var pr in protos) maxDraw = Mathf.Max(maxDraw, pr.lodEnd[^1] * distanceScale);
            for (int p = 0; p < protos.Length; p++) foreach (var g in gather[p]) g.Clear();
            int reach = Mathf.CeilToInt(maxDraw / cell) + 1;
            int cx0 = Mathf.Clamp((int)((c.x - originX) / cell) - reach, 0, cellsPerSide - 1), cx1 = Mathf.Clamp((int)((c.x - originX) / cell) + reach, 0, cellsPerSide - 1);
            int cz0 = Mathf.Clamp((int)((c.z - originZ) / cell) - reach, 0, cellsPerSide - 1), cz1 = Mathf.Clamp((int)((c.z - originZ) / cell) + reach, 0, cellsPerSide - 1);
            for (int z = cz0; z <= cz1; z++)
                for (int x = cx0; x <= cx1; x++)
                {
                    int ci = z * cellsPerSide + x;
                    var list = cells[ci];
                    if (list == null) continue;
                    var b = cellBounds[ci];
                    float cd = Mathf.Sqrt(b.SqrDistance(c));
                    if (cd > maxDraw || !GeometryUtility.TestPlanesAABB(planes, b)) continue;
                    bool near = cd < 40f;     // close cells: LOD per instance
                    foreach (int i in list)
                    {
                        var pr = protos[proto[i]];
                        float d = near ? Vector3.Distance(position[i], c) : cd;
                        int lod = 0;
                        while (lod < pr.lods.Length && d > pr.lodEnd[lod] * distanceScale) lod++;
                        if (lod >= pr.lods.Length) continue;
                        gather[proto[i]][lod].Add(matrices[i]);
                    }
                }
            int drawn = 0;
            for (int p = 0; p < protos.Length; p++)
            {
                var pr = protos[p];
                for (int l = 0; l < pr.lods.Length; l++)
                {
                    var g = gather[p][l];
                    if (g.Count == 0 || !pr.lods[l]) continue;
                    var mesh = pr.lods[l];
                    int subs = Mathf.Min(mesh.subMeshCount, pr.materials.Length);
                    for (int s = 0; s < subs; s++)
                    {
                        ref var r = ref rp[p][l * pr.materials.Length + s];
                        if (r.material == null)
                            r = new RenderParams(pr.materials[s])
                            {
                                shadowCastingMode = pr.shadows && l <= pr.shadowLodMax ? ShadowCastingMode.On : ShadowCastingMode.Off,
                                receiveShadows = true, layer = gameObject.layer,
                            };
                        for (int k = 0; k < g.Count; k += 1023)
                            Graphics.RenderMeshInstanced(r, mesh, s, g, Mathf.Min(1023, g.Count - k), k);
                    }
                    drawn += g.Count;
                }
            }
            DrawnInstances = drawn;
        }
    }
}
