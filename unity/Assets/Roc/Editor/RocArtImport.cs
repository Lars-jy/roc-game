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
            bool isCover = assetPath.Contains("/branding/");
            bool isUi = assetPath.StartsWith("Assets/Resources/Roc/Art/UI/", StringComparison.Ordinal);
            bool isMaterial = assetPath.StartsWith("Assets/Resources/Roc/Art/materials/", StringComparison.Ordinal);
            bool isEnding = assetPath.Contains("/ending-demo/");
            if (isCover)
            {
                // Keep start screen cover, title lettering & prism layers razor-sharp HD
                mobile.maxTextureSize = 2048;
                mobile.format = TextureImporterFormat.ASTC_4x4;
                mobile.compressionQuality = 85;
            }
            else if (isUi)
            {
                mobile.maxTextureSize = 1024;
                mobile.format = TextureImporterFormat.ASTC_4x4;
                mobile.compressionQuality = 75;
            }
            else if (isMaterial)
            {
                mobile.maxTextureSize = 1024;
                mobile.format = TextureImporterFormat.ASTC_6x6;
                mobile.compressionQuality = 70;
            }
            else if (isEnding)
            {
                mobile.maxTextureSize = 1024;
                mobile.format = TextureImporterFormat.ASTC_8x8;
                mobile.compressionQuality = 55;
            }
            else
            {
                mobile.maxTextureSize = 1024;
                mobile.format = TextureImporterFormat.ASTC_6x6;
                mobile.compressionQuality = 65;
            }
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

            // Balanced mobile audio (~47-48 MB total APK) without affecting PC quality
            if (!longTrack) audio.forceToMono = true;
            var android = new AudioImporterSampleSettings
            {
                loadType = longTrack ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = longTrack ? .20f : .24f,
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
