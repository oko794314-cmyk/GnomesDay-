using System;
using System.Linq;
using GnomesDay.Puzzles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    // Play-mode check for the forest dungeon: every puzzle door starts shut and opens once its puzzle is solved.
    // -executeMethod GnomesDay.Editor.PuzzleSmoke.Run   (environment GD_MAP, default ForestCamp)
    [InitializeOnLoad]
    public static class PuzzleSmoke
    {
        private const string Key = "GnomesDay.PuzzleSmoke";
        private static double started;
        private static int stage;

        static PuzzleSmoke()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            string map = Environment.GetEnvironmentVariable("GD_MAP");
            if (string.IsNullOrEmpty(map)) map = "ForestCamp";
            EditorSceneManager.OpenScene(TrailBuilder.MapScenePath(map));
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static PuzzleDoor Door(string g) => Object.FindObjectsByType<PuzzleDoor>(FindObjectsSortMode.None).FirstOrDefault(d => d.group == g);

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (started == 0) started = EditorApplication.timeSinceStartup;
                double t = EditorApplication.timeSinceStartup - started;
                if (stage == 0 && t > 1.0)
                {
                    var doors = Object.FindObjectsByType<PuzzleDoor>(FindObjectsSortMode.None);
                    Require(doors.Length >= 3, $"three puzzle doors in the dungeon (found {doors.Length})");
                    Require(doors.All(d => !d.open), "every door starts shut");
                    Require(Object.FindObjectsByType<Lever>(FindObjectsSortMode.None).Length == 3, "three levers");
                    Require(Object.FindObjectsByType<RuneStone>(FindObjectsSortMode.None).Length == 4, "four rune drums");
                    Require(Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Length >= 1, "pressure plate");
                    Require(Object.FindObjectsByType<PushBlock>(FindObjectsSortMode.None).Length >= 1, "push block");
                    foreach (var l in Object.FindObjectsByType<Lever>(FindObjectsSortMode.None))
                        if (!l.Solved) l.Interact(null);
                    stage = 1; started = EditorApplication.timeSinceStartup;
                }
                else if (stage == 1 && t > 1.0)
                {
                    Require(Door("A").open, "levers in the hinted positions open door A");
                    var block = Object.FindObjectsByType<PushBlock>(FindObjectsSortMode.None).First().GetComponent<Rigidbody>();
                    var plate = Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).First();
                    Require(!Door("B").open, "door B shut before the block is on the plate");
                    block.position = plate.transform.position + Vector3.up * .05f;
                    stage = 2; started = EditorApplication.timeSinceStartup;
                }
                else if (stage == 2 && t > 1.5)
                {
                    Require(Door("B").open, "the push block on the plate opens door B");
                    foreach (var r in Object.FindObjectsByType<RuneStone>(FindObjectsSortMode.None))
                        for (int i = 0; i < 4 && !r.Solved; i++) r.Interact(null);
                    stage = 3; started = EditorApplication.timeSinceStartup;
                }
                else if (stage == 3 && t > 1.0)
                {
                    Require(Door("C").open, "matching runes open the treasure gate");
                    Debug.Log("Puzzle smoke passed");
                    Finish(0);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(1);
            }
        }

        private static void Require(bool condition, string label)
        {
            if (!condition) throw new Exception("Puzzle smoke failed: " + label);
            Debug.Log("Puzzle smoke verified: " + label);
        }

        private static void Finish(int code)
        {
            SessionState.SetBool(Key, false);
            EditorApplication.update -= Tick;
            EditorApplication.ExitPlaymode();
            EditorApplication.Exit(code);
        }
    }
}
