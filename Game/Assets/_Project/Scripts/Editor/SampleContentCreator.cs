#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Veilstrike.Combat;
using Veilstrike.Missions;

namespace Veilstrike.EditorTools
{
    /// <summary>Menu: Veilstrike > Create Mission Content. Creates the story mission chain (chapters 1-2) + weapons.</summary>
    public static class SampleContentCreator
    {
        const string Root = "Assets/_Project/Data";

        [MenuItem("Veilstrike/Create Mission Content (Chapters 1-2)")]
        public static void Create()
        {
            Directory.CreateDirectory($"{Root}/Missions");
            Directory.CreateDirectory($"{Root}/Weapons");

            Weapon("wpn_pistol_sd", "Silenced Pistol", 34, 300, false, 12, 48, true, 1.6f, 1.5f, 0.3f, 45);
            Weapon("wpn_smg", "Compact SMG", 18, 800, true, 30, 120, false, 2.0f, 4f, 1.2f, 50);
            Weapon("wpn_rifle", "Assault Rifle", 28, 600, true, 30, 120, false, 2.4f, 3f, 0.5f, 40);
            Weapon("wpn_sniper", "Marksman Rifle", 95, 50, false, 5, 20, false, 3f, 6f, 0.05f, 15);
            WeaponStats.ApplyAll();   // the real numbers (class, calibre, damage, fire rate) live in WeaponStats

            // Chapter 1 - OPERATION BLACK VEIL, chapter 2 - OPERATION GLASS TIDE. Each mission's intel (codes, locations)
            // is what the next one needs; the chain runs straight on from chapter 1 into chapter 2.
            var story = Story();
            var db = Load<MissionDatabase>($"{Root}/MissionDatabase.asset");
            db.missions.Clear();
            MissionDefinition prev = null;
            int i = 1, order = 0, chapter = 0;
            foreach (var d in story)
            {
                if (d.chapter != chapter) { chapter = d.chapter; order = 0; }
                order++;
                var m = Load<MissionDefinition>($"{Root}/Missions/Mission_{d.id}.asset");
                m.missionId = d.id; m.chapter = d.chapter; m.order = order; m.title = d.title; m.briefing = d.briefing; m.sceneName = d.scene;
                m.operation = d.chapter == 1 ? "OPERATION BLACK VEIL" : "OPERATION GLASS TIDE";
                m.location = d.location; m.localTime = d.time; m.openingRadio = d.opening; m.debrief = d.debrief;
                m.intelGained = d.intel;
                m.prerequisites = prev ? new List<MissionDefinition> { prev } : new List<MissionDefinition>();
                m.rewardXp = 150 + i * 50; m.rewardCredits = 100 + i * 50;
                m.objectives = new List<ObjectiveDefinition>();
                for (int o = 0; o < d.obj.Length; o++)
                {
                    var (text, type, count, radio) = d.obj[o];
                    m.objectives.Add(new ObjectiveDefinition
                    {
                        objectiveId = $"obj_{o + 1}", description = text, type = type, requiredCount = count, radioOnComplete = radio
                    });
                }
                m.objectives.Add(new ObjectiveDefinition { objectiveId = "bonus_stealth", description = "Stay undetected", type = ObjectiveType.StayUndetected, optional = true });
                // weapon unlocks: rifle + silenced pistol from the start, one new gun for each of the first four missions
                m.unlockWeaponIds = i switch
                {
                    1 => new List<string> { "wpn_carbine" },
                    2 => new List<string> { "wpn_smg" },
                    3 => new List<string> { "wpn_shotgun" },
                    4 => new List<string> { "wpn_sniper" },
                    _ => new List<string>(),
                };
                m.coopEnabled = i == 3;
                m.maxPlayers = m.coopEnabled ? 2 : 1;
                EditorUtility.SetDirty(m);
                db.missions.Add(m);
                prev = m; i++;
            }
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Selection.activeObject = db;
            Debug.Log($"[Veilstrike] Created {story.Length} missions (each unlocks the next) + 4 weapons. Assign MissionDatabase to GameBootstrap.");
        }

        struct StoryMission
        {
            public string id, title, scene, location, time, briefing, opening, debrief;
            public int chapter;
            public (string text, ObjectiveType type, int count, string radio)[] obj;
            public List<IntelEntry> intel;
        }

