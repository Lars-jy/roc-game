using System;
using UnityEditor;
using UnityEngine;

namespace Roc.EditorTools
{
    public sealed class RocArtImport : AssetPostprocessor
    {
        bool IsArt => assetPath.StartsWith("Assets/Resources/Roc/Art/", StringComparison.Ordinal);

        void OnPreprocessTexture()
        {
            if (!IsArt) return;
            var texture = (TextureImporter)assetImporter;
            texture.textureType = TextureImporterType.Sprite;
            texture.spriteImportMode = SpriteImportMode.Single;
            texture.spritePixelsPerUnit = 100;
            texture.alphaIsTransparency = true;
            texture.mipmapEnabled = false;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.maxTextureSize = 4096;
            texture.textureCompression = TextureImporterCompression.CompressedHQ;

            // Configure crisp 9-slice borders & tiling for generated UI frames
            if (assetPath.StartsWith("Assets/Resources/Roc/Art/UI/", StringComparison.Ordinal))
            {
                string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
                if (file == "board-texture")
                    texture.wrapMode = TextureWrapMode.Repeat;
                else if (file == "paper-sheet")
                    texture.spriteBorder = new Vector4(20, 20, 20, 20);
                else if (file == "a4-sheet")
                    texture.spriteBorder = new Vector4(12, 20, 20, 12);
                else if (file == "polaroid-top" || file == "question-sheet")
                    texture.spriteBorder = new Vector4(16, 18, 18, 16);
                else if (file == "dialog-dark" || file == "talk-panel" || file == "progress-panel" || file == "reader-shell" || file == "card-vintage")
                    texture.spriteBorder = new Vector4(16, 16, 16, 16);
                else if (file == "nameplate" || file == "controls-dock" || file.StartsWith("btn-", StringComparison.Ordinal))
                    texture.spriteBorder = new Vector4(12, 12, 12, 12);
                else if (file == "table-cell" || file == "table-head" || file == "chip-tag" || file == "number-input-bg")
                    texture.spriteBorder = new Vector4(6, 6, 6, 6);
                texture.textureCompression = TextureImporterCompression.Uncompressed;
            }

            var mobile = texture.GetPlatformTextureSettings("Android");
            mobile.overridden = true;
            bool isUi = assetPath.StartsWith("Assets/Resources/Roc/Art/UI/", StringComparison.Ordinal);
            bool isMaterial = assetPath.StartsWith("Assets/Resources/Roc/Art/materials/", StringComparison.Ordinal);
            bool isLargeBg = assetPath.Contains("/branding/") || assetPath.Contains("/receipt-window-v1/") || assetPath.Contains("/characters-room-v1/") || assetPath.Contains("/ending-demo/");
            mobile.maxTextureSize = isUi ? 512 : 1024;
            mobile.format = isUi ? TextureImporterFormat.ASTC_6x6
                : (isMaterial || isLargeBg) ? TextureImporterFormat.ASTC_8x8
                : TextureImporterFormat.ASTC_6x6;
            mobile.compressionQuality = 50;
            texture.SetPlatformTextureSettings(mobile);
        }

        void OnPreprocessAudio()
        {
            if (!IsArt) return;
            var audio = (AudioImporter)assetImporter;
            bool longTrack = assetPath.Contains("/music/") || assetPath.Contains("/ending-demo/");
            var choice = audio.defaultSampleSettings;
            choice.loadType = longTrack ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            choice.compressionFormat = AudioCompressionFormat.Vorbis;
            choice.quality = longTrack ? .52f : .72f;
            choice.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            audio.defaultSampleSettings = choice;
            audio.loadInBackground = longTrack;

            // Compact mobile audio settings for Android APK (< 50 MB target) without affecting PC quality
            if (!longTrack) audio.forceToMono = true;
            var android = new AudioImporterSampleSettings
            {
                loadType = longTrack ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = longTrack ? .16f : .20f,
                sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate,
                sampleRateOverride = longTrack ? 32000u : 22050u
            };
            audio.SetOverrideSampleSettings("Android", android);
        }

        [MenuItem("R.O.C./重导入原生素材")]
        public static void Reimport() =>
            AssetDatabase.ImportAsset("Assets/Resources/Roc/Art",
                ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
    }
}
