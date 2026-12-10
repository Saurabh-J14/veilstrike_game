#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Veilstrike.Combat;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// One table for every gun's numbers, so balance lives in one place. Body damage and fire rates follow real-world
    /// weapon classes (7.62 rifles hit harder but kick more, 5.56 carbines are steadier, SMGs fire fastest); hit location
    /// scales it (head x2, chest x1, arms x0.9, legs x0.8 - see Hitbox). Guards have 100 health.
    /// Applied every time the mission content is created, so editing a line here and rebuilding retunes the gun.
    /// The full planned arsenal (and when each unlocks) is in Docs/09_Arsenal.md.
    /// </summary>
    public static class WeaponStats
    {
        struct Row
        {
            public string id, name, caliber, desc;
            public WeaponClass cls;
            public float dmg, rpm, range, hip, aim, reload, fov, noise;
            public bool auto, suppressed;
            public int mag, reserve, pellets;
        }

        static readonly Row[] Rows =
        {
            new Row { id = "wpn_pistol_sd", name = "SD-9 Suppressed Pistol", cls = WeaponClass.Pistol, caliber = "9mm",
                      dmg = 26, rpm = 400, auto = false, mag = 15, reserve = 60, reload = 1.6f, range = 60, hip = 1.4f, aim = 0.35f, fov = 50,
                      suppressed = true, noise = 40,
                      desc = "Quiet sidearm with an integral suppressor. Guards nearby barely hear it. Weak at range - aim for the head." },
            new Row { id = "wpn_smg", name = "KV-9 Submachine Gun", cls = WeaponClass.SMG, caliber = "9mm",
                      dmg = 33, rpm = 900, auto = true, mag = 30, reserve = 120, reload = 2.0f, range = 80, hip = 1.8f, aim = 0.9f, fov = 50, noise = 38,
                      desc = "Compact and very fast-firing. Best inside buildings and at close range; the spread opens up quickly past 30 m." },
            new Row { id = "wpn_rifle", name = "VK-47 Assault Rifle", cls = WeaponClass.AssaultRifle, caliber = "7.62mm",
                      dmg = 48, rpm = 545, auto = true, mag = 30, reserve = 120, reload = 2.5f, range = 200, hip = 3.2f, aim = 0.75f, fov = 40, noise = 45,
                      desc = "Heavy-hitting rifle: three body hits drop a guard. Strong recoil - fire in short bursts." },
            new Row { id = "wpn_carbine", name = "TR-5 Tactical Carbine", cls = WeaponClass.AssaultRifle, caliber = "5.56mm",
                      dmg = 41, rpm = 625, auto = true, mag = 30, reserve = 150, reload = 2.2f, range = 200, hip = 2.6f, aim = 0.4f, fov = 38, noise = 42,
                      desc = "Flat-top carbine with a red-dot sight. Less punch than the VK-47 but steady and easy to control." },
            new Row { id = "wpn_shotgun", name = "P-12 Pump Shotgun", cls = WeaponClass.Shotgun, caliber = "12 gauge",
                      dmg = 22, rpm = 70, auto = false, pellets = 9, mag = 6, reserve = 30, reload = 3.2f, range = 35, hip = 5f, aim = 3.5f, fov = 50, noise = 48,
                      desc = "Nine pellets per shell. Devastating inside 10 m, useless at range." },
            new Row { id = "wpn_sniper", name = "LR-88 Sniper Rifle", cls = WeaponClass.Sniper, caliber = "7.62mm",
                      dmg = 88, rpm = 45, auto = false, mag = 5, reserve = 20, reload = 3.2f, range = 400, hip = 6f, aim = 0.05f, fov = 15, noise = 60,
                      desc = "Bolt-action rifle with a fixed scope. One head shot is a kill at any range; every shot can be heard across the map." },
        };

        /// <summary>Retune every weapon asset from the table (creates the newer ones if missing).</summary>
        public static void ApplyAll()
        {
            foreach (var r in Rows)
            {
                var def = MeshyArt.EnsureWeapon(r.id) ?? AssetDatabase.LoadAssetAtPath<WeaponDefinition>($"Assets/_Project/Data/Weapons/Weapon_{r.id}.asset");
                if (!def) continue;
                def.displayName = r.name;
                def.weaponClass = r.cls;
                def.caliber = r.caliber;
                def.description = r.desc;
                def.damage = r.dmg;
                def.fireRateRpm = r.rpm;
                def.automatic = r.auto;
                def.pelletsPerShot = Mathf.Max(1, r.pellets);
                def.magazineSize = r.mag;
                def.startingReserve = r.reserve;
                def.reloadSeconds = r.reload;
                def.range = r.range;
                def.hipSpread = r.hip;
                def.aimSpread = r.aim;
                def.aimFov = r.fov;
                def.suppressed = r.suppressed;
                def.noiseRadius = r.noise;
                EditorUtility.SetDirty(def);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