        static IntelEntry Intel(string id, string title, string body, string code = "") =>
            new IntelEntry { intelId = id, title = title, body = body, code = code };

        /// <summary>
        /// The chapter's plot. A prototype warhead was stolen from a military depot by a private army, the Grey Hand.
        /// Radar logs -> convoy checkpoint code -> bridge terminal -> captured informant -> rail transport -> black site.
        /// </summary>
        static StoryMission[] Story()
        {
            var all = new List<StoryMission>();
            foreach (var m in ChapterOne()) { var c = m; c.chapter = 1; all.Add(c); }
            foreach (var m in ChapterTwo()) { var c = m; c.chapter = 2; all.Add(c); }
            return all.ToArray();
        }

        static StoryMission[] ChapterOne() => new[]
        {
            new StoryMission
            {
                id = "m01", title = "First Contact", scene = "M01_RadarOutpost",
                location = "Radar outpost, Varkon Ridge", time = "23:10",
                briefing = "Three days ago a prototype warhead was stolen from a military depot. The thieves - a private army " +
                           "called the Grey Hand - talk over a radar relay on Varkon Ridge. Get inside the outpost, override the " +
                           "electronic lock on the main gate and download their signal logs from the command table. " +
                           "Extract by helicopter.",
                opening = "Overwatch to Veil One. You're on the ground. The outpost is fifty metres north. " +
                          "The main gate runs on an electronic lock - the access panel is on the booth by the gate.",
                debrief = "The logs are gold. The warhead leaves with a convoy that crosses the Kessel River bridge at dawn, " +
                          "and the checkpoint's gate code was sitting in their messages.",
                obj = new[]
                {
                    ("Reach the outpost", ObjectiveType.ReachLocation, 1,
                        "Overwatch: Good. Use the access panel on the booth to override the gate."),
                    ("Override the main gate lock", ObjectiveType.OperateSystem, 1,
                        "Overwatch: Gate's open. The logs are on the command table beside the radar building."),
                    ("Download the signal logs", ObjectiveType.CollectIntel, 1,
                        "Overwatch: Download complete. They're moving the warhead by convoy. Get to the helipad - the rear gate opens from the inside panel."),
                    ("Extract at the helipad", ObjectiveType.Extract, 1, ""),
                },
                intel = new List<IntelEntry>
                {
                    Intel("intel_convoy", "Convoy schedule", "The Grey Hand convoy crosses the Kessel River bridge at dawn and stops at the north checkpoint."),
                    Intel("intel_checkpoint_code", "Checkpoint gate code", "Access code for the convoy yard gate at the Kessel River checkpoint.", "4719"),
                },
            },
            new StoryMission
            {
                id = "m02", title = "Silent Bridge", scene = "M02_Bridge",
                location = "Kessel River crossing", time = "05:40",
                briefing = "The convoy waits in a fenced yard at the north checkpoint before it crosses. Its terminal holds the " +
                           "route - and the name of whoever is being held for selling the warhead's codes. Cross the bridge unseen, " +
                           "open the yard gate with the code from the radar logs and copy the terminal. A boat waits at the jetty.",
                opening = "Overwatch to Veil One. Sun's coming up - you don't have long. The bridge is the only way across. " +
                          "The yard gate takes the code from the radar logs: four, seven, one, nine.",
                debrief = "The terminal had more than a route. They're holding our informant, Kestrel, in the Hollow Peak " +
                          "mountain base - and the cell block code was in the prisoner transfer orders.",
                obj = new[]
                {
                    ("Cross the bridge", ObjectiveType.ReachLocation, 1,
                        "Overwatch: You're across. The yard gate is east of the road - its panel is by the gate."),
                    ("Open the convoy yard gate", ObjectiveType.OperateSystem, 1,
                        "Overwatch: You're in. The terminal is under the camouflage canopy."),
                    ("Copy the convoy terminal", ObjectiveType.HackTerminal, 1,
                        "Overwatch: We have it all. Kestrel is alive... Get to the boat, jetty to the west along the bank."),
                    ("Extract by boat", ObjectiveType.Extract, 1, ""),
                },
                intel = new List<IntelEntry>
                {
                    Intel("intel_kestrel", "Prisoner: Kestrel", "Our informant, codename Kestrel, is held in cell block B of the Hollow Peak mountain base."),
                    Intel("intel_cell_code", "Cell block B code", "Door code for cell block B, from the prisoner transfer orders.", "2086"),
                },
            },
            new StoryMission
            {
                id = "m03", title = "The Informant", scene = "M03_MountainBase",
                location = "Hollow Peak mountain base", time = "02:15",
                briefing = "Kestrel knows where the warhead is going. Get into Hollow Peak, open cell block B with the code from " +
                           "the convoy terminal, free Kestrel and bring him to the extraction point alive.",
                opening = "Overwatch to Veil One. Snow on the ground, guards in the towers. Cell block B is in the north wing. " +
                          "Door code two, zero, eight, six.",
                debrief = "Kestrel talked on the flight home: the warhead goes by train from the Brannock rail yard to a black site.",
                obj = new[]
                {
                    ("Infiltrate the base", ObjectiveType.ReachLocation, 1, "Overwatch: You're inside. North wing, cell block B."),
                    ("Open cell block B", ObjectiveType.OperateSystem, 1, "Overwatch: Door's open. Find Kestrel."),
                    ("Free Kestrel", ObjectiveType.Rescue, 1, "Overwatch: Kestrel is with you. Keep him alive."),
                    ("Escort Kestrel to extraction", ObjectiveType.Extract, 1, ""),
                },
                intel = new List<IntelEntry>
                {
                    Intel("intel_train", "Rail transport", "The warhead leaves the Brannock rail yard by train. Tracking the wagons will lead to the black site."),
                },
            },
            new StoryMission
            {
                id = "m04", title = "Rail Yard", scene = "M04_RailYard",
                location = "Brannock rail yard", time = "19:30",
                briefing = "We don't know which wagon carries the warhead. Kill the yard's camera system from the signal box, " +
                           "plant trackers on the three guarded wagons and get out before the train leaves.",
                opening = "Overwatch to Veil One. Train leaves in twenty minutes. Cameras first - the signal box controls them.",
                debrief = "One tracker stopped in Sorrow Valley, at a site that isn't on any map. That's where the warhead is.",
                obj = new[]
                {
                    ("Enter the rail yard", ObjectiveType.ReachLocation, 1, "Overwatch: You're in. Signal box is on the west side."),
                    ("Disable the yard cameras", ObjectiveType.OperateSystem, 1, "Overwatch: Cameras are down. Plant the trackers."),
                    ("Plant trackers on the wagons", ObjectiveType.CollectIntel, 3, "Overwatch: All three are live. Get out."),
                    ("Extract", ObjectiveType.Extract, 1, ""),
                },
                intel = new List<IntelEntry>
                {
                    Intel("intel_blacksite", "Black site", "The warhead train stopped at a hidden site in Sorrow Valley. Perimeter run by the Grey Hand commander."),
                },
            },
            new StoryMission
            {
                id = "m05", title = "Black Site", scene = "M05_BlackSite",
                location = "Black site, Sorrow Valley", time = "04:00",
                briefing = "Chapter finale. Breach the black site's perimeter control, take out the Grey Hand commander and " +
                           "recover the warhead before it disappears for good.",
                opening = "Overwatch to Veil One. This is it. Everything we learned led here. Perimeter control first.",
                debrief = "The warhead is secure and the Grey Hand has lost its commander. Operation Black Veil is complete.\n\n" +
                          "But the casing is light. Its guidance core is gone - and the commander's notebook names a harbour.",
                obj = new[]
                {
                    ("Breach the perimeter control", ObjectiveType.OperateSystem, 1, "Overwatch: Perimeter is down. Find the commander."),
                    ("Eliminate the commander", ObjectiveType.EliminateTarget, 1, "Overwatch: Commander down. The warhead is in the vault."),
                    ("Recover the warhead", ObjectiveType.CollectIntel, 1, "Overwatch: You have it. Get out of there."),
                    ("Extract", ObjectiveType.Extract, 1, ""),
                },
                intel = new List<IntelEntry>
                {
                    Intel("intel_crane_code", "Port Kelvane crane control", "From the commander's notebook: 'Kelvane - cranes - 4471'. " +
                          "The guidance core left by sea.", "4471"),
                },
            },
        };

