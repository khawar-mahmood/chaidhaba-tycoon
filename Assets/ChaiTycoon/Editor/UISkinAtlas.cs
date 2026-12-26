using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace ChaiTycoon.EditorTools
{
    /// <summary>
    /// Packs the painted UI pieces in ChaiTycoon/UISkin into one sprite atlas, Resources/UISkin, so the HUD's
    /// images share a texture and UGUI batches them (one draw call per piece before). The pieces themselves are
    /// outside Resources, so only the atlas ships. The big full-screen panels and the guide arrow live loose in
    /// Resources/UISkinLoose (Skin.KeepOutOfAtlas). Run Chai/Rebuild UI Atlas after copy_ui_skin.ps1 adds or
    /// removes pieces.
    /// </summary>
    public static class UISkinAtlas
    {
        public const string SkinFolder = "Assets/ChaiTycoon/UISkin";
        public const string AtlasPath = "Assets/ChaiTycoon/Resources/UISkin.spriteatlasv2";

        [MenuItem("Chai/Rebuild UI Atlas")]
        public static void Rebuild()
        {
            // sprite atlases are only used when the packer is on (V2: packed for play mode and builds)
            if (EditorSettings.spritePackerMode != SpritePackerMode.SpriteAtlasV2)
                EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;

            var sprites = new List<Object>();
            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { SkinFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Skin.KeepOutOfAtlas(Path.GetFileNameWithoutExtension(path))) continue;
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (s) sprites.Add(s);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(AtlasPath));
            var atlas = new SpriteAtlasAsset();
            atlas.Add(sprites.ToArray());
            SpriteAtlasAsset.Save(atlas, AtlasPath);
            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceUpdate);

            var imp = (SpriteAtlasImporter)AssetImporter.GetAtPath(AtlasPath);
            imp.includeInBuild = true;
            imp.packingSettings = new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                padding = 4,
                enableRotation = false,      // UGUI images don't support rotated sprites
                enableTightPacking = false,  // full rects: 9-slicing needs them
                enableAlphaDilation = true,
            };
            imp.textureSettings = new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 0,
            };
            var ps = imp.GetPlatformSettings("DefaultTexturePlatform");
            ps.maxTextureSize = 2048;
            ps.format = TextureImporterFormat.Automatic;
            ps.textureCompression = TextureImporterCompression.CompressedHQ;
            ps.crunchedCompression = true;
            ps.compressionQuality = 85;
            imp.SetPlatformSettings(ps);
            imp.SaveAndReimport();

            SpriteAtlasUtility.PackAllAtlases(EditorUserBuildSettings.activeBuildTarget);
            Debug.Log($"[UI atlas] {sprites.Count} sprites packed into {AtlasPath}");
        }
    }
}
