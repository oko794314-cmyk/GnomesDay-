using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GnomesDay.Editor
{
    // Logs the mesh layout of the Mushroom Valley kit FBX files (child meshes, local scales, bounds).
    // -executeMethod GnomesDay.Editor.KitInspect.Run
    public static class KitInspect
    {
        public static void Run()
        {
            string kitDir = System.Environment.GetEnvironmentVariable("GD_KIT"); if (string.IsNullOrEmpty(kitDir)) kitDir = "Assets/Maps/MushroomValley/Kit";
            foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { kitDir }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var parts = go.GetComponentsInChildren<MeshFilter>(true);
                string line = $"KIT {System.IO.Path.GetFileNameWithoutExtension(path)} root scale {go.transform.localScale} parts {parts.Length}:";
                foreach (var f in parts)
                    line += $" [{f.name} depth {Depth(f.transform, go.transform)} lossy {f.transform.lossyScale} bounds {f.sharedMesh.bounds.size} subs {f.sharedMesh.subMeshCount} colors {f.sharedMesh.colors.Length}/{f.sharedMesh.vertexCount} uv {f.sharedMesh.uv.Length} mats {string.Join("/", f.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m ? m.name + ":" + m.shader.name + ":" + (m.HasProperty("_Color") ? m.GetColor("_Color").ToString() : "") : "-"))}]";
                Debug.Log(line);
            }
            EditorApplication.Exit(0);
        }

        // -executeMethod GnomesDay.Editor.KitInspect.Terrain : splat weights and layer textures of the valley tiles
        public static void Terrain()
        {
            foreach (var path in AssetDatabase.FindAssets("t:TerrainData", new[] { "Assets/World/Valley" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var d = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
                var a = d.GetAlphamaps(0, 0, d.alphamapWidth, d.alphamapHeight);
                var sums = new float[d.alphamapLayers];
                for (int z = 0; z < d.alphamapHeight; z++) for (int x = 0; x < d.alphamapWidth; x++) for (int k = 0; k < sums.Length; k++) sums[k] += a[z, x, k];
                float n = d.alphamapWidth * d.alphamapHeight;
                string det = "";
                for (int k = 0; k < d.detailPrototypes.Length; k++)
                {
                    var dl = d.GetDetailLayer(0, 0, d.detailWidth, d.detailHeight, k);
                    long sum = 0; foreach (int c in dl) sum += c;
                    var pr = d.detailPrototypes[k];
                    det += $" [{(pr.prototype ? pr.prototype.name : "null")} n={sum} inst={pr.useInstancing} w={pr.minWidth:F2}-{pr.maxWidth:F2} h={pr.minHeight:F2}-{pr.maxHeight:F2} valid={pr.Validate()}]";
                }
                Debug.Log($"DETAILS {path}: res {d.detailResolution} perPatch {d.detailResolutionPerPatch}{det}");
                Debug.Log($"TERRAIN {path}: layers {string.Join(", ", d.terrainLayers.Select((l, k) => $"{(l ? l.name : "null")} tex {(l && l.diffuseTexture ? l.diffuseTexture.name : "NONE")} w {sums[k] / n:F2}"))} alphamapTextures {d.alphamapTextureCount}");
            }
            var t = Object.FindAnyObjectByType<UnityEngine.Terrain>();
            EditorApplication.Exit(0);
        }

        private static int Depth(Transform t, Transform root) { int d = 0; while (t && t != root) { d++; t = t.parent; } return d; }
    }
}
