#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Realistic gun surfaces. When a gun model (Art/Models/Meshy/Weapons/*.fbx) is imported, its flat-colour materials
    /// get the tileable detail textures from Art/Textures/Guns (Tools/Art/make_gun_textures.py), matched by material name:
    ///   *Steel*   -> GunMetal  (brushed, milled, worn edges; metallic, varied gloss)
    ///   Polymer*  -> Polymer   (stippled satin)
    ///   Wood*     -> Wood      (oiled walnut grain along the stock)
    ///   Rubber    -> Rubber    (diamond knurl)
    /// The models carry metre-scale UVs (build_weapons.py world_uvs), so the tiling below is "repeats per metre".
    /// Guns look the same everywhere they appear: first-person view, third-person hands, pickups, the guards' drops.
    /// </summary>
    public class GunSkins : AssetPostprocessor
    {
        const string GunDir = "Assets/_Project/Art/Models/Meshy/Weapons/";
        const string TexDir = "Assets/_Project/Art/Textures/Guns/";

        public override int GetPostprocessOrder() => 50;   // after URP's own FBX material setup

        static (string tex, float tiling)? SkinFor(string materialName)
        {
            string n = materialName.ToLowerInvariant();
            if (n.Contains("steel")) return ("GunMetal", 10f);
            if (n.Contains("polymer")) return ("Polymer", 12f);
            if (n.Contains("wood")) return ("Wood", 4f);
            if (n.Contains("rubber")) return ("Rubber", 16f);
            return null;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(TexDir)) return;
            var ti = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath);
            ti.textureType = n.EndsWith("_Normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = n.EndsWith("_Albedo");
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.maxTextureSize = 512;
            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 512;
            android.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(android);
        }

        void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
        {
            if (!assetPath.Replace('\\', '/').StartsWith(GunDir)) return;
            var skin = SkinFor(description.materialName ?? material.name);
            if (skin == null) return;
            var (tex, tiling) = skin.Value;
            string albedoPath = $"{TexDir}{tex}_Albedo.png", maskPath = $"{TexDir}{tex}_Mask.png", normalPath = $"{TexDir}{tex}_Normal.png";
            // the textures must be imported before this model (and a texture change re-imports the guns)
            context.DependsOnArtifact(albedoPath);
            context.DependsOnArtifact(maskPath);
            context.DependsOnArtifact(normalPath);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (!albedo) return;

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit && material.shader != lit)
            {
                Color c = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
                material.shader = lit;
                material.SetColor("_BaseColor", c);
            }
            if (description.TryGetProperty("DiffuseColor", out Vector4 diffuse))
                material.SetColor("_BaseColor", new Color(diffuse.x, diffuse.y, diffuse.z, 1f));

            material.SetTexture("_BaseMap", albedo);
            material.SetTextureScale("_BaseMap", Vector2.one * tiling);
            if (material.HasProperty("_MainTex")) { material.SetTexture("_MainTex", albedo); material.SetTextureScale("_MainTex", Vector2.one * tiling); }
            if (mask)
            {
                material.SetTexture("_MetallicGlossMap", mask);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
                material.SetFloat("_Metallic", 1f);
                material.SetFloat("_Smoothness", 1f);   // smoothness = mask alpha x this
            }
            if (normal)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", tex == "Rubber" ? 1f : 0.7f);
                material.EnableKeyword("_NORMALMAP");
            }
        }

        /// <summary>Re-imports the gun models once if they were imported before the textures existed.</summary>
        public static void EnsureApplied()
        {
            var rifle = AssetDatabase.LoadAllAssetsAtPath(GunDir + "Rifle.fbx").OfType<Material>().ToList();
            if (rifle.Count == 0 || rifle.Any(m => m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap"))) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { GunDir.TrimEnd('/') }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            Debug.Log("[GunSkins] Gun models re-imported with surface textures.");
        }
    }
}
#endif
