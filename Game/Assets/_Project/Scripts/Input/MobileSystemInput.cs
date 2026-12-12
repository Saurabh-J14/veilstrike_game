using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Veilstrike.Controls
{
    /// <summary>Marks a screen's back / close button: the phone's Back key (or gesture) presses it.</summary>
    public class BackAction : MonoBehaviour { }

    /// <summary>
    /// Phone system controls:
    ///  - Android Back (button or swipe gesture; Unity reports it as the Escape key): closes the top-most open screen
    ///    (settings, map, bag, terminal, gun details, arsenal...), otherwise pauses / resumes the mission, and on the
    ///    main menu sends the game to the background like any Android app.
    ///  - Keeps the game running when the notification shade is pulled down or a system popup appears (the window
    ///    only loses focus then). Leaving the app (home / app switch) still pauses it as normal.
    /// </summary>
    public class MobileSystemInput : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            Application.runInBackground = true;   // focus loss (notification shade) must not freeze the game
            var go = new GameObject("MobileSystemInput");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<MobileSystemInput>();
        }

        void Update()
        {
            if (!Application.isMobilePlatform) return;   // PC / editor: KeyboardMouseInput handles Esc
            var k = Keyboard.current;
            if (k == null || !k.escapeKey.wasPressedThisFrame) return;
            Back();
        }

        void OnApplicationFocus(bool focus)
        {
            // pulling the status bar down: Unity may drop the audio when focus goes; keep everything going
            if (!focus && !UI.PauseMenu.IsOpen) AudioListener.pause = false;
        }

        void OnApplicationPause(bool paused)
        {
            // really leaving the app (home, phone call, app switch): come back to the pause menu, not mid-fight
            if (paused && UI.TouchControlsHUD.Instance && !UI.PauseMenu.IsOpen) UI.PauseMenu.Open();
        }

        public static void Back()
        {
            // 1) the top-most visible screen with a back / close button
            BackAction best = null;
            int bestOrder = int.MinValue;
            foreach (var b in FindObjectsByType<BackAction>(FindObjectsSortMode.None))
            {
                if (!b.isActiveAndEnabled) continue;
                var btn = b.GetComponent<Button>();
                if (!btn || !btn.interactable) continue;
                var canvas = b.GetComponentInParent<Canvas>();
                int order = canvas ? canvas.rootCanvas.sortingOrder : 0;
                if (order > bestOrder) { bestOrder = order; best = b; }
            }
            if (best) { best.GetComponent<Button>().onClick.Invoke(); return; }

            // 2) in a mission: pause menu on / off
            if (UI.TouchControlsHUD.Instance) { GameInput.PressPause(); return; }

            // 3) main menu home: behave like any Android app and go to the background
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                activity.Call<bool>("moveTaskToBack", true);
#endif
        }
    }
}
