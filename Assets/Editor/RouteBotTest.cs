using System;
using System.IO;
using GnomesDay.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    // Plays the hand-designed world (GD_ROUTE = A easy / B hard / C medium) in the editor with RouteBot and writes RouteBot.txt (failures per waypoint).
    // -executeMethod GnomesDay.Editor.RouteBotTest.Run   (GD_SEED picks the seed, GD_TIMESCALE speeds it up)
    [InitializeOnLoad]
    public static class RouteBotTest
    {
        private const string Key = "GnomesDay.RouteBotTest";
        private static RouteBot bot;
        private static double started;

        static RouteBotTest()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(TrailBuilder.MapWorldScene);
            PlayerPrefs.SetInt("GnomesDay.startNew", 1);
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (!bot)
                {
                    var map = Object.FindFirstObjectByType<WorldMap>();
                    if (!map || map.botPaths.Count == 0) return;
                    string route = Environment.GetEnvironmentVariable("GD_ROUTE");
                    char rc = string.IsNullOrEmpty(route) ? 'A' : route[0];
                    var fe = Object.FindFirstObjectByType<TrailFrontEnd>();
                    if (fe && !fe.Started) fe.Play(false);
                    if (float.TryParse(Environment.GetEnvironmentVariable("GD_TIMESCALE"), out float ts)) Time.timeScale = ts;
                    bot = map.gameObject.AddComponent<RouteBot>();
                    bot.path = map.botPaths[rc];
                    bot.title = $"route {rc}: {map.Summary}";
                    bot.describe = p => $"tier {MapDesign.Tier(p.x, p.z, p.y) + 1} ({p.x:F0}, {p.y:F0}, {p.z:F0})";
                    started = EditorApplication.timeSinceStartup;
                }
                if (bot.Done || EditorApplication.timeSinceStartup - started > 3600)
                {
                    File.WriteAllText($"RouteBot_{Environment.GetEnvironmentVariable("GD_ROUTE") ?? "A"}.txt", bot.Report);
                    Debug.Log("ROUTEBOT\n" + bot.Report);
                    Finish(bot.Done ? 0 : 1);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(1);
            }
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
