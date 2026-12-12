using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Veilstrike.UI
{
    /// <summary>
    /// Loading screen: emblem, title, tip and a progress bar while the next scene loads in the background.
    /// Use SceneLoader.Load("SceneName", "Title") instead of SceneManager.LoadScene.
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        static readonly string[] Tips =
        {
            "Crouch to move silently. Guards hear footsteps, not crouched steps.",
            "A yellow ? above a guard means he is suspicious. A red ! means you have been spotted.",
            "The silenced pistol does not raise the alarm. Rifle shots can be heard far away.",
            "Stay out of a guard's view cone. They see much further in front than to the side.",
            "Press VIEW to switch between first and third person.",
            "You can move and resize every button: Settings > Controls > Customize layout.",
            "Lower graphics quality in Settings if your phone gets hot or the game stutters.",
            "Collect the intel before calling the helicopter. Extraction needs all main objectives.",
        };

        static bool loading;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => loading = false;

        public static void Load(string sceneName, string title = null)
        {
            if (loading) return;
            loading = true;
            // freeze the scene we're leaving: its guards, cameras and timers must not act on the new run while it loads
            Time.timeScale = 0f;
            AudioListener.pause = false;
            Controls.GameInput.ResetAll();
            var canvas = UIKit.Canvas("LoadingScreen", 1000, dontDestroy: true);
            canvas.gameObject.AddComponent<SceneLoader>().StartCoroutine(canvas.GetComponent<SceneLoader>().Run(sceneName, title));
        }

        IEnumerator Run(string sceneName, string title)
        {
            var root = (RectTransform)transform;
            var group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            group.blocksRaycasts = true;

            var bg = UIKit.Stretch(UIKit.Rect("Bg", root));
            UIKit.Image(bg, UIKit.Bg, null, true);
            var vig = UIKit.Stretch(UIKit.Rect("Vignette", root));
            UIKit.Image(vig, Color.white, "Vignette");
            var emblem = UIKit.Rect("Emblem", root, new Vector2(0.5f, 0.5f), new Vector2(0, 110), new Vector2(300, 300));
            UIKit.Image(emblem, Color.white, "Logo_Emblem");
            var t = UIKit.Label(root, (title ?? "Loading").ToUpper(), 52, new Vector2(0.5f, 0.5f), new Vector2(0, -90),
                                new Vector2(1400, 70), UIKit.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            t.characterSpacing = 10;
            var barRt = UIKit.Rect("Bar", root, new Vector2(0.5f, 0), new Vector2(0, 170), new Vector2(900, 12));
            var bar = UIKit.ProgressBar(barRt, UIKit.Accent);
            var pct = UIKit.Label(root, "0%", 28, new Vector2(0.5f, 0), new Vector2(0, 215), new Vector2(300, 40),
                                  UIKit.TextDim, TextAlignmentOptions.Center);
            var tip = UIKit.Label(root, "TIP:  " + Tips[Random.Range(0, Tips.Length)], 28, new Vector2(0.5f, 0), new Vector2(0, 90),
                                  new Vector2(1500, 80), UIKit.TextDim, TextAlignmentOptions.Center);
            tip.fontStyle = FontStyles.Italic;

            // fade in
            for (float a = 0; a < 1f; a += Time.unscaledDeltaTime * 4f) { group.alpha = a; yield return null; }
            group.alpha = 1;

            // Load at full speed and let the scene start as soon as it's ready. (Holding it back with
            // allowSceneActivation = false can stall the whole loading queue on Android.)
            var oldPriority = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = ThreadPriority.High;
            var op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null) { Debug.LogError($"[SceneLoader] Scene '{sceneName}' is not in the build."); Application.backgroundLoadingPriority = oldPriority; Finish(); yield break; }
            float shown = 0, start = Time.unscaledTime, nextLog = 0;
            while (!op.isDone)
            {
                shown = Mathf.MoveTowards(shown, Mathf.Clamp01(op.progress / 0.9f) * 0.95f, Time.unscaledDeltaTime * 1.5f);
                bar.fillAmount = shown;
                pct.text = Mathf.RoundToInt(shown * 100) + "%";
                emblem.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 3f) * 0.02f);
                if (Time.unscaledTime >= nextLog)
                {
                    nextLog = Time.unscaledTime + 1f;
                    Debug.Log($"[SceneLoader] {sceneName}: {op.progress * 100:0}% after {Time.unscaledTime - start:0.0}s");
                }
                yield return null;
            }
            Application.backgroundLoadingPriority = oldPriority;
            Time.timeScale = 1f;
            Debug.Log($"[SceneLoader] {sceneName} loaded in {Time.unscaledTime - start:0.0}s");
            yield return null; // let the new scene run Start()
            // finish the bar so it never jumps away half-full
            for (; shown < 1f; shown = Mathf.MoveTowards(shown, 1f, Time.unscaledDeltaTime * 4f))
            {
                bar.fillAmount = shown;
                pct.text = Mathf.RoundToInt(shown * 100) + "%";
                yield return null;
            }
            bar.fillAmount = 1f;
            pct.text = "100%";

            for (float a = 1; a > 0f; a -= Time.unscaledDeltaTime * 3f) { group.alpha = a; yield return null; }
            Finish();
        }

        void Finish()
        {
            loading = false;
            Destroy(gameObject);
        }
    }
}
