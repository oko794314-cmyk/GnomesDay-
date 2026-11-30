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
            foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Maps/MushroomValley/Kit" }).Select(AssetDatabase.GUIDToAssetPath))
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

        private static int Depth(Transform t, Transform root) { int d = 0; while (t && t != root) { d++; t = t.parent; } return d; }
    }
}
