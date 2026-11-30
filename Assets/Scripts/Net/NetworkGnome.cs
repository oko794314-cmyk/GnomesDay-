using System.Linq;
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
            if (IsOwner) return;
            BuildVisual();
        }

        public override void OnNetworkDespawn()
        {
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
                        if (!child.GetComponent<Renderer>()) continue;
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
            s.flags = (byte)((local.IsClimbing ? 1 : 0) | (local.IsTumbling ? 2 : 0));
            for (int i = 0; i < localChannels.Length; i++)
                if (localChannels[i]) s.Set(i, localChannels[i].localPosition, localChannels[i].localRotation);
            state.Value = s;
            transform.SetPositionAndRotation(s.position, Quaternion.Euler(0, s.yaw, 0));
        }

        private void Show()
        {
            var s = state.Value;
            transform.SetPositionAndRotation(s.position, Quaternion.Euler(0, s.yaw, 0));
            if (!visual) { BuildVisual(); if (!visual) return; }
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
