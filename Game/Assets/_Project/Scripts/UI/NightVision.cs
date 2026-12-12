using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Veilstrike.AI;
using Veilstrike.Controls;

namespace Veilstrike.UI
{
    /// <summary>
    /// Night vision goggles (NVG button / N key): a green, grainy, brightened view through a soft vignette.
    /// Lamps and searchlights flare (strong bloom). In daylight the gain stays low so it doesn't blind you.
    /// A runtime global Volume blended in over the scene's own grading; set through Volume.profile (not
    /// sharedProfile) so the Brightness setting leaves it alone. Created by the HUD.
    /// </summary>
    public class NightVision : MonoBehaviour
    {
        Volume volume;
        ColorAdjustments grade;
        AudioSource source;
        static AudioClip whine, off;
        bool wasOn;

        public static NightVision Create()
        {
            var go = new GameObject("NightVision");
            var nv = go.AddComponent<NightVision>();
            nv.Build();
            return nv;
        }

        void Build()
        {
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.weight = 0f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            grade = profile.Add<ColorAdjustments>(true);
            grade.saturation.Override(-100f);
            grade.colorFilter.Override(new Color(0.45f, 1f, 0.5f));
            grade.contrast.Override(18f);
            grade.postExposure.Override(2.6f);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(2.2f);
            bloom.threshold.Override(0.75f);
            bloom.tint.Override(new Color(0.6f, 1f, 0.6f));
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.75f);
            grain.response.Override(0.4f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.5f);
            vig.smoothness.Override(0.55f);
            vig.color.Override(Color.black);
            volume.profile = profile;

            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            if (!whine) { whine = Tone("NvgOn", 900f, 3200f, 0.35f); off = Tone("NvgOff", 2400f, 700f, 0.15f); }
        }

        void Update()
        {
            bool on = GameInput.NightVisionOn;
            if (on != wasOn)
            {
                wasOn = on;
                source.PlayOneShot(on ? whine : off, 0.35f);
            }
            // a quick power-up rather than a cut
            volume.weight = Mathf.MoveTowards(volume.weight, on ? 1f : 0f, Time.unscaledDeltaTime * (on ? 2.5f : 6f));
            grade.postExposure.Override(StealthLight.IsNight ? 2.6f : 0.3f);
        }

        void OnDestroy()
        {
            if (volume && volume.profile) Destroy(volume.profile);
        }

        /// <summary>The rising capacitor whine of the goggles powering up (or the falling one off).</summary>
        static AudioClip Tone(string name, float from, float to, float seconds)
        {
            int rate = 44100, n = (int)(rate * seconds);
            var d = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                phase += 2 * Mathf.PI * Mathf.Lerp(from, to, Mathf.Sqrt(t)) / rate;
                d[i] = Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * t) * 0.25f;
            }
            var c = AudioClip.Create(name, n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
