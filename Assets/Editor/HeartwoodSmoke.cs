using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    [InitializeOnLoad]
    public static class HeartwoodSmoke
    {
        private const string Key = "GnomesDay.HeartwoodProbe";
        private static double start;
        private static RowanTraversal player;
        private static Vector3 spawn;
        private static HeartwoodStory story;
        private static bool sawStormAcorn, sawDisappearance;
        static HeartwoodSmoke() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }

        public static void Run()
        {
            EditorSceneManager.OpenScene(TrailBuilder.OakScenePath);
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (!player)
                {
                    player = Object.FindFirstObjectByType<RowanTraversal>();
                    story = Object.FindFirstObjectByType<HeartwoodStory>();
                    spawn = player.transform.position;
                    start = EditorApplication.timeSinceStartup;
                    foreach (string prefix in new[] { "01", "02", "03", "04", "05" })
                        Require(Array.Exists(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None), x => x.name.StartsWith(prefix + " •")),
                            "missing zone " + prefix);
                    var tree = GameObject.Find("Great Oak / grooved ancient trunk");
                    Require(tree && tree.GetComponent<MeshCollider>() && tree.GetComponent<ClimbSurface>() &&
                        tree.GetComponent<Renderer>().bounds.size.y > 15, "landmark and climb collider");
                    Require(Physics.Raycast(new Vector3(-3.38f, 1.3f, 6.05f), Vector3.down, out RaycastHit bridge, 2) &&
                        bridge.collider.name.Contains("boardwalk"), "bog boardwalk crossing");
                    Require(Physics.Raycast(new Vector3(0, 1.65f, 10.15f), Vector3.down, out RaycastHit arch, 2) &&
                        arch.collider.name.Contains("Moss and packed trail"), "ruins arch opening");
                    player.PreviewInput = () => (Vector2.up, false, false, false);
                    return;
                }
                double elapsed = EditorApplication.timeSinceStartup - start;
                if (story)
                {
                    sawStormAcorn |= story.Progress == 0 && story.acornAtHome.activeSelf;
                    sawDisappearance |= story.Progress == 0 && !story.acornAtHome.activeSelf;
                }
                if (elapsed < 1.2) return;
                Require(player.transform.position.z > spawn.z + 1.8f, "playable village exit");
                player.PreviewInput = () => (Vector2.zero, false, false, false);
                if (story)
                {
                    if (elapsed < 5.8) return;
                    Require(sawStormAcorn && sawDisappearance && story.Progress == 1 && story.tracks.activeSelf,
                        "storm removes acorn and reveals bear tracks");
                    Require(!story.TryInspect(story.clues[2].position), "future clue gated");
                    foreach (Transform clue in story.clues) Require(story.TryInspect(clue.position), "ordered story clue");
                    Require(story.restoredHeart.activeSelf, "restored Heart");
                    Debug.Log("Heartwood story passed: storm, disappearance, tracks, clue order, and restoration.");
                }
                Preview();
                Debug.Log("Heartwood Play Mode passed: five zones, playable village, bog crossing, arch opening, and climbable Great Oak.");
                Finish(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(1);
            }
        }

        private static void Preview()
        {
            Camera camera = Camera.main;
            var previous = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(1280, 720, 24);
            var frame = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                camera.transform.position = new Vector3(5.15f, 3.7f, -13.2f);
                camera.transform.LookAt(new Vector3(-.04f, 6.5f, 11.35f));
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                frame.Apply();
                File.WriteAllBytes(Path.GetFullPath("../Heartwood Route - Preview.png"), frame.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(frame);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception("Heartwood probe: " + message);
        }

        private static void Finish(int result)
        {
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(result);
        }
    }
}
