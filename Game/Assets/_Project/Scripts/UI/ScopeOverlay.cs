using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Combat;
using Veilstrike.Controls;

namespace Veilstrike.UI
{
    /// <summary>
    /// The view through a rifle scope: round lens with a fine mil-dot reticle, black around it, the zoom level, and
    /// + / - buttons to zoom in and out (mouse wheel on PC). Shown while aiming a scoped gun; the gun model is hidden
    /// meanwhile (PlayerWeapons). The scope picture is drawn in code at start-up, no art file needed.
    /// </summary>
    public class ScopeOverlay : MonoBehaviour
    {
        PlayerWeapons weapons;
        CanvasGroup group, controls;
        TMP_Text zoomText, rangeText;
        Camera cam;
        static Sprite lens;

        public static ScopeOverlay Create(Transform hudRoot, PlayerWeapons weapons)
        {
            if (!weapons) return null;
            // the lens sits under the HUD (FIRE / AIM stay on top); the zoom buttons get a canvas above the touch look area
            var lensCanvas = UIKit.Canvas("ScopeLens", -5);
            var s = lensCanvas.gameObject.AddComponent<ScopeOverlay>();
            s.weapons = weapons;
            var top = UIKit.Canvas("ScopeControls", 15);
            s.Build((RectTransform)lensCanvas.transform, (RectTransform)top.transform);
            return s;
        }

        void Build(RectTransform root, RectTransform top)
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            controls = top.gameObject.AddComponent<CanvasGroup>();
            controls.alpha = 0f;
            controls.blocksRaycasts = false;

            // lens: a square the height of the screen, black bars either side
            var lensRt = UIKit.Rect("Lens", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080, 1080));
            var fitter = lensRt.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            fitter.aspectRatio = 1f;
            lensRt.anchorMin = new Vector2(0.5f, 0f);
            lensRt.anchorMax = new Vector2(0.5f, 1f);
            var img = lensRt.gameObject.AddComponent<Image>();
            img.sprite = Lens();
            img.raycastTarget = false;
            foreach (var side in new[] { 0f, 1f })
            {
                var bar = UIKit.Rect(side == 0 ? "BarLeft" : "BarRight", root);
                bar.anchorMin = new Vector2(side, 0);
                bar.anchorMax = new Vector2(side, 1);
                bar.pivot = new Vector2(side, 0.5f);
                bar.sizeDelta = new Vector2(2000, 0);
                bar.anchoredPosition = Vector2.zero;
                UIKit.Image(bar, Color.black, null);
                // keep the bars just outside the lens
                bar.gameObject.AddComponent<ScopeBar>().Init(lensRt, side == 0);
            }

            zoomText = UIKit.Label(top, "", 34, new Vector2(1, 1), new Vector2(-400, -170), new Vector2(160, 46),
                                   UIKit.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            rangeText = UIKit.Label(top, "", 22, new Vector2(1, 1), new Vector2(-400, -210), new Vector2(200, 30),
                                    UIKit.TextDim, TextAlignmentOptions.Center, FontStyles.Bold);
            // top right under the pause button, clear of CROUCH / RELOAD on the right edge
            ZoomButton(top, "−", -1, new Vector2(-460, -300));
            ZoomButton(top, "+", 1, new Vector2(-340, -300));
        }

        void ZoomButton(RectTransform root, string label, int step, Vector2 pos)
        {
            var b = UIKit.Rect("Zoom" + (step > 0 ? "In" : "Out"), root, new Vector2(1, 0.5f), pos, new Vector2(96, 96));
            var bg = UIKit.Image(b, new Color(1, 1, 1, 0.12f), "Circle", true);
            var btn = b.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => GameInput.AddZoom(step));
            b.gameObject.AddComponent<PressScale>();
            UIKit.Label(b, label, 56, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(96, 96), UIKit.Text,
                        TextAlignmentOptions.Center, FontStyles.Bold).raycastTarget = false;
        }

        void LateUpdate()
        {
            bool on = weapons && weapons.Scoped;
            group.alpha = Mathf.MoveTowards(group.alpha, on ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            group.blocksRaycasts = false;   // the lens never takes touches: dragging still aims
            controls.alpha = group.alpha;
            controls.blocksRaycasts = controls.interactable = group.alpha > 0.5f;
            if (!on) return;
            zoomText.text = $"{weapons.ZoomMagnification:0}x";
            if (!cam) cam = Camera.main;
            if (cam && Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, 600f, ~0, QueryTriggerInteraction.Ignore))
                rangeText.text = $"{hit.distance:0} m";
            else
                rangeText.text = "--- m";
        }

        /// <summary>Round lens with a thin dark edge, duplex crosshair with mil-dots and a small lit centre dot.</summary>
        static Sprite Lens()
        {
            if (lens) return lens;
            const int N = 1024;
            var px = new Color32[N * N];
            float c = (N - 1) / 2f, R = N * 0.5f - 2f;
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = x - c, dy = y - c, r = Mathf.Sqrt(dx * dx + dy * dy);
                byte a;
                if (r > R) a = 255;                                         // outside the lens: black
                else
                {
                    float edge = Mathf.InverseLerp(R * 0.9f, R, r);          // dark ring inside the tube
                    a = (byte)(Mathf.Pow(edge, 2.2f) * 235);
                    float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
                    bool thickH = ay < 4f && ax > R * 0.55f, thickV = ax < 4f && ay > R * 0.55f;      // heavy outer posts
                    bool thinH = ay < 1.1f && ax <= R * 0.55f && ax > 6f, thinV = ax < 1.1f && ay <= R * 0.55f && ay > 6f;
                    bool dot = false;
                    for (int k = 1; k <= 5 && !dot; k++)                      // mil-dots on both thin lines
                    {
                        float m = k * R * 0.1f;
                        dot = (Mathf.Abs(ax - m) < 3.2f && ay < 3.2f) || (Mathf.Abs(ay - m) < 3.2f && ax < 3.2f);
                    }
                    if (thickH || thickV || thinH || thinV || dot) a = 255;
                    if (r < 3.2f) { px[y * N + x] = new Color32(230, 40, 30, 255); continue; }   // lit centre dot
                }
                px[y * N + x] = new Color32(0, 0, 0, a);
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            lens = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
            return lens;
        }
    }

    /// <summary>Sizes a black side bar so it exactly meets the scope lens.</summary>
    public class ScopeBar : MonoBehaviour
    {
        RectTransform lens, self, canvasRt;
        bool left;

        public void Init(RectTransform lensRt, bool isLeft) { lens = lensRt; left = isLeft; self = (RectTransform)transform; }

        void LateUpdate()
        {
            if (!canvasRt) canvasRt = (RectTransform)self.parent;
            float w = (canvasRt.rect.width - lens.rect.width) / 2f + 2f;
            self.sizeDelta = new Vector2(Mathf.Max(0f, w), 0f);
        }
    }
}
