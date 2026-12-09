using UnityEngine;
using Veilstrike.Combat;

namespace Veilstrike.Player
{
    /// <summary>
    /// The agent's body sounds: a grunt when hit (not every bullet - he can't shout that fast),
    /// a death cry, and below 40% health a heartbeat and heavy breathing that get louder as health drops.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerPain : MonoBehaviour
    {
        Health health;
        AudioSource heart, breath;
        float nextGrunt;

        void Awake()
        {
            health = GetComponent<Health>();
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        void OnDestroy()
        {
            if (!health) return;
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        AudioSource Loop(AudioClip clip)
        {
            if (!clip) return null;
            var a = gameObject.AddComponent<AudioSource>();
            a.clip = clip;
            a.loop = true;
            a.spatialBlend = 0f;
            a.volume = 0f;
            a.playOnAwake = false;
            return a;
        }

        void OnDamaged(float amount, GameObject source)
        {
            var ca = CombatAudio.Instance;
            if (!ca || health.IsDead || Time.time < nextGrunt) return;
            nextGrunt = Time.time + Random.Range(0.45f, 0.8f);
            CombatAudio.PlayAt(CombatAudio.Pick(ca.pain), transform.position, Mathf.Clamp(0.55f + amount / 30f, 0.55f, 1f), 0f, 10f, 0.05f);
        }

        void OnDied(Health h)
        {
            var ca = CombatAudio.Instance;
            if (ca) CombatAudio.PlayAt(CombatAudio.Pick(ca.death), transform.position, 1f, 0f, 10f, 0.03f);
        }

        void Update()
        {
            var ca = CombatAudio.Instance;
            if (!ca) return;
            if (!heart && ca.heartbeat) heart = Loop(ca.heartbeat);
            if (!breath && ca.heavyBreathing) breath = Loop(ca.heavyBreathing);

            float hp = health.IsDead ? 1f : health.Current / health.Max;
            float low = Mathf.InverseLerp(0.4f, 0.1f, hp);   // 0 above 40%, 1 at 10%
            Drive(heart, low * 0.9f, Mathf.Lerp(1f, 1.45f, low));
            Drive(breath, low * 0.45f, 1f);
        }

        void Drive(AudioSource a, float volume, float pitch)
        {
            if (!a) return;
            a.volume = Mathf.MoveTowards(a.volume, volume, Time.deltaTime * 0.8f);
            a.pitch = pitch;
            if (a.volume > 0.001f && !a.isPlaying) a.Play();
            else if (a.volume <= 0.001f && a.isPlaying) a.Stop();
        }
    }
}
