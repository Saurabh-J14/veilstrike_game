using System.Collections.Generic;
using UnityEngine;

namespace Veilstrike.Combat
{
    public enum PickupKind { Weapon, Ammo, Health, Item, Gear }

    /// <summary>
    /// Something the agent can pick up: a weapon (dropped by a guard or left in a cache), an ammo box or a
    /// medkit, a bag item (bandage / medkit) or a piece of gear (helmet / vest / bag, level 1-3).
    /// Ammo and bag items are taken automatically when you walk over them (if there is room); weapons
    /// and gear ask first (TAKE / EQUIP button) so you don't swap by accident. Shown on the minimap and map.
    /// </summary>
    public class Pickup : MonoBehaviour
    {
        public PickupKind kind = PickupKind.Weapon;
        public WeaponDefinition weapon;          // Weapon: the gun. Ammo: which gun the rounds are for (null = current gun)
        public int magazine = -1;                // Weapon: rounds in the mag (-1 = full)
        public int ammo = 30;                    // spare rounds
        public float heal = 50f;                 // Health
        public ItemType item;                    // Item
        public int itemCount = 1;
        public GearSlot gear;                    // Gear
        [Range(1, 3)] public int gearLevel = 1;
        public float gearDurability = -1f;       // -1 = new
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
            PickupKind.Item => itemCount > 1 ? $"{ItemInfo.Name(item)} x{itemCount}" : ItemInfo.Name(item),
            PickupKind.Gear => $"{GearInfo.Name(gear)} Lv.{gearLevel}",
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

        /// <summary>Model file in Resources/Pickups for an item or piece of gear.</summary>
        public static string ModelName(PickupKind kind, ItemType item, GearSlot gear, int level) =>
            kind == PickupKind.Gear ? (gear == GearSlot.Bag ? "Backpack" : gear.ToString()) + "_L" + Mathf.Clamp(level, 1, 3)
            : kind == PickupKind.Item ? item.ToString() : "Medkit";

        public static Pickup SpawnItem(ItemType type, int count, Vector3 position)
        {
            var p = Create("Pickup_" + type, position, PickupKind.Item, ModelName(PickupKind.Item, type, default, 1));
            p.item = type;
            p.itemCount = count;
            p.Rearm();
            return p;
        }

        public static Pickup SpawnGear(GearSlot slot, int level, float durability, Vector3 position)
        {
            var p = Create($"Pickup_{slot}_L{level}", position, PickupKind.Gear, ModelName(PickupKind.Gear, default, slot, level));
            p.gear = slot;
            p.gearLevel = level;
            p.gearDurability = durability;
            p.Rearm();
            return p;
        }

        static Pickup Create(string name, Vector3 position, PickupKind kind, string model)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            var p = go.AddComponent<Pickup>();
            p.kind = kind;
            var prefab = Resources.Load<GameObject>("Pickups/" + model);
            if (prefab)
            {
                // real size, lying on the ground at a random angle - no floating or spinning
                var holder = new GameObject("Visual").transform;
                holder.SetParent(go.transform, false);
                holder.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                Instantiate(prefab, holder, false);
                p.visual = holder;
                p.animate = false;
            }
            return p;
        }

        float rearmAt;
        /// <summary>Something you just dropped is not picked straight back up.</summary>
        public void Rearm(float seconds = 2.5f) { rearmAt = Time.time + seconds; WaitForLeave = true; }
        /// <summary>Dropped by the agent: not offered or auto-collected until the agent has stepped away from it once.</summary>
        public bool WaitForLeave { get; set; }
        public bool Armed => Time.time >= rearmAt && !WaitForLeave;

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
