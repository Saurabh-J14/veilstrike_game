#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Veilstrike.Combat;
using Veilstrike.Missions;

namespace Veilstrike.EditorTools
{
    /// <summary>Menu: Veilstrike > Create Chapter 1 Sample Content. Creates mission chain + weapons.</summary>
    public static class SampleContentCreator
    {
        const string Root = "Assets/_Project/Data";

        [MenuItem("Veilstrike/Create Chapter 1 Sample Content")]
        public static void Create()
        {
            Directory.CreateDirectory($"{Root}/Missions");
            Directory.CreateDirectory($"{Root}/Weapons");

            Weapon("wpn_pistol_sd", "Silenced Pistol", 34, 300, false, 12, 48, true, 1.6f, 1.5f, 0.3f, 45);
            Weapon("wpn_smg", "Compact SMG", 18, 800, true, 30, 120, false, 2.0f, 4f, 1.2f, 50);
            Weapon("wpn_rifle", "Assault Rifle", 28, 600, true, 30, 120, false, 2.4f, 3f, 0.5f, 40);
            Weapon("wpn_sniper", "Marksman Rifle", 95, 50, false, 5, 20, false, 3f, 6f, 0.05f, 15);

            var data = new (string id, string title, string brief, string scene, string[] obj)[]
            {
                ("m01", "First Contact", "Infiltrate the radar outpost on the ridge. Find the intel on the stolen warhead.",
                    "M01_RadarOutpost", new[] { "Reach the outpost", "Collect the intel", "Extract at the helipad" }),
                ("m02", "Silent Bridge", "The convoy crosses the river at dawn. Hack the checkpoint terminal without alerting the guards.",
                    "M02_Bridge", new[] { "Reach the checkpoint", "Hack the terminal", "Extract by boat" }),
                ("m03", "The Informant", "Our informant is held in a mountain base. Get him out alive.",
                    "M03_MountainBase", new[] { "Locate the informant", "Eliminate the warden", "Extract with the informant" }),
                ("m04", "Rail Yard", "The warhead is being moved by train. Plant trackers on 3 wagons.",
                    "M04_RailYard", new[] { "Enter the rail yard", "Plant trackers", "Extract" }),
                ("m05", "Black Site", "Chapter finale: storm the black site and recover the warhead.",
                    "M05_BlackSite", new[] { "Breach the perimeter", "Eliminate the commander", "Recover the warhead", "Extract" }),
            };

            var db = Load<MissionDatabase>($"{Root}/MissionDatabase.asset");
            db.missions.Clear();
            MissionDefinition prev = null;
            int i = 1;
            foreach (var d in data)
            {
                var m = Load<MissionDefinition>($"{Root}/Missions/Mission_{d.id}.asset");
                m.missionId = d.id; m.chapter = 1; m.order = i; m.title = d.title; m.briefing = d.brief; m.sceneName = d.scene;
                m.prerequisites = prev ? new List<MissionDefinition> { prev } : new List<MissionDefinition>();
                m.rewardXp = 150 + i * 50; m.rewardCredits = 100 + i * 50;
                m.objectives = new List<ObjectiveDefinition>();
                for (int o = 0; o < d.obj.Length; o++)
                {
                    bool last = o == d.obj.Length - 1;
                    var type = last ? ObjectiveType.Extract
                             : d.obj[o].StartsWith("Eliminate") ? ObjectiveType.EliminateTarget
                             : d.obj[o].StartsWith("Hack") ? ObjectiveType.HackTerminal
                             : d.obj[o].StartsWith("Collect") || d.obj[o].StartsWith("Plant") || d.obj[o].StartsWith("Recover") ? ObjectiveType.CollectIntel
                             : ObjectiveType.ReachLocation;
                    m.objectives.Add(new ObjectiveDefinition
                    {
                        objectiveId = $"obj_{o + 1}", description = d.obj[o], type = type,
                        requiredCount = d.obj[o].StartsWith("Plant") ? 3 : 1
                    });
                }
                m.objectives.Add(new ObjectiveDefinition { objectiveId = "bonus_stealth", description = "Stay undetected", type = ObjectiveType.StayUndetected, optional = true });
                if (i == 2) m.unlockWeaponIds = new List<string> { "wpn_smg" };
                if (i == 4) m.unlockWeaponIds = new List<string> { "wpn_sniper" };
                if (i == 3) m.coopEnabled = true;
                m.maxPlayers = m.coopEnabled ? 2 : 1;
                EditorUtility.SetDirty(m);
                db.missions.Add(m);
                prev = m; i++;
            }
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Selection.activeObject = db;
            Debug.Log("[Veilstrike] Created 5 missions (each unlocks the next) + 4 weapons. Assign MissionDatabase to GameBootstrap.");
        }

        static void Weapon(string id, string name, float dmg, float rpm, bool auto, int mag, int reserve,
                           bool suppressed, float reload, float hip, float aim, float fov)
        {
            var w = Load<WeaponDefinition>($"{Root}/Weapons/Weapon_{id}.asset");
            w.weaponId = id; w.displayName = name; w.damage = dmg; w.fireRateRpm = rpm; w.automatic = auto;
            w.magazineSize = mag; w.startingReserve = reserve; w.suppressed = suppressed; w.reloadSeconds = reload;
            w.hipSpread = hip; w.aimSpread = aim; w.aimFov = fov;
            EditorUtility.SetDirty(w);
        }

        static T Load<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }
    }
}
#endif
