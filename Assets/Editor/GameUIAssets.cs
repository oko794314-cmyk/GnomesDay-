using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GnomesDay.Editor
{
    // Makes sure Resources/GameUIPanel.asset exists: the PanelSettings GameUI renders with, using Unity's
    // default runtime theme (a theme is required, an empty runtime-made one breaks UI Toolkit styling).
    public static class GameUIAssets
    {
        private const string PanelPath = "Assets/Resources/GameUIPanel.asset";
        private const string ThemePath = "Assets/UI Toolkit/UnityThemes/UnityDefaultRuntimeTheme.tss";

        [InitializeOnLoadMethod]
        private static void Schedule() => EditorApplication.delayCall += Ensure;

        [MenuItem("Gnomes Day/Rebuild UI Panel Settings")]
        public static void Ensure()
        {
            if (AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath)) return;
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (!theme) { Debug.LogWarning("GameUI: default runtime theme not found at " + ThemePath); return; }
            System.IO.Directory.CreateDirectory("Assets/Resources");
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = .5f;
            panel.sortingOrder = 10;
            AssetDatabase.CreateAsset(panel, PanelPath);
            AssetDatabase.SaveAssets();
            Debug.Log("GameUI panel settings created: " + PanelPath);
        }
    }
}
