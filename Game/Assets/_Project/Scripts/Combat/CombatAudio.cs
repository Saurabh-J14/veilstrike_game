using UnityEngine;

namespace Veilstrike.Combat
{
    /// <summary>
    /// Scene-wide combat sounds (one per scene, filled in by the scene builder from Art/Audio):
    /// bullet impacts, near misses, hits on people, pain, deaths, guard shouts.
    /// Plays 3D one-shots from a small pool of AudioSources so many can overlap.
    /// </summary>
    public class CombatAudio : MonoBehaviour
    {
        public static CombatAudio Instance { get; private set; }

        public AudioClip impactDirt, impactMetal, hitFlesh, bulletWhiz, bodyFall;
        public AudioClip[] pain, death, guardAlert;
        public AudioClip heartbeat, heavyBreathing;
        [Header("Systems (radio, panels, gates)")]
        public AudioClip radioSquelch, keypadBeep, accessGranted, accessDenied, gateMotor, dataChatter;
        AudioSource uiSource;

        const int PoolSize = 12;
        AudioSource[] pool;
        int next;

        void Awake()
        {
            Instance = this;
            pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Sfx" + i);
                go.transform.SetParent(transform, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 1f;
                a.rolloffMode = AudioRolloffMode.Linear;
                a.minDistance = 2f;
                a.maxDistance = 60f;
                pool[i] = a;
            }
            uiSource = gameObject.AddComponent<AudioSource>();   // 2D: radio, keypad
            uiSource.playOnAwake = false;
            uiSource.spatialBlend = 0f;
        }

        /// <summary>Non-positional sound (radio squelch, keypad beeps).</summary>
        public void PlayUI(AudioClip clip, float volume = 1f)
        {
            if (clip && uiSource) uiSource.PlayOneShot(clip, volume);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Play a clip at a world position (spatial = 0 plays it "in your head", e.g. your own pain).</summary>
        public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f, float spatial = 1f, float maxDistance = 60f, float pitchJitter = 0.06f)
        {
            var me = Instance;
            if (!me || !clip) return;
            var a = me.pool[me.next];
            me.next = (me.next + 1) % PoolSize;
            a.transform.position = pos;
            a.spatialBlend = spatial;
            a.maxDistance = maxDistance;
            a.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            a.clip = clip;
            a.volume = volume;
            a.Play();
        }

        public static AudioClip Pick(AudioClip[] clips) => clips != null && clips.Length > 0 ? clips[Random.Range(0, clips.Length)] : null;

        /// <summary>Bullet hitting the world: metal ring for vehicles / tanks / fences, dirt thud for the rest.</summary>
        public static void Impact(Vector3 pos, Collider c)
        {
            var me = Instance;
            if (!me) return;
            bool metal = false;
            if (c)
            {
                string n = c.transform.root.name + "/" + c.name;
                metal = n.Contains("Truck") || n.Contains("Generator") || n.Contains("Water") || n.Contains("Fence")
                     || n.Contains("Barrel") || n.Contains("Tower") || n.Contains("Radar") || n.Contains("Lamp") || n.Contains("Gate");
            }
            PlayAt(metal ? me.impactMetal : me.impactDirt, pos, metal ? 0.7f : 0.6f, 1f, 40f, 0.12f);
        }
    }
}
