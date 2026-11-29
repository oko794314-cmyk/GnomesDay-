using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    // Play-mode check for E interactions and pushing: a probe lever in front of Rowan must receive Interact,
    // and a loose 60 kg block must move when Rowan walks into it.
    // -executeMethod GnomesDay.Editor.InteractSmoke.Run
    [InitializeOnLoad]
    public static class InteractSmoke
    {
        private const string Key = "GnomesDay.InteractSmoke";
        private static RowanTraversal rowan;
        private static ProbeLever lever;
        private static Rigidbody block;
        private static Vector3 blockStart;
        private static double started;
        private static int stage;

        private sealed class ProbeLever : MonoBehaviour, IInteractable
        {
            public int presses;
            public string Prompt => "Потягнути важіль";
            public bool CanInteract(RowanTraversal gnome) => true;
            public void Interact(RowanTraversal gnome) => presses++;
            public Vector3 InteractPoint => transform.position + Vector3.up * .5f;
        }

        static InteractSmoke()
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

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (!rowan)
                {
                    rowan = Object.FindFirstObjectByType<RowanTraversal>();
                    if (!rowan) throw new Exception("Missing Rowan");
                    rowan.ResetForProbe(new Vector3(0, .075f, -7f));
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    post.name = "Probe lever";
                    post.transform.position = rowan.transform.position + rowan.transform.forward * .9f + Vector3.up * .5f;
                    post.transform.localScale = new Vector3(.2f, 1f, .2f);
                    lever = post.AddComponent<ProbeLever>();
                    started = EditorApplication.timeSinceStartup;
                    rowan.PreviewInput = () => (stage == 2 ? Vector2.up : Vector2.zero, false, false, false);
                }
                double t = EditorApplication.timeSinceStartup - started;
                var interactor = rowan.GetComponent<RowanInteractor>();
                if (stage == 0 && t > .6)
                {
                    Require(interactor && interactor.CurrentPrompt == "Потягнути важіль", "lever is targeted with its prompt");
                    interactor.PreviewPress = true;
                    Next();
                }
                else if (stage == 1 && t > .5)
                {
                    Require(lever.presses == 1, $"E press reaches the lever once (presses {lever.presses})");
                    Object.Destroy(lever.gameObject);
                    var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube.name = "Probe push block";
                    cube.transform.position = rowan.transform.position + rowan.transform.forward * 1.1f + Vector3.up * .45f;
                    cube.transform.localScale = Vector3.one * .9f;
                    block = cube.AddComponent<Rigidbody>();
                    block.mass = 60;
                    block.constraints = RigidbodyConstraints.FreezeRotation;
                    blockStart = block.position;
                    Next();
                }
                else if (stage == 2 && t > 2.2)
                {
                    float moved = Vector3.ProjectOnPlane(block.position - blockStart, Vector3.up).magnitude;
                    Require(moved > .4f, $"walking into a 60 kg block pushes it ({moved:F2} m)");
                    Debug.Log("Interact smoke passed.");
                    Finish(0);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(1);
            }
        }

        private static void Next() { stage++; started = EditorApplication.timeSinceStartup; }

        private static void Require(bool ok, string label)
        {
            if (!ok) throw new Exception("Interact smoke failed: " + label);
            Debug.Log("Interact smoke verified: " + label);
        }

        private static void Finish(int code)
        {
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }
    }
}
