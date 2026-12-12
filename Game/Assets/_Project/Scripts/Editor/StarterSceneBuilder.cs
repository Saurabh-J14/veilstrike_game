#if UNITY_EDITOR
using System.Linq;
using System.IO;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Veilstrike.AI;
using Veilstrike.Combat;
using Veilstrike.Controls;
using Veilstrike.Core;
using Veilstrike.Missions;
using Veilstrike.Player;
using Veilstrike.UI;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Menu: Veilstrike > Build Starter Scenes.
    /// Creates three fully wired scenes and adds them to the build list:
    ///   Boot             - GameBootstrap (services)
    ///   MainMenu         - create/continue agent, mission select
    ///   M01_RadarOutpost - grey-box mission: player, touch controls, HUD, 3 guards, objectives
    /// Safe to run again: it rebuilds the scenes from scratch.
    /// </summary>
    public static partial class StarterSceneBuilder
    {
        const string ScenesDir = "Assets/_Project/Scenes";
        const string MatDir = "Assets/_Project/Art/Materials";
        const string UiPrefabDir = "Assets/_Project/Prefabs/UI";
        const string DbPath = "Assets/_Project/Data/MissionDatabase.asset";

        [MenuItem("Veilstrike/Build Starter Scenes (Boot, MainMenu, Missions 1-7)")]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Veilstrike", "Stop Play mode first (press the Play button again), then run this menu.", "OK");
                return;
            }
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length == 0)
            {
                EditorUtility.DisplayDialog("Veilstrike",
                    "TextMeshPro resources are missing.\n\nRun  Window > TextMeshPro > Import TMP Essential Resources,\nthen run this menu again.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            SampleContentCreator.Create();
            MeshyArt.BeginBuild();
            EnsureFxMaterials();
            foreach (var dir in new[] { ScenesDir, MatDir, UiPrefabDir }) Directory.CreateDirectory(dir);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            GunSkins.EnsureApplied();
            EnvTextures.EnsureReady();   // Poly Haven surfaces on the world models
            // Load AFTER the refresh: a refresh can re-import the asset and invalidate an earlier reference.
            var db = AssetDatabase.LoadAssetAtPath<MissionDatabase>(DbPath);
            if (!db)
            {
                EditorUtility.DisplayDialog("Veilstrike", $"Could not load {DbPath}. Run Veilstrike > Create Mission Content first.", "OK");
                return;
            }

            string boot = BuildBoot(db);
            string menu = BuildMainMenu(db);
            string m01 = BuildMission01(db);
            string m02 = BuildMission02(db);
            string m03 = BuildMission03(db);
            string m04 = BuildMission04(db);
            string m05 = BuildMission05(db);
            string m06 = BuildMission06(db);
            string m07 = BuildMission07(db);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(boot, true),
                new EditorBuildSettingsScene(menu, true),
                new EditorBuildSettingsScene(m01, true),
                new EditorBuildSettingsScene(m02, true),
                new EditorBuildSettingsScene(m03, true),
                new EditorBuildSettingsScene(m04, true),
                new EditorBuildSettingsScene(m05, true),
                new EditorBuildSettingsScene(m06, true),
                new EditorBuildSettingsScene(m07, true),
            };
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(m01);
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();   // Game view would keep showing the old frame

            EditorUtility.DisplayDialog("Veilstrike",
                "Scenes created: Boot, MainMenu, M01_RadarOutpost, M02_Bridge, M03_MountainBase, M04_RailYard, M05_BlackSite, M06_Harbour, M07_Dam.\n\n" +
                "M01_RadarOutpost is open - press Play to test it directly. To test another mission, open Scenes/M02_Bridge or " +
                "Scenes/M03_MountainBase / M04_RailYard / M05_BlackSite / M06_Harbour / M07_Dam and press Play.\n" +
                "Controls in Editor: WASD move, mouse look, Left click fire, Right click aim, " +
                "Shift sprint, Space jump, C crouch, R reload, Q switch weapon, V first/third person, Esc pause menu.\n\n" +
                "To test the full flow, open Scenes/Boot and press Play.\n\n" +
                "Models used (- = placeholder shape):\n" + MeshyArt.Report(), "OK");
        }

        // =====================================================================  BOOT
        static string BuildBoot(MissionDatabase db)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateBootstrap(db, null);
            var cam = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            new GameObject("Splash").AddComponent<SplashScreen>();   // studio logo -> title -> loading screen -> MainMenu
            return Save(scene, "Boot");
        }

        static void CreateBootstrap(MissionDatabase db, string devMission)
        {
            var b = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            // Reload here: NewScene(Single) unloads unused assets, which destroys an earlier-loaded reference.
            db = AssetDatabase.LoadAssetAtPath<MissionDatabase>(DbPath);
            SetRef(b, "missionDatabase", db);
            if (!db) Debug.LogError("[SceneBuilder] MissionDatabase could not be loaded from " + DbPath);
            if (!string.IsNullOrEmpty(devMission)) SetString(b, "devAutoStartMissionId", devMission);
        }

        // =====================================================================  MAIN MENU
        static string BuildMainMenu(MissionDatabase db)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.035f, 0.05f, 0.065f);
            CreateBootstrap(db, null); // lets you press Play directly in MainMenu too
            CreateEventSystem();
            // the whole menu (agents, home, campaign, settings) is built at runtime by MainMenuController
            new GameObject("MainMenu").AddComponent<MainMenuController>();
            return Save(scene, "MainMenu");
        }

        static Button ListButtonPrefab()
        {
            string path = $"{UiPrefabDir}/ListButton.prefab";
            var go = TMP_DefaultControls.CreateButton(TmpRes());
            go.name = "ListButton";
            ((RectTransform)go.transform).sizeDelta = new Vector2(700, 64);
            var t = go.GetComponentInChildren<TMP_Text>();
            t.fontSize = 28;
            t.alignment = TextAlignmentOptions.Left;
            t.margin = new Vector4(20, 0, 10, 0);
            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 64;
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<Button>();
        }

        // =====================================================================  MISSION 1
        static string BuildMission01(MissionDatabase db)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.7f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.42f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.2f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.62f, 0.68f, 0.72f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 70f;   // far enough to see the mountains as hazy silhouettes
            RenderSettings.fogEndDistance = 480f;

            CreateBootstrap(db, "m01"); // press Play here to test this mission directly

            var mGround = Mat("M_Ground", new Color(0.33f, 0.38f, 0.27f));
            var mConcrete = Mat("M_Concrete", new Color(0.55f, 0.55f, 0.52f));
            var mMetal = Mat("M_Metal", new Color(0.3f, 0.33f, 0.36f));
            var mCrate = Mat("M_Crate", new Color(0.45f, 0.36f, 0.22f));
            var mEnemy = Mat("M_Enemy", new Color(0.55f, 0.15f, 0.12f));
            var mIntel = Mat("M_Intel", new Color(1f, 0.8f, 0.1f));
            var mExtract = Mat("M_Extract", new Color(0.15f, 0.75f, 0.3f));
            var mGun = Mat("M_Gun", new Color(0.12f, 0.12f, 0.13f));

            // ---- environment (everything here is baked into the NavMesh)
            var env = new GameObject("Environment").transform;
            // terrain: flat valley where the mission is played, hills from its edge, rocky mountains beyond
            TerrainBuilder.Build(env, new TerrainBuilder.Settings
            {
                size = 760f, height = 150f, flatHalf = 74f, flatCenter = Vector2.zero, seed = 11, name = "M01_RadarOutpost",
                dirt = new[] { new Rect(-30, 5, 60, 53), new Rect(-3.5f, -55, 7, 60), new Rect(29, 35, 12, 6) },
            });

            // weapons first: pickups use the gun models
            var wPistol = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_pistol_sd.asset");
            var wRifle = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_rifle.asset");
            var wSmg = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_smg.asset");
            var wSniper = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_sniper.asset");
            MeshyArt.BuildWeaponViewModels(wPistol, wRifle, mGun);   // also creates the shotgun / carbine and the catalog
            var wShotgun = MeshyArt.EnsureWeapon("wpn_shotgun");
            var wCarbine = MeshyArt.EnsureWeapon("wpn_carbine");
            guardRifle = wRifle;

            var mDirt = Mat("M_Dirt", new Color(0.36f, 0.31f, 0.23f));
            var mRoad = Mat("M_Road", new Color(0.3f, 0.27f, 0.21f));
            var yard = Box("CompoundGround", env, new Vector3(0, 0.02f, 31.5f), new Vector3(60, 0.01f, 53), mDirt);
            Object.DestroyImmediate(yard.GetComponent<Collider>());
            var road = Box("Road", env, new Vector3(0, 0.03f, -25), new Vector3(7, 0.01f, 60), mRoad);
            Object.DestroyImmediate(road.GetComponent<Collider>());
            var rearRoad = Box("RearTrack", env, new Vector3(35, 0.03f, 38), new Vector3(12, 0.01f, 6), mRoad);
            Object.DestroyImmediate(rearRoad.GetComponent<Collider>());

            // ---- perimeter: concrete front wall with the main gate, chain-link fence on the other sides,
            //      rear gate in the east fence toward the helipad
            MeshyArt.DressWall(Box("Wall_S_Left", env, new Vector3(-17, 1.5f, 5), new Vector3(26, 3, 1), mConcrete));
            MeshyArt.DressWall(Box("Wall_S_Right", env, new Vector3(17, 1.5f, 5), new Vector3(26, 3, 1), mConcrete));
            bool fences = CampBuilder.Fence(env, new Vector3(-30, 0, 5.5f), new Vector3(-30, 0, 58), "Fence_W") != null;
            if (fences)
            {
                CampBuilder.Fence(env, new Vector3(-30, 0, 58), new Vector3(30, 0, 58), "Fence_N");
                CampBuilder.Fence(env, new Vector3(30, 0, 5.5f), new Vector3(30, 0, 34), "Fence_E_South");
                CampBuilder.Fence(env, new Vector3(30, 0, 42), new Vector3(30, 0, 58), "Fence_E_North");
            }
            else
            {
                MeshyArt.DressWall(Box("Wall_W", env, new Vector3(-30, 1.5f, 31.5f), new Vector3(1, 3, 53), mConcrete));
                MeshyArt.DressWall(Box("Wall_N", env, new Vector3(0, 1.5f, 58), new Vector3(60, 3, 1), mConcrete));
                MeshyArt.DressWall(Box("Wall_E_S", env, new Vector3(30, 1.5f, 19.5f), new Vector3(1, 3, 29), mConcrete));
                MeshyArt.DressWall(Box("Wall_E_N", env, new Vector3(30, 1.5f, 50), new Vector3(1, 3, 16), mConcrete));
            }
            // gates
            // main gate: concrete pillars on the wall ends, boom barrier on the road outside, guard booth beside it
            MeshyArt.DressWall(Box("GatePillar_W", env, new Vector3(-4.35f, 1.7f, 5f), new Vector3(0.8f, 3.4f, 1.3f), mConcrete));
            MeshyArt.DressWall(Box("GatePillar_E", env, new Vector3(4.35f, 1.7f, 5f), new Vector3(0.8f, 3.4f, 1.3f), mConcrete));
            if (!BoomBarrier(env, new Vector3(1.2f, 0, 2.6f), 0))
                CampBuilder.Place("GateBarrier", env, new Vector3(1.6f, 0, 3.2f), 0, 1, CampBuilder.Col.Box);
            CampBuilder.PlaceFacing("GuardBooth", env, new Vector3(7.6f, 0, 2.2f), Vector3.left, 1, CampBuilder.Col.Box, "Bridge");
            // sandbag nests in front of the main gate and inside the yard
            CampBuilder.Place("SandbagWall", env, new Vector3(-8.5f, 0, -3), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(-10.5f, 0, -1.8f), 70);
            CampBuilder.Place("SandbagWall", env, new Vector3(8.5f, 0, -3), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(10.5f, 0, -1.8f), -70);
            CampBuilder.Place("SandbagWall", env, new Vector3(14, 0, 36), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(-4, 0, 18), 15);
            CampBuilder.Place("SandbagWall", env, new Vector3(26, 0, 33), 90);

            // ---- buildings
            var radar = Box("RadarBuilding", env, new Vector3(8, 2, 30), new Vector3(8, 4, 6), mMetal);
            var radarDish = Box("RadarDish", env, new Vector3(8, 5, 30), new Vector3(3, 2, 0.3f), mMetal);
            if (MeshyArt.DressProp(radar, "RadarBuilding", "Buildings")) MeshyArt.PlaceRoofDish(radar, radarDish);
            MeshyArt.DressProp(Box("Barracks", env, new Vector3(-10, 1.5f, 32), new Vector3(8, 3, 10), mConcrete), "Barracks", "Buildings");
            MeshyArt.DressProp(Box("Barracks_2", env, new Vector3(-16, 1.5f, 48), new Vector3(8, 3, 10), mConcrete), "Barracks", "Buildings");
            MeshyArt.DressProp(Box("Watchtower_SW", env, new Vector3(-26, 3, 10), new Vector3(3, 6, 3), mMetal), "Watchtower", "Buildings");
            MeshyArt.DressProp(Box("Watchtower_NE", env, new Vector3(26, 3, 54), new Vector3(3, 6, 3), mMetal), "Watchtower", "Buildings");
            MeshyArt.DressProp(Box("IntelTable", env, new Vector3(4, 0.5f, 24), new Vector3(1.6f, 1, 1), mCrate), "IntelTable", "Buildings");
            CampBuilder.Place("Tent", env, new Vector3(15, 0, 50), 0);
            CampBuilder.Place("Tent", env, new Vector3(21, 0, 50), 0);
            CampBuilder.Place("WaterTower", env, new Vector3(-23, 0, 25), 10);
            CampBuilder.Place("Generator", env, new Vector3(14.5f, 0, 27.5f), 90);
            CampBuilder.Place("Truck", env, new Vector3(-1, 0, 41), 35);
            foreach (var (x, z, yaw) in new[] { (-14f, 23f, 0f), (22f, 29f, 30f), (6f, 49f, 0f), (-26f, 40f, 15f) })
                CampBuilder.Place("BarrelGroup", env, new Vector3(x, 0, z), yaw);
            foreach (var (x, z) in new[] { (-5f, 12f), (10.5f, 14f), (-27f, 30f), (27f, 46f), (3f, 52f) })
                CampBuilder.Place("Barrel", env, new Vector3(x, 0, z), Random.Range(0f, 360f));
            foreach (var (x, z, yaw) in new[] { (-5.5f, 7f, 180f), (5.5f, 7f, 180f), (0f, 30f, 90f), (-16f, 40f, 0f), (18f, 41f, 180f), (28f, 38f, 90f) })
                CampBuilder.Place("LampPost", env, new Vector3(x, 0, z), yaw, 1, CampBuilder.Col.Trunk);

            // ---- cover on the approach + crates inside
            MeshyArt.DressProp(Box("Crate_1", env, new Vector3(-6, 0.6f, -10), new Vector3(2, 1.2f, 2), mCrate), "Crate");
            MeshyArt.DressProp(Box("Crate_2", env, new Vector3(5, 0.6f, -18), new Vector3(2, 1.2f, 2), mCrate), "Crate");
            MeshyArt.DressProp(Box("Crate_3", env, new Vector3(-3, 0.6f, -28), new Vector3(2, 1.2f, 2), mCrate), "Crate");
            MeshyArt.DressProp(Box("Crate_4", env, new Vector3(10, 0.6f, -5), new Vector3(2, 1.2f, 2), mCrate), "Crate");
            MeshyArt.DressProp(Box("Crate_5", env, new Vector3(-12, 0.6f, 18), new Vector3(2, 1.2f, 2), mCrate), "Crate");
            MeshyArt.DressProp(Box("Crate_6", env, new Vector3(14, 0.6f, 12), new Vector3(2, 1.2f, 2), mCrate), "Crate");
            var rock1 = Box("Rock_1", env, new Vector3(-25, 1.5f, -20), new Vector3(8, 3, 6), mConcrete);
            var rock2 = Box("Rock_2", env, new Vector3(28, 1.2f, 0), new Vector3(6, 2.4f, 10), mConcrete);
            MeshyArt.DressProp(rock1, "Rock", "Camp");
            MeshyArt.DressProp(rock2, "Rock", "Camp");

            // ---- forest and boulders around the base (keeps the approach road and the helipad track clear)
            Random.InitState(1234);
            int trees = 0;
            for (int tries = 0; tries < 400 && trees < 70; tries++)
            {
                var pt = new Vector3(Random.Range(-68f, 68f), 0, Random.Range(-68f, 68f));
                bool inCompound = pt.x > -34 && pt.x < 34 && pt.z > 1 && pt.z < 62;
                bool onRoad = Mathf.Abs(pt.x) < 12 && pt.z < 6;
                bool nearPad = (new Vector2(pt.x, pt.z) - new Vector2(40, 40)).magnitude < 14 || (pt.x > 28 && pt.x < 46 && pt.z > 30 && pt.z < 48);
                bool nearStart = (new Vector2(pt.x, pt.z) - new Vector2(0, -45)).magnitude < 10;
                if (inCompound || onRoad || nearPad || nearStart) continue;
                float pick = Random.value;
                string kind = pick < 0.45f ? "PineTree" : pick < 0.8f ? "PineTree_B" : "BroadleafTree";
                if (!CampBuilder.Place(kind, env, pt, Random.Range(0f, 360f), Random.Range(0.8f, 1.35f), CampBuilder.Col.Trunk)) continue;
                trees++;
                if (Random.value < 0.6f)   // undergrowth next to most trees (no collider: you can push through bushes)
                    CampBuilder.Place("Bush", env, pt + new Vector3(Random.Range(-2.5f, 2.5f), 0, Random.Range(-2.5f, 2.5f)),
                                      Random.Range(0f, 360f), Random.Range(0.7f, 1.4f), CampBuilder.Col.None);
            }
            foreach (var (x, z) in new[] { (-33f, 12f), (-33f, 30f), (-34f, 46f), (33f, 14f), (34f, 24f), (-12f, 61f), (8f, 61f) })
                CampBuilder.Place("Bush", env, new Vector3(x, 0, z), Random.Range(0f, 360f), Random.Range(1f, 1.5f), CampBuilder.Col.None);
            for (int r = 0; r < 10; r++)
            {
                var pt = new Vector3(Random.Range(-65f, 65f), 0, Random.Range(-65f, 65f));
                if ((pt.x > -36 && pt.x < 36 && pt.z > -2 && pt.z < 64) || (Mathf.Abs(pt.x) < 10 && pt.z < 6)) continue;
                CampBuilder.Place("Rock", env, pt, Random.Range(0f, 360f), Random.Range(0.8f, 2.2f));
            }

            // ---- supplies: weapons, ammo and medkits (shown on the map; HQ radio tells the player)
            var supplies = new GameObject("Supplies").transform;
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-22.5f, 0, -15.5f), wPistol, 24, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-21.5f, 0, -16.5f));
            CampBuilder.Item(supplies, ItemType.Bandage, 2, new Vector3(-23.2f, 0, -16.8f));
            CampBuilder.Gear(supplies, GearSlot.Bag, 1, new Vector3(-22f, 0, -17.8f));
            // weapons cache by the tents: SMG on a crate + ammo
            CampBuilder.Place("AmmoCrate", env, new Vector3(18, 0, 45.5f), 10);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(18, 0.5f, 45.5f), wSmg, wSmg ? wSmg.startingReserve : 60, height: 0.25f);
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(19.6f, 0, 45.2f), wSmg, 60, modelFile: "AmmoBox", height: 0.15f);
            // sniper rifle behind the second barracks
            CampBuilder.Place("AmmoCrate", env, new Vector3(-23, 0, 49), 80);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(-23, 0.5f, 49), wSniper, wSniper ? wSniper.startingReserve : 15, height: 0.25f);
            // shotgun at barracks 2, carbine on the radar building's loading dock
            CampBuilder.Place("AmmoCrate", env, new Vector3(-12.5f, 0, 42.2f), 0);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(-12.5f, 0.5f, 42.2f), wShotgun, wShotgun ? wShotgun.startingReserve : 24, height: 0.25f);
            CampBuilder.Place("AmmoCrate", env, new Vector3(3.2f, 0, 31.8f), 90);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(3.2f, 0.5f, 31.8f), wCarbine, wCarbine ? wCarbine.startingReserve : 90, height: 0.25f);
            // rifle ammo by the truck, medkits by the barracks and the radar building
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(1.8f, 0, 38.2f), wRifle, 60, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-7.5f, 0, 26));
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(13, 0, 23.5f));
            CampBuilder.Item(supplies, ItemType.Bandage, 2, new Vector3(4f, 0, 51f));
            CampBuilder.Item(supplies, ItemType.Bandage, 1, new Vector3(-26f, 0, 36f));

            // ---- gear, level 1 near the start, better gear deeper in the base (riskier to reach)
            CampBuilder.Gear(supplies, GearSlot.Helmet, 1, new Vector3(-6.5f, 0, 27.5f));        // by barracks 1
            CampBuilder.Gear(supplies, GearSlot.Vest, 1, new Vector3(-3.2f, 0, 38.6f));          // next to the truck
            CampBuilder.Gear(supplies, GearSlot.Helmet, 2, new Vector3(13.5f, 0, 33.5f));        // behind the radar building
            CampBuilder.Gear(supplies, GearSlot.Vest, 2, new Vector3(16.6f, 0, 46.6f));          // weapons cache by the tents
            CampBuilder.Gear(supplies, GearSlot.Bag, 2, new Vector3(-21f, 0, 43.5f));            // behind barracks 2
            CampBuilder.Gear(supplies, GearSlot.Helmet, 3, new Vector3(24.2f, 0, 51.2f));        // under the NE watchtower
            CampBuilder.Gear(supplies, GearSlot.Vest, 3, new Vector3(22.8f, 0, 52.4f));
            CampBuilder.Gear(supplies, GearSlot.Bag, 3, new Vector3(36f, 0, 45f));               // outside the rear gate
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-12.5f, 0, 26.2f), wPistol, 24, modelFile: "AmmoBox", height: 0.15f);

            var surface = env.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders; // colliders only: hidden grey boxes + model colliders
            surface.BuildNavMesh();
            string navPath = $"{ScenesDir}/M01_RadarOutpost_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            // ---- objectives (ids match Mission_m01)
            Trigger("Obj1_ReachOutpost", "obj_1", ObjectiveType.ReachLocation, new Vector3(0, 2, 0.5f), new Vector3(16, 4, 6), null);
            // main gate: electronic lock, overridden from the panel beside the booth (no code yet - hack it)
            var mainGate = SlidingGate("MainGate", new Vector3(0, 0, 5.75f), 0, slide: -8.6f, width: 8.6f);
            AccessPanelAt("MainGatePanel", new Vector3(-5.4f, 0, 2.4f), Vector3.back, mainGate, "MAIN GATE",
                          code: "8350", objectiveId: "obj_2", bypassSeconds: 10f);
            // rear gate toward the helipad: opens from the inside panel only
            var rearGate = SlidingGate("RearGate", new Vector3(29.75f, 0, 38f), 90);
            AccessPanelAt("RearGatePanel", new Vector3(27.4f, 0, 32.6f), Vector3.left, rearGate, "REAR GATE");
            var intel = Trigger("Obj3_SignalLogs", "obj_3", ObjectiveType.CollectIntel, new Vector3(4, 1.5f, 24), new Vector3(4f, 3f, 4f), null);
            var intelVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            intelVisual.name = "IntelFolder";
            Object.DestroyImmediate(intelVisual.GetComponent<Collider>());
            intelVisual.transform.SetParent(intel.transform, false);
            intelVisual.transform.localPosition = new Vector3(0, -0.2f, 0);
            intelVisual.transform.localScale = new Vector3(0.45f, 0.1f, 0.32f);
            intel.GetComponent<ObjectiveTrigger>().spinVisual = intelVisual.transform;
            intelVisual.GetComponent<Renderer>().sharedMaterial = mIntel;
            var intelModel = MeshyArt.SmallModel("IntelFolder", intel.transform, new Vector3(0.5f, 0.3f, 0.5f));
            if (intelModel)
            {
                Object.DestroyImmediate(intelVisual);
                intelModel.name = "IntelFolder";
                intelModel.transform.localPosition += new Vector3(0, -0.2f, 0);
                intel.GetComponent<ObjectiveTrigger>().spinVisual = intelModel.transform;
            }
            var extract = Trigger("Obj4_ExtractHelipad", "obj_4", ObjectiveType.Extract, new Vector3(40, 1.5f, 40), new Vector3(7, 3, 7), null);
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "HelipadMarker";
            Object.DestroyImmediate(pad.GetComponent<Collider>());
            pad.transform.SetParent(extract.transform, false);
            pad.transform.localPosition = new Vector3(0, -1.45f, 0);
            pad.transform.localScale = new Vector3(6, 0.05f, 6);
            pad.GetComponent<Renderer>().sharedMaterial = mExtract;
            var helipad = MeshyArt.SmallModel("Helipad", extract.transform, new Vector3(6.5f, 0.5f, 6.5f), "Buildings");
            if (helipad)
            {
                Object.DestroyImmediate(pad);
                helipad.name = "Helipad";
                var hb = helipad.GetComponentInChildren<Renderer>().bounds;
                foreach (var r in helipad.GetComponentsInChildren<Renderer>()) hb.Encapsulate(r.bounds);
                helipad.transform.position += Vector3.up * (0.01f - hb.min.y); // sit on the ground
            }
            // extraction helicopter: waits hidden at its landing pose, flies in when called
            float padTop = 0.02f;
            if (helipad)
            {
                var hb2 = helipad.GetComponentInChildren<Renderer>().bounds;
                foreach (var r in helipad.GetComponentsInChildren<Renderer>()) hb2.Encapsulate(r.bounds);
                padTop = hb2.max.y;
            }
            var padCenter = new Vector3(extract.transform.position.x, padTop, extract.transform.position.z);
            // land facing back toward the outpost (nose to the south-west), door toward the player's approach
            MeshyArt.DressExtraction(extract, padCenter, new Vector3(-1f, 0f, -1f).normalized,
                                     Sfx("Helicopter_Loop"));

            // ---- top-down map for the minimap (helicopter hidden: it only appears when called)
            var heli = GameObject.Find("ExtractionHelicopter");
            if (heli) heli.SetActive(false);
            MapBaker.Bake("M01_RadarOutpost", new Vector2(-70, -70), new Vector2(140, 140), "Radar Outpost");
            if (heli) heli.SetActive(true);

            // ---- HQ radio: what to do and where the supplies are
            var radio = new GameObject("RadioMessages").AddComponent<Veilstrike.World.RadioMessages>();
            radio.lines = new[]
            {
                new Veilstrike.World.RadioMessages.Line { delay = 4f, seconds = 7f, text = "HQ: Our scout left a bag, medical supplies and pistol rounds behind the big rock, west of the road." },
                new Veilstrike.World.RadioMessages.Line { delay = 8f, seconds = 7f, text = "HQ: Helmets and vests are stored around the camp. Better armour is deeper inside. Tap the bag icon to check your kit." },
                new Veilstrike.World.RadioMessages.Line { delay = 8f, seconds = 7f, text = "HQ: Weapon cache spotted by the tents in the north-east corner. Tap the minimap to see it." },
            };

            // ---- player
            var player = BuildPlayer(db, mGun);
            player.transform.position = new Vector3(0, 0, -45);

            // ---- guards
            Guard("Guard_Gate", new Vector3(-6, 0, 0), mEnemy, new Vector3(-6, 0, 0), new Vector3(6, 0, 0));
            Guard("Guard_Yard", new Vector3(-16, 0, 15), mEnemy,
                new Vector3(-16, 0, 15), new Vector3(12, 0, 15), new Vector3(12, 0, 40), new Vector3(-16, 0, 40));
            Guard("Guard_Radar", new Vector3(14, 0, 22), mEnemy, new Vector3(14, 0, 22), new Vector3(14, 0, 40));
            Guard("Guard_Tents", new Vector3(12, 0, 44), mEnemy, new Vector3(12, 0, 44), new Vector3(25, 0, 44), new Vector3(25, 0, 55), new Vector3(10, 0, 55));
            Guard("Guard_RearGate", new Vector3(27, 0, 38), mEnemy, new Vector3(27, 0, 34), new Vector3(27, 0, 42));
            Guard("Guard_North", new Vector3(-25, 0, 54), mEnemy, new Vector3(-25, 0, 54), new Vector3(0, 0, 54), new Vector3(-8, 0, 46));

            // ---- touch controls + HUD
            BuildHud(player);

            return Save(scene, "M01_RadarOutpost");
        }

        static GameObject BuildPlayer(MissionDatabase db, Material gunMat)
        {
            var player = new GameObject("Player") { tag = "Player" };
            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0, 0.9f, 0);
            var playerHealth = player.AddComponent<Health>();
            playerHealth.regenPerSecond = 12f; // full heal in ~8 s after 5 s without being hit
            playerHealth.regenDelay = 5f;
            var controller = player.AddComponent<PlayerController>();
            var audio = player.AddComponent<AudioSource>();
            audio.playOnAwake = false;

            var pivot = new GameObject("CameraPivot").transform;
            pivot.SetParent(player.transform, false);
            pivot.localPosition = new Vector3(0, 1.65f, 0);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            camGo.transform.SetParent(pivot, false);
            var cam = camGo.GetComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 520f;
            cam.fieldOfView = 65f;

            var socket = new GameObject("WeaponSocket").transform;
            socket.SetParent(camGo.transform, false);
            socket.localPosition = new Vector3(0.25f, -0.22f, 0.45f);
            var pistol = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_pistol_sd.asset");
            var rifle = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_rifle.asset");
            if (!MeshyArt.BuildWeaponViewModels(pistol, rifle, gunMat))
            {
                var gun = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gun.name = "PlaceholderGun (replace with Meshy model)";
                Object.DestroyImmediate(gun.GetComponent<Collider>());
                gun.transform.SetParent(socket, false);
                gun.transform.localScale = new Vector3(0.07f, 0.12f, 0.45f);
                gun.GetComponent<Renderer>().sharedMaterial = gunMat;
                gun.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            var weapons = player.AddComponent<PlayerWeapons>();
            player.AddComponent<KeyboardMouseInput>();

            // ---- sounds (Tools/Audio/make_sfx.py) ----
            // every weapon has its own shot and reload (AK-type rifle, 9 mm SMG, bolt-action marksman, suppressed pistol)
            foreach (var w in new[] { pistol, rifle,
                     AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_smg.asset"),
                     AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_sniper.asset"),
                     MeshyArt.EnsureWeapon("wpn_shotgun"), MeshyArt.EnsureWeapon("wpn_carbine") })
            {
                if (!w) continue;
                (string shot, string reload) = w.weaponId switch
                {
                    "wpn_pistol_sd" => ("Pistol_Suppressed", "Reload_Pistol"),
                    "wpn_smg" => ("SMG_Shot", "Reload_SMG"),
                    "wpn_sniper" => ("Sniper_Shot", "Reload_Sniper"),
                    "wpn_shotgun" => ("Shotgun_Shot", "Reload_Shotgun"),
                    "wpn_carbine" => ("Carbine_Shot", Sfx("Reload_Carbine") ? "Reload_Carbine" : "Reload_Rifle"),
                    _ => (w.suppressed ? "Pistol_Suppressed" : "Rifle_Shot", "Reload_Rifle"),
                };
                w.fireSound = Sfx(shot) ? Sfx(shot) : Sfx("Rifle_Shot");
                w.reloadSound = Sfx(reload) ? Sfx(reload) : Sfx("Reload");
                EditorUtility.SetDirty(w);
            }

            // scene-wide combat sounds (impacts, near misses, pain, deaths, guard shouts)
            var ca = new GameObject("CombatAudio").AddComponent<CombatAudio>();
            ca.impactDirt = Sfx("Impact_Dirt"); ca.impactMetal = Sfx("Impact_Metal");
            ca.hitFlesh = Sfx("Hit_Flesh"); ca.bulletWhiz = Sfx("Bullet_Whiz"); ca.bodyFall = Sfx("Body_Fall");
            ca.pain = new[] { Sfx("Pain_1"), Sfx("Pain_2"), Sfx("Pain_3"), Sfx("Pain_4") }.Where(c => c).ToArray();
            ca.death = new[] { Sfx("Death_1"), Sfx("Death_2") }.Where(c => c).ToArray();
            ca.guardAlert = new[] { Sfx("Guard_Alert_1"), Sfx("Guard_Alert_2") }.Where(c => c).ToArray();
            ca.heartbeat = Sfx("Heartbeat"); ca.heavyBreathing = Sfx("Breathing_Heavy");
            ca.radioSquelch = Sfx("Radio_Squelch"); ca.keypadBeep = Sfx("Keypad_Beep");
            ca.accessGranted = Sfx("Access_Granted"); ca.accessDenied = Sfx("Access_Denied");
            ca.gateMotor = Sfx("Gate_Motor"); ca.dataChatter = Sfx("Data_Chatter");
            player.AddComponent<PlayerPain>();
            SetRef(weapons, "switchSound", Sfx("Weapon_Switch"));
            player.AddComponent<PlayerInventory>();
            SetRef(player.AddComponent<PlayerInteractor>(), "pickupSound", Sfx("Weapon_Switch"));
            SetRef(weapons, "dryFireSound", Sfx("Dry_Fire"));
            var steps = player.AddComponent<AudioSource>();
            steps.playOnAwake = false;
            SetRef(controller, "footstepSource", steps);
            var cso = new SerializedObject(controller);
            var clips = cso.FindProperty("footstepClips");
            var stepClips = Enumerable.Range(1, 4).Select(i => Sfx($"Footstep_{i}")).Where(c => c).ToArray();
            clips.arraySize = stepClips.Length;
            for (int i = 0; i < stepClips.Length; i++) clips.GetArrayElementAtIndex(i).objectReferenceValue = stepClips[i];
            cso.ApplyModifiedPropertiesWithoutUndo();

            // ---- third-person body + view toggle (V key / VIEW button) ----
            var body = MeshyArt.DressPlayer(player, out var bodyMuzzle);
            var view = player.AddComponent<CameraViewToggle>();
            SetRef(view, "cameraPivot", pivot);
            SetRef(view, "cameraTransform", camGo.transform);
            SetRef(view, "viewModelSocket", socket.gameObject);
            SetRef(view, "body", body);
            SetRef(view, "bodyMuzzle", bodyMuzzle);
            SetRef(view, "weapons", weapons);

            SetRef(controller, "cameraPivot", pivot);
            SetRef(weapons, "aimCamera", cam);
            SetRef(weapons, "viewModelSocket", socket);
            SetRef(weapons, "audioSource", audio);
            var so = new SerializedObject(weapons);
            var loadout = so.FindProperty("loadout");
            loadout.arraySize = 2;
            loadout.GetArrayElementAtIndex(0).objectReferenceValue = pistol;
            loadout.GetArrayElementAtIndex(1).objectReferenceValue = rifle;
            so.ApplyModifiedPropertiesWithoutUndo();
            return player;
        }

        static WeaponDefinition guardRifle;

        static void Guard(string name, Vector3 pos, Material mat, params Vector3[] waypoints) =>
            GuardAt(name, null, pos, mat, waypoints);

        /// <summary>Guard capsule with AI, patrol route and a soldier model (<paramref name="model"/> = Characters/ file, null = Guard).</summary>
        static GameObject GuardAt(string name, string model, Vector3 pos, Material mat, params Vector3[] waypoints)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            g.name = name;
            g.transform.position = pos + Vector3.up;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            var agent = g.AddComponent<NavMeshAgent>();
            agent.baseOffset = 1f;
            agent.radius = 0.4f;
            agent.height = 2f;
            agent.stoppingDistance = 0.5f;
            g.AddComponent<Health>();
            var audio = g.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            var ai = g.AddComponent<EnemyAI>();

            var eyes = new GameObject("Eyes").transform;
            eyes.SetParent(g.transform, false);
            eyes.localPosition = new Vector3(0, 0.6f, 0.3f);

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head (Hitbox x2)";
            head.transform.SetParent(g.transform, false);
            head.transform.localPosition = new Vector3(0, 0.78f, 0);
            head.transform.localScale = Vector3.one * 0.38f;
            head.GetComponent<Renderer>().sharedMaterial = mat;
            head.AddComponent<Hitbox>().damageMultiplier = Hitbox.Head;
            MeshyArt.DressGuard(g, 1.85f, model);

            var route = new GameObject(name + "_Route").AddComponent<PatrolRoute>();
            for (int i = 0; i < waypoints.Length; i++)
            {
                var wp = new GameObject($"WP{i + 1}").transform;
                wp.SetParent(route.transform, false);
                wp.position = waypoints[i];
            }

            SetRef(ai, "route", route);
            SetRef(ai, "eyes", eyes);
            SetRef(ai, "audioSource", audio);
            SetRef(ai, "shotSound", Sfx("Guard_Shot"));
            audio.maxDistance = 80f;
            audio.rolloffMode = AudioRolloffMode.Linear;
            var muzzle = MeshyArt.FindMuzzle(g);
            if (muzzle) SetRef(ai, "muzzle", muzzle);
            var held = g.GetComponent<HeldRifle>();
            if (held && guardRifle) held.dropWeapon = guardRifle;   // dead guard's rifle can be picked up
            return g;
        }

        /// <summary>Particle materials for ShotFX in Resources/FX (so the shader is included in builds).
        /// Additive = glow (flash, tracer, sparks), Alpha = dust.</summary>
        static void EnsureFxMaterials()
        {
            const string dir = "Assets/_Project/Resources/FX";
            Directory.CreateDirectory(dir);
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) { Debug.LogWarning("[Veilstrike] URP Particles/Unlit shader not found"); return; }
            foreach (var additive in new[] { true, false })
            {
                string path = $"{dir}/{(additive ? "FX_Additive" : "FX_Alpha")}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
                m.shader = shader;
                m.SetFloat("_Surface", 1f);                       // transparent
                m.SetFloat("_Blend", additive ? 2f : 0f);         // additive / alpha
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One
                                                          : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_Cull", 0f);                          // both sides
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
        }

        static AudioClip Sfx(string name) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Project/Art/Audio/{name}.wav");

        static GameObject Trigger(string name, string objectiveId, ObjectiveType type, Vector3 pos, Vector3 size, Health target)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            var t = go.AddComponent<ObjectiveTrigger>();
            t.objectiveId = objectiveId;
            t.type = type;
            t.target = target;
            return go;
        }

        // =====================================================================  HUD + TOUCH
        static Sprite Ui(string n) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/_Project/Resources/UI/{n}.png");

        static Image Rounded(RectTransform rt, Color c)
        {
            var img = Img(rt, c, Ui("Panel"));
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2.2f;
            img.raycastTarget = false;
            return img;
        }

        static void BuildHud(GameObject player)
        {
            CreateEventSystem();
            var canvas = CreateCanvas("HUDCanvas");
            canvas.GetComponent<CanvasScaler>().matchWidthOrHeight = 1f;
            var root = canvas.transform;
            var accent = new Color(0.91f, 0.64f, 0.24f);
            var dim = new Color(0.6f, 0.66f, 0.71f);

            // touch controls + pause button are created at runtime from the saved layout (Settings > Controls)
            canvas.gameObject.AddComponent<TouchControlsHUD>();

            // crosshair
            var cross = MakeRect("Crosshair", root, Center(), Vector2.zero, new Vector2(46, 46));
            var ci = Img(cross, new Color(1, 1, 1, 0.75f), Ui("Icon_Aim"));
            ci.raycastTarget = false;

            // health, top-left
            var hp = MakeRect("HealthPanel", root, new Vector2(0, 1), new Vector2(250, -60), new Vector2(420, 64));
            Rounded(hp, new Color(0.03f, 0.05f, 0.07f, 0.55f));
            var hpLabel = Label("Label", hp, "HP", 24, TextAlignmentOptions.Left, new Vector2(0, 0.5f), new Vector2(45, 0), new Vector2(60, 40));
            hpLabel.color = accent; hpLabel.fontStyle = FontStyles.Bold; hpLabel.raycastTarget = false;
            var sliderGo = DefaultControls.CreateSlider(UiRes());
            sliderGo.name = "HealthBar";
            Place((RectTransform)sliderGo.transform, hp, new Vector2(0.5f, 0.5f), new Vector2(30, 0), new Vector2(320, 18));
            var slider = sliderGo.GetComponent<Slider>();
            slider.interactable = false;
            slider.value = 1f;
            if (slider.handleRect) slider.handleRect.gameObject.SetActive(false);
            slider.fillRect.GetComponent<Image>().color = new Color(0.35f, 0.8f, 0.45f);
            foreach (var img in sliderGo.GetComponentsInChildren<Image>()) img.raycastTarget = false;

            // objectives, under health
            var objPanel = MakeRect("ObjectivesPanel", root, new Vector2(0, 1), new Vector2(290, -215), new Vector2(500, 210));
            Rounded(objPanel, new Color(0.03f, 0.05f, 0.07f, 0.45f));
            var objTitle = Label("Title", objPanel, "OBJECTIVES", 22, TextAlignmentOptions.Left, new Vector2(0, 1), new Vector2(160, -26), new Vector2(280, 30));
            objTitle.color = accent; objTitle.fontStyle = FontStyles.Bold; objTitle.characterSpacing = 5; objTitle.raycastTarget = false;
            var objectives = Label("Objectives", objPanel, "", 24, TextAlignmentOptions.TopLeft, new Vector2(0.5f, 0.5f), new Vector2(0, -18), new Vector2(460, 150));
            objectives.raycastTarget = false;

            // ammo + weapon, top-right (left of the pause button)
            var ammoPanel = MakeRect("AmmoPanel", root, new Vector2(1, 1), new Vector2(-300, -68), new Vector2(300, 100));
            Rounded(ammoPanel, new Color(0.03f, 0.05f, 0.07f, 0.55f));
            var ammo = Label("Ammo", ammoPanel, "", 48, TextAlignmentOptions.Right, new Vector2(0.5f, 0.5f), new Vector2(-10, 10), new Vector2(260, 60));
            ammo.fontStyle = FontStyles.Bold; ammo.raycastTarget = false;
            var weapon = Label("Weapon", ammoPanel, "", 20, TextAlignmentOptions.Right, new Vector2(0.5f, 0), new Vector2(-10, 20), new Vector2(260, 28));
            weapon.color = dim; weapon.characterSpacing = 4; weapon.raycastTarget = false;

            // alarm banner
            var alarm = MakeRect("AlarmBanner", root, Top(), new Vector2(0, -60), new Vector2(620, 70));
            Rounded(alarm, new Color(0.75f, 0.1f, 0.08f, 0.85f));
            var al = Label("Label", alarm, "ALARM!  YOU HAVE BEEN SPOTTED", 30, TextAlignmentOptions.Center, Center(), Vector2.zero, new Vector2(620, 70));
            al.fontStyle = FontStyles.Bold; al.characterSpacing = 4; al.raycastTarget = false;

            var message = Label("RadioMessage", root, "", 30, TextAlignmentOptions.Center, Top(), new Vector2(0, -150), new Vector2(1100, 60));
            message.color = new Color(1f, 0.92f, 0.6f);
            message.raycastTarget = false;

            // result panel
            var result = MakeRect("ResultPanel", root, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            Stretch(result);
            Img(result, new Color(0.01f, 0.02f, 0.03f, 0.82f));
            var card = MakeRect("Card", result, Center(), Vector2.zero, new Vector2(900, 620));
            Rounded(card, new Color(0.07f, 0.095f, 0.12f, 0.97f));
            var resultText = Label("ResultText", card, "", 64, TextAlignmentOptions.Center, Top(), new Vector2(0, -90), new Vector2(840, 90));
            resultText.fontStyle = FontStyles.Bold; resultText.characterSpacing = 8;
            var resultSub = Label("ResultSub", card, "", 32, TextAlignmentOptions.Center, Top(), new Vector2(0, -165), new Vector2(820, 50));
            resultSub.color = dim;
            var stars = new Image[3];
            for (int k = 0; k < 3; k++)
            {
                var st = MakeRect("Star" + k, card, Center(), new Vector2((k - 1) * 150, 20 + (k == 1 ? 25 : 0)), new Vector2(k == 1 ? 150 : 120, k == 1 ? 150 : 120));
                stars[k] = Img(st, accent, Ui("Icon_Star"));
                stars[k].preserveAspect = true;
            }
            var retry = ResultButton(card, "RETRY", new Vector2(-210, 90), new Color(0.12f, 0.16f, 0.2f), Color.white);
            var back = ResultButton(card, "MAIN MENU", new Vector2(210, 90), accent, new Color(0.08f, 0.06f, 0.03f));

            var hud = canvas.gameObject.AddComponent<HUD>();
            SetRef(hud, "playerHealth", player.GetComponent<Health>());
            SetRef(hud, "weapons", player.GetComponent<PlayerWeapons>());
            SetRef(hud, "healthBar", slider);
            SetRef(hud, "ammoText", ammo);
            SetRef(hud, "weaponText", weapon);
            SetRef(hud, "objectivesText", objectives);
            SetRef(hud, "alarmBanner", alarm.gameObject);
            SetRef(hud, "resultPanel", result.gameObject);
            SetRef(hud, "resultText", resultText);
            SetRef(hud, "resultSubText", resultSub);
            SetRef(hud, "messageText", message);
            var so = new SerializedObject(hud);
            var arr = so.FindProperty("resultStars");
            arr.arraySize = 3;
            for (int k = 0; k < 3; k++) arr.GetArrayElementAtIndex(k).objectReferenceValue = stars[k];
            so.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddPersistentListener(back.onClick, new UnityAction(hud.BackToMenuButton));
            UnityEventTools.AddPersistentListener(retry.onClick, new UnityAction(hud.RetryButton));
        }

        static Button ResultButton(RectTransform parent, string text, Vector2 pos, Color bg, Color fg)
        {
            var rt = MakeRect("Btn" + text, parent, Bottom(), pos, new Vector2(360, 100));
            var img = Rounded(rt, bg);
            img.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var t = Label("Label", rt, text, 32, TextAlignmentOptions.Center, Center(), Vector2.zero, new Vector2(360, 100));
            t.color = fg; t.fontStyle = FontStyles.Bold; t.characterSpacing = 5; t.raycastTarget = false;
            return b;
        }

        // =====================================================================  HELPERS
        /// <summary>Starts outside a mission's flat area can be below the hills: put the player on the ground.</summary>
        static void SnapPlayerToGround()
        {
            var player = GameObject.FindWithTag("Player");
            var terrain = Terrain.activeTerrain ? Terrain.activeTerrain : Object.FindAnyObjectByType<Terrain>();
            if (!player || !terrain) return;
            var p = player.transform.position;
            float ground = terrain.SampleHeight(p) + terrain.transform.position.y;
            if (p.y < ground + 0.05f)
            {
                player.transform.position = new Vector3(p.x, ground + 0.1f, p.z);
                Debug.Log($"[Builder] {player.scene.name}: player start lifted {ground + 0.1f - p.y:0.0} m onto the ground");
            }
        }

        static string Save(Scene scene, string name)
        {
            Atmosphere.Apply(scene);   // sky, light, fog and colour grading for the mission scenes
            SnapPlayerToGround();
            string path = $"{ScenesDir}/{name}.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        static void SetRef(Object target, string prop, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(prop);
            if (p == null) { Debug.LogError($"[SceneBuilder] {target.GetType().Name} has no field '{prop}'"); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetString(Object target, string prop, string value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(prop);
            if (p == null) { Debug.LogError($"[SceneBuilder] {target.GetType().Name} has no field '{prop}'"); return; }
            p.stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material Mat(string name, Color c)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            EnvTextures.Apply(m, c, name);   // concrete, asphalt, metal, wood... get a real photo surface
            EditorUtility.SetDirty(m);
            return m;
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            g.isStatic = true;
            if (mat && mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap")) EnvTextures.WorldUv(g);   // texture at real size
            return g;
        }

        static void CreateEventSystem()
        {
            var go = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        static Canvas CreateCanvas(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            return c;
        }

        static Vector2 Center() => new Vector2(0.5f, 0.5f);
        static Vector2 Top() => new Vector2(0.5f, 1f);
        static Vector2 Bottom() => new Vector2(0.5f, 0f);

        /// <summary>UI rect anchored at one point.</summary>
        static RectTransform MakeRect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size) =>
            MakeRect(name, parent, anchor, anchor, pos, size);

        static RectTransform MakeRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static RectTransform MakeRect(string name, Transform parent) => MakeRect(name, parent, Center(), Vector2.zero, Vector2.zero);

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform rt, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static Image Img(RectTransform rt, Color color, Sprite sprite = null)
        {
            var i = rt.gameObject.AddComponent<Image>();
            i.color = color;
            if (sprite) i.sprite = sprite;
            return i;
        }

        static TextMeshProUGUI Label(string name, Transform parent, string text, float size, TextAlignmentOptions align,
                                    Vector2 anchor, Vector2 pos, Vector2 boxSize)
        {
            var rt = MakeRect(name, parent, anchor, pos, boxSize);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.alignment = align;
            t.color = Color.white;
            return t;
        }

        static Button MakeButton(string name, Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var go = TMP_DefaultControls.CreateButton(TmpRes());
            go.name = name;
            Place((RectTransform)go.transform, parent, anchor, pos, size);
            var t = go.GetComponentInChildren<TMP_Text>();
            t.text = label;
            t.fontSize = 30;
            return go.GetComponent<Button>();
        }

        static void AddVerticalLayout(RectTransform rt)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 10;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
        }

        static Sprite Builtin(string n) => AssetDatabase.GetBuiltinExtraResource<Sprite>($"UI/Skin/{n}.psd");

        static TMP_DefaultControls.Resources TmpRes() => new TMP_DefaultControls.Resources
        {
            standard = Builtin("UISprite"),
            background = Builtin("Background"),
            inputField = Builtin("InputFieldBackground"),
            knob = Builtin("Knob"),
            checkmark = Builtin("Checkmark"),
            dropdown = Builtin("DropdownArrow"),
            mask = Builtin("UIMask"),
        };

        static DefaultControls.Resources UiRes() => new DefaultControls.Resources
        {
            standard = Builtin("UISprite"),
            background = Builtin("Background"),
            inputField = Builtin("InputFieldBackground"),
            knob = Builtin("Knob"),
            checkmark = Builtin("Checkmark"),
            dropdown = Builtin("DropdownArrow"),
            mask = Builtin("UIMask"),
        };
    }
}
#endif
