using UnityEngine;

namespace GnomesDay.World
{
    // Falling into a mesa gorge or off the floating islands puts Rowan back at the last campfire.
    public sealed class MapFallGuard : MonoBehaviour
    {
        public WorldMap map;
        private RowanTraversal rowan;

        private void Update()
        {
            if (!rowan) { rowan = FindFirstObjectByType<RowanTraversal>(); if (!rowan) return; }
            Vector3 p = rowan.transform.position;
            if (p.y > MapDesign.KillY(p.x, p.z)) return;
            Vector3 back = WorldCheckpoint.Last ?? (map ? map.Spawn : Vector3.up * 30);
            rowan.RestoreCheckpoint(back + Vector3.up * .2f, Mathf.Max(.3f, rowan.Health - .15f), rowan.Hunger);
        }
    }
}
