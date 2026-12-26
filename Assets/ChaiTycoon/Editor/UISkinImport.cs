using UnityEditor;
using UnityEngine;

namespace ChaiTycoon.EditorTools
{
    /// <summary>
    /// Import settings for the UI pieces Art/UI/copy_ui_skin.ps1 writes to ChaiTycoon/UISkin (packed into the
    /// Resources/UISkin sprite atlas, see UISkinAtlas) and Resources/UISkinLoose (the big panels and the arrow).
    /// They import as single sprites at 150 PPU, full-rect, with the 9-slice borders UI/Skin.cs lists. No mipmaps
    /// (screen UI), clamped. The atlas pieces stay uncompressed: only the atlas ships, and it is compressed once
    /// (compressing the pieces too would compress them twice). The loose ones are crunch-compressed to keep the
    /// WebGL build small (the script pads every image to a multiple of 4 px so it can be block-compressed).
    /// </summary>
    public class UISkinImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            var p = assetPath.Replace('\\', '/');
            bool packed = p.Contains("/ChaiTycoon/UISkin/");
            if (!packed && !p.Contains("/Resources/UISkinLoose/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = Skin.PPU;
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;     // 9-slicing needs the full rectangle
            st.spriteAlignment = (int)SpriteAlignment.Center;
            st.spriteGenerateFallbackPhysicsShape = false;
            ti.SetTextureSettings(st);
            ti.spriteBorder = Skin.BorderForFile(System.IO.Path.GetFileNameWithoutExtension(assetPath));
            ti.sRGBTexture = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 2048;
            if (packed)
            {
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.crunchedCompression = false;
            }
            else
            {
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.crunchedCompression = true;
                ti.compressionQuality = 85;
            }
        }
    }
}
