using TMPro;
using UnityEngine;
using Veilstrike.Controls;
using Veilstrike.Core;
using Veilstrike.Missions;

namespace Veilstrike.UI
{
    /// <summary>In-mission pause: Resume, Settings, Customize controls, Restart, Quit. Freezes the game (timeScale 0).</summary>
    public class PauseMenu : MonoBehaviour
    {
        static PauseMenu instance;
        GameObject window;

        public static bool IsOpen => instance != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        public static void Toggle()
        {
            if (instance) instance.Resume();
            else Open();
        }

        public static void Open()
        {
            if (instance) return;
            if (TouchControlsHUD.Instance && TouchControlsHUD.Instance.HiddenByHud) return;   // cutscene / result card
            if (Services.TryGet<MissionManager>(out var mm) && mm.Active == null && Object.FindAnyObjectByType<HUD>()) return; // result screen showing
            var canvas = UIKit.Canvas("PauseMenu", 150);
            instance = canvas.gameObject.AddComponent<PauseMenu>();
            instance.Build();
            Time.timeScale = 0f;
            AudioListener.pause = true;
            GameInput.ResetAll();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Build()
        {
            var root = (RectTransform)transform;
            var dim = UIKit.Stretch(UIKit.Rect("Dim", root));
            UIKit.Image(dim, new Color(0.01f, 0.02f, 0.03f, 0.78f), null, true);

            window = UIKit.Rect("Window", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720, 860)).gameObject;
            var w = (RectTransform)window.transform;
            UIKit.Panel(w);
            var list = UIKit.Stretch(UIKit.Rect("List", w), 60, 60, 50, 50);
            UIKit.VList(list, 18);

            var title = UIKit.Label(list, "PAUSED", 56, UIKit.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            title.characterSpacing = 12;
            UIKit.Layout(title, 80);
            if (Services.TryGet<MissionManager>(out var mm) && mm.Active != null)
            {
                var sub = UIKit.Label(list, mm.Active.title.ToUpper(), 28, UIKit.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
                sub.characterSpacing = 6;
                UIKit.Layout(sub, 44);
            }

            UIKit.Layout(UIKit.Button(list, "RESUME", Resume, UIKit.Style.Primary, "Icon_Play"), 104);
            UIKit.Layout(UIKit.Button(list, "SETTINGS", () => Sub(() => SettingsScreen.Open(Back)), UIKit.Style.Secondary, "Icon_Settings"), 104);
            UIKit.Layout(UIKit.Button(list, "CUSTOMIZE CONTROLS", () => Sub(() => HudLayoutEditor.Open(Back)), UIKit.Style.Secondary, "Icon_Crouch"), 104);
            UIKit.Layout(UIKit.Button(list, "RESTART MISSION", Restart, UIKit.Style.Secondary, "Icon_Reload"), 104);
            UIKit.Layout(UIKit.Button(list, "QUIT TO MENU", Quit, UIKit.Style.Danger, "Icon_Back"), 104);
        }

        void Sub(System.Action open)
        {
            window.SetActive(false);
            open();
        }

        void Back()
        {
            if (this && window) window.SetActive(true);
        }

        void Resume()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            instance = null;
            Destroy(gameObject);
        }

        void Restart()
        {
            Resume();
            if (!Services.TryGet<MissionManager>(out var mm)) return;
            var m = mm.Active ?? mm.LastPlayed;
            mm.Abandon();
            if (m == null || !mm.StartMission(m)) mm.Abort();
        }

        void Quit()
        {
            Resume();
            if (Services.TryGet<MissionManager>(out var mm)) mm.Abort();
        }

        void OnDestroy()
        {
            if (instance == this) { instance = null; Time.timeScale = 1f; AudioListener.pause = false; }
        }
    }

    /// <summary>Small FPS readout, top-left, shown when Settings > Show FPS counter is on.</summary>
    public class FpsCounter : MonoBehaviour
    {
        TextMeshProUGUI text;
        float timer, frames;

        public static void Create(Transform parent)
        {
            var t = UIKit.Label(parent, "", 26, new Vector2(0, 1), new Vector2(110, -24), new Vector2(200, 36),
                                UIKit.Success, TextAlignmentOptions.Left, FontStyles.Bold);
            t.name = "FpsCounter";
            t.gameObject.AddComponent<FpsCounter>().text = t;
        }

        void Update()
        {
            text.enabled = GameSettings.V.showFps;
            frames++;
            timer += Time.unscaledDeltaTime;
            if (timer < 0.5f) return;
            text.text = $"{Mathf.RoundToInt(frames / timer)} FPS";
            frames = 0;
            timer = 0;
        }
    }
}
