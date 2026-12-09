using System.Collections.Generic;
using UnityEngine;

namespace Veilstrike.Combat
{
    /// <summary>
    /// Every weapon in the game (Resources/WeaponCatalog, kept up to date by the scene builder), plus the
    /// agent's chosen loadout: one primary and one sidearm, saved between sessions.
    /// </summary>
    [CreateAssetMenu(menuName = "Veilstrike/Weapon Catalog", fileName = "WeaponCatalog")]
    public class WeaponCatalog : ScriptableObject
    {
        public List<WeaponDefinition> weapons = new List<WeaponDefinition>();
        [Tooltip("Weapon ids that go in the sidearm slot; everything else is a primary.")]
        public List<string> sidearms = new List<string> { "wpn_pistol_sd" };

        static WeaponCatalog cached;
        public static WeaponCatalog Instance => cached ? cached : cached = Resources.Load<WeaponCatalog>("WeaponCatalog");

        public WeaponDefinition Get(string id) => weapons.Find(w => w && w.weaponId == id);
        public bool IsSidearm(WeaponDefinition w) => w && sidearms.Contains(w.weaponId);

        public IEnumerable<WeaponDefinition> Primaries { get { foreach (var w in weapons) if (w && !IsSidearm(w)) yield return w; } }
        public IEnumerable<WeaponDefinition> Sidearms { get { foreach (var w in weapons) if (IsSidearm(w)) yield return w; } }
    }

    /// <summary>The loadout picked in the Arsenal (PlayerPrefs).</summary>
    public static class Loadout
    {
        const string PrimaryKey = "veilstrike_loadout_primary", SidearmKey = "veilstrike_loadout_sidearm";

        public static string PrimaryId
        {
            get => PlayerPrefs.GetString(PrimaryKey, "wpn_rifle");
            set { PlayerPrefs.SetString(PrimaryKey, value); PlayerPrefs.Save(); }
        }

        public static string SidearmId
        {
            get => PlayerPrefs.GetString(SidearmKey, "wpn_pistol_sd");
            set { PlayerPrefs.SetString(SidearmKey, value); PlayerPrefs.Save(); }
        }

        /// <summary>Sidearm first (missions start quiet), then the primary. Null if there is no catalog.</summary>
        public static List<WeaponDefinition> Resolve()
        {
            var cat = WeaponCatalog.Instance;
            if (!cat) return null;
            var list = new List<WeaponDefinition>();
            var side = cat.Get(SidearmId);
            var prim = cat.Get(PrimaryId);
            if (side) list.Add(side);
            if (prim) list.Add(prim);
            return list.Count > 0 ? list : null;
        }

        /// <summary>0..1 ratings for the Arsenal stat bars.</summary>
        public static float Damage(WeaponDefinition w) => Mathf.Clamp01(w.damage * Mathf.Max(1, w.pelletsPerShot) / 110f);
        public static float FireRate(WeaponDefinition w) => Mathf.Clamp01(w.fireRateRpm / 900f);
        public static float Range(WeaponDefinition w) => Mathf.Clamp01(w.range / 400f);
        public static float Accuracy(WeaponDefinition w) => Mathf.Clamp01(1f - w.hipSpread / 9f);
        public static float Stealth(WeaponDefinition w) => Mathf.Clamp01(1f - w.EffectiveNoise / 60f);
    }
}
