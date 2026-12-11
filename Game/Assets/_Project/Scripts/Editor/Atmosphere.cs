#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Realistic sky, light and colour for every mission scene (called from StarterSceneBuilder.Save):
    ///   - Sky: a real photographed sky (Poly Haven HDRI kloofendal_48d_partly_cloudy_puresky, CC0) on a panoramic
    ///     skybox, exposed and tinted to the mission's own mood, read from its fog colour: full daylight in Mission 1,
    ///     warm golden hour in 2, dusk in 4, a dim blue cloudy night in 3 / 5 / 6 / 7.
    ///   - Sun: soft, strong shadows.
    ///   - Colour: a global post-processing volume per scene - filmic (ACES) tone mapping, a little contrast, slightly
    ///     muted colour, soft bloom on bright lights, a light vignette - so it reads like footage, not a cartoon.
    /// Menus (no terrain) are left alone.
    /// </summary>
    public static class Atmosphere
    {
        const string SkyHdr = EnvTextures.Dir + "kloofendal_48d_partly_cloudy_puresky_2k.hdr";
        const string SettingsDir = "Assets/_Project/Settings/PostProcess";
        const string MatDir = "Assets/_Project/Art/Materials";

        public static void Apply(Scene scene)
        {
            if (Object.FindAnyObjectByType<Terrain>() == null) return;   // menus and boot: nothing to do
            Color fog = RenderSettings.fogColor;
            float lum = fog.r * 0.3f + fog.g * 0.59f + fog.b * 0.11f;
            bool day = lum > 0.5f;

            // ---- sky
            var hdr = AssetDatabase.LoadAssetAtPath<Texture2D>(SkyHdr);
            var shader = Shader.Find("Skybox/Panoramic");
            if (hdr && shader)
            {
                string path = $"{MatDir}/Sky_{scene.name}.mat";
                var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!sky) { sky = new Material(shader); AssetDatabase.CreateAsset(sky, path); }
                sky.shader = shader;
                sky.SetTexture("_MainTex", hdr);
                sky.SetFloat("_Mapping", 1f);          // latitude-longitude
                sky.SetFloat("_ImageType", 0f);        // 360 degrees
                // daylight shows the photo as it is; darker missions dim it and tint it towards their fog
                float exposure = day ? 1.0f : Mathf.Clamp(lum * 2.2f, 0.07f, 0.9f);
                var tint = day ? new Color(0.5f, 0.5f, 0.5f) : Color.Lerp(new Color(0.5f, 0.5f, 0.5f), fog / Mathf.Max(0.05f, fog.maxColorComponent) * 0.5f, 0.6f);
                sky.SetFloat("_Exposure", exposure);
                sky.SetColor("_Tint", tint);
                sky.SetFloat("_Rotation", 40f);
                EditorUtility.SetDirty(sky);
                RenderSettings.skybox = sky;
                foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                    if (cam.clearFlags == CameraClearFlags.SolidColor && cam.targetTexture == null) cam.clearFlags = CameraClearFlags.Skybox;
                // fog fades into the sky's own horizon colour in daylight
                if (day) RenderSettings.fogColor = new Color(0.66f, 0.71f, 0.76f);
            }

            // ---- sun
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = day ? 0.9f : 0.8f;
                l.shadowBias = 0.04f;
                l.shadowNormalBias = 0.3f;
                if (day && l.color == Color.white) l.color = new Color(1f, 0.95f, 0.88f);
            }

            // ---- post-processing
            Directory.CreateDirectory(SettingsDir);
            string ppPath = $"{SettingsDir}/PP_{scene.name}.asset";
            AssetDatabase.DeleteAsset(ppPath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ppPath);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var grade = profile.Add<ColorAdjustments>(true);
            grade.postExposure.Override(day ? 0.35f : 0.55f);   // ACES darkens; win it back
            grade.contrast.Override(12f);
            grade.saturation.Override(day ? -6f : -14f);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(day ? 0.25f : 0.55f);      // lamps and searchlights glow at night
            bloom.scatter.Override(0.65f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.45f);
            var lift = profile.Add<LiftGammaGain>(true);
            lift.lift.Override(day ? new Vector4(1f, 1f, 1.02f, 0f) : new Vector4(0.98f, 1f, 1.06f, 0f));   // cool shadows
            foreach (var c in profile.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, profile); }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var old = GameObject.Find("PostProcess");
            if (old) Object.DestroyImmediate(old);
            var vol = new GameObject("PostProcess").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 0;
            vol.sharedProfile = profile;

            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (cam.targetTexture != null) continue;   // minimap / render-texture cameras stay plain
                var data = cam.GetComponent<UniversalAdditionalCameraData>();
                if (!data) data = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
        }
    }
}
#endif
