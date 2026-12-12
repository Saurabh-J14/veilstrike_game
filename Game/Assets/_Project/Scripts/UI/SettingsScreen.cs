using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Core;

namespace Veilstrike.UI
{
    /// <summary>
    /// Settings overlay with tabs: Graphics (preset, FPS, resolution, shadows, anti-aliasing, textures, HDR,
    /// battery saver, FPS counter), Controls (sensitivity, invert, aim mode, button size/opacity, layout editor)
    /// and Audio. Changes apply instantly and are saved when the screen closes.
    /// </summary>
    public class SettingsScreen : MonoBehaviour
    {
        enum Tab { Graphics, Controls, Audio }

        Action onClosed;
        RectTransform content;
        readonly Dictionary<Tab, Image> tabBg = new Dictionary<Tab, Image>();
        readonly Dictionary<Tab, TextMeshProUGUI> tabText = new Dictionary<Tab, TextMeshProUGUI>();
        Tab current;

        public static void Open(Action onClosed = null)
        {
            var canvas = UIKit.Canvas("Settings", 200);
            var s = canvas.gameObject.AddComponent<SettingsScreen>();
            s.onClosed = onClosed;
            s.Build();
        }

        void Build()
        {
            var root = (RectTransform)transform;
            var dim = UIKit.Stretch(UIKit.Rect("Dim", root));
            UIKit.Image(dim, new Color(0, 0, 0, 0.7f), null, true);

            var win = UIKit.Stretch(UIKit.Rect("Window", root), 120, 120, 60, 60);
            UIKit.Panel(win, new Color(0.055f, 0.075f, 0.095f, 0.98f));

            // header
            var title = UIKit.Label(win, "SETTINGS", 48, new Vector2(0, 1), new Vector2(330, -70), new Vector2(500, 70),
                                    UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            title.characterSpacing = 8;
            var close = UIKit.IconButton(win, "Icon_Back", Close, 90, new Color(1, 1, 1, 0.08f));
            close.gameObject.AddComponent<Controls.BackAction>();   // Android Back presses it
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0, 1);
            crt.anchoredPosition = new Vector2(80, -70);

            // tabs
            var tabs = UIKit.Rect("Tabs", win, new Vector2(1, 1), new Vector2(-470, -70), new Vector2(860, 84));
            UIKit.HList(tabs, 12).childForceExpandWidth = true;
            foreach (Tab t in Enum.GetValues(typeof(Tab)))
            {
                var tab = t;
                var b = UIKit.Button(tabs, t.ToString().ToUpper(), () => Show(tab), UIKit.Style.Ghost, null, 28);
                UIKit.Layout(b, 84, -1, 1);
                tabBg[t] = (Image)b.targetGraphic;
                tabText[t] = b.GetComponentInChildren<TextMeshProUGUI>();
            }

            var area = UIKit.Stretch(UIKit.Rect("Area", win), 60, 60, 150, 40);
            content = UIKit.Scroll(area, 12, 6);
            Show(Tab.Graphics);
        }

        void Show(Tab t)
        {
            current = t;
            foreach (var kv in tabBg)
            {
                kv.Value.color = kv.Key == t ? UIKit.Accent : new Color(1, 1, 1, 0.06f);
                tabText[kv.Key].color = kv.Key == t ? new Color(0.08f, 0.06f, 0.03f) : UIKit.Text;
            }
            foreach (Transform c in content) Destroy(c.gameObject);
            var s = GameSettings.V;
            switch (t)
            {
                case Tab.Graphics: BuildGraphics(s); break;
                case Tab.Controls: BuildControls(s); break;
                case Tab.Audio: BuildAudio(s); break;
            }
            ((RectTransform)content).anchoredPosition = Vector2.zero;
        }

        // ------------------------------------------------------------------ graphics
        void BuildGraphics(SettingsValues s)
        {
            UIKit.Header(content, "Quality");
            Action<int> setPreset = null;
            setPreset = UIKit.OptionRow(content, "Graphics quality", GameSettings.PresetNames, s.preset, i =>
            {
                if (i == 4) { s.preset = 4; return; } // Custom: keep current values
                GameSettings.ApplyPreset(s, i);
                GameSettings.ApplyGraphics();
                Show(Tab.Graphics); // refresh all rows to the preset's values
            });

            void Custom()
            {
                s.preset = 4;
                setPreset?.Invoke(4);
                GameSettings.ApplyGraphics();
            }

            int fpsIndex = Mathf.Max(0, Array.IndexOf(GameSettings.FpsOptions, s.fps));
            UIKit.OptionRow(content, "Frame rate (FPS)", Array.ConvertAll(GameSettings.FpsOptions, f => f + " FPS"), fpsIndex,
                i => { s.fps = GameSettings.FpsOptions[i]; Custom(); });
            UIKit.SliderRow(content, "Resolution", 0.5f, 1f, s.renderScale, v => $"{Mathf.RoundToInt(v * 100)}%",
                v => { s.renderScale = v; Custom(); });
            UIKit.OptionRow(content, "Shadows", new[] { "Off", "Low", "High" }, s.shadows, i => { s.shadows = i; Custom(); });
            UIKit.OptionRow(content, "Anti-aliasing", new[] { "Off", "2x MSAA", "4x MSAA" }, s.antiAliasing, i => { s.antiAliasing = i; Custom(); });
            UIKit.OptionRow(content, "Texture quality", new[] { "Full", "Half" }, s.textureQuality, i => { s.textureQuality = i; Custom(); });
            UIKit.ToggleRow(content, "HDR lighting", s.hdr, v => { s.hdr = v; Custom(); });
            UIKit.SliderRow(content, "Brightness", -0.5f, 1.5f, s.brightness, v => (v >= 0 ? "+" : "") + v.ToString("0.0"),
                v => { s.brightness = v; GameSettings.ApplyBrightness(); });

            UIKit.Header(content, "Performance");
            UIKit.ToggleRow(content, "Battery saver (30 FPS)", s.batterySaver, v => { s.batterySaver = v; GameSettings.ApplyGraphics(); });
            UIKit.ToggleRow(content, "Show FPS counter", s.showFps, v => { s.showFps = v; GameSettings.ApplyAll(); });
            var info = UIKit.Label(content, $"Device: {SystemInfo.deviceModel}   GPU: {SystemInfo.graphicsDeviceName}   RAM: {SystemInfo.systemMemorySize} MB\n" +
                                            "Higher settings look better but use more battery and can make the phone hot.", 24, UIKit.TextDim);
            UIKit.Layout(info, 90);
            info.margin = new Vector4(12, 8, 12, 0);
        }

