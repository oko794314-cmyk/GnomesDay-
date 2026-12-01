using System;
using System.IO;
using System.Linq;
using GnomesDay.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    // Play-mode check of the Mushroom Valley gameplay content:
    //   the golden acorn exists, glows, its guiding beam heads for the Great Oak; the Oak has a goal and a sky beacon;
    //   cliff ropes are hung; 4 abandoned camps with checkpoints and gear; a rope coil taken into the hands is pegged
    //   at a 6 m drop with RopePlacer (coil used up, new rope hangs); the acorn brought to the Oak ends the expedition.
    // -executeMethod GnomesDay.Editor.ValleySmoke.Run   (shots to Screenshots/stage3/valley_content)
    [InitializeOnLoad]
    public static class ValleySmoke
    {
        private const string Key = "GnomesDay.ValleySmoke";
        private static double started;
        private static int stage;
        private static int ropesBefore;

        static ValleySmoke()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(TrailBuilder.ValleyScene);
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || !SmokeWarmup.Ready()) return;
            if (started == 0) { started = EditorApplication.timeSinceStartup; return; }
            double t = EditorApplication.timeSinceStartup - started;
            try
            {
                var rowan = Object.FindFirstObjectByType<RowanTraversal>();
                var acorn = Object.FindFirstObjectByType<GoldenAcorn>();
                var goal = Object.FindFirstObjectByType<GreatOakGoal>();
                var cam = Camera.main;
                if (stage == 0 && t > 2)
                {
                    foreach (var tc in Object.FindObjectsByType<TrailCamera>(FindObjectsSortMode.None)) tc.enabled = false;
                    Require(acorn && goal && acorn.oak == goal.transform, "golden acorn and Great Oak goal are linked");
                    var beam = acorn.GetComponentsInChildren<LineRenderer>().FirstOrDefault(l => l.name == "Guiding beam");
                    Require(beam && !beam.enabled, "no guiding beam while the acorn lies on the ground");
                    Require(rowan.GetComponent<TrailCargo>().TakeForTest(acorn.GetComponent<ForageItem>()), "the acorn is taken into the hands");
                    acorn.SendMessage("Update");
                    Require(beam.enabled && beam.positionCount > 2, "the held acorn casts its guiding beam");
                    Vector3 a = beam.GetPosition(0), b = beam.GetPosition(beam.positionCount - 1);
                    Require(Vector3.Distance(b, goal.transform.position) < Vector3.Distance(a, goal.transform.position) - 5f, "the beam points to the Oak");
                    Require(acorn.GetComponentInChildren<Light>(), "the acorn glows");
                    int ropes = Object.FindObjectsByType<ClimbRope>(FindObjectsSortMode.None).Length;
                    Require(ropes >= 6, $"ropes hang on the cliff bands ({ropes})");
                    var checkpoints = Object.FindObjectsByType<WorldCheckpoint>(FindObjectsSortMode.None);
                    Require(checkpoints.Length >= 4, $"abandoned camps with respawn points ({checkpoints.Length})");
                    var coils = Object.FindObjectsByType<ForageItem>(FindObjectsSortMode.None).Where(i => i.kind == ForageItem.Kind.Rope).ToArray();
                    Require(coils.Length >= 9, $"rope coils left in the camps ({coils.Length})");
                    // shots: the acorn and its beam, the Oak from afar
                    Vector3 toOak = Vector3.ProjectOnPlane(goal.transform.position - acorn.transform.position, Vector3.up).normalized;
                    cam.transform.position = acorn.transform.position - toOak * 3.2f + Vector3.up * 1.4f;
                    cam.transform.LookAt(acorn.transform.position + toOak * 6f + Vector3.up * 1.2f);
                    Shot(cam, "acorn_beam");
                    cam.transform.position = goal.transform.position + new Vector3(-40, 25, -70);
                    cam.transform.LookAt(goal.transform.position + Vector3.up * 35f);
                    Shot(cam, "great_oak_beacon");
                    var camp = checkpoints[0].transform.parent;
                    cam.transform.position = checkpoints[0].transform.position + new Vector3(-6, 2.2f, -7);
                    cam.transform.LookAt(checkpoints[0].transform.position);
                    Shot(cam, "abandoned_camp");

                    // rope placement test: a 6 m high block next to the camp, gnome at its edge with a coil
                    Vector3 ground = rowan.transform.position + new Vector3(18, 0, 18);
                    var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    block.name = "Rope probe block";
                    block.transform.position = ground + Vector3.up * 3f;
                    block.transform.localScale = new Vector3(6, 6, 6);
                    Physics.SyncTransforms();
                    rowan.ResetForProbe(ground + new Vector3(0, 6.1f, 2.4f));
                    rowan.transform.rotation = Quaternion.identity;   // facing +z, the edge is 0.6 m ahead
                    var cargo = rowan.GetComponent<TrailCargo>();
                    cargo.Drop();   // let go of the acorn, take a rope coil instead
                    var coil = coils.OrderBy(c => Vector3.Distance(c.transform.position, rowan.transform.position)).First();
                    Require(cargo.TakeForTest(coil), "a rope coil is taken into the hands");
                    ropesBefore = ropes;
                    stage = 1; started = EditorApplication.timeSinceStartup;
                }
                else if (stage == 1 && t > 1)
                {
                    var placer = rowan.GetComponent<RopePlacer>();
                    Require(placer && placer.HoldingRope, "the rope placer sees the coil in the hands");
                    Require(placer.TryPlace(), "the rope is pegged at the 6 m drop");
                    int ropes = Object.FindObjectsByType<ClimbRope>(FindObjectsSortMode.None).Length;
                    Require(ropes == ropesBefore + 1 && !rowan.GetComponent<TrailCargo>().HandsFull, "a new rope hangs and the coil is used up");
                    var placed = Object.FindObjectsByType<ClimbRope>(FindObjectsSortMode.None).First(r => r.name == "Placed rope");
                    cam.transform.position = placed.transform.position + new Vector3(3.5f, -2.5f, 4.5f);
                    cam.transform.LookAt(placed.transform.position + Vector3.down * 3f);
                    Shot(cam, "placed_rope");
                    // deliver the acorn
                    var body = acorn.GetComponent<Rigidbody>();
                    Vector3 drop = goal.transform.position + new Vector3(6, 2, -6);
                    body.position = drop; acorn.transform.position = drop; body.linearVelocity = Vector3.zero;
                    stage = 2; started = EditorApplication.timeSinceStartup;
                }
                else if (stage == 2 && t > 1.5)
                {
                    Require(goal.ReachedAt >= 0 && acorn.Delivered, "bringing the acorn to the Oak ends the expedition");
                    Debug.Log("Valley smoke passed.");
                    Finish(0);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(1);
            }
        }

        private static void Shot(Camera cam, string label)
        {
            string dir = Path.GetFullPath("Screenshots/stage3/valley_content");
            Directory.CreateDirectory(dir);
            int mask = cam.cullingMask; cam.cullingMask = ~0;
            var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            cam.targetTexture = target; cam.Render(); cam.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); pixels.Apply();
            File.WriteAllBytes(Path.Combine(dir, label + ".png"), pixels.EncodeToPNG());
            cam.targetTexture = null; RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
            cam.cullingMask = mask;
        }

        private static void Require(bool ok, string label)
        {
            if (!ok) throw new Exception("Valley smoke failed: " + label);
            Debug.Log("Valley smoke verified: " + label);
        }

        private static void Finish(int code)
        {
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }
    }
}
