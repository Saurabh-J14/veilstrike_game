using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Veilstrike.Core
{
    /// <summary>Saved position / size / opacity of one on-screen control (HUD layout editor).</summary>
    [Serializable]
    public class ControlLayoutEntry
    {
        public string id;
        public Vector2 anchor;      // 0..1 screen-relative centre
        public float size = 1f;     // multiplier of the default size
        public float opacity = -1f; // -1 = use global opacity
    }

    /// <summary>All device settings (graphics, controls, audio). Stored on the device, not in the cloud profile.</summary>
    [Serializable]
    public class SettingsValues
    {
        // ---- graphics
        public int preset = -1;            // 0 Low, 1 Medium, 2 High, 3 Ultra, 4 Custom; -1 = auto-detect on first launch
        public int fps = 60;               // 30 / 60 / 90 / 120
        public float renderScale = 0.85f;  // 0.5 .. 1.0  (resolution)
        public int shadows = 2;            // 0 off, 1 low, 2 high
        public int antiAliasing = 1;       // 0 off, 1 = 2x, 2 = 4x
        public int textureQuality = 0;     // 0 full, 1 half
        public bool hdr = false;
        public bool showFps = false;
        public bool batterySaver = false;  // caps at 30 fps and lowers resolution
        public float brightness = 0f;      // -0.5 .. +1.5 exposure stops on top of the mission's own look

        // ---- controls
        public float lookSensitivity = 1f;
        public float aimSensitivity = 0.6f;
        public bool invertY = false;
        public bool aimToggle = true;      // tap AIM to toggle, else hold
        public bool vibration = true;
        public float controlsOpacity = 0.6f;
        public float controlsScale = 1f;
        public int gyroMode = 0;           // 0 off, 1 while aiming / scoped, 2 always
        public float gyroSensitivity = 1f; // 1 = turn the phone 10 degrees, the view turns 10 degrees
        public bool gyroInvertY = false;
        public List<ControlLayoutEntry> layout = new List<ControlLayoutEntry>();

        // ---- audio
        public float masterVolume = 1f;
        public float sfxVolume = 1f;
        public float musicVolume = 0.7f;
    }

    /// <summary>
    /// Load / save / apply device settings. Graphics changes go to a runtime copy of the URP asset, so the
    /// project's own asset is never modified (important in the Editor).
    /// </summary>
    public static class GameSettings
    {
        const string Key = "veilstrike_settings_v1";
        public static readonly string[] PresetNames = { "Low", "Medium", "High", "Ultra", "Custom" };
        public static readonly int[] FpsOptions = { 30, 60, 90, 120 };

        static SettingsValues values;
        static UniversalRenderPipelineAsset runtimeAsset, originalAsset;

        public static event Action Changed;

        public static SettingsValues V
        {
            get
            {
                if (values == null) Load();
                return values;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { values = null; runtimeAsset = null; originalAsset = null; Changed = null; }

        public static void Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            values = string.IsNullOrEmpty(json) ? new SettingsValues() : JsonUtility.FromJson<SettingsValues>(json) ?? new SettingsValues();
            if (values.preset < 0)
            {
                ApplyPreset(values, AutoDetectPreset());
            }
        }

        public static void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(V));
            PlayerPrefs.Save();
        }

        /// <summary>Apply everything and notify listeners (HUD rebuilds its controls, etc.).</summary>
        public static void ApplyAll()
        {
            ApplyGraphics();
            ApplyAudio();
            Changed?.Invoke();
        }

        /// <summary>Guess a preset from the phone's memory and GPU.</summary>
        public static int AutoDetectPreset()
        {
            if (!Application.isMobilePlatform) return 2;
            int mem = SystemInfo.systemMemorySize;
            if (mem < 3500) return 0;
            if (mem < 6000) return 1;
            return 2;
        }

        public static void ApplyPreset(SettingsValues s, int preset)
        {
            s.preset = preset;
            switch (preset)
            {
                case 0: s.renderScale = 0.65f; s.shadows = 0; s.antiAliasing = 0; s.textureQuality = 1; s.hdr = false; s.fps = 30; break;
                case 1: s.renderScale = 0.8f; s.shadows = 1; s.antiAliasing = 0; s.textureQuality = 0; s.hdr = false; s.fps = 60; break;
                case 2: s.renderScale = 0.9f; s.shadows = 2; s.antiAliasing = 1; s.textureQuality = 0; s.hdr = false; s.fps = 60; break;
                case 3: s.renderScale = 1.0f; s.shadows = 2; s.antiAliasing = 2; s.textureQuality = 0; s.hdr = true; s.fps = 60; break;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void HookScenes()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => ApplyBrightness();
            ApplyBrightness();
        }

        /// <summary>Brightness slider: adds exposure on top of the scene's colour grading (its "PostProcess" volume).</summary>
        public static void ApplyBrightness()
        {
            foreach (var vol in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (!vol.isGlobal || !vol.sharedProfile) continue;
                if (!vol.sharedProfile.TryGet<ColorAdjustments>(out var baseGrade)) continue;
                if (!vol.profile.TryGet<ColorAdjustments>(out var grade)) continue;   // .profile = this scene's own copy
                grade.postExposure.Override(baseGrade.postExposure.value + V.brightness);
            }
        }

        public static void ApplyGraphics()
        {
            ApplyBrightness();
            var s = V;
            int fps = s.batterySaver ? 30 : s.fps;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fps;
            QualitySettings.globalTextureMipmapLimit = s.textureQuality;

            var urp = GetRuntimeAsset();
            if (!urp) return;
            urp.renderScale = Mathf.Clamp(s.batterySaver ? Mathf.Min(s.renderScale, 0.7f) : s.renderScale, 0.5f, 1f);
            urp.msaaSampleCount = s.antiAliasing == 0 ? 1 : s.antiAliasing == 1 ? 2 : 4;
            urp.supportsHDR = s.hdr;
            urp.shadowDistance = s.shadows == 0 ? 0f : s.shadows == 1 ? 20f : 40f;
            urp.shadowCascadeCount = s.shadows == 2 ? 2 : 1;
        }

        public static void ApplyAudio()
        {
            AudioListener.volume = Mathf.Clamp01(V.masterVolume * V.sfxVolume);
        }

        /// <summary>Copy of the URP asset that we are free to change at runtime.</summary>
        static UniversalRenderPipelineAsset GetRuntimeAsset()
        {
            if (runtimeAsset) return runtimeAsset;
            var current = QualitySettings.renderPipeline as UniversalRenderPipelineAsset
                          ?? GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (!current) return null;
            originalAsset = current;
            runtimeAsset = UnityEngine.Object.Instantiate(current);
            runtimeAsset.name = current.name + " (Runtime)";
            QualitySettings.renderPipeline = runtimeAsset;
            Application.quitting += RestoreOriginal;
            return runtimeAsset;
        }

        static void RestoreOriginal()
        {
            // Editor: don't leave the runtime copy assigned in the project's quality settings.
            if (originalAsset) QualitySettings.renderPipeline = originalAsset;
        }

        // ---------------------------------------------------------------- layout helpers
        public static ControlLayoutEntry GetLayout(string id) => V.layout.Find(e => e.id == id);

        public static ControlLayoutEntry GetOrAddLayout(string id, Vector2 defaultAnchor)
        {
            var e = GetLayout(id);
            if (e == null) { e = new ControlLayoutEntry { id = id, anchor = defaultAnchor }; V.layout.Add(e); }
            return e;
        }

        public static void ResetLayout()
        {
            V.layout.Clear();
            V.controlsOpacity = 0.6f;
            V.controlsScale = 1f;
        }
    }
}