        // ------------------------------------------------------------------ controls
        void BuildControls(SettingsValues s)
        {
            UIKit.Header(content, "Camera");
            UIKit.SliderRow(content, "Look sensitivity", 0.2f, 3f, s.lookSensitivity, v => v.ToString("0.0"), v => s.lookSensitivity = v);
            UIKit.SliderRow(content, "Aim sensitivity", 0.2f, 1.5f, s.aimSensitivity, v => v.ToString("0.0"), v => s.aimSensitivity = v);
            UIKit.ToggleRow(content, "Invert look up/down", s.invertY, v => s.invertY = v);

            UIKit.Header(content, "Gyroscope");
            UIKit.OptionRow(content, "Gyro aiming", new[] { "Off", "When aiming", "Always" }, s.gyroMode, i => s.gyroMode = i);
            UIKit.SliderRow(content, "Gyro sensitivity", 0.3f, 3f, s.gyroSensitivity, v => v.ToString("0.0"), v => s.gyroSensitivity = v);
            UIKit.ToggleRow(content, "Invert gyro up/down", s.gyroInvertY, v => s.gyroInvertY = v);
            if (!Controls.GyroLook.Available)
                UIKit.Layout(UIKit.Label(content, "This device has no gyroscope.", 24, UIKit.TextDim), 40);

            UIKit.Header(content, "Buttons");
            UIKit.OptionRow(content, "Aim button", new[] { "Tap to toggle", "Hold to aim" }, s.aimToggle ? 0 : 1, i => s.aimToggle = i == 0);
            UIKit.SliderRow(content, "Button size", 0.7f, 1.4f, s.controlsScale, v => $"{Mathf.RoundToInt(v * 100)}%",
                v => { s.controlsScale = v; GameSettings.ApplyAll(); });
            UIKit.SliderRow(content, "Button opacity", 0.2f, 1f, s.controlsOpacity, v => $"{Mathf.RoundToInt(v * 100)}%",
                v => { s.controlsOpacity = v; GameSettings.ApplyAll(); });

            var row = UIKit.Rect("LayoutButtons", content);
            UIKit.Layout(row, 100);
            UIKit.HList(row, 16).childForceExpandWidth = true;
            UIKit.Layout(UIKit.Button(row, "CUSTOMIZE LAYOUT", OpenLayoutEditor, UIKit.Style.Primary, "Icon_Settings", 30), 96, -1, 1);
            UIKit.Layout(UIKit.Button(row, "RESET LAYOUT", () =>
            {
                GameSettings.ResetLayout();
                GameSettings.Save();
                GameSettings.ApplyAll();
                Show(Tab.Controls);
            }, UIKit.Style.Ghost, "Icon_Reload", 30), 96, -1, 1);
        }

        void OpenLayoutEditor()
        {
            gameObject.SetActive(false);
            HudLayoutEditor.Open(() => { if (this) { gameObject.SetActive(true); Show(Tab.Controls); } });
        }

        // ------------------------------------------------------------------ audio
        void BuildAudio(SettingsValues s)
        {
            UIKit.Header(content, "Volume");
            UIKit.SliderRow(content, "Master volume", 0f, 1f, s.masterVolume, v => $"{Mathf.RoundToInt(v * 100)}%",
                v => { s.masterVolume = v; GameSettings.ApplyAudio(); });
            UIKit.SliderRow(content, "Effects", 0f, 1f, s.sfxVolume, v => $"{Mathf.RoundToInt(v * 100)}%",
                v => { s.sfxVolume = v; GameSettings.ApplyAudio(); });
            UIKit.SliderRow(content, "Music", 0f, 1f, s.musicVolume, v => $"{Mathf.RoundToInt(v * 100)}%",
                v => { s.musicVolume = v; GameSettings.ApplyAudio(); });
        }

        void Close()
        {
            GameSettings.Save();
            GameSettings.ApplyAll();
            Destroy(gameObject);
            onClosed?.Invoke();
        }
    }
}
