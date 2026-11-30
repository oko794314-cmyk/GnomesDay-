using UnityEditor;
using UnityEngine;

namespace GnomesDay.Editor
{
    // Play-mode smokes time their stages in real seconds while Rowan's step clamps dt to 0.04 s. On a cold shader cache
    // (first URP run) the first seconds compile variants and the frame rate drops, so the gnome covers less ground than
    // the test expects. Ready() holds a test until 20 frames in a row ran faster than 30 FPS (or 25 s passed); once
    // ready it stays ready for the rest of the run.
    public static class SmokeWarmup
    {
        private static int good;
        private static double since = -1;
        private static bool done;

        public static bool Ready()
        {
            if (done) return true;
            if (!EditorApplication.isPlaying) return false;
            if (since < 0) since = EditorApplication.timeSinceStartup;
            good = Time.unscaledDeltaTime < 1f / 30f ? good + 1 : 0;
            done = good >= 20 || EditorApplication.timeSinceStartup - since > 25;
            if (done) Debug.Log($"Smoke warm-up done after {EditorApplication.timeSinceStartup - since:F1} s");
            return done;
        }
    }
}
