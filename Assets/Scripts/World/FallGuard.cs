using UnityEngine;

namespace GnomesDay.World
{
    // Falling off the floating islands (or deep below the route anywhere) puts Rowan back at the last campfire.
    public sealed class FallGuard : MonoBehaviour
    {
        public WorldGen world;
        private RowanTraversal rowan;
        private int hint;

        private void Update()
        {
            if (!world || world.route.Count == 0) return;
            if (!rowan) { rowan = FindFirstObjectByType<RowanTraversal>(); if (!rowan) return; }
            Vector3 p = rowan.transform.position;
            hint = world.NearestSample(p, hint);
            float floor = world.route[hint].c.y - 12f;     // chasms, ledge drops: no climbing out of 30+ m
            bool sky = world.IsSky(p, hint);
            if (sky) floor = world.SkyMinY - 25f;
            if (p.y > floor) return;
            Vector3 back = WorldCheckpoint.Last ?? world.Spawn;
            rowan.RestoreCheckpoint(back + Vector3.up * .2f, Mathf.Max(.3f, rowan.Health - .15f), rowan.Hunger);
        }
    }
}
