using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    // Play-mode check of the movement state transitions on a probe course built off to the side of Juniper Trail:
    //   run -> crouch = slide (faster than a walk, carries a few metres, ends crouched),
    //   crouch on a 50° slope = controlled slide down, no tumble,
    //   jump at a 1.4 m block = ledge grab + pull-up, standing on top,
    //   grip a 3.2 m wall = climb -> mantle at the lip -> standing on top.
    // -executeMethod GnomesDay.Editor.MoveSmoke.Run      (shots go to <repo>/Screenshots/stage2b)
    [InitializeOnLoad]
    public static class MoveSmoke
    {
        private const string Key = "GnomesDay.MoveSmoke";
        private static readonly Vector3 O = new(300, 40, 300);
        private static RowanTraversal rowan;
        private static Camera view;
        private static double started;
        private static int stage;
        private static Vector3 start;
        private static Vector2 move;
        private static bool sprint, crouch, grab, jumpOnce;
        private static bool slideSeen, tumbleSeen, mantleSeen, climbSeen;
        private static float slideStartSpeed, slideTopSpeed;
        private static Vector3 slideFrom;
        private static Transform ramp;
        private static int lastTrace = -1;

        static MoveSmoke()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(TrailBuilder.ScenePath);
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static GameObject Box(string name, Vector3 center, Vector3 size, Quaternion rotation)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Move probe / " + name;
            go.transform.SetPositionAndRotation(center, rotation);
            go.transform.localScale = size;
            return go;
        }

        private static void Place(Vector3 point)
        {
            rowan.ResetForProbe(point);
            rowan.RefillStaminaForProbe();
            move = Vector2.zero; sprint = crouch = grab = jumpOnce = false;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || !SmokeWarmup.Ready()) return;
            try
            {
                if (!rowan)
                {
                    rowan = Object.FindFirstObjectByType<RowanTraversal>();
                    if (!rowan) throw new Exception("Missing Rowan");
                    view = Camera.main;
                    // drive the camera ourselves: input is camera-relative, +Z is forward
                    foreach (var cam in Object.FindObjectsByType<TrailCamera>(FindObjectsSortMode.None)) cam.enabled = false;
                    Box("floor", O + new Vector3(0, -.25f, 0), new Vector3(40, .5f, 50), Quaternion.identity);
                    ramp = Box("50 deg slope", O + new Vector3(12, 3.9f, -6), new Vector3(5, .5f, 10), Quaternion.Euler(50, 0, 0)).transform;
                    Box("1.4 m block", O + new Vector3(-10, .7f, 0), new Vector3(4, 1.4f, 3), Quaternion.identity);
                    Box("3.2 m wall", O + new Vector3(-2, 1.6f, 10), new Vector3(4, 3.2f, 3), Quaternion.identity);
                    rowan.PreviewInput = () =>
                    {
                        bool j = jumpOnce; jumpOnce = false;
                        return (move, sprint, grab, j);
                    };
                    rowan.PreviewCrouch = () => crouch;
                    Place(O + new Vector3(0, .1f, -20));
                    Next();
                    return;
                }
                Follow();
                double t = EditorApplication.timeSinceStartup - started;
                if (rowan.IsTumbling) tumbleSeen = true;
                if (rowan.IsMantling) mantleSeen = true;
                if (rowan.IsClimbing) climbSeen = true;

                switch (stage)
                {
                    case 1:   // run up to speed
                        move = Vector2.up; sprint = true;
                        if (t > 1.6) { crouch = true; slideStartSpeed = Flat(rowan.Velocity); slideFrom = rowan.transform.position; Next(); }
                        break;
                    case 2:   // crouch at a run: slide
                        if (rowan.IsSliding) { slideSeen = true; slideTopSpeed = Mathf.Max(slideTopSpeed, rowan.SlideSpeed); }
                        if (t > .5 && t < .6) Capture("slide_run");
                        if (t > 2.8)
                        {
                            float carried = Vector3.Distance(Flat3(rowan.transform.position), Flat3(slideFrom));
                            Require(slideSeen, "crouch at a run starts a slide");
                            Require(slideTopSpeed > 4.5f, $"slide is faster than a walk (run {slideStartSpeed:F1}, slide top {slideTopSpeed:F1} m/s)");
                            Require(carried > 3f, $"slide carries the gnome ({carried:F1} m)");
                            Require(!rowan.IsSliding && rowan.IsCrouched, "slide runs out into a crouch");
                            Require(!tumbleSeen, "no tumble while sliding on flat ground");
                            Vector3 top = ramp.TransformPoint(new Vector3(0, .5f, -.3f)) + Vector3.up * .25f;
                            Place(top);
                            crouch = true;
                            slideSeen = false;
                            slideFrom = top;
                            Next();
                        }
                        break;
                    case 3:   // crouch on a 50 degree slope: controlled slide down
                        crouch = true;
                        if (rowan.IsSliding) slideSeen = true;
                        if (t > .6 && t < .7) Capture("slide_slope");
                        if (t > 3.0)
                        {
                            float down = rowan.transform.position.z - slideFrom.z;
                            float drop = slideFrom.y - rowan.transform.position.y;
                            Require(slideSeen, "crouching on a slope too steep to stand on slides");
                            Require(down > 3f && drop > 2.5f, $"slides down the fall line ({down:F1} m along, {drop:F1} m down)");
                            Require(!tumbleSeen, "a crouched slope slide does not tumble");
                            Place(O + new Vector3(-10, .1f, -4.2f));
                            mantleSeen = false;
                            Next();
                        }
                        break;
                    case 4:   // jump at a 1.4 m block: ledge grab and pull-up
                        move = mantleSeen && !rowan.IsMantling ? Vector2.zero : Vector2.up;   // stop once on top
                        if ((int)(t * 8) != lastTrace) { lastTrace = (int)(t * 8); Debug.Log($"MoveSmoke ledge t={t:F2} pos={rowan.transform.position - O} mantle={rowan.IsMantling} slide={rowan.IsSliding} tumble={rowan.IsTumbling}"); }
                        if (!jumpOnce && rowan.transform.position.z > O.z - 2.9f && rowan.transform.position.y < O.y + .2f && t < 3) jumpOnce = true;
                        if (rowan.IsMantling && t < 4) Capture("ledge_pullup");
                        if (t > 3.5)
                        {
                            float y = rowan.transform.position.y - O.y;
                            Require(mantleSeen, "jumping at a 1.4 m block grabs its lip");
                            Require(y > 1.3f && !rowan.IsMantling, $"pulled up and standing on the block (feet at {y:F2} m)");
                            Require(!tumbleSeen, "no tumble on the ledge grab");
                            Place(O + new Vector3(-2, .1f, 7.7f));
                            mantleSeen = climbSeen = false;
                            Next();
                        }
                        break;
                    case 5:   // grip a 3.2 m wall, climb, mantle at the top
                        move = Vector2.up; grab = true;
                        if (rowan.IsClimbing && t > 1 && t < 1.1) Capture("wall_climb");
                        if (rowan.transform.position.y > O.y + 3f && !rowan.IsMantling && !rowan.IsClimbing) { grab = false; move = Vector2.zero; }
                        if (t > 6)
                        {
                            float y = rowan.transform.position.y - O.y;
                            Require(climbSeen, "grips the wall");
                            Require(mantleSeen, "climb ends in a mantle at the lip");
                            Require(y > 3.1f, $"standing on top of the 3.2 m wall (feet at {y:F2} m)");
                            Require(!tumbleSeen, "no tumble on climb and mantle");
                            Debug.Log("Move smoke passed.");
                            Finish(0);
                        }
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(1);
            }
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
        private static Vector3 Flat3(Vector3 v) => new(v.x, 0, v.z);

        private static void Follow()
        {
            if (!view) return;
            // stable chase camera looking along +Z (input is camera-relative)
            view.transform.SetPositionAndRotation(rowan.transform.position + new Vector3(0, 1.6f, -3.2f), Quaternion.Euler(12, 0, 0));
        }

        private static void Next()
        {
            stage++;
            started = EditorApplication.timeSinceStartup;
            start = rowan.transform.position;
            tumbleSeen = false;
        }

        private static void Capture(string label)
        {
            string dir = Path.GetFullPath("Screenshots/stage2b");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, $"move_{label}.png");
            if (File.Exists(file) && SessionState.GetBool(Key + label, false)) return;
            SessionState.SetBool(Key + label, true);
            Vector3 p = view.transform.position; Quaternion r = view.transform.rotation; int mask = view.cullingMask;
            view.cullingMask = ~0;
            Vector3 focus = rowan.transform.position + Vector3.up * .8f;
            view.transform.position = focus + new Vector3(3.0f, .9f, -1.4f);
            view.transform.LookAt(focus);
            var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                view.targetTexture = target; view.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); pixels.Apply();
                File.WriteAllBytes(file, pixels.EncodeToPNG());
            }
            finally
            {
                view.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
                view.transform.SetPositionAndRotation(p, r); view.cullingMask = mask;
            }
        }

        private static void Require(bool condition, string label)
        {
            if (!condition) throw new Exception("Move smoke failed: " + label);
            Debug.Log("Move smoke verified: " + label);
        }

        private static void Finish(int code)
        {
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }
    }
}
