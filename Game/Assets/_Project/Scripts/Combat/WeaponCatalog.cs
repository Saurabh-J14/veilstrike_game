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

    /// <summary>
    /// The loadout picked in the Arsenal, saved in each agent's own profile. Guns are unlocked by mission rewards
    /// (MissionDefinition.unlockWeaponIds); the rifle and the silenced pistol are owned from the start. A locked or
    /// unknown gun is never handed out: the starter gun is used instead.
    /// </summary>
    public static class Loadout
    {
        public const string StarterPrimary = "wpn_rifle", StarterSidearm = "wpn_pistol_sd";

        static Save.PlayerSession Session => Core.Services.TryGet<Save.PlayerSession>(out var s) && s.HasProfile ? s : null;

        /// <summary>Owned by the signed-in agent: starter gun, unlocked before, or a reward of a mission already done
        /// (so profiles from before weapon locking get what they earned).</summary>
        public static bool IsOwned(string weaponId)
        {
            if (weaponId == StarterPrimary || weaponId == StarterSidearm) return true;
            var s = Session;
            if (s == null) return true;   // no agent signed in (editor test): everything allowed
            var p = s.Profile;
            if (p.ownedWeapons.Contains(weaponId)) return true;
            if (Core.Services.TryGet<Missions.MissionManager>(out var mm) && mm.Database)
                foreach (var id in p.completedMissions)
                {
                    var m = mm.Database.Find(id);
                    if (m && m.unlockWeaponIds.Contains(weaponId)) { p.ownedWeapons.Add(weaponId); return true; }
                }
            return false;
        }

        /// <summary>The mission whose reward unlocks this gun (for the Arsenal's "how to get it" line).</summary>
        public static Missions.MissionDefinition UnlockedBy(string weaponId)
        {
            if (!Core.Services.TryGet<Missions.MissionManager>(out var mm) || !mm.Database) return null;
            foreach (var m in mm.Database.missions)
                if (m && m.unlockWeaponIds.Contains(weaponId)) return m;
            return null;
        }

        public static string PrimaryId
        {
            get { var id = Session?.Profile.loadoutPrimary; return !string.IsNullOrEmpty(id) && IsOwned(id) ? id : StarterPrimary; }
            set { Set(value, primary: true); }
        }

        public static string SidearmId
        {
            get { var id = Session?.Profile.loadoutSidearm; return !string.IsNullOrEmpty(id) && IsOwned(id) ? id : StarterSidearm; }
            set { Set(value, primary: false); }
        }

        static void Set(string id, bool primary)
        {
            var s = Session;
            if (s == null || !IsOwned(id)) return;
            if (primary) s.Profile.loadoutPrimary = id; else s.Profile.loadoutSidearm = id;
            s.SaveAll();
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
