using UnityEngine;

namespace GnomesDay
{
    public sealed class RowanLook : MonoBehaviour
    {
        public Transform head;
        public Vector2 Angles { get; private set; }

        // A future network component can send these two angles with the player's root pose.
        public void ApplyAngles(Vector2 angles)
        {
            Angles = new Vector2(Mathf.Clamp(angles.x, -78, 78), Mathf.Clamp(angles.y, -75, 75));
            head.localRotation = Quaternion.Euler(Angles.x, Angles.y, 0);
        }
    }
}
