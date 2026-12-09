using System.Collections.Generic;
using UnityEngine;

namespace Veilstrike.Combat
{
    public enum PickupKind { Weapon, Ammo, Health }

    /// <summary>
    /// Something the agent can pick up: a weapon (dropped by a guard or left in a cache), an ammo box or a
    /// medkit. Ammo and medkits are taken automatically when you walk over them; weapons ask first
    /// (TAKE / SWAP button) so you don't lose your gun by accident. Shown on the minimap and map.
    /// </summary>
    public class Pickup : MonoBehaviour
    {
        public PickupKind kind = PickupKind.Weapon;
        public WeaponDefinition weapon;          // Weapon: the gun. Ammo: which gun the rounds are for (null = current gun)
        public int magazine = -1;                // Weapon: rounds in the mag (-1 = full)
        public int ammo = 30;                    // spare rounds
        public float heal = 50f;                 // Health
        public float radius = 1.6f;
        [Tooltip("Spin / bob the model so it catches the eye.")]
        public bool animate = true;
        public Transform visual;

        static readonly List<Pickup> all = new List<Pickup>();
        public static IReadOnlyList<Pickup> All => all;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        Vector3 basePos;
        float phase;
        bool baseSet;

        void OnEnable() { all.Add(this); phase = Random.value * 10f; }
        void OnDisable() => all.Remove(this);

        public string DisplayName => kind switch
        {
            PickupKind.Weapon => weapon ? weapon.displayName : "Weapon",
            PickupKind.Ammo => weapon ? weapon.displayName + " ammo" : "Ammo",
            _ => "Medkit",
        };

        /// <summary>World position used for range checks and map icons (follows a dropped, falling gun).</summary>
        public Vector3 Position => visual ? visual.position : transform.position;

        void Update()
        {
            if (!animate || !visual) return;
            if (!baseSet) { basePos = visual.localPosition; baseSet = true; }
            phase += Time.deltaTime;
            visual.localPosition = basePos + Vector3.up * (Mathf.Sin(phase * 2f) * 0.06f);
            visual.Rotate(0f, 60f * Time.deltaTime, 0f, Space.World);
        }

        public void Consume() => Destroy(gameObject);

        /// <summary>Drop a weapon in the world (swap, or a dead guard's rifle).</summary>
        public static Pickup SpawnWeapon(WeaponDefinition def, int mag, int reserve, Vector3 position, GameObject model = null)
        {
            var go = new GameObject("Pickup_" + (def ? def.weaponId : "weapon"));
            go.transform.position = position;
            var p = go.AddComponent<Pickup>();
            p.kind = PickupKind.Weapon;
            p.weapon = def;
            p.magazine = mag;
            p.ammo = reserve;
            if (model)
            {
                model.transform.SetParent(go.transform, true);
                p.visual = model.transform;
                p.animate = false;
            }
            else if (def && def.viewModelPrefab)
            {
                var m = Instantiate(def.viewModelPrefab, go.transform, false);
                m.transform.localPosition = Vector3.up * 0.25f;
                m.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                foreach (var r in m.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                p.visual = m.transform;
            }
            return p;
        }
    }
}
