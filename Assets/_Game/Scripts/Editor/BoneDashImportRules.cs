using UnityEditor;
using UnityEngine;

namespace BoneDash.EditorTools
{
    /// <summary>Folder locations used by the editor tools.</summary>
    public static class P
    {
        public const string Root = "Assets/_Game";
        public const string Art = Root + "/Art";
        public const string Chars = Art + "/Characters";
        public const string Anims = Art + "/Animations";
        public const string Env = Art + "/Environment";
        public const string Pickups = Art + "/Pickups";
        public const string UI = Art + "/UI";
        public const string FX = Art + "/FX";
        public const string Fonts = Art + "/Fonts";
        public const string Audio = Root + "/Audio";
        public const string Music = Audio + "/Music";
        public const string SFX = Audio + "/SFX";
        public const string Gen = Root + "/Generated";
        public const string Prefabs = Root + "/Prefabs";
        public const string Scenes = Root + "/Scenes";
    }

    /// <summary>
    /// AssetPostprocessor = automatic import settings. Whenever a file is imported into one of
    /// our folders, Unity calls these methods first, so every model/texture/sound gets the
    /// right settings without clicking through the Inspector.
    /// </summary>
    public class BoneDashImportRules : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(P.Art)) return;
            var mi = (ModelImporter)assetImporter;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.isReadable = false;

            bool isCharacter = assetPath.StartsWith(P.Chars + "/") && !assetPath.Contains("/Props/");
            bool isAnimation = assetPath.StartsWith(P.Anims + "/");

            if (isCharacter || isAnimation)
            {
                // Generic rig: KayKit characters and the KayKit animation files share the same
                // skeleton (Rig_Medium), so clips from one file play on every character.
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = isAnimation;
                mi.optimizeGameObjects = false;
                if (isAnimation) mi.animationCompression = ModelImporterAnimationCompression.Optimal;
            }
            else
            {
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
            }
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(P.Anims + "/")) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                // "Rig_Medium|Idle_A" -> "Idle_A"
                int bar = c.name.LastIndexOf('|');
                if (bar >= 0) c.name = c.name.Substring(bar + 1);
                c.loopTime = IsLoop(c.name);
                c.loopPose = false;
                // keep characters on the spot: the code moves them, not the animation
                c.lockRootRotation = true;
                c.lockRootHeightY = false;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionXZ = true;
                c.keepOriginalPositionY = true;
            }
            mi.clipAnimations = clips;
        }

        public static bool IsLoop(string n) =>
            n.Contains("Idle") || n.Contains("Running") || n.Contains("Walking") ||
            n.Contains("Taunt") || n.Contains("Spinning") || n.Contains("Blocking") ||
            n == "Jump_Full_Short" || n.Contains("Sneaking") || n.Contains("Crouching");

        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            if (assetPath.StartsWith(P.UI + "/"))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
            }
            else if (assetPath.StartsWith(P.FX + "/"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
            }
            else if (assetPath.StartsWith(P.Art + "/"))
            {
                // KayKit colour-palette textures: tiny, keep them crisp
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Bilinear;
            }
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(P.Audio + "/")) return;
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            if (assetPath.StartsWith(P.Music + "/"))
            {
                // Music: stream from disk, don't keep the whole song in RAM.
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.5f;
                ai.forceToMono = false;
            }
            else
            {
                // Short sound effects: decompress once, play instantly.
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
                ai.forceToMono = true;
            }
            ai.defaultSampleSettings = s;
        }
    }
}
