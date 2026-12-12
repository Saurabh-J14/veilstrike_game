#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Veilstrike > Build Android APK (test on phone)
    /// Sets the Android player settings and builds D:\VeilStrike\Builds\Veilstrike.apk.
    /// Signed with Unity's debug key: fine for testing on your own phone, NOT for the Play Store
    /// (that needs a release keystore + .aab, see Docs).
    /// </summary>
    public static class AndroidBuilder
    {
        const string OutDir = "../Builds";
        const string ApkName = "Veilstrike.apk";

        [MenuItem("Veilstrike/Build Android APK (test on phone)")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Veilstrike", "Stop Play mode first, then run this menu.", "OK");
                return;
            }
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("Veilstrike", "No scenes in the build list. Run 'Veilstrike > Build Starter Scenes' first.", "OK");
                return;
            }
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android &&
                !EditorUtility.DisplayDialog("Veilstrike",
                    "The project will switch to Android. The first time, Unity re-imports all assets for phones - " +
                    "this can take 5-15 minutes. Continue?", "Build", "Cancel"))
                return;

            if (!EnsureNewInputSystemOnly()) return;
            ApplyPlayerSettings();
            EnsureAlwaysIncludedShaders();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = false;      // .apk for direct install

            Directory.CreateDirectory(OutDir);
            string path = Path.GetFullPath(Path.Combine(OutDir, ApkName));
            // A stale or locked player-data cache (often antivirus scanning it mid-build) fails the build with
            // "Failed to write file: Library/PlayerDataCache/...". It is only a cache: clear it, and retry once clean.
            ClearPlayerDataCache();
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Failed)
            {
                Debug.LogWarning("[Veilstrike] Android build failed - clearing the build cache and trying once more.");
                ClearPlayerDataCache();
                options.options = BuildOptions.CleanBuildCache;
                report = BuildPipeline.BuildPlayer(options);
            }

            var s = report.summary;
            if (s.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Veilstrike] APK built: {path} ({s.totalSize / (1024 * 1024)} MB, {s.totalTime.TotalMinutes:F1} min)");
                EditorUtility.RevealInFinder(path);
                EditorUtility.DisplayDialog("Veilstrike",
                    $"APK ready:\n{path}\n\nSize: {s.totalSize / (1024 * 1024)} MB\n\n" +
                    "Copy it to your phone and open it to install (allow 'Install unknown apps' when asked).", "OK");
            }
            else
            {
                Debug.LogError($"[Veilstrike] Android build {s.result}: {s.totalErrors} errors. See the Console.");
                EditorUtility.DisplayDialog("Veilstrike", $"Build {s.result} with {s.totalErrors} errors.\nCheck the Console window.", "OK");
            }
        }

        /// <summary>
        /// Unity 6.6 refuses Android builds with Active Input Handling = "Both". Our code only uses the
        /// new Input System (old-input lines are #else fallbacks), so switch to "Input System Package (New)".
        /// Unity must restart once after this change.
        /// </summary>
        static bool EnsureNewInputSystemOnly()
        {
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (!ps) return true;
            var so = new SerializedObject(ps);
            var prop = so.FindProperty("activeInputHandler");
            if (prop == null || prop.intValue == 1) return true;   // 0 = old, 1 = new, 2 = both
            prop.intValue = 1;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            if (EditorUtility.DisplayDialog("Veilstrike",
                    "Input handling was switched to the new Input System (Android needs this).\n\n" +
                    "Unity has to restart once. After it reopens, run 'Veilstrike > Build Android APK' again.",
                    "Restart Unity now", "Later"))
                EditorApplication.OpenProject(Directory.GetCurrentDirectory());
            return false;
        }

        /// <summary>
        /// The phone build drew every UI image solid magenta: "Always Included Shaders" was empty, so the
        /// UI shader was stripped. Put the shaders that UI / sprites / effects need back in the list.
        /// </summary>
        public static void EnsureAlwaysIncludedShaders()
        {
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset").FirstOrDefault();
            if (!gs) return;
            var so = new SerializedObject(gs);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            // Only Unity's own UI / sprite shaders. URP package shaders must NOT be in this list: the build then
            // fails writing unity_builtin_extra ("m_LockCount == 0"). They are included anyway through the
            // materials that use them (Resources/FX, scene materials).
            string[] keep = { "UI/Default", "Sprites/Default" };
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                var sh = list.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (sh && System.Array.IndexOf(keep, sh.name) >= 0) continue;
                Debug.Log($"[Veilstrike] Removed '{(sh ? sh.name : "missing shader")}' from Always Included Shaders");
                list.GetArrayElementAtIndex(i).objectReferenceValue = null;   // a set reference is only cleared by Delete
                list.DeleteArrayElementAtIndex(i);
            }
            foreach (var name in keep)
            {
                var sh = Shader.Find(name);
                if (!sh) continue;
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == sh) present = true;
                if (present) continue;
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh;
                Debug.Log($"[Veilstrike] Added '{name}' to Always Included Shaders");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        static void ApplyPlayerSettings()
        {
            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "Novaroot Games";
            PlayerSettings.productName = "Veilstrike";
            PlayerSettings.SetApplicationIdentifier(android, "com.novarootgames.veilstrike");
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "1.0")
                PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = Mathf.Max(1, PlayerSettings.Android.bundleVersionCode) + 1;   // new every build
            PlayerSettings.runInBackground = true;   // pulling the notification shade down must not freeze the game

            // 64-bit IL2CPP is required by Google Play
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;

            // landscape only, either way round
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.Android.renderOutsideSafeArea = false;   // keep buttons away from the notch

            ApplyIconAndSplash();
        }

        const string BrandingDir = "Assets/_Project/Art/Branding";

        /// <summary>
        /// Veilstrike app icon (legacy, round and adaptive) instead of the Unity logo, and no Unity splash:
        /// the game shows its own Novaroot / Veilstrike splash in the Boot scene.
        /// </summary>
        public static void ApplyIconAndSplash()
        {
            var full = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BrandingDir}/AppIcon.png");
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BrandingDir}/AppIcon_Foreground.png");
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>($"{BrandingDir}/AppIcon_Background.png");
            if (!full) { Debug.LogWarning("[Veilstrike] App icon missing - run Tools/Art/make_ui_art.py"); return; }

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);
            var android = NamedBuildTarget.Android;
            void Fill(PlatformIconKind kind, params Texture2D[] layers)
            {
                var icons = PlayerSettings.GetPlatformIcons(android, kind);
                foreach (var icon in icons) icon.SetTextures(layers);
                PlayerSettings.SetPlatformIcons(android, kind, icons);
            }
            if (fg && bg) Fill(UnityEditor.Android.AndroidPlatformIconKind.Adaptive, bg, fg);

            // Unity 6: the "Made with Unity" splash is optional
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.backgroundColor = Color.black;
        }

        static void ClearPlayerDataCache()
        {
            const string dir = "Library/PlayerDataCache";
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch (System.Exception e) { Debug.LogWarning($"[Veilstrike] Could not clear {dir}: {e.Message}"); }
        }
    }
}
#endif
