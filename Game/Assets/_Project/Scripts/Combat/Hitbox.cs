using UnityEngine;

namespace Veilstrike.Combat
{
    /// <summary>Put on head / body colliders of a character. Head = multiplier 3 for headshots.</summary>
    public class Hitbox : MonoBehaviour, IDamageable
    {
        [SerializeField] Health owner;
        public float damageMultiplier = 1f;

        void Awake() { if (!owner) owner = GetComponentInParent<Health>(); }

        public void TakeDamage(float amount, GameObject source, Vector3 hitPoint)
        {
            if (owner) owner.TakeDamage(amount * damageMultiplier, source, hitPoint);
        }
    }
}
