using System.IO;
using UnityEditor;
using UnityEngine;

namespace GnomesDay.Editor
{
    // Textured "storybook realism" surfaces. The detail textures in Assets/Art/Surface/Textures come from CC0 Poly Haven
    // scans (see Assets/Art/Surface/CREDITS.txt), stylised by GnomesDay_Maps/Textures_CC0/stylize.py.
    // Apply(material) turns a map/pack material into the Gnomes Day/Surface shader with the right family textures,
    // keeping its palette colour and the Blender vertex paint. Unknown names are returned unchanged.
    public static class SurfaceLibrary
    {
        public const string TexDir = "Assets/Art/Surface/Textures";

        public static Material Apply(Material m, string lowerName)
        {
            if (!m) return m;
            string n = lowerName;
            if (n.Contains("glow") || n.Contains("flame") || n.Contains("water") || n.Contains("foam") || n.Contains("cloud") ||
                n.Contains("ember") || n.Contains("window") || n.Contains("shaft") || n.Contains("mist") || n.Contains("firefl") ||
                n.Contains("stream") || n.Contains("glass") || n.Contains("lily") || n.Contains("lotus") || n.Contains("stew") ||
                n.Contains("fx_")) return m;

            string fam = null, top = null;
            float scale = .5f, topAmount = 0, ground = 0, gloss = .1f, metal = 0, bump = .8f, contrast = .85f, paint = 1;
            if (n.Contains("ground") || n.Contains("turf")) { fam = "Dirt"; top = "Grass"; ground = 1; scale = .35f; }
            else if (n.Contains("mossrock") || n.Contains("cliff")) { fam = "Rock"; top = "Moss"; topAmount = .45f; scale = .22f; }
            else if (n.Contains("rock") || n.Contains("boulder")) { fam = "Rock"; top = "Moss"; topAmount = .3f; scale = .3f; }
            else if (n.Contains("stone")) { fam = "Rock"; top = "Moss"; topAmount = .2f; scale = .45f; }
            else if (n.Contains("bark") || n.Contains("stump") || n.Contains("trunk") || n.Contains("root")) { fam = "Bark"; top = "Moss"; topAmount = .18f; scale = .45f; }
            else if (n.Contains("wood") || n.Contains("plank") || n.Contains("props") || n.Contains("roof") || n.Contains("door")) { fam = "Wood"; scale = .7f; }
            else if (n.Contains("canvas") || n.Contains("banner") || n.Contains("leather") || n.Contains("rope") || n.Contains("straw") || n.Contains("fabric")) { fam = "Fabric"; scale = 1.6f; bump = .6f; }
            else if (n.Contains("iron") || n.Contains("brass") || n.Contains("metal")) { fam = "Metal"; scale = .9f; gloss = .45f; metal = n.Contains("brass") ? .7f : .4f; }
            else if (n.Contains("mush") || n.Contains("fungus") || n.Contains("parasol") || n.Contains("plaster") || n.Contains("acorn") || n.Contains("pumpkin")) { fam = "Soft"; scale = .35f; bump = .35f; contrast = .6f; gloss = .25f; }
            else if (n.Contains("leaves") || n.Contains("leaf") || n.Contains("bush") || n.Contains("foliage")) return m;   // Foliage shader keeps these
            if (fam == null) return m;

            var surface = Shader.Find("Gnomes Day/Surface");
            if (!surface) return m;
            Color c = m.HasProperty("_Color") ? m.color : Color.white;
            Color glow = m.HasProperty("_Glow") ? m.GetColor("_Glow") : Color.black;
            if (m.shader != surface) m.shader = surface;
            m.color = c;
            m.SetColor("_Glow", glow);
            m.SetTexture("_MainTex", Tex(fam, false));
            m.SetTexture("_BumpMap", Tex(fam, true));
            m.SetFloat("_Scale", scale);
            m.SetFloat("_BumpScale", bump);
            m.SetFloat("_DetailContrast", contrast);
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_PaintAmount", paint);
            m.SetFloat("_GroundMode", ground);
            m.SetFloat("_TopAmount", topAmount);
            if (top != null)
            {
                m.SetTexture("_TopTex", Tex(top, false));
                m.SetTexture("_TopBump", Tex(top, true));
                m.SetFloat("_TopScale", top == "Grass" ? .3f : .55f);
            }
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Texture2D Tex(string fam, bool normal)
        {
            string path = $"{TexDir}/GD_{fam}_{(normal ? "Normal" : "Albedo")}.png";
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                bool dirty = false;
                if (normal && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (imp.anisoLevel != 4) { imp.anisoLevel = 4; dirty = true; }
                if (imp.maxTextureSize != 1024) { imp.maxTextureSize = 1024; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        [MenuItem("Gnomes Day/Reimport Surface Textures")]
        public static void ReimportTextures()
        {
            foreach (var f in Directory.GetFiles(TexDir, "*.png"))
            {
                string fam = Path.GetFileNameWithoutExtension(f).Replace("GD_", "").Replace("_Albedo", "").Replace("_Normal", "");
                Tex(fam, f.Contains("_Normal"));
            }
        }
    }
}
