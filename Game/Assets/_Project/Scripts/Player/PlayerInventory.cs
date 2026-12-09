using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Veilstrike.Combat;

namespace Veilstrike.Player
{
    /// <summary>
    /// The agent's bag and equipment.
    ///   Bag: medkits / bandages, one slot each; capacity depends on the bag level (4 / 8 / 12 / 16).
    ///   Helmet and vest (level 1-3): stop part of each hit until their durability runs out.
    /// Guards' shots have no body part, so a hit is rolled: 15% head (x1.8 damage, helmet protects),
    /// 55% body (vest protects), 30% arms / legs.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerInventory : MonoBehaviour
    {
        public class Stack { public ItemType type; public int count; }

        readonly List<Stack> items = new List<Stack>();
        readonly int[] level = new int[3];
        readonly float[] durability = new float[3];
        Health health;
        Coroutine usingRoutine;

        public IReadOnlyList<Stack> Items => items;
        public event Action Changed;
        /// <summary>Raised when armour stops part of a hit: slot, damage stopped.</summary>
        public event Action<GearSlot, float> Absorbed;
        public event Action<GearSlot> GearBroke;

        public ItemType? Using { get; private set; }
        public float UseProgress { get; private set; }

        public int Capacity => GearInfo.BagSlots[level[(int)GearSlot.Bag]];
        public int Used { get { int n = 0; foreach (var s in items) n += s.count; return n; } }
        public int FreeSlots => Capacity - Used;
        public int Level(GearSlot s) => level[(int)s];
        public float Durability01(GearSlot s) =>
            level[(int)s] == 0 ? 0f : s == GearSlot.Bag ? 1f : durability[(int)s] / GearInfo.MaxDurability(s, level[(int)s]);
        public int Count(ItemType t) { foreach (var s in items) if (s.type == t) return s.count; return 0; }

        void Awake()
        {
            health = GetComponent<Health>();
            health.ModifyDamage = ApplyArmour;
        }

        void OnDestroy() { if (health && health.ModifyDamage == ApplyArmour) health.ModifyDamage = null; }

        // ---------------------------------------------------------------- items
        /// <summary>Adds up to count items; returns how many fitted.</summary>
        public int Add(ItemType type, int count = 1)
        {
            int n = Mathf.Min(count, FreeSlots);
            if (n <= 0) return 0;
            var s = items.Find(x => x.type == type);
            if (s == null) items.Add(s = new Stack { type = type });
            s.count += n;
            Changed?.Invoke();
            return n;
        }

        bool Remove(ItemType type, int count)
        {
            var s = items.Find(x => x.type == type);
            if (s == null || s.count < count) return false;
            s.count -= count;
            if (s.count == 0) items.Remove(s);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Why an item can't be used right now (null = it can).</summary>
        public string CannotUse(ItemType type)
        {
            if (Count(type) <= 0) return "None left";
            if (Using != null) return "Already healing";
            if (health.IsDead) return "";
            if (health.Current >= health.Max - 0.5f) return "Health is full";
            return null;
        }

        public bool Use(ItemType type)
        {
            if (CannotUse(type) != null) return false;
            usingRoutine = StartCoroutine(UseRoutine(type));
            return true;
        }

        public void CancelUse()
        {
            if (usingRoutine != null) StopCoroutine(usingRoutine);
            usingRoutine = null;
            Using = null;
            UseProgress = 0f;
            Changed?.Invoke();
        }

        IEnumerator UseRoutine(ItemType type)
        {
            Using = type;
            Changed?.Invoke();
            float time = ItemInfo.UseTime(type);
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                if (health.IsDead) { CancelUse(); yield break; }
                UseProgress = t / time;
                yield return null;
            }
            if (Remove(type, 1)) health.Heal(ItemInfo.Heal(type));
            Using = null;
            UseProgress = 0f;
            usingRoutine = null;
            Changed?.Invoke();
        }

        /// <summary>Drop items on the ground in front of the agent.</summary>
        public void Drop(ItemType type, int count = 1)
        {
            if (Using == type && Count(type) <= count) CancelUse();
            if (!Remove(type, count)) return;
            Pickup.SpawnItem(type, count, DropPoint());
        }

        // ---------------------------------------------------------------- gear
        /// <summary>Puts on a helmet / vest / bag. The old piece is dropped on the ground.</summary>
        public void Equip(GearSlot slot, int newLevel, float newDurability = -1f)
        {
            int i = (int)slot;
            if (level[i] > 0) DropGear(slot, notify: false);
            level[i] = Mathf.Clamp(newLevel, 1, 3);
            durability[i] = newDurability >= 0 ? newDurability : GearInfo.MaxDurability(slot, level[i]);
            Changed?.Invoke();
        }

        public void DropGear(GearSlot slot) => DropGear(slot, true);

        void DropGear(GearSlot slot, bool notify)
        {
            int i = (int)slot;
            if (level[i] == 0) return;
            Pickup.SpawnGear(slot, level[i], durability[i], DropPoint());
            level[i] = 0;
            durability[i] = 0;
            if (slot == GearSlot.Bag) SpillOverflow();
            if (notify) Changed?.Invoke();
        }

        /// <summary>A smaller bag can't hold everything: what doesn't fit falls out.</summary>
        void SpillOverflow()
        {
            while (Used > Capacity && items.Count > 0)
            {
                var last = items[items.Count - 1];
                int spill = Mathf.Min(last.count, Used - Capacity);
                Remove(last.type, spill);
                Pickup.SpawnItem(last.type, spill, DropPoint());
            }
        }

        Vector3 DropPoint() =>
            transform.position + transform.forward * 0.9f + transform.right * UnityEngine.Random.Range(-0.4f, 0.4f) + Vector3.up * 0.05f;

        float ApplyArmour(float amount, GameObject source, Vector3 hitPoint)
        {
            float roll = UnityEngine.Random.value;
            GearSlot? slot = roll < 0.15f ? GearSlot.Helmet : roll < 0.7f ? GearSlot.Vest : (GearSlot?)null;
            if (slot == GearSlot.Helmet) amount *= 1.8f;   // head hits hurt more
            if (slot == null) return amount;
            int i = (int)slot.Value;
            if (level[i] == 0 || durability[i] <= 0f) return amount;
            float stopped = amount * GearInfo.Protection[level[i]];
            durability[i] -= amount;   // the armour takes the full hit
            Absorbed?.Invoke(slot.Value, stopped);
            if (durability[i] <= 0f)
            {
                level[i] = 0;
                durability[i] = 0f;
                GearBroke?.Invoke(slot.Value);
            }
            Changed?.Invoke();
            return amount - stopped;
        }
    }
}
