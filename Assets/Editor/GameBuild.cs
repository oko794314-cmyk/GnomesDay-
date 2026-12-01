using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GnomesDay.Editor
{
    // Windows build that starts in the Forest Camp title screen.
    // Menu: Gnomes Day/Build Windows Game, or -executeMethod GnomesDay.Editor.GameBuild.BuildWindows
    // (environment GD_BUILD_DIR overrides the output folder, default <project>/Builds/Windows).
    public static class GameBuild
    {
        [MenuItem("Gnomes Day/Build Windows Game")]
        public static void BuildWindowsMenu() => Build();

        public static void BuildWindows()
        {
            bool ok = false;
            try { ok = Build(); }
            catch (Exception e) { Debug.LogException(e); }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        private static bool Build()
        {
            string dir = Environment.GetEnvironmentVariable("GD_BUILD_DIR");
            if (string.IsNullOrEmpty(dir)) dir = System.IO.Path.GetFullPath("Builds/Windows");
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToList();
            // the hand-designed five-tier world is the main game; the hand-made maps stay in the build after it
            // the Mushroom Valley is the test build's game; then the designed world, else the Forest Camp
            string first = scenes.Contains(TrailBuilder.ValleyScene) ? TrailBuilder.ValleyScene
                : scenes.Contains(TrailBuilder.MapWorldScene) ? TrailBuilder.MapWorldScene : TrailBuilder.MapScenePath("ForestCamp");
            if (scenes.Remove(first)) scenes.Insert(0, first);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = System.IO.Path.Combine(dir, "GnomesDay.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log($"Gnomes Day build: {report.summary.result}, {report.summary.totalSize / 1048576} MB -> {dir}");
            return report.summary.result == BuildResult.Succeeded;
        }
    }
}
