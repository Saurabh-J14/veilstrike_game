using UnityEngine;

namespace Veilstrike.Combat
{
    /// <summary>
    /// Put on head / body colliders of a character. Hit-location damage: head x2, chest x1, arms x0.9, legs x0.8.
    /// Head colliders carry a Hitbox (x2); hits on the body capsule are graded by <see cref="BodyMultiplier"/>.
    /// </summary>
    public class Hitbox : MonoBehaviour, IDamageable
    {
        [SerializeField] Health owner;
        public float damageMultiplier = 1f;

        void Awake() { if (!owner) owner = GetComponentInParent<Health>(); }

        public const float Head = 2f, Chest = 1f, Arms = 0.9f, Legs = 0.8f;

        /// <summary>Damage multiplier for a hit on a whole-body collider: low = legs, out at the sides = arms, else chest.</summary>
        public static float BodyMultiplier(Collider body, Vector3 point)
        {
            var b = body.bounds;
            float up = Mathf.InverseLerp(b.min.y, b.max.y, point.y);
            if (up < 0.45f) return Legs;
            var flat = new Vector2(point.x - b.center.x, point.z - b.center.z);
            if (flat.magnitude > Mathf.Min(b.extents.x, b.extents.z) * 0.75f) return Arms;
            return Chest;
        }

        public void TakeDamage(float amount, GameObject source, Vector3 hitPoint)
        {
            if (owner) owner.TakeDamage(amount * damageMultiplier, source, hitPoint);
        }
    }
}
