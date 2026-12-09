using System.Collections;
using TMPro;
using UnityEngine;

namespace Veilstrike.UI
{
    /// <summary>
    /// Boot scene intro: NOVAROOT GAMES studio logo, then the VEILSTRIKE emblem and title, then the main menu
    /// loads behind the loading screen. Tap to skip.
    /// </summary>
    public class SplashScreen : MonoBehaviour
    {
        [SerializeField] string nextScene = "MainMenu";
        bool skip;

        IEnumerator Start()
        {
            var canvas = UIKit.Canvas("Splash", 500);
            var root = (RectTransform)canvas.transform;
            var bg = UIKit.Stretch(UIKit.Rect("Bg", root));
            UIKit.Image(bg, Color.black, null, true);
            bg.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => skip = true);

            // ---- studio
            var studio = UIKit.Stretch(UIKit.Rect("Studio", root));
            var sg = studio.gameObject.AddComponent<CanvasGroup>();
            sg.alpha = 0; sg.blocksRaycasts = false;
            var logo = UIKit.Rect("Logo", studio, new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(260, 260));
            UIKit.Image(logo, Color.white, "Logo_Studio");
            var name = UIKit.Label(studio, "NOVAROOT  GAMES", 54, new Vector2(0.5f, 0.5f), new Vector2(0, -120), new Vector2(1200, 80),
                                   Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
            name.characterSpacing = 18;

            // ---- game title
            var game = UIKit.Stretch(UIKit.Rect("Game", root));
            var gg = game.gameObject.AddComponent<CanvasGroup>();
            gg.alpha = 0; gg.blocksRaycasts = false;
            var gbg = UIKit.Stretch(UIKit.Rect("Bg", game));
            UIKit.Image(gbg, UIKit.Bg);
            var vig = UIKit.Stretch(UIKit.Rect("Vignette", game));
            UIKit.Image(vig, Color.white, "Vignette");
            var emblem = UIKit.Rect("Emblem", game, new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(380, 380));
            UIKit.Image(emblem, Color.white, "Logo_Emblem");
            var title = UIKit.Label(game, "VEILSTRIKE", 120, new Vector2(0.5f, 0.5f), new Vector2(0, -170), new Vector2(1400, 140),
                                    UIKit.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            title.characterSpacing = 30;
            var tag = UIKit.Label(game, "COVERT  OPERATIONS", 30, new Vector2(0.5f, 0.5f), new Vector2(0, -255), new Vector2(1000, 50),
                                  UIKit.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            tag.characterSpacing = 16;

            yield return Fade(sg, 0, 1, 0.8f);
            yield return Hold(1.6f);
            yield return Fade(sg, 1, 0, 0.6f);
            skip = false;
            float t0 = Time.unscaledTime;
            StartCoroutine(Fade(gg, 0, 1, 0.7f));
            while (Time.unscaledTime - t0 < 2.6f && !skip)
            {
                float k = (Time.unscaledTime - t0) / 2.6f;
                emblem.localScale = Vector3.one * Mathf.Lerp(0.92f, 1.04f, k);
                title.characterSpacing = Mathf.Lerp(40, 30, Mathf.Clamp01(k * 2));
                yield return null;
            }
            gg.alpha = 1;
            SceneLoader.Load(nextScene, "Headquarters");
        }

        IEnumerator Fade(CanvasGroup g, float from, float to, float seconds)
        {
            for (float t = 0; t < seconds && !skip; t += Time.unscaledDeltaTime)
            {
                g.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            g.alpha = to;
        }

        IEnumerator Hold(float seconds)
        {
            for (float t = 0; t < seconds && !skip; t += Time.unscaledDeltaTime) yield return null;
        }
    }
}
