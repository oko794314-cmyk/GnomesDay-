using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GnomesDay.Puzzles
{
    public static class PuzzleWiring
    {
        public static int Build(Transform root)
        {
            var parts = root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("PZ_")).ToArray();
            var inputs = new List<PuzzleInput>();
            var doors = new List<PuzzleDoor>();
            var chests = new List<(PuzzleChest chest, string group)>();
            var lids = new Dictionary<string, Transform>();
            foreach (var t in parts)
            {
                var bits = t.name.Split('.')[0].Split('_');
                if (bits.Length < 3) continue;
                string type = bits[1], group = bits[2];
                var go = t.gameObject;
                switch (type)
                {
                    case "Lever":
                    {
                        var l = go.AddComponent<Lever>(); l.group = group;
                        l.wantOn = !bits.Contains("off"); l.on = bits.Contains("starton");
                        EnsureTrigger(go, 1.0f); inputs.Add(l); break;
                    }
                    case "Rune":
                    {
                        var r = go.AddComponent<RuneStone>(); r.group = group;
                        var tk = bits.FirstOrDefault(b => b.Length > 1 && b[0] == 't' && char.IsDigit(b[1]));
                        r.target = tk != null ? int.Parse(tk.Substring(1)) : 0;
                        r.step = (r.target + 2) % r.faces;
                        inputs.Add(r); break;
                    }
                    case "Plate":
                    {
                        // the visible slab becomes a child so the trigger stays put while the slab sinks
                        var plate = new GameObject(t.name + " / trigger");
                        plate.transform.SetParent(t.parent, false);
                        plate.transform.SetPositionAndRotation(t.position, t.rotation);
                        t.SetParent(plate.transform, true);
                        var box = plate.AddComponent<BoxCollider>();
                        var mf = go.GetComponent<MeshFilter>();
                        Vector3 size = mf ? Vector3.Scale(mf.sharedMesh.bounds.size, t.localScale) : Vector3.one;
                        box.isTrigger = true; box.size = new Vector3(size.x * .9f, .6f, size.z * .9f); box.center = Vector3.up * .3f;
                        var p = plate.AddComponent<PressurePlate>(); p.group = group;
                        inputs.Add(p); break;
                    }
                    case "Door":
                    {
                        var d = go.AddComponent<PuzzleDoor>(); d.group = group;
                        var mf = go.GetComponent<MeshFilter>();
                        if (mf) d.lift = mf.sharedMesh.bounds.size.y * t.lossyScale.y * .95f;
                        doors.Add(d); break;
                    }
                    case "Block":
                    {
                        var mc = go.GetComponent<MeshCollider>();
                        if (mc) mc.convex = true;
                        var body = go.GetComponent<Rigidbody>();
                        if (!body) body = go.AddComponent<Rigidbody>();
                        PushBlock.Setup(body); go.AddComponent<PushBlock>();
                        go.isStatic = false; break;
                    }
                    case "Chest": chests.Add((go.AddComponent<PuzzleChest>(), group)); break;
                    case "Spin":
                    {
                        go.isStatic = false;
                        var mc = go.GetComponent<MeshCollider>();
                        if (mc) Object.DestroyImmediate(mc);
                        go.AddComponent<Spinner>(); break;
                    }
                    case "Lid": lids[group] = t; break;
                }
            }
            foreach (var d in doors) { d.inputs = inputs.Where(i => i.group == d.group).ToArray(); d.gameObject.isStatic = false; }
            foreach (var (chest, group) in chests)
            {
                chest.door = doors.FirstOrDefault(d => d.group == group);
                if (lids.TryGetValue(group, out var lid)) { chest.lid = lid; lid.gameObject.isStatic = false; }
            }
            foreach (var i in inputs) i.gameObject.isStatic = false;
            return parts.Length;
        }

        private static void EnsureTrigger(GameObject go, float radius)
        {
            var s = go.AddComponent<SphereCollider>();
            s.isTrigger = true; s.radius = radius / Mathf.Max(.01f, go.transform.lossyScale.x);
        }
    }
}
