using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.AI;

namespace Veilstrike.UI
{
    /// <summary>
    /// Small eye under the crosshair: how lit the agent is (StealthLight). Dim eye + "HIDDEN" in shadow,
    /// bright eye in lamp light. Also drives StealthLight's updates. Created by the HUD.
    /// </summary>
    public class VisibilityMeter : MonoBehaviour
    {
        Transform player;
        Image eye, fill;
        TMP_Text label;
        float shown = 1f;
        CanvasGroup group;

        public static VisibilityMeter Create(Transform hudRoot, Transform player)
        {
            var rt = UIKit.Rect("Visibility", hudRoot, new Vector2(0.5f, 0.5f), new Vector2(0, -78), new Vector2(110, 50));
            var m = rt.gameObject.AddComponent<VisibilityMeter>();
            m.player = player;
            m.Build(rt);
            return m;
        }

        void Build(RectTransform rt)
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var e = UIKit.Rect("Eye", rt, new Vector2(0.5f, 1f), new Vector2(0, -14), new Vector2(30, 30));
            eye = UIKit.Image(e, Color.white, "Icon_Eye");
            eye.raycastTarget = false;
            var bar = UIKit.Rect("Bar", rt, new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(84, 6));
            UIKit.Image(bar, new Color(0, 0, 0, 0.45f), null).raycastTarget = false;
            var f = UIKit.Rect("Fill", bar);
            f.anchorMin = Vector2.zero; f.anchorMax = new Vector2(1, 1);
            f.pivot = new Vector2(0, 0.5f);
            f.offsetMin = f.offsetMax = Vector2.zero;
            fill = UIKit.Image(f, Color.white, null);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.raycastTarget = false;
            label = UIKit.Label(rt, "", 16, new Vector2(0.5f, 0f), new Vector2(0, -8), new Vector2(160, 22),
                                new Color(0.6f, 0.85f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);
            label.characterSpacing = 5;
            label.raycastTarget = false;
        }

        void Update()
        {
            StealthLight.Tick(player);
            shown = Mathf.MoveTowards(shown, StealthLight.Level, Time.deltaTime * 2.5f);
            fill.fillAmount = shown;
            var c = Color.Lerp(new Color(0.45f, 0.7f, 1f), new Color(1f, 0.82f, 0.35f), shown);
            fill.color = c;
            eye.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.35f, 0.95f, shown));
            label.text = shown < 0.3f ? "HIDDEN" : "";
            // in daylight the meter has little to say: keep it faint
            group.alpha = StealthLight.IsNight ? 1f : 0.45f;
        }
    }
}
