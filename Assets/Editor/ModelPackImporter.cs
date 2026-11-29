using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GnomesDay.Editor
{
    // Imports the Blender model pack (Assets/ModelPack/Models/*.fbx). Each asset has its own 0..1 UV layout for hand painting.
    // Material per asset: if Textures/<Asset>_Albedo.png exists it gets its own Painted material with that texture,
    // otherwise it uses the shared plain family material (PK_Wood, PK_Stone, ...) tinted with the family colour.
    // GPU instancing on; one prefab per asset in Assets/ModelPack/Prefabs. Menu: Gnomes Day/Import Model Pack,
    // batch: -executeMethod GnomesDay.Editor.ModelPackImporter.RunBatch
    public static class ModelPackImporter
    {
        private const string Root = "Assets/ModelPack";

        [MenuItem("Gnomes Day/Import Model Pack")]
        public static void Run()
        {
            Directory.CreateDirectory(Root + "/Materials");
            Directory.CreateDirectory(Root + "/Prefabs");
            AssetDatabase.Refresh();
            var models = Directory.GetFiles(Root + "/Models", "*.fbx").Select(p => p.Replace('\\', '/')).ToArray();
            int made = 0;
            foreach (var path in models)
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (importer == null) continue;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.importAnimation = false; importer.importCameras = importer.importLights = false;
                importer.indexFormat = ModelImporterIndexFormat.UInt32;
                string asset = Path.GetFileNameWithoutExtension(path);
                foreach (var src in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().Select(m => m.name).Distinct().ToArray())
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src), Pick(asset, src));
                importer.SaveAndReimport();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterials = r.sharedMaterials.Select(m => m ? Pick(asset, m.name) : m).ToArray();
                    bool small = r.bounds.size.magnitude < 2.2f;
                    if (small && r.sharedMaterials.Any(m => m && m.name.Contains("Foliage"))) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                PrefabUtility.SaveAsPrefabAsset(go, $"{Root}/Prefabs/{Path.GetFileNameWithoutExtension(path)}.prefab");
                UnityEngine.Object.DestroyImmediate(go);
                made++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Model pack: {made} prefabs, materials {string.Join(", ", Directory.GetFiles(Root + "/Materials", "*.mat").Select(Path.GetFileNameWithoutExtension))}");
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        private static readonly System.Collections.Generic.Dictionary<string, Color> Tint = new System.Collections.Generic.Dictionary<string, Color>
        {
            { "PK_Wood", new Color(.62f, .45f, .30f) }, { "PK_Stone", new Color(.62f, .62f, .64f) }, { "PK_Mushroom", new Color(.92f, .85f, .80f) },
            { "PK_Fabric", new Color(.88f, .80f, .66f) }, { "PK_Metal", new Color(.32f, .31f, .30f) }, { "PK_Foliage", new Color(.42f, .66f, .26f) },
        };

        // Glow parts always use the emissive family material; other parts use the asset's own hand-painted texture when it exists.
        private static Material Pick(string asset, string sourceName)
        {
            string fam = sourceName.Split(' ')[0].Split('.')[0];
            if (fam == "PK_Glow") return Family(fam, null, fam);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/{asset}_Albedo.png");
            return tex ? Family(asset, tex, fam) : Family(fam, null, fam);
        }

        private static Material Family(string matName, Texture2D tex, string fam)
        {
            string path = $"{Root}/Materials/{matName}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Gnomes Day/Painted"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = Shader.Find("Gnomes Day/Painted");
            m.mainTexture = tex ? tex : Texture2D.whiteTexture;
            m.SetColor("_Color", tex ? Color.white : (Tint.TryGetValue(fam, out var c) ? c : Color.white));
            m.enableInstancing = true;
            if (fam == "PK_Glow")
            {
                m.mainTexture = Texture2D.whiteTexture;
                m.SetColor("_Color", new Color(1f, .75f, .4f));
                m.SetColor("_Glow", new Color(2.2f, 1.3f, .55f));
            }
            if (fam == "PK_Foliage") { m.SetFloat("_Wind", .09f); m.SetFloat("_Wrap", .6f); }
            if (fam == "PK_Metal") m.SetFloat("_Glossiness", .45f);
            if (fam == "PK_Mushroom") m.SetFloat("_Glossiness", .3f);
            // no hand-painted texture yet: textured storybook surface (CC0 detail + the asset's vertex paint)
            if (!tex && fam != "PK_Glow")
            {
                if (fam == "PK_Foliage")
                {
                    m.shader = Shader.Find("Gnomes Day/Surface");
                    m.color = Color.white;
                    m.SetTexture("_MainTex", SurfaceLibrary.Tex("Moss", false)); m.SetTexture("_BumpMap", SurfaceLibrary.Tex("Moss", true));
                    m.SetFloat("_Scale", .8f); m.SetFloat("_BumpScale", .5f); m.SetFloat("_DetailContrast", .7f);
                    m.SetFloat("_PaintAmount", 1); m.SetFloat("_TopAmount", 0); m.SetFloat("_Wind", .05f); m.SetFloat("_Glossiness", .05f);
                }
                else
                {
                    SurfaceLibrary.Apply(m, fam.ToLowerInvariant());
                    m.color = Color.white;
                    m.SetFloat("_PaintAmount", 1);
                }
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
