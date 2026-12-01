using System.Collections.Generic;
using System.Linq;
using GnomesDay.World;
using UnityEditor;
using UnityEngine;
using D = GnomesDay.World.OakValleyDesign;

namespace GnomesDay.Editor
{
    // Abandoned gnome settlements from Blender pack 2 (Assets/World/OakValley/Kit2): stump houses with mushroom-cap roofs,
    // a mushroom house, a windmill whose sails turn, a waterwheel turning in the river, log watchtowers at the
    // viewpoints, wells. Each building finds a level spot near its site, away from the routes, and keeps the forest off.
    public static partial class TrailBuilder
    {
        private const string Kit2Dir = OakDir + "/Kit2";
        private static readonly List<Vector3> buildingClear = new();   // x, z = centre; y = radius
        private static Dictionary<string, Material> kit2Mats;

        private static Material Kit2Mat(string slot)
        {
            kit2Mats ??= new Dictionary<string, Material>();
            slot = slot.Replace(" (Instance)", "");
            if (kit2Mats.TryGetValue(slot, out var m)) return m;
            if (slot == "OV_Glow") return kit2Mats[slot] = ovGlow;
            string fam = slot switch { "OV_Bark" => "bark", "OV_Wood" => "wood", "OV_Cap" => "mushroom", "OV_Stone" => "stone", "OV_Thatch" => "straw", _ => "wood" };
            m = OvMat("OV_U2_" + slot.Replace("OV_", ""), "Gnomes Day/Clay", Color.white);
            SurfaceLibrary.Apply(m, fam);
            if (fam == "mushroom") m.SetFloat("_Glossiness", .28f);
            if (fam == "bark") m.SetFloat("_TopAmount", .3f);
            EditorUtility.SetDirty(m);
            return kit2Mats[slot] = m;
        }

        private static GameObject Building(string file, Transform parent, Vector3 pos, float yaw, bool collide = true)
        {
            string fbx = $"{Kit2Dir}/{file}.fbx";
            if (AssetImporter.GetAtPath(fbx) is ModelImporter mi && (!mi.isReadable || mi.importAnimation))
            { mi.isReadable = true; mi.importAnimation = false; mi.importCameras = mi.importLights = false; mi.SaveAndReimport(); }
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var mf = src ? src.GetComponentInChildren<MeshFilter>() : null;
            if (!mf) { Debug.LogWarning("Pack 2 missing: " + file); return null; }
            var go = new GameObject(file);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mf.GetComponent<MeshRenderer>().sharedMaterials.Select(m => Kit2Mat(m ? m.name : "")).ToArray();
            if (collide) { go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; go.layer = WorldMap.GroundLayer; }
            return go;
        }

        // a level, free spot near `c`: away from routes, events, river, other buildings; sunk by the local slope
        private static bool FindSpot(OakValleyField f, Vector2 c, float search, float footprint, out Vector3 at, int seed)
        {
            var rnd = new System.Random(seed);
            at = default;
            float best = float.MaxValue;
            for (int k = 0; k < 220; k++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2, r = Mathf.Sqrt((float)rnd.NextDouble()) * search;
                float x = c.x + Mathf.Cos(a) * r, z = c.y + Mathf.Sin(a) * r;
                int gi = OakValleyField.Idx(x, z);
                if (f.routeDist[gi] < footprint + 3f || f.riverDist[gi] < footprint + 4f) continue;
                if (buildingClear.Any(b => (b.x - x) * (b.x - x) + (b.z - z) * (b.z - z) < (b.y + footprint + 2) * (b.y + footprint + 2))) continue;
                if (D.Events.Any(e => (e.x - x) * (e.x - x) + (e.z - z) * (e.z - z) < (footprint + 6) * (footprint + 6))) continue;
                float lo = float.MaxValue, hi = float.MinValue;
                for (int s = 0; s < 8; s++)
                {
                    float sa = s * Mathf.PI / 4, h = f.At(x + Mathf.Cos(sa) * footprint, z + Mathf.Sin(sa) * footprint);
                    lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
                }
                float score = (hi - lo) * 3 + r * .05f;
                if (hi - lo < footprint * .45f && score < best) { best = score; at = new Vector3(x, lo + (hi - lo) * .2f - .15f, z); }
            }
            if (best == float.MaxValue) return false;
            buildingClear.Add(new Vector3(at.x, footprint + 3f, at.z));
            return true;
        }

