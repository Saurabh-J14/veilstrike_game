using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Combat;

namespace Veilstrike.UI
{
    /// <summary>
    /// Tells the agent his shot landed: a white X on the crosshair (red for a kill, bigger for a headshot)
    /// and a short tick sound - higher for a headshot, a heavier thud for a kill. Created by the HUD.
    /// </summary>
    public class HitMarker : MonoBehaviour
    {
        const float Life = 0.28f, KillLife = 0.5f;
        static readonly Color Hit = new Color(1f, 1f, 1f, 0.95f);
        static readonly Color Head = new Color(1f, 0.85f, 0.35f, 1f);
        static readonly Color Kill = new Color(0.95f, 0.18f, 0.12f, 1f);

        RectTransform root;
        readonly Image[] arms = new Image[4];
        float shownAt = -10f, life = Life;
        bool big;
        AudioSource source;
        static AudioClip tickClip, headClip, killClip;

        public static HitMarker Create(Transform hudRoot)
        {
            var rt = UIKit.Rect("HitMarker", hudRoot);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(80, 80);
            var hm = rt.gameObject.AddComponent<HitMarker>();
            hm.root = rt;
            hm.Build();
            return hm;
        }

        void Build()
        {
            for (int i = 0; i < 4; i++)
            {
                var a = UIKit.Rect("Arm" + i, root);
                a.anchorMin = a.anchorMax = new Vector2(0.5f, 0.5f);
                a.sizeDelta = new Vector2(5, 18);
                a.localRotation = Quaternion.Euler(0, 0, 45 + 90 * i);
                arms[i] = UIKit.Image(a, new Color(1, 1, 1, 0), null);
                arms[i].raycastTarget = false;
            }
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            if (!tickClip)
            {
                tickClip = Tone("HitTick", 1900f, 0.035f, 0.5f);
                headClip = Tone("HeadTick", 2600f, 0.05f, 0.6f);
                killClip = Tone("KillThud", 420f, 0.11f, 0.8f);
            }
            PlayerWeapons.PlayerHit += OnHit;
        }

        void OnDestroy() => PlayerWeapons.PlayerHit -= OnHit;

        void OnHit(bool headshot, bool killed)
        {
            shownAt = Time.unscaledTime;
            life = killed ? KillLife : Life;
            big = headshot || killed;
            var c = killed ? Kill : headshot ? Head : Hit;
            foreach (var a in arms) a.color = c;
            source.PlayOneShot(tickClip, 0.55f);
            if (headshot) source.PlayOneShot(headClip, 0.45f);
            if (killed) source.PlayOneShot(killClip, 0.6f);
        }

        void Update()
        {
            float t = (Time.unscaledTime - shownAt) / life;
            if (t > 1f)
            {
                if (arms[0].color.a > 0) foreach (var a in arms) a.color = new Color(a.color.r, a.color.g, a.color.b, 0);
                return;
            }
            // pops out from the centre, then fades
            float gap = Mathf.Lerp(big ? 14f : 10f, big ? 24f : 17f, Mathf.Min(1f, t * 3f));
            float len = big ? 22f : 16f;
            for (int i = 0; i < 4; i++)
            {
                var rt = arms[i].rectTransform;
                float ang = (45 + 90 * i) * Mathf.Deg2Rad;
                rt.anchoredPosition = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang)) * (gap + len * 0.5f);
                rt.sizeDelta = new Vector2(big ? 6 : 5, len);
                var c = arms[i].color;
                arms[i].color = new Color(c.r, c.g, c.b, 1f - t * t);
            }
        }

        /// <summary>A short sine blip with a fast decay (no audio files needed).</summary>
        static AudioClip Tone(string name, float freq, float seconds, float gain)
        {
            int rate = 44100, n = Mathf.CeilToInt(rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t / (seconds * 0.3f)) * Mathf.Min(1f, i / 40f);
                data[i] = Mathf.Sin(2 * Mathf.PI * freq * t) * env * gain;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
