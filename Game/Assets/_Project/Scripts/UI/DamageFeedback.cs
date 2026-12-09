using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Combat;

namespace Veilstrike.UI
{
    /// <summary>
    /// What the agent feels when hit:
    ///   - red flash at the screen edges (stronger for bigger hits)
    ///   - red arrows around the crosshair pointing to where the shots came from
    ///   - when health is low the edges stay red and pulse like a heartbeat
    /// Created by the HUD; works with any camera.
    /// </summary>
    public class DamageFeedback : MonoBehaviour
    {
        const int ArrowCount = 4;
        const float ArrowRadius = 210f, ArrowLife = 1.6f;

        Health health;
        Image flash, lowHealth;
        float flashAlpha;
        readonly List<(Image img, Vector3 from, float t)> arrows = new List<(Image, Vector3, float)>();
        int nextArrow;

        public static DamageFeedback Create(Transform hudRoot, Health health)
        {
            if (!health) return null;
            var root = UIKit.Rect("DamageFeedback", hudRoot);
            UIKit.Stretch(root);
            root.SetAsFirstSibling();   // under the buttons
            var fb = root.gameObject.AddComponent<DamageFeedback>();
            fb.health = health;
            fb.Build(root);
            return fb;
        }

        void Build(RectTransform root)
        {
            lowHealth = Full(root, "LowHealth");
            flash = Full(root, "HitFlash");
            for (int i = 0; i < ArrowCount; i++)
            {
                var rt = UIKit.Rect("HitArrow", root);
                var img = UIKit.Image(rt, new Color(0.95f, 0.12f, 0.08f, 0f), "Icon_HitArrow");
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(120, 120);
                img.raycastTarget = false;
                arrows.Add((img, Vector3.zero, -10f));
            }
            health.Damaged += OnDamaged;
        }

        static Image Full(RectTransform root, string name)
        {
            var rt = UIKit.Stretch(UIKit.Rect(name, root));
            return UIKit.Image(rt, new Color(0.75f, 0.02f, 0.02f, 0f), "VignetteWhite");
        }

        void OnDestroy() { if (health) health.Damaged -= OnDamaged; }

        void OnDamaged(float amount, GameObject source)
        {
            flashAlpha = Mathf.Clamp(flashAlpha + 0.25f + amount / 25f, 0f, 0.9f);
            if (!source) return;
            var a = arrows[nextArrow];
            arrows[nextArrow] = (a.img, source.transform.position, Time.time);
            nextArrow = (nextArrow + 1) % ArrowCount;
        }

        void Update()
        {
            if (!health) return;
            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.deltaTime * 1.4f);
            flash.color = new Color(0.8f, 0.02f, 0.02f, flashAlpha);

            // low health: heartbeat pulse (two quick beats, then rest), faster the lower it gets
            float hp = health.IsDead ? 0f : health.Current / health.Max;
            float low = Mathf.InverseLerp(0.4f, 0.1f, hp);
            float alpha = 0f;
            if (low > 0f && !health.IsDead)
            {
                float rate = Mathf.Lerp(1.1f, 2f, low);
                float ph = Time.time * rate % 1f;
                float beat = Mathf.Exp(-Mathf.Pow((ph - 0.05f) * 14f, 2)) + 0.7f * Mathf.Exp(-Mathf.Pow((ph - 0.28f) * 14f, 2));
                alpha = low * (0.35f + 0.35f * beat);
            }
            lowHealth.color = new Color(0.6f, 0f, 0f, alpha);

            var cam = Camera.main;
            for (int i = 0; i < arrows.Count; i++)
            {
                var (img, from, t) = arrows[i];
                float age = Time.time - t;
                if (age > ArrowLife || !cam) { if (img.color.a > 0f) img.color = new Color(img.color.r, img.color.g, img.color.b, 0f); continue; }
                var to = from - cam.transform.position; to.y = 0;
                var fwd = cam.transform.forward; fwd.y = 0;
                float ang = Vector3.SignedAngle(fwd, to, Vector3.up);   // 0 = in front, 90 = right
                var rt = img.rectTransform;
                rt.anchoredPosition = new Vector2(Mathf.Sin(ang * Mathf.Deg2Rad), Mathf.Cos(ang * Mathf.Deg2Rad)) * ArrowRadius;
                rt.localRotation = Quaternion.Euler(0, 0, -ang);
                img.color = new Color(0.95f, 0.12f, 0.08f, Mathf.Clamp01(1f - age / ArrowLife) * 0.95f);
            }
        }
    }
}