        private static void Settlements(OakValleyField f, Transform root)
        {
            buildingClear.Clear(); kit2Mats = null;
            AssetDatabase.Refresh();
            var parent = new GameObject("Abandoned gnome settlements").transform; parent.SetParent(root, false);
            int placed = 0;
            void Put(string file, Vector2 near, float search, float footprint, int seed, System.Action<GameObject> extra = null)
            {
                if (!FindSpot(f, near, search, footprint, out var at, seed)) { Debug.LogWarning($"No spot for {file} near {near}"); return; }
                // face the nearest route
                var (dir, _) = RouteDirAt(at.x, at.z, "*");
                var nearest = D.Routes.Select(r => D.Nearest(D.RoutePoints(r), at.x, at.z)).OrderBy(n => n.d).First();
                float yaw = new System.Random(seed).Next(360);
                var go = Building(file, parent, at, yaw);
                if (go) { extra?.Invoke(go); placed++; }
                if (go && go.GetComponent<MeshRenderer>().sharedMaterials.Contains(ovGlow))
                    glowSpots.Add((at + Vector3.up * 2.4f, new Color(1, .72f, .38f), 1.1f));
            }
            // the broken start camp: two stump houses and a well
            Put("OV_StumpHouse_0", new Vector2(205, 235), 30, 5, 1);
            Put("OV_StumpHouse_1", new Vector2(250, 165), 30, 6, 2);
            Put("OV_Well", new Vector2(240, 220), 20, 2, 3);
            // shepherds' camp on the meadow: windmill, mushroom house, well
            Put("OV_Windmill", new Vector2(1010, 560), 40, 4, 4, go => Spinner(go, "OV_Windmill_Blades", new Vector3(0, 4.6f, -1.85f), Vector3.forward, 22f));
            Put("OV_MushroomHouse", new Vector2(960, 500), 35, 5, 5);
            Put("OV_StumpHouse_0", new Vector2(1030, 490), 40, 5, 6);
            Put("OV_Well", new Vector2(985, 540), 25, 2, 7);
            // the ford: a waterwheel on the bank, a house
            Waterwheel(f, parent);
            Put("OV_StumpHouse_1", new Vector2(590, 320), 35, 6, 8);
            // ruins: old houses left by the Old Gnomes
            Put("OV_StumpHouse_0", new Vector2(860, 1000), 45, 5, 9);
            Put("OV_MushroomHouse", new Vector2(960, 1090), 45, 5, 10);
            // shortcut camp and the ridge saddle
            Put("OV_StumpHouse_1", new Vector2(1150, 1060), 35, 6, 11);
            // watchtowers at the viewpoints
            Put("OV_Watchtower", new Vector2(398, 705), 25, 2.5f, 12);
            Put("OV_Watchtower", new Vector2(1250, 850), 25, 2.5f, 13);
            Put("OV_Watchtower", new Vector2(700, 1225), 60, 2.5f, 14);
            Put("OV_Watchtower", new Vector2(615, 585), 25, 2.5f, 15);
            Debug.Log($"Oak valley settlements: {placed} buildings + waterwheel");
        }

        private static void Spinner(GameObject host, string file, Vector3 local, Vector3 axis, float degPerSec)
        {
            var part = Building(file, host.transform, host.transform.TransformPoint(local), host.transform.eulerAngles.y, false);
            if (!part) return;
            var s = part.AddComponent<OakSpin>(); s.axis = axis; s.speed = degPerSec;
        }

        private static void Waterwheel(OakValleyField f, Transform parent)
        {
            // on the river bank above the ford, the wheel dipping into the current
            Vector3 a = new(538, 0, 320), b = new(528, 0, 262);
            Vector3 flow = new Vector3(b.x - a.x, 0, b.z - a.z).normalized, side = Vector3.Cross(Vector3.up, flow);
            Vector3 c = Vector3.Lerp(a, b, .5f);
            Vector3 at = new Vector3(c.x, 0, c.z) + side * (D.RiverHalfWidth - 1.2f);
            at.y = D.Nearest(D.River, at.x, at.z).y - .8f;
            float yaw = Quaternion.LookRotation(side).eulerAngles.y;
            var frame = Building("OV_Waterwheel", parent, at, yaw);
            if (frame) Spinner(frame, "OV_Waterwheel_Wheel", new Vector3(0, 3.2f, 0), Vector3.right, -18f);
            buildingClear.Add(new Vector3(at.x, 6, at.z));
        }
    }
}
