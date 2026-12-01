using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace GnomesDay.Net
{
    // Everything another player needs to draw a gnome: root pose, the eight articulated channels of the Rowan rig
    // (torso, feet, shoulders, head, beard, hood, pack) as local transforms, and a few state flags.
    public struct GnomeState : INetworkSerializable
    {
        public Vector3 position;
        public float yaw;
        public byte flags;               // 1 climbing, 2 tumbling, 4 crouched, 8 holding an item, 16 sliding, 32 mantling
        public Vector3 p0, p1, p2, p3, p4, p5, p6, p7;
        public Quaternion r0, r1, r2, r3, r4, r5, r6, r7;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref position); s.SerializeValue(ref yaw); s.SerializeValue(ref flags);
            s.SerializeValue(ref p0); s.SerializeValue(ref p1); s.SerializeValue(ref p2); s.SerializeValue(ref p3);
            s.SerializeValue(ref p4); s.SerializeValue(ref p5); s.SerializeValue(ref p6); s.SerializeValue(ref p7);
            s.SerializeValue(ref r0); s.SerializeValue(ref r1); s.SerializeValue(ref r2); s.SerializeValue(ref r3);
            s.SerializeValue(ref r4); s.SerializeValue(ref r5); s.SerializeValue(ref r6); s.SerializeValue(ref r7);
        }

        public void Set(int i, Vector3 p, Quaternion r)
        {
            switch (i)
            {
                case 0: p0 = p; r0 = r; break; case 1: p1 = p; r1 = r; break; case 2: p2 = p; r2 = r; break; case 3: p3 = p; r3 = r; break;
                case 4: p4 = p; r4 = r; break; case 5: p5 = p; r5 = r; break; case 6: p6 = p; r6 = r; break; default: p7 = p; r7 = r; break;
            }
        }

        public (Vector3, Quaternion) Get(int i) => i switch
        {
            0 => (p0, r0), 1 => (p1, r1), 2 => (p2, r2), 3 => (p3, r3), 4 => (p4, r4), 5 => (p5, r5), 6 => (p6, r6), _ => (p7, r7),
        };
    }

    // What a gnome carries: the item in the hands and the four backpack slots, by scene item name (scene items
    // have unique names, the save system uses them as ids too). Empty string = nothing.
    public struct GnomeCargo : INetworkSerializable
    {
        public FixedString64Bytes held, s0, s1, s2, s3;

        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref held); s.SerializeValue(ref s0); s.SerializeValue(ref s1); s.SerializeValue(ref s2); s.SerializeValue(ref s3);
        }

        public FixedString64Bytes Slot(int i) => i switch { 0 => s0, 1 => s1, 2 => s2, _ => s3 };

        public void SetSlot(int i, FixedString64Bytes v)
        {
            switch (i) { case 0: s0 = v; break; case 1: s1 = v; break; case 2: s2 = v; break; default: s3 = v; break; }
        }

        public bool Same(in GnomeCargo o) => held == o.held && s0 == o.s0 && s1 == o.s1 && s2 == o.s2 && s3 == o.s3;
    }
}
