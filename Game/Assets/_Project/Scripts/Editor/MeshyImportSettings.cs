#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Automatic import settings for everything dropped into Assets/_Project/Art/Models/Meshy/.
    ///   Characters/  -> Humanoid rig; clips named *idle*, *walk*, *run*, *captive* loop and play in place.
    ///   everything else (Weapons/, Props/) -> static mesh, no rig, no animation.
    /// </summary>
    public class MeshyImportSettings : AssetPostprocessor
    {
        public const string Root = "Assets/_Project/Art/Models/Meshy";

        static bool InMeshy(string path)
        {
            var p = path.Replace('\\', '/');
            return p.StartsWith(Root + "/") || p.StartsWith("Assets/_Project/Resources/Pickups/");   // gear spawned at runtime
        }
        static bool IsCharacter(string path) => path.Replace('\\', '/').Contains("/Characters/");

        void OnPreprocessModel()
        {
            if (!InMeshy(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.importCameras = false;
            mi.importLights = false;

            if (IsCharacter(assetPath))
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = true;
            }
            else
            {
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
            }
        }

        void OnPreprocessAnimation()
        {
            if (!InMeshy(assetPath) || !IsCharacter(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            string file = Path.GetFileNameWithoutExtension(assetPath);
            var clips = mi.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                var c = clips[i];
                // One clip per file (Meshy) -> name it after the file; many clips per file (Quaternius) -> keep clip names.
                if (clips.Length == 1) c.name = file;
                string n = (c.name + " " + file).ToLowerInvariant();
                bool loop = (n.Contains("idle") || n.Contains("walk") || n.Contains("run") || n.Contains("captive")) && !n.Contains("death");
                c.loopTime = loop;
                c.loopPose = loop;
                // Play in place: the NavMeshAgent moves the guard, not the animation.
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
                clips[i] = c;
            }
            mi.clipAnimations = clips;
        }

        /// <summary>Character textures (extracted from Mixamo FBX): normal maps flagged, size capped for phones.</summary>
        void OnPreprocessTexture()
        {
            if (!InMeshy(assetPath) || !IsCharacter(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            if (n.Contains("normal")) ti.textureType = TextureImporterType.NormalMap;
            ti.maxTextureSize = 2048;
            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 1024;
            android.format = TextureImporterFormat.ASTC_6x6;
            ti.SetPlatformTextureSettings(android);
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!InMeshy(assetPath) || !IsCharacter(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            // animation-only files (Guard_Walk, Extra/...) have a skeleton but no body - that's expected
            string file = Path.GetFileNameWithoutExtension(assetPath);
            bool animationOnly = file.Contains("_") || assetPath.Replace('\\', '/').Contains("/Extra/");
            if (!animationOnly && mi.animationType == ModelImporterAnimationType.Human && root.GetComponentInChildren<SkinnedMeshRenderer>() == null)
                Debug.LogWarning($"[Meshy] {assetPath} has no skinned mesh. Characters must be RIGGED in Meshy before download.");
        }
    }
}
#endif