        /// <summary>
        /// Chapter 2 - OPERATION GLASS TIDE. The warhead from chapter 1 was an empty shell: its guidance core was shipped out
        /// through Port Kelvane by the Grey Hand's paymaster, known only as the Broker, to be sold. Planned chain:
        /// m06 Dead Harbour (find and tag the core's containers) -> m07 Cold Storage -> m08 The Pilot -> m09 Glass Tower ->
        /// m10 Last Light (finale). Missions are added here as their scenes are built.
        /// </summary>
        static StoryMission[] ChapterTwo() => new[]
        {
            new StoryMission
            {
                id = "m06", title = "Dead Harbour", scene = "M06_Harbour",
                location = "Port Kelvane, container terminal", time = "01:30",
                briefing = "The warhead we recovered was a shell - its guidance core is missing. The commander's notebook points to " +
                           "Port Kelvane, where the Grey Hand's paymaster, the Broker, is loading a ship tonight: the MV Saltreach. " +
                           "Steal the shipping manifest from the harbour office, tag the containers holding the core and stop the " +
                           "loading at crane control before the ship sails. A boat waits at the west jetty.",
                opening = "Overwatch to Veil One. Welcome to Chapter Two. The harbour office is just inside the gate, on your left. " +
                          "The manifest will tell us which containers to tag.",
                debrief = "The Saltreach sailed without its cargo, and our trackers are riding in the Broker's containers. " +
                          "They're already moving inland. Operation Glass Tide has begun.",
                obj = new[]
                {
                    ("Steal the manifest from the harbour office", ObjectiveType.CollectIntel, 1,
                     "Overwatch: Three containers for the Saltreach - they're marked with red lights. Tag them."),
                    ("Tag the three containers", ObjectiveType.CollectIntel, 3, "Overwatch: All three tagged. Now stop that crane."),
                    ("Stop the loading at crane control", ObjectiveType.OperateSystem, 1,
                     "Overwatch: Cranes are frozen. The ship's going nowhere tonight. Get to the boat."),
                    ("Extract by boat from the west jetty", ObjectiveType.Extract, 1, ""),
                },
                intel = new List<IntelEntry>
                {
                    Intel("intel_core_route", "Guidance core route", "The tagged containers left Port Kelvane by road, heading for the " +
                          "Halden dam."),
                    Intel("intel_coldstore_code", "Halden cold store", "Consignee on the manifest: 'Halden hydro plant - cold store - door 5830'.", "5830"),
                },
            },
            new StoryMission
            {
                id = "m07", title = "Cold Storage", scene = "M07_Dam",
                location = "Halden hydro dam", time = "05:40",
                briefing = "Our trackers stopped at the Halden hydro dam. The Broker's men run the plant on the north bank and keep the " +
                           "guidance core in its cold store. The only way across the gorge is the dam itself, swept by searchlights " +
                           "and cameras. Cut the alarm at the switchyard on the south bank, cross the dam, open the cold store with " +
                           "the code from the manifest and recover the core. Extract from the plant's helipad.",
                opening = "Overwatch to Veil One. Cold one this morning. The switchyard is west of the road, inside its own fence. " +
                          "Kill the alarm there before you set foot on that dam.",
                debrief = "The core was already gone. A contract pilot flew it out yesterday - and her flight log says she never " +
                          "landed where she was paid to. The Broker has her. So that's where we go next.",
                obj = new[]
                {
                    ("Cut the alarm at the switchyard", ObjectiveType.OperateSystem, 1,
                     "Overwatch: The dam's searchlights and cameras are dead. Cross now."),
                    ("Cross the dam", ObjectiveType.ReachLocation, 1, "Overwatch: You're across. The cold store is the bunker on the west side."),
                    ("Open the cold store", ObjectiveType.OperateSystem, 1, "Overwatch: Door's open. Find the core."),
                    ("Search the cold store", ObjectiveType.CollectIntel, 1,
                     "Overwatch: Nothing here... it's gone. Take the flight log and get to the helipad."),
                    ("Extract", ObjectiveType.Extract, 1, ""),
                },
                intel = new List<IntelEntry>
                {
                    Intel("intel_pilot", "The pilot", "Flight log: contract pilot Ilse Marr flew the core out of Halden. She diverted to " +
                          "Varrow airfield and was taken there by the Broker's men."),
                },
            },
        };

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
