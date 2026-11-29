using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace GnomesDay.Editor
{
    // Light probes for the Blender maps, so the gnome, grass, mushrooms and props pick up the sky occlusion under the
    // canopy and the coloured bounce from the ground instead of looking pasted on. Probes only: no lightmaps (every
    // renderer receives GI from probes), the sun is Mixed (baked indirect, realtime direct + shadows), the day
    // lighting is baked and GDProbeTint dims/tints it for the night at runtime. Skip with environment GD_NOBAKE=1.
    public static class ProbeBake
    {
        public static void Bake(GameObject map, Bounds bounds, Vector3 spawn, Light sun, TrailAtmosphere atmosphere, string scenePath)
        {
            if (Environment.GetEnvironmentVariable("GD_NOBAKE") == "1") { Debug.Log("Probe bake skipped (GD_NOBAKE)"); return; }
            var t0 = DateTime.Now;
            atmosphere.ApplyEditor(0);                       // bake the day light
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            foreach (var r in map.GetComponentsInChildren<MeshRenderer>())
            {
                r.receiveGI = ReceiveGI.LightProbes;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                bool big = r.bounds.size.magnitude > 2.2f && r.gameObject.layer != MapCulling.SmallLayer;
                bool fx = r.sharedMaterials.Any(m => m && (m.name.Contains("Shaft") || m.name.Contains("Mist") || m.name.Contains("Water")));
                if (big && !fx) flags |= StaticEditorFlags.ContributeGI; else flags &= ~StaticEditorFlags.ContributeGI;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, flags);
            }

            var points = Positions(bounds, spawn);
            var group = new GameObject("Light probes").AddComponent<LightProbeGroup>();
            group.probePositions = points.ToArray();

            string lightingPath = System.IO.Path.ChangeExtension(scenePath, null) + "_Probes.lighting";
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lightingPath);
            if (!ls) { ls = new LightingSettings(); AssetDatabase.CreateAsset(ls, lightingPath); }
            ls.bakedGI = true; ls.realtimeGI = false;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.mixedBakeMode = MixedLightingMode.IndirectOnly;
            ls.directSampleCount = 16; ls.indirectSampleCount = 128; ls.environmentSampleCount = 128;
            ls.maxBounces = 2; ls.lightmapResolution = .5f; ls.lightmapMaxSize = 512; ls.ao = false;
            ls.autoGenerate = false;
            Lightmapping.lightingSettings = ls;
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scenePath);
            bool ok = Lightmapping.Bake();
            if (!ok)
            {
                ls.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
                ok = Lightmapping.Bake();
            }
            Debug.Log($"Probe bake {(ok ? "done" : "FAILED")}: {points.Count} probes, {(DateTime.Now - t0).TotalSeconds:F0} s");
        }

        // A grid over the map (denser near the spawn): a probe 0.8 m above every walkable surface found by a downward
        // ray (ground under trees too) and one 4 m above the top surface.
        private static List<Vector3> Positions(Bounds b, Vector3 spawn)
        {
            var list = new List<Vector3>();
            float area = b.size.x * b.size.z;
            float step = Mathf.Max(6f, Mathf.Sqrt(area / 2600f));
            void Column(float x, float z)
            {
                var from = new Vector3(x, b.max.y + 5, z);
                var hits = Physics.RaycastAll(from, Vector3.down, b.size.y + 10).OrderBy(h => h.distance).ToArray();
                bool top = true;
                foreach (var h in hits)
                {
                    if (top) { list.Add(h.point + Vector3.up * 4f); top = false; }
                    if (h.normal.y > .55f) list.Add(h.point + Vector3.up * .8f);
                }
            }
            for (float x = b.min.x + step * .5f; x < b.max.x; x += step)
            for (float z = b.min.z + step * .5f; z < b.max.z; z += step)
                Column(x, z);
            for (float x = -30; x <= 30; x += 4)
            for (float z = -30; z <= 30; z += 4)
                Column(spawn.x + x, spawn.z + z);
            // drop near-duplicates
            var outp = new List<Vector3>();
            var seen = new HashSet<Vector3Int>();
            foreach (var p in list)
                if (seen.Add(Vector3Int.RoundToInt(p / 1.5f))) outp.Add(p);
            return outp;
        }
    }
}
