using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.AI;
using Veilstrike.Controls;

namespace Veilstrike.UI
{
    /// <summary>
    /// Binoculars (BINOS button / B key): a zoomed view through two lenses with a rangefinder.
    /// Hold a guard in the centre ring for a moment to TAG him: tagged guards show on the minimap at any range and
    /// as a red diamond over their head (through walls) for TagSeconds. The gun can't fire while they are up;
    /// FIRE or AIM puts them away.
    /// </summary>
    public class BinocularsView : MonoBehaviour
    {
        public const float TagSeconds = 90f;
        const float DwellToTag = 0.5f, MaxRange = 220f, CentreRadius = 0.09f;   // viewport units

        CanvasGroup group;
        Image progress;
        TMP_Text range, status;
        float statusUntil;
        Camera cam;
        readonly Dictionary<EnemyAI, float> dwell = new Dictionary<EnemyAI, float>();
        AudioSource source;
        static AudioClip tagClip;

        public static BinocularsView Create()
        {
            var canvas = UIKit.Canvas("Binoculars", -5);   // under the HUD buttons, like the scope
            var v = canvas.gameObject.AddComponent<BinocularsView>();
            v.Build((RectTransform)canvas.transform);
            return v;
        }

        void Build(RectTransform root)
        {
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;

            // dark surround with two overlapping lenses
            UIKit.Image(UIKit.Stretch(UIKit.Rect("Shade", root)), new Color(0, 0, 0, 0.92f), "Vignette").raycastTarget = false;
            foreach (var x in new[] { -260f, 260f })
            {
                var lens = UIKit.Rect("Lens", root, new Vector2(0.5f, 0.5f), new Vector2(x, 0), new Vector2(820, 820));
                UIKit.Image(lens, new Color(0.02f, 0.03f, 0.03f, 0.85f), "Ring").raycastTarget = false;
            }
            // reticle: a thin horizontal scale and the centre ring that fills while tagging
            var line = UIKit.Rect("Scale", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 2));
            UIKit.Image(line, new Color(0.75f, 1f, 0.8f, 0.55f), null).raycastTarget = false;
            for (int i = -5; i <= 5; i++)
            {
                if (i == 0) continue;
                var tick = UIKit.Rect("Tick", root, new Vector2(0.5f, 0.5f), new Vector2(i * 48, 0), new Vector2(2, i % 5 == 0 ? 26 : 12));
                UIKit.Image(tick, new Color(0.75f, 1f, 0.8f, 0.55f), null).raycastTarget = false;
            }
            var ring = UIKit.Rect("Ring", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 150));
            UIKit.Image(ring, new Color(0.75f, 1f, 0.8f, 0.35f), "Ring").raycastTarget = false;
            var prog = UIKit.Rect("Progress", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 150));
            progress = UIKit.Image(prog, new Color(1f, 0.3f, 0.2f, 0.95f), "Ring");
            progress.type = Image.Type.Filled;
            progress.fillMethod = Image.FillMethod.Radial360;
            progress.fillOrigin = (int)Image.Origin360.Top;
            progress.fillAmount = 0f;
            progress.raycastTarget = false;

            range = UIKit.Label(root, "", 26, new Vector2(0.5f, 0.5f), new Vector2(0, -140), new Vector2(500, 36),
                                new Color(0.75f, 1f, 0.8f, 0.9f), TextAlignmentOptions.Center, FontStyles.Bold);
            range.characterSpacing = 4;
            status = UIKit.Label(root, "", 30, new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(700, 40),
                                 new Color(1f, 0.35f, 0.25f, 1f), TextAlignmentOptions.Center, FontStyles.Bold);
            status.characterSpacing = 6;
            var hint = UIKit.Label(root, "HOLD A GUARD IN THE RING TO TAG HIM", 20, new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(900, 30),
                                   new Color(1, 1, 1, 0.55f), TextAlignmentOptions.Center, FontStyles.Bold);
            hint.characterSpacing = 4;

            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            if (!tagClip) tagClip = TagBeep();
        }

        void Update()
        {
            bool on = GameInput.BinocularsOn;
            group.alpha = Mathf.MoveTowards(group.alpha, on ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            if (!on) { dwell.Clear(); progress.fillAmount = 0f; return; }
            if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
            if (!cam) return;

            // rangefinder: distance to whatever is under the centre
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            range.text = Physics.Raycast(ray, out var hit, 1000f, ~0, QueryTriggerInteraction.Ignore)
                ? $"RANGE  {hit.distance:0} m" : "RANGE  ---";

            // tagging: the guard nearest the centre, in range and in clear view
            EnemyAI best = null;
            float bestOff = CentreRadius;
            foreach (var g in EnemyAI.All)
            {
                if (!g || g.State == GuardState.Dead || g.Tagged) continue;
                var chest = g.transform.position + Vector3.up * 1.3f;
                var vp = cam.WorldToViewportPoint(chest);
                if (vp.z <= 0f || vp.z > MaxRange) continue;
                float off = Vector2.Distance(new Vector2(vp.x, vp.y), new Vector2(0.5f, 0.5f));
                if (off > bestOff || !InClearView(g, chest)) continue;
                best = g;
                bestOff = off;
            }

            float fill = 0f;
            var keys = new List<EnemyAI>(dwell.Keys);
            foreach (var k in keys) if (k != best) dwell.Remove(k);
            if (best)
            {
                dwell.TryGetValue(best, out float d);
                d += Time.deltaTime;
                dwell[best] = d;
                fill = d / DwellToTag;
                if (d >= DwellToTag)
                {
                    best.TaggedUntil = Time.time + TagSeconds;
                    dwell.Remove(best);
                    source.PlayOneShot(tagClip, 0.6f);
                    int tagged = 0;
                    foreach (var g in EnemyAI.All) if (g && g.Tagged) tagged++;
                    status.text = $"TAGGED  ({tagged})";
                    statusUntil = Time.unscaledTime + 1.2f;
                    fill = 0f;
                }
            }
            progress.fillAmount = Mathf.Lerp(progress.fillAmount, fill, Time.unscaledDeltaTime * 20f);
            if (Time.unscaledTime > statusUntil) status.text = "";
        }

        bool InClearView(EnemyAI g, Vector3 chest)
        {
            var from = cam.transform.position;
            if (!Physics.Linecast(from, chest, out var hit, ~0, QueryTriggerInteraction.Ignore)) return true;
            return hit.collider.GetComponentInParent<EnemyAI>() == g;
        }

        static AudioClip TagBeep()
        {
            int rate = 44100, n = rate / 6;
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float f = t < 0.07f ? 1500f : 2100f;   // two-note "locked" chirp
                float env = Mathf.Min(1f, i / 60f) * (t < 0.07f ? 1f : Mathf.Exp(-(t - 0.07f) * 30f)) * (t > 0.065f && t < 0.075f ? 0f : 1f);
                data[i] = Mathf.Sin(2 * Mathf.PI * f * t) * env * 0.45f;
            }
            var clip = AudioClip.Create("TagBeep", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
