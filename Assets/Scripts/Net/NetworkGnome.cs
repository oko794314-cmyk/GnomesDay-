using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace GnomesDay.Net
{
    // One per connected player (NGO player prefab). The owner copies its local Rowan rig (root + eight articulated
    // channels) into a NetworkVariable ~20 times a second; everyone else draws that gnome by cloning the visual part
    // of their own local rig and easing it toward the received pose. A kinematic capsule lets gnomes bump into and
    // stand on each other.
    public sealed class NetworkGnome : NetworkBehaviour
    {
        private readonly NetworkVariable<GnomeState> state = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<GnomeCargo> cargo = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private TrailCargo localCargo;
        private CapsuleCollider remoteCapsule;
        private Transform remotePack;
        // remote side: what this gnome is shown carrying (item name -> mesh copy) and the scene items it hides
        private readonly Dictionary<string, Transform> carried = new();
        private readonly Dictionary<string, ForageItem> hiddenItems = new();
        public GnomeCargo Cargo => cargo.Value;
        public byte Flags => state.Value.flags;
        private RowanTraversal local;
        private Transform[] localChannels;
        private Transform visual;
        private Transform[] remoteChannels;
        private float nextSend;
        private GnomeState shown;
        private bool hasShown;

        public static int Count => FindObjectsByType<NetworkGnome>(FindObjectsSortMode.None).Length;

        public override void OnNetworkSpawn()
        {
            if (IsOwner) { World.RopePlacer.Placed += OnRopePlaced; return; }
            BuildVisual();
        }

        // co-op ropes: the owner pegged a rope; everyone else hangs the same rope and drops their copy of the used coil
        private void OnRopePlaced(Vector3 anchor, float length, string coil)
        {
            var name = new FixedString64Bytes();
            name.CopyFromTruncated(coil ?? "");
            PlaceRopeRpc(anchor, length, name);
        }

        [Rpc(SendTo.NotMe)]
        private void PlaceRopeRpc(Vector3 anchor, float length, FixedString64Bytes coil)
        {
            var placer = FindFirstObjectByType<World.RopePlacer>();
            World.RopePlacer.Spawn(anchor, length, placer ? placer.ropeMaterial : null);
            string n = coil.ToString();
            if (carried.TryGetValue(n, out var copy) && copy) Destroy(copy.gameObject);
            carried.Remove(n);
            if (hiddenItems.TryGetValue(n, out var item) && item) Destroy(item.gameObject);
            hiddenItems.Remove(n);
        }

        public override void OnNetworkDespawn()
        {
            World.RopePlacer.Placed -= OnRopePlaced;
            foreach (var name in hiddenItems.Keys.ToList()) Release(name);
            if (visual) Destroy(visual.gameObject);
        }

        private static Transform[] Channels(RowanTraversal r) =>
            new[] { r.body, r.leftFoot, r.rightFoot, r.leftArm, r.rightArm, r.head, r.beard, r.hood }.Concat(new[] { r.pack }).Take(8).ToArray();

        private void BuildVisual()
        {
            var source = FindFirstObjectByType<RowanTraversal>();
            if (!source) return;
            // clone the local rig and keep only transforms + meshes
            // instantiate under an inactive holder so none of the rig's scripts wake up, then strip them
            var holder = new GameObject("clone holder");
            holder.SetActive(false);
            var clone = Instantiate(source.gameObject, holder.transform);
            clone.name = $"Gnome {OwnerClientId}";
            // RowanPhysics moved the local gnome's meshes off the rig onto its physics bodies: put copies of them
            // back onto the cloned rig so the remote gnome is visible and follows the synced channels
            var physics = source.GetComponent<RowanPhysics>();
            if (physics)
                foreach (var (target, skin) in physics.Skins)
                {
                    if (!target || !skin) continue;
                    var dst = target == source.transform ? clone.transform : FindByPath(clone.transform, source.transform, target);
                    if (!dst) continue;
                    float k = skin.lossyScale.x / Mathf.Max(1e-5f, target.lossyScale.x);
                    foreach (Transform child in skin)
                    {
                        if (!child.GetComponent<Renderer>() || child.GetComponent<ForageItem>()) continue;   // not our own stowed items
                        var copy = Instantiate(child.gameObject, dst).transform;
                        copy.name = child.name;
                        copy.localPosition = child.localPosition * k;
                        copy.localRotation = child.localRotation;
                        copy.localScale = child.localScale * k;
                    }
                }
            // strip everything but transforms and meshes; reverse order removes dependents before what they require
            var comps = clone.GetComponentsInChildren<Component>(true);
            for (int i = comps.Length - 1; i >= 0; i--)
            {
                var c = comps[i];
                if (!c || c is Transform || c is MeshFilter || c is MeshRenderer) continue;
                DestroyImmediate(c);
            }
            clone.transform.SetParent(null, true);
            Destroy(holder);
            clone.layer = 0;
            foreach (var t in clone.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
            visual = clone.transform;
            var srcCh = Channels(source);
            remoteChannels = srcCh.Select(ch => ch ? FindByPath(visual, source.transform, ch) : null).ToArray();
            var col = clone.AddComponent<CapsuleCollider>();
            col.center = Vector3.up * .83f; col.height = 1.66f; col.radius = .3f;
            remoteCapsule = col;
            remotePack = source.pack ? FindByPath(visual, source.transform, source.pack) : null;
            var rb = clone.AddComponent<Rigidbody>(); rb.isKinematic = true;
            clone.AddComponent<NoClimb>();
            var label = new GameObject("Name").AddComponent<TextMesh>();
            label.transform.SetParent(visual, false); label.transform.localPosition = Vector3.up * 2.3f;
            label.text = OwnerClientId == 0 ? "Гном-хост" : $"Гном {OwnerClientId + 1}";
            label.characterSize = .05f; label.fontSize = 60; label.anchor = TextAnchor.MiddleCenter; label.color = new Color(1, .95f, .8f);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            label.gameObject.AddComponent<FaceCamera>();
        }

        private static Transform FindByPath(Transform cloneRoot, Transform srcRoot, Transform target)
        {
            var path = new System.Collections.Generic.List<int>();
            for (var t = target; t && t != srcRoot; t = t.parent) path.Insert(0, t.GetSiblingIndex());
            var cur = cloneRoot;
            foreach (int i in path) { if (i >= cur.childCount) return null; cur = cur.GetChild(i); }
            return cur;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner) Send();
            else Show();
        }

        private void Send()
        {
            if (!local) { local = FindFirstObjectByType<RowanTraversal>(); if (!local) return; localChannels = Channels(local); }
            if (Time.unscaledTime < nextSend) return;
            nextSend = Time.unscaledTime + .05f;
            var s = new GnomeState { position = local.transform.position, yaw = local.transform.eulerAngles.y };
            if (!localCargo) localCargo = local.GetComponent<TrailCargo>();
            s.flags = (byte)((local.IsClimbing ? 1 : 0) | (local.IsTumbling ? 2 : 0) | (local.IsCrouched ? 4 : 0) |
                (localCargo && localCargo.HandsFull ? 8 : 0) | (local.IsSliding ? 16 : 0) | (local.IsMantling ? 32 : 0));
            for (int i = 0; i < localChannels.Length; i++)
                if (localChannels[i]) s.Set(i, localChannels[i].localPosition, localChannels[i].localRotation);
            state.Value = s;
            transform.SetPositionAndRotation(s.position, Quaternion.Euler(0, s.yaw, 0));
            if (localCargo)
            {
                var c = new GnomeCargo { held = Id(localCargo.Held) };
                for (int i = 0; i < 4 && i < localCargo.SlotCount; i++) c.SetSlot(i, Id(localCargo.ItemAt(i)));
                if (!c.Same(cargo.Value)) cargo.Value = c;
            }
        }

        private static FixedString64Bytes Id(ForageItem item)
        {
            var f = new FixedString64Bytes();
            if (item) f.CopyFromTruncated(item.name);
            return f;
        }

        // ---------------------------------------------------------------- remote cargo
        private void ShowCargo()
        {
            var c = cargo.Value;
            var wanted = new HashSet<string>();
            if (c.held.Length > 0) wanted.Add(c.held.ToString());
            for (int i = 0; i < 4; i++) if (c.Slot(i).Length > 0) wanted.Add(c.Slot(i).ToString());
            foreach (var name in carried.Keys.ToList()) if (!wanted.Contains(name)) Release(name);
            if (c.held.Length > 0) Mount(c.held.ToString(), -1);
            for (int i = 0; i < 4; i++) if (c.Slot(i).Length > 0) Mount(c.Slot(i).ToString(), i);
        }

        private void Mount(string name, int slot)
        {
            if (!carried.TryGetValue(name, out var copy) || !copy)
            {
                ForageItem item = null;
                foreach (var f in FindObjectsByType<ForageItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (f.name == name && !f.Owner && !hiddenItems.ContainsValue(f)) { item = f; break; }   // never steal what this player holds
                if (!item) return;   // not in this world (other scene): nothing to draw
                copy = MeshCopy(item.gameObject, name);
                carried[name] = copy;
                hiddenItems[name] = item;
                SetHidden(item, true);
            }
            var kind = hiddenItems.TryGetValue(name, out var src) && src ? src.kind : ForageItem.Kind.Amanita;
            if (slot < 0 || !remotePack)
            {
                if (copy.parent != visual) copy.SetParent(visual, false);
                copy.SetLocalPositionAndRotation(new Vector3(.27f, .57f, .58f), Quaternion.Euler(kind == ForageItem.Kind.Amanita ? 24 : 7, 0, 5));
            }
            else
            {
                if (copy.parent != remotePack) copy.SetParent(remotePack, false);
                // same staging as TrailCargo.SeatItem: the tall cap high, the cup tucked in
                float x = kind == ForageItem.Kind.Amanita ? 0 : kind == ForageItem.Kind.Chanterelle ? -.146f : .152f;
                float y = kind == ForageItem.Kind.Cup ? .045f : kind == ForageItem.Kind.Chanterelle ? -.07f : -.22f;
                float z = kind == ForageItem.Kind.Amanita ? -.055f : -.025f;
                copy.SetLocalPositionAndRotation(new Vector3(x, y, z),
                    Quaternion.Euler(kind == ForageItem.Kind.Amanita ? -15 : -7, 7, x < 0 ? 13 : x > 0 ? -14 : -4));
            }
        }

        // The other gnome let go of (or used up) an item: the scene item comes back where the copy was.
        private void Release(string name)
        {
            Vector3 at = carried.TryGetValue(name, out var copy) && copy ? copy.position : transform.position + Vector3.up;
            if (copy) Destroy(copy.gameObject);
            carried.Remove(name);
            if (hiddenItems.TryGetValue(name, out var item) && item)
            {
                item.transform.SetParent(null, true);
                item.transform.position = at;
                item.Body.position = at;
                SetHidden(item, false);
            }
            hiddenItems.Remove(name);
        }

        private static void SetHidden(ForageItem item, bool hidden)
        {
            foreach (var r in item.GetComponentsInChildren<Renderer>(true)) r.enabled = !hidden;
            foreach (var c in item.GetComponentsInChildren<Collider>(true)) c.enabled = !hidden;
            var body = item.Body;
            if (hidden) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            body.isKinematic = hidden;
            body.detectCollisions = !hidden;
        }

        private static Transform MeshCopy(GameObject source, string name)
        {
            var holder = new GameObject("copy holder");
            holder.SetActive(false);
            var copy = Instantiate(source, holder.transform);
            copy.name = name + " (carried by a remote gnome)";
            var comps = copy.GetComponentsInChildren<Component>(true);
            for (int i = comps.Length - 1; i >= 0; i--)
            {
                var c = comps[i];
                if (!c || c is Transform || c is MeshFilter || c is MeshRenderer) continue;
                DestroyImmediate(c);
            }
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.enabled = true;
            copy.transform.SetParent(null, false);
            Destroy(holder);
            return copy.transform;
        }

        private void Show()
        {
            var s = state.Value;
            transform.SetPositionAndRotation(s.position, Quaternion.Euler(0, s.yaw, 0));
            if (!visual) { BuildVisual(); if (!visual) return; }
            bool low = (s.flags & (4 | 16)) != 0;   // crouched or sliding: a lower bump capsule
            if (remoteCapsule)
            {
                remoteCapsule.height = Mathf.MoveTowards(remoteCapsule.height, low ? 1.2f : 1.66f, Time.deltaTime * 4f);
                remoteCapsule.center = Vector3.up * (remoteCapsule.height * .5f);
            }
            ShowCargo();
            float k = 1 - Mathf.Exp(-Time.deltaTime * 14f);
            if (!hasShown || (visual.position - s.position).sqrMagnitude > 25) { shown = s; hasShown = true; visual.position = s.position; }
            visual.SetPositionAndRotation(Vector3.Lerp(visual.position, s.position, k), Quaternion.Slerp(visual.rotation, Quaternion.Euler(0, s.yaw, 0), k));
            for (int i = 0; i < remoteChannels.Length; i++)
            {
                if (!remoteChannels[i]) continue;
                var (p, r) = s.Get(i);
                if (r.x == 0 && r.y == 0 && r.z == 0 && r.w == 0) continue;
                remoteChannels[i].localPosition = Vector3.Lerp(remoteChannels[i].localPosition, p, k);
                remoteChannels[i].localRotation = Quaternion.Slerp(remoteChannels[i].localRotation, r, k);
            }
        }
    }
}
