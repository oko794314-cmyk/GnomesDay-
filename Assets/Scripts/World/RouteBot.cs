using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GnomesDay.World
{
#if UNITY_EDITOR
    // Automated play-through of the generated route (editor play mode only, driven by RouteBotTest): walks Rowan along
    // WorldGen.botPath with real input (move / sprint / jump / grab), so every module is tried with the actual movement
    // code. A waypoint not reached in 25 s is logged as a failure and the bot is moved past it.
    public sealed class RouteBot : MonoBehaviour
    {
        public List<(Vector3 p, int kind)> path;
        public System.Func<Vector3, string> describe = p => $"{p:F0}";
        public string title = "";
        public bool Done { get; private set; }
        public string Report => report.ToString();
        public int Failures { get; private set; }
        public int Respawns { get; private set; }
        private readonly StringBuilder report = new();
        private RowanTraversal rowan;
        private CharacterController capsule;
        private int i;
        private float since, lastProgressAt, startTime, bestDist = float.MaxValue;
        private Vector3 lastPos;
        private bool wantJump;
        private float jumpCooldown;

        private void Start()
        {
            rowan = FindFirstObjectByType<RowanTraversal>();
            capsule = rowan.GetComponent<CharacterController>();
            startTime = Time.time;
            lastPos = rowan.transform.position;
            rowan.PreviewInput = BotInput;
            report.AppendLine($"bot start: {path.Count} waypoints, {title}");
        }

        private (Vector2, bool, bool, bool) BotInput()
        {
            if (Done || i >= path.Count) return (Vector2.zero, false, false, false);
            var (target, kind) = path[i];
            Vector3 p = rowan.transform.position;
            Vector3 to = target - p; float dy = to.y; to.y = 0;
            float dist = to.magnitude;
            Transform cam = Camera.main.transform;
            Vector3 f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized, r = Vector3.Cross(Vector3.up, f);
            Vector3 dir = dist > .05f ? to / dist : f;
            Vector2 move = new(Vector3.Dot(dir, r), Vector3.Dot(dir, f));
            bool grab = kind == 2 || (dy > 1.1f && dist < 3.5f) || (rowan.IsClimbing && dy > -.2f);
            if (rowan.IsClimbing) move = new Vector2(0, 1);
            bool sprint = kind == 1 && dist > 1.4f;
            bool jump = wantJump; wantJump = false;
            return (move, sprint, grab, jump);
        }

        private void Update()
        {
            if (Done || !rowan) return;
            if (i >= path.Count) { Finish(); return; }
            var (target, kind) = path[i];
            Vector3 p = rowan.transform.position;
            Vector3 to = target - p; float dy = to.y; to.y = 0;
            float dist = to.magnitude;
            since += Time.deltaTime;
            jumpCooldown -= Time.deltaTime;
            if ((p - lastPos).magnitude > 6f && !rowan.IsClimbing)
            {
                Respawns++;
                report.AppendLine($"  respawn near wp {i} kind {kind} in {Biome(target)}");
                i = Nearest(p);
                since = 0; bestDist = float.MaxValue;
            }
            lastPos = p;
            bool reached = kind switch
            {
                1 => dist < .9f && Mathf.Abs(dy) < .9f,
                2 => dist < 1.3f && dy < .4f,
                3 => dist < 1.2f,
                _ => dist < 1.3f && dy > -2.5f && dy < 1.6f,
            };
            if (reached) { Next(); return; }
            if (dist < bestDist - .25f) { bestDist = dist; lastProgressAt = Time.time; }
            if (capsule.isGrounded && jumpCooldown <= 0 && !rowan.IsClimbing &&
                ((kind == 1 && dist < 2.8f && dist > .6f) || (Time.time - lastProgressAt > 1.2f && dy > .25f)))
            {
                wantJump = true; jumpCooldown = .8f;
            }
            if (since > 25f)
            {
                Failures++;
                report.AppendLine($"  FAIL wp {i} kind {kind} {Biome(target)} target {target} rowan {p} (dist {dist:F1}, dy {dy:F1})");
                rowan.RestoreCheckpoint(target + Vector3.up * .3f, rowan.Health, rowan.Hunger);
                lastPos = rowan.transform.position;
                Next();
            }
        }

        private string Biome(Vector3 p) => describe(p);

        private int Nearest(Vector3 p)
        {
            int best = i; float bd = float.MaxValue;
            for (int k = 0; k < path.Count; k++)
            {
                float d = (path[k].p - p).sqrMagnitude;
                if (d < bd) { bd = d; best = k; }
            }
            return best;
        }

        private void Next()
        {
            i++; since = 0; bestDist = float.MaxValue; lastProgressAt = Time.time;
            if (i % 100 == 0) report.AppendLine($"  wp {i}/{path.Count} at {Time.time - startTime:F0}s, {Biome(rowan.transform.position)}");
        }

        private void Finish()
        {
            Done = true;
            report.AppendLine($"bot end: {Time.time - startTime:F0} s game time, failures {Failures}, respawns {Respawns}");
        }
    }
#endif
}
