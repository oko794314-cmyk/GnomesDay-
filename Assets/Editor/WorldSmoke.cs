using System;
using GnomesDay.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GnomesDay.Editor
{
    // Batch check of the world generator: builds the route for several seeds in edit mode and reports length, climb,
    // bridges, ropes, mushrooms and camps.  -executeMethod GnomesDay.Editor.WorldSmoke.Run
    public static class WorldSmoke
    {
        public static void Run()
        {
            int code = 0;
            try
            {
                foreach (int seed in new[] { 2026333, 2026334, 2026335, 7, 12345 })
                {
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    var go = new GameObject("gen");
                    var gen = go.AddComponent<WorldGen>();
                    gen.seed = seed; gen.dailySeed = false;
                    var mat = new Material(Shader.Find("Gnomes Day/Clay"));
                    gen.ground = gen.rock = gen.wood = gen.rope = gen.leaves = gen.mushroom = gen.water = gen.glow = mat;
                    var t0 = DateTime.Now;
                    gen.GenerateForSeed(seed);
                    int bridges = UnityEngine.Object.FindObjectsByType<SwayBridge>(FindObjectsSortMode.None).Length;
                    int ropes = UnityEngine.Object.FindObjectsByType<ClimbRope>(FindObjectsSortMode.None).Length;
                    int camps = UnityEngine.Object.FindObjectsByType<WorldCheckpoint>(FindObjectsSortMode.None).Length;
                    int goals = UnityEngine.Object.FindObjectsByType<WorldGoal>(FindObjectsSortMode.None).Length;
                    int renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Length;
                    Debug.Log($"WORLD {gen.Summary} | bridges {bridges} ropes {ropes} camps {camps} goal {goals} renderers {renderers} | {(DateTime.Now - t0).TotalMilliseconds:F0} ms");
                    if (goals != 1 || camps < 5) { Debug.LogError("WORLD invalid"); code = 1; }
                }
            }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }
    }
}
