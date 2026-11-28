using UnityEditor;
using UnityEditor.SceneManagement;

namespace GnomesDay.Editor
{
    // Opens the starting world and enters Play mode, so the title screen appears straight away.
    // Menu: Gnomes Day/Play From Forest Camp, or -executeMethod GnomesDay.Editor.PlayGame.Open
    public static class PlayGame
    {
        [MenuItem("Gnomes Day/Play From Forest Camp")]
        public static void Open()
        {
            EditorSceneManager.OpenScene(TrailBuilder.MapScenePath("ForestCamp"));
            EditorApplication.EnterPlaymode();
        }
    }
}
