using System;
using UnityEngine;

namespace Veilstrike.Combat
{
    public interface IDamageable
    {
        void TakeDamage(float amount, GameObject source, Vector3 hitPoint);
    }

    /// <summary>Health for player, enemies and NPCs.</summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField] float maxHealth = 100f;
        [Range(0, 0.9f)] public float damageReduction;
        [Tooltip("Health per second regained after not being hit for regenDelay seconds. 0 = no regeneration (enemies).")]
        public float regenPerSecond;
        public float regenDelay = 5f;
        float lastHitTime = -999f;

        public float Current { get; private set; }
        public float Max => maxHealth;
        public bool IsDead { get; private set; }
        /// <summary>Ignore all damage (cutscenes, e.g. boarding the extraction helicopter).</summary>
        public bool Invulnerable { get; set; }

        public event Action<float, GameObject> Damaged;   // amount, source
        /// <summary>Optional armour hook: (amount, source, hitPoint) -> damage actually taken.</summary>
        public Func<float, GameObject, Vector3, float> ModifyDamage;
        public event Action<Health> Died;

        void Awake() => Current = maxHealth;

        /// <summary>Change max health (Firebase tuning); current health keeps the same fraction.</summary>
        public void SetMax(float max)
        {
            max = Mathf.Max(1f, max);
            if (Mathf.Approximately(max, maxHealth)) return;
            float frac = maxHealth > 0 ? Current / maxHealth : 1f;
            maxHealth = max;
            if (!IsDead) Current = Mathf.Max(1f, max * frac);
        }

        void Update()
        {
            if (regenPerSecond <= 0f || IsDead || Current >= maxHealth) return;
            if (Time.time - lastHitTime >= regenDelay)
                Current = Mathf.Min(maxHealth, Current + regenPerSecond * Time.deltaTime);
        }

        public void TakeDamage(float amount, GameObject source, Vector3 hitPoint)
        {
            if (IsDead || Invulnerable || amount <= 0) return;
            if (ModifyDamage != null) amount = ModifyDamage(amount, source, hitPoint);
            amount *= 1f - damageReduction;
            if (amount <= 0f) return;
            Current = Mathf.Max(0, Current - amount);
            lastHitTime = Time.time;
            Damaged?.Invoke(amount, source);
            if (Current <= 0) { IsDead = true; Died?.Invoke(this); }
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            Current = Mathf.Min(maxHealth, Current + amount);
        }

        public void ResetHealth() { IsDead = false; Current = maxHealth; }
    }
}
