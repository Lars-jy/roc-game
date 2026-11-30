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
            bool isSoftMask = assetPath.Contains("shadow-alpha")
                || assetPath.Contains("glass-light-scope")
                || assetPath.Contains("warm-face-regions")
                || assetPath.Contains("fang-mouth-region");
            bool isCoverArt = assetPath.Contains("/branding/") && !isSoftMask;
            bool isEnding = assetPath.Contains("/ending-demo/");
            bool isMaterial = assetPath.StartsWith("Assets/Resources/Roc/Art/materials/", StringComparison.Ordinal);
            bool isUi = assetPath.StartsWith("Assets/Resources/Roc/Art/UI/", StringComparison.Ordinal);
            bool isWideScene = assetPath.Contains("/reception/scenes/")
                || assetPath.Contains("/receipt-window-v1/")
                || assetPath.Contains("/characters-room-v1/");

            if (isSoftMask)
            {
                // Smooth shader masks look identical at 512px
                mobile.maxTextureSize = 512;
                mobile.format = TextureImporterFormat.ASTC_8x8;
                mobile.compressionQuality = 50;
            }
            else if (isCoverArt || isEnding || isMaterial)
            {
                // Maximum native 2048px near-lossless ASTC 4x4 HD for start cover, all 13 PDF docs, and ending video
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
            else if (isWideScene)
            {
                mobile.maxTextureSize = 2048;
                mobile.format = TextureImporterFormat.ASTC_6x6;
                mobile.compressionQuality = 65;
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
            bool isEndingAudio = assetPath.Contains("/ending-demo/");
            bool isMusic = assetPath.Contains("/music/");
            bool longTrack = isMusic || isEndingAudio;
            var choice = audio.defaultSampleSettings;
            choice.loadType = longTrack ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            choice.compressionFormat = AudioCompressionFormat.Vorbis;
            choice.quality = longTrack ? .52f : .72f;
            choice.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            audio.defaultSampleSettings = choice;
            audio.loadInBackground = longTrack;

            // Keep ending soundtrack stereo HD; use valid 22050 Hz mono Vorbis on mobile for BGM & voice to fit full 2048px ASTC 4x4 visuals under ~48 MB
            audio.forceToMono = !isEndingAudio;
            var android = new AudioImporterSampleSettings
            {
                loadType = longTrack ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad,
                compressionFormat = AudioCompressionFormat.Vorbis,
                quality = isEndingAudio ? .28f : isMusic ? .16f : .20f,
                sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate,
                sampleRateOverride = isEndingAudio ? 44100u : 22050u
            };
            audio.SetOverrideSampleSettings("Android", android);
        }

        [MenuItem("R.O.C./重导入原生素材")]
        public static void Reimport() =>
            AssetDatabase.ImportAsset("Assets/Resources/Roc/Art",
                ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
    }
}
