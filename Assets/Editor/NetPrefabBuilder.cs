using System;
using System.IO;
using GnomesDay.Net;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace GnomesDay.Editor
{
    // Creates Assets/Resources/Network/GnomeAvatar.prefab: the NGO player object (NetworkObject + NetworkGnome).
    // Menu: Gnomes Day/Build Network Prefabs    batch: -executeMethod GnomesDay.Editor.NetPrefabBuilder.RunBatch
    public static class NetPrefabBuilder
    {
        public const string PrefabPath = "Assets/Resources/Network/GnomeAvatar.prefab";

        [MenuItem("Gnomes Day/Build Network Prefabs")]
        public static void Build()
        {
            Directory.CreateDirectory("Assets/Resources/Network");
            var go = new GameObject("GnomeAvatar");
            go.AddComponent<NetworkObject>();
            go.AddComponent<NetworkGnome>();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            Debug.Log("Network prefab saved: " + PrefabPath);
        }

        public static void RunBatch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
