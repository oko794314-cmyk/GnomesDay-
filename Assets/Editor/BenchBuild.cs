using System;
using UnityEditor;

namespace GnomesDay.Editor
{
    // Player build for GDBenchmark: turns on frame timing stats (CPU/GPU ms in the bench report), then runs the normal
    // Windows build. -executeMethod GnomesDay.Editor.BenchBuild.Run   (GD_BUILD_DIR selects the output folder)
    public static class BenchBuild
    {
        public static void Run()
        {
            PlayerSettings.enableFrameTimingStats = true;
            PlayerSettings.fullScreenMode = UnityEngine.FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            GameBuild.BuildWindows();
        }
    }
}
