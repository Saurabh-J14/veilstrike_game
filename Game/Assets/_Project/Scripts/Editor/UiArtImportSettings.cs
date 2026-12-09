using UnityEditor;
using UnityEngine;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Import rules for the generated UI art (Tools/Art/make_ui_art.py):
    ///  Resources/UI/*   -> Sprite, no mipmaps, crisp alpha (Panel gets a 9-slice border)
    ///  Art/Branding/*   -> app icon textures, uncompressed
    /// </summary>
    public class UiArtImportSettings : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            string p = assetPath.Replace('\\', '/');
            var ti = (TextureImporter)assetImporter;
            if (p.Contains("/_Project/Resources/UI/"))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.maxTextureSize = 1024;
                if (p.EndsWith("/Panel.png")) ti.spriteBorder = new Vector4(40, 40, 40, 40);
            }
            else if (p.Contains("/_Project/Art/Branding/"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.npotScale = TextureImporterNPOTScale.None;
            }
        }
    }
}
