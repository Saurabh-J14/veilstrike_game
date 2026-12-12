#if UNITY_EDITOR
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Veilstrike.Combat;
using Veilstrike.Missions;
using Veilstrike.World;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Mission 5 - BLACK SITE (scene M05_BlackSite), Sorrow Valley at 04:00. Chapter finale.
    ///   Outer fence (96 x 92 m): locked south gate (hack it) or the landslide gap in the east fence.
    ///   Perimeter control hut (south-west, inside the outer fence): its panel opens the inner blast gate and kills the
    ///   four tower searchlights and five cameras.
    ///   Inner compound (concrete walls, 52 x 46 m): HQ, barracks, radar, the Grey Hand helipad and the VAULT. The vault
    ///   is keyed to the commander - kill him (black fatigues, maroon helmet, two bodyguards) and it unlocks.
    ///   Lift the warhead: the sirens go off and the whole base comes for you. The helicopter lands on their own pad.
    /// Objectives match Mission_m05: obj_1 perimeter control, obj_2 eliminate the commander, obj_3 recover the warhead,
    /// obj_4 extract.
    /// </summary>
    public static partial class StarterSceneBuilder
    {
        const string M05 = "M05_BlackSite";

        static string BuildMission05(MissionDatabase db)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---- 04:00: cold grey-blue before dawn, low cloud, heavy valley fog
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.6f, 0.68f, 0.85f);
            moon.intensity = 0.38f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.7f;
            moon.transform.rotation = Quaternion.Euler(30f, 140f, 0f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.17f, 0.2f, 0.27f);
            RenderSettings.ambientEquatorColor = new Color(0.12f, 0.13f, 0.16f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.06f, 0.07f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.1f, 0.12f, 0.15f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 20f;
            RenderSettings.fogEndDistance = 170f;

            CreateBootstrap(db, "m05");

            var mConcrete = Mat("M_Concrete_Bunker", new Color(0.42f, 0.42f, 0.41f));
            var mFloor = Mat("M_Floor_Concrete", new Color(0.36f, 0.36f, 0.35f));
            var mMetal = Mat("M_Metal", new Color(0.3f, 0.33f, 0.36f));
            var mEnemy = Mat("M_Enemy", new Color(0.55f, 0.15f, 0.12f));
            var mGun = Mat("M_Gun", new Color(0.12f, 0.12f, 0.13f));
            var mExtract = Mat("M_Extract", new Color(0.15f, 0.75f, 0.3f));
            var mDoor = Mat("M_SecurityDoor", new Color(0.3f, 0.32f, 0.31f));

            var wPistol = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_pistol_sd.asset");
            var wRifle = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_rifle.asset");
            var wSmg = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_smg.asset");
            var wSniper = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_sniper.asset");
            var wCarbine = MeshyArt.EnsureWeapon("wpn_carbine");
            guardRifle = wRifle;

            // ---- valley terrain, gravel roads
            var env = new GameObject("Environment").transform;
            TerrainBuilder.Build(env, new TerrainBuilder.Settings
            {
                size = 760f, height = 190f, flatHalf = 90f, flatCenter = new Vector2(0, 30), seed = 55, name = M05,
                dirt = new[] { new Rect(-3.5f, -90, 7, 132), new Rect(-26, 40, 52, 46), new Rect(-40, 12, 40, 6), new Rect(-4, 14, 8, 26) },
            });

            // ---- outer fence: south gate, landslide gap in the east fence (z 30..36)
            CampBuilder.Fence(env, new Vector3(-48, 0, 0), new Vector3(-4.4f, 0, 0), "Fence_S_West");
            CampBuilder.Fence(env, new Vector3(4.4f, 0, 0), new Vector3(48, 0, 0), "Fence_S_East");
            CampBuilder.Fence(env, new Vector3(48, 0, 0), new Vector3(48, 0, 30), "Fence_E_South");
            CampBuilder.Fence(env, new Vector3(48, 0, 36), new Vector3(48, 0, 92), "Fence_E_North");
            CampBuilder.Fence(env, new Vector3(48, 0, 92), new Vector3(-48, 0, 92), "Fence_N");
            CampBuilder.Fence(env, new Vector3(-48, 0, 92), new Vector3(-48, 0, 0), "Fence_W");
            foreach (var (x, z, s) in new[] { (50f, 28.5f, 2.2f), (51.5f, 37.5f, 2.6f), (46f, 38.6f, 1.4f), (53f, 33f, 1.2f), (45.5f, 27.6f, 1.1f) })
                CampBuilder.Place("Rock", env, new Vector3(x, 0, z), x * 9f, s);
            if (!BoomBarrier(env, new Vector3(1.2f, 0, -4f), 0))
                CampBuilder.Place("GateBarrier", env, new Vector3(1.6f, 0, -4f), 0, 1, CampBuilder.Col.Box);
            CampBuilder.PlaceFacing("GuardBooth", env, new Vector3(7.4f, 0, -3.6f), Vector3.left, 1, CampBuilder.Col.Box, "Bridge");
            foreach (var (x, z) in new[] { (-9f, -8f), (10f, -10f), (-30f, -6f), (30f, -4f) })
                CampBuilder.PlaceFacing("RadSign", env, new Vector3(x, 0, z), Vector3.back, 1, CampBuilder.Col.None, "BlackSite");

            // ---- inner compound walls (gate gap at x -4.4..4.4 on the south wall)
            var walls = new GameObject("InnerWalls").transform;
            walls.SetParent(env, false);
            const float WH = 3.6f;
            foreach (var (n, c, sz) in new[] {
                ("Wall_S_West", new Vector3(-15.2f, WH / 2, 40), new Vector3(21.6f, WH, 0.6f)),
                ("Wall_S_East", new Vector3(15.2f, WH / 2, 40), new Vector3(21.6f, WH, 0.6f)),
                ("Wall_N", new Vector3(0, WH / 2, 86), new Vector3(52.6f, WH, 0.6f)),
                ("Wall_W", new Vector3(-26, WH / 2, 63), new Vector3(0.6f, WH, 46)),
                ("Wall_E", new Vector3(26, WH / 2, 63), new Vector3(0.6f, WH, 46)) })
                MeshyArt.DressWall(Box(n, walls, c, sz, mConcrete));
            foreach (var x in new[] { -4.75f, 4.75f })
                MeshyArt.DressWall(Box($"GatePillar_{x}", walls, new Vector3(x, 2.1f, 40), new Vector3(0.9f, 4.2f, 1.2f), mConcrete));

            // ---- towers with searchlights at the outer corners (wired to perimeter control below)
            var towerSpots = new[] { (-44f, 4f), (44f, 4f), (-44f, 88f), (44f, 88f) };
            foreach (var (x, z) in towerSpots)
                MeshyArt.DressProp(Box($"Watchtower_{x}_{z}", env, new Vector3(x, 3, z), new Vector3(3, 6, 3), mMetal), "Watchtower", "Buildings");

            // ---- outer area: motor pool, stores
            CampBuilder.Place("Truck", env, new Vector3(14, 0, 14), 90);
            CampBuilder.Place("Truck", env, new Vector3(14, 0, 21.5f), 90);
            CampBuilder.Place("Truck", env, new Vector3(-14, 0, 30), 0);
            foreach (var (x, z, yaw) in new[] { (30f, 12f, 0f), (33f, 16f, 90f), (-20f, 6f, 0f), (36f, 62f, 90f), (-36f, 70f, 0f) })
                CampBuilder.Place("Container", env, new Vector3(x, 0, z), yaw, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("BarrelGroup", env, new Vector3(24, 0, 28), 0);
            CampBuilder.Place("BarrelGroup", env, new Vector3(-40, 0, 40), 60);
            CampBuilder.Place("SandbagWall", env, new Vector3(-7.5f, 0, 36.5f), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(7.5f, 0, 36.5f), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(-6, 0, 4.5f), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(6, 0, 4.5f), 0);
            CampBuilder.Place("Tent", env, new Vector3(34, 0, 46), 0);
            CampBuilder.Place("Tent", env, new Vector3(34, 0, 76), 0);
            CampBuilder.Place("WaterTower", env, new Vector3(-38, 0, 56), 0, 1, CampBuilder.Col.Trunk);
            foreach (var (x, z, yaw) in new[] { (-5.5f, -6f, 0f), (5.5f, 6f, 180f), (-6f, 34f, 0f), (6f, 34f, 0f), (20f, 25f, 90f), (-25f, 25f, 0f),
                                                 (-10f, 50f, 0f), (12f, 64f, 180f), (-3f, 70f, 0f), (36f, 30f, 90f) })
                LitLamp(env, new Vector3(x, 0, z), yaw);

            // ---- inside the compound: HQ, barracks, radar, generator, their helipad (our extraction)
            CampBuilder.Place("CommandPost", env, new Vector3(-15, 0, 55), 0, 1, CampBuilder.Col.Box, "Bridge");
            MeshyArt.DressProp(Box("Barracks", env, new Vector3(14, 1.5f, 50), new Vector3(8, 3, 10), mConcrete), "Barracks", "Buildings");
            MeshyArt.DressProp(Box("RadarDish", env, new Vector3(19, 2.5f, 81), new Vector3(5, 5, 5), mMetal), "RadarDish", "Buildings");
            CampBuilder.Place("Generator", env, new Vector3(-21.5f, 0, 47), 90);
            CampBuilder.Place("BarrelGroup", env, new Vector3(-21.5f, 0, 50.5f), 0);
            foreach (var (x, z) in new[] { (2f, 48f), (-4f, 60f), (6f, 80f), (-21f, 64f) })
                CampBuilder.Place("Crate", env, new Vector3(x, 0, z), x * 13f, 1, CampBuilder.Col.Box, "Props");

            // ---- perimeter control hut (south-west), the vault bunker (north-west of the compound)
            var hutPos = new Vector3(-34f, 0, 16f);
            BuildPerimeterHut(env, hutPos, mConcrete, mFloor);
            BuildVault(env, mConcrete, mFloor, mDoor, out var vaultDoor);

            // ---- woods and rocks outside the fence
            Random.InitState(5505);
            int trees = 0;
            for (int tries = 0; tries < 700 && trees < 110; tries++)
            {
                var pt = new Vector3(Random.Range(-85f, 85f), 0, Random.Range(-85f, 120f));
                bool site = pt.x > -56 && pt.x < 56 && pt.z > -12 && pt.z < 100;
                bool road = Mathf.Abs(pt.x) < 8f && pt.z < 0;
                bool start = (new Vector2(pt.x, pt.z) - new Vector2(0, -70)).magnitude < 10;
                if (site || road || start) continue;
                string kind = Random.value < 0.6f ? "PineTree" : "PineTree_B";
                if (!CampBuilder.Place(kind, env, pt, Random.Range(0f, 360f), Random.Range(0.9f, 1.5f), CampBuilder.Col.Trunk)) continue;
                trees++;
                if (Random.value < 0.35f)
                    CampBuilder.Place("Bush", env, pt + new Vector3(Random.Range(-2.5f, 2.5f), 0, Random.Range(-2.5f, 2.5f)),
                                      Random.Range(0f, 360f), Random.Range(0.7f, 1.2f), CampBuilder.Col.None);
            }
            foreach (var (x, z, s) in new[] { (-14f, -56f, 2.4f), (18f, -40f, 2f), (-60f, -20f, 2.8f), (64f, 20f, 2.4f), (-62f, 60f, 2.6f) })
                CampBuilder.Place("Rock", env, new Vector3(x, 0, z), x * 7f, s);

            // ---- supplies
            var supplies = new GameObject("Supplies").transform;
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-15.8f, 0, -58.4f), wPistol, 24, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Bandage, 2, new Vector3(-16.4f, 0, -59.6f));
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-12.6f, 0, -59f));
            CampBuilder.Gear(supplies, GearSlot.Vest, 2, new Vector3(-13.8f, 0, -60.2f));
            CampBuilder.Place("AmmoCrate", env, new Vector3(-58.5f, 0, -18.5f), 70);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(-58.5f, 0.5f, -18.5f), wSniper, wSniper ? wSniper.startingReserve : 15, height: 0.25f);
            CampBuilder.Gear(supplies, GearSlot.Helmet, 2, new Vector3(9.6f, 0, -5.5f));
            CampBuilder.Place("AmmoCrate", env, new Vector3(28f, 0, 20f), 0);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(28f, 0.5f, 20f), wCarbine, wCarbine ? wCarbine.startingReserve : 90, height: 0.25f);
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(29.4f, 0, 20.6f), wCarbine, 60, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-32.4f, 0, 17.4f));                // in the hut
            CampBuilder.Place("AmmoCrate", env, new Vector3(9f, 0, 57f), 90);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(9f, 0.5f, 57f), wSmg, wSmg ? wSmg.startingReserve : 60, height: 0.25f);
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-20f, 0, 60f));
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-6.2f, 0, 79.5f));                  // in the vault
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-14.5f, 0, 79.5f), wRifle, 90, modelFile: "AmmoBox", height: 0.15f);

            // ---- NavMesh (the gates and the vault door are carving obstacles outside the Environment)
            var surface = env.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            string navPath = $"{ScenesDir}/{M05}_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            // ---- gates, perimeter control (obj_1)
            var outerGate = SlidingGate("OuterGate", new Vector3(0, 0, 0.3f), 0, slide: -8.8f, width: 8.8f);
            AccessPanelAt("OuterGatePanel", new Vector3(-5.6f, 0, -1.6f), Vector3.back, outerGate, "OUTER GATE", code: "9314", bypassSeconds: 12f);
            var innerGate = SlidingGate("InnerGate", new Vector3(0, 0, 40.3f), 0, slide: -8.8f, width: 8.8f);
            var perimeter = AccessPanelAt("PerimeterControlPanel", hutPos + new Vector3(-2.2f, 0, 0), Vector3.right, innerGate,
                                          "PERIMETER CONTROL", code: "6602", objectiveId: "obj_1", bypassSeconds: 18f);
            foreach (var (x, z) in towerSpots)
                SearchlightTower(new Vector3(x, 6.1f, z), new Vector3(0, 0, 46) - new Vector3(x, 0, z), perimeter);
            foreach (var (x, z, fx, fz) in new[] { (-22f, 37f, 0.3f, -1f), (22f, 37f, -0.3f, -1f), (-29.5f, 64f, -1f, 0f), (29.5f, 64f, 1f, 0f),
                                                   (0f, 66f, -1f, 0.5f) })
                YardCamera(env, new Vector3(x, 0, z), new Vector3(fx, 0, fz), perimeter);

            // ---- the commander (obj_2) and his bodyguards; the vault opens when he dies
            var commander = GuardAt("Commander", "Commander", new Vector3(-13, 0, 62), mEnemy,
                                    new Vector3(-13, 0, 62), new Vector3(-10, 0, 69.5f), new Vector3(6, 0, 70), new Vector3(8, 0, 60), new Vector3(-6, 0, 52));
            var cHealth = commander.GetComponent<Health>();
            var hso = new SerializedObject(cHealth);
            hso.FindProperty("maxHealth").floatValue = 180f;   // plate carrier - go for the head
            hso.ApplyModifiedPropertiesWithoutUndo();
            GuardAt("Bodyguard_1", null, new Vector3(-11.5f, 0, 60.5f), mEnemy,
                    new Vector3(-11.5f, 0, 60.5f), new Vector3(-8.5f, 0, 68f), new Vector3(7.5f, 0, 68.5f), new Vector3(9.5f, 0, 58.5f), new Vector3(-4.5f, 0, 50.5f));
            GuardAt("Bodyguard_2", null, new Vector3(-14.5f, 0, 63.5f), mEnemy,
                    new Vector3(-14.5f, 0, 63.5f), new Vector3(-11.5f, 0, 71f), new Vector3(4.5f, 0, 71.5f), new Vector3(6.5f, 0, 61.5f), new Vector3(-7.5f, 0, 53.5f));
            Trigger("Obj2_Commander", "obj_2", ObjectiveType.EliminateTarget, new Vector3(-13, 1, 62), Vector3.one, cHealth);
            var opener = new GameObject("VaultOpensOnCommanderDeath").AddComponent<OpenOnDeath>();
            opener.target = cHealth;
            opener.gate = vaultDoor;

            // ---- the warhead (obj_3): lift it and the base wakes up
            var warhead = Trigger("Obj3_Warhead", "obj_3", ObjectiveType.CollectIntel, new Vector3(-10, 1.5f, 78.4f), new Vector3(3.6f, 3f, 2.6f), null);
            var wModel = CampBuilder.Place("Warhead", warhead.transform, new Vector3(-10, 0.06f, 78.6f), 0, 1, CampBuilder.Col.None, "BlackSite");
            if (!wModel)
            {
                var stub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(stub.GetComponent<Collider>());
                stub.name = "Warhead_Placeholder";
                stub.transform.SetParent(warhead.transform, false);
                stub.transform.SetPositionAndRotation(new Vector3(-10, 0.9f, 78.6f), Quaternion.Euler(0, 0, 90));
                stub.transform.localScale = new Vector3(0.6f, 1.2f, 0.6f);
            }
            var sirens = new GameObject("BaseSirens").AddComponent<AlarmOnObjective>();
            sirens.transform.position = new Vector3(0, 4, 60);
            sirens.objectiveId = "obj_3";
            sirens.siren = Sfx("Siren_Loop");

            // ---- extraction (obj_4) on the Grey Hand's own helipad
            var extract = Trigger("Obj4_ExtractPad", "obj_4", ObjectiveType.Extract, new Vector3(13, 1.5f, 72), new Vector3(9, 3, 9), null);
            var pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "HelipadMarker";
            Object.DestroyImmediate(pad.GetComponent<Collider>());
            pad.transform.SetParent(extract.transform, false);
            pad.transform.localPosition = new Vector3(0, -1.45f, 0);
            pad.transform.localScale = new Vector3(6, 0.05f, 6);
            pad.GetComponent<Renderer>().sharedMaterial = mExtract;
            float padTop = 0.02f;
            var helipad = MeshyArt.SmallModel("Helipad", extract.transform, new Vector3(6.5f, 0.5f, 6.5f), "Buildings");
            if (helipad)
            {
                Object.DestroyImmediate(pad);
                helipad.name = "Helipad";
                var hb = helipad.GetComponentInChildren<Renderer>().bounds;
                foreach (var r in helipad.GetComponentsInChildren<Renderer>()) hb.Encapsulate(r.bounds);
                helipad.transform.position += Vector3.up * (0.01f - hb.min.y);
                hb = helipad.GetComponentInChildren<Renderer>().bounds;
                foreach (var r in helipad.GetComponentsInChildren<Renderer>()) hb.Encapsulate(r.bounds);
                padTop = hb.max.y;
            }
            MeshyArt.DressExtraction(extract, new Vector3(13, padTop, 72), new Vector3(0f, 0f, -1f), Sfx("Helicopter_Loop"));

            // ---- minimap
            var heli = GameObject.Find("ExtractionHelicopter");
            if (heli) heli.SetActive(false);
            MapBaker.Bake(M05, new Vector2(-90, -85), new Vector2(180, 190), "Sorrow Valley");
            if (heli) heli.SetActive(true);

            // ---- HQ radio
            var radio = new GameObject("RadioMessages").AddComponent<RadioMessages>();
            radio.lines = new[]
            {
                new RadioMessages.Line { delay = 4f, seconds = 7f, text = "HQ: Last supply drop is behind the rock on your left. A scoped rifle is up on the west slope." },
                new RadioMessages.Line { delay = 8f, seconds = 7f, text = "HQ: Perimeter control is in the hut in the south-west corner. It runs the inner gate, the searchlights and the cameras." },
                new RadioMessages.Line { delay = 9f, seconds = 7f, text = "HQ: There's a landslide through the east fence, if you'd rather not use the gate." },
                new RadioMessages.Line { delay = 9f, seconds = 7f, text = "HQ: The commander wears black, with a maroon helmet. The vault is keyed to him." },
            };

            // ---- player
            var player = BuildPlayer(db, mGun);
            player.transform.position = new Vector3(0, 0, -70);

            // ---- guards
            Guard("Guard_GateOutside", new Vector3(-3, 0, -6.5f), mEnemy, new Vector3(-3, 0, -6.5f), new Vector3(5, 0, -6.5f));
            Guard("Guard_GateInside", new Vector3(-6, 0, 3), mEnemy, new Vector3(-6, 0, 3), new Vector3(6, 0, 3));
            Guard("Guard_Hut", new Vector3(-29, 0, 12), mEnemy, new Vector3(-29, 0, 12), new Vector3(-29, 0, 21), new Vector3(-40, 0, 22));
            Guard("Guard_MotorPool", new Vector3(10, 0, 10), mEnemy, new Vector3(10, 0, 10), new Vector3(20, 0, 10), new Vector3(20, 0, 26), new Vector3(10, 0, 26));
            Guard("Guard_EastFence", new Vector3(44, 0, 10), mEnemy, new Vector3(44, 0, 10), new Vector3(44, 0, 56));
            Guard("Guard_WestFence", new Vector3(-44, 0, 80), mEnemy, new Vector3(-44, 0, 80), new Vector3(-44, 0, 30));
            Guard("Guard_InnerGate", new Vector3(-6, 0, 37.6f), mEnemy, new Vector3(-6, 0, 37.6f), new Vector3(6, 0, 37.6f));
            Guard("Guard_Ring", new Vector3(-30, 0, 38), mEnemy, new Vector3(-30, 0, 38), new Vector3(-30, 0, 89), new Vector3(30, 0, 89), new Vector3(30, 0, 38));
            Guard("Guard_Barracks", new Vector3(8, 0, 44), mEnemy, new Vector3(8, 0, 44), new Vector3(20, 0, 44), new Vector3(20, 0, 58));
            Guard("Guard_Radar", new Vector3(12, 0, 82), mEnemy, new Vector3(12, 0, 82), new Vector3(23, 0, 76));
            Guard("Guard_VaultDoor", new Vector3(-13, 0, 70.6f), mEnemy, new Vector3(-13, 0, 70.6f), new Vector3(-6.5f, 0, 70.6f));
            Guard("Guard_HQ", new Vector3(-22, 0, 58), mEnemy, new Vector3(-22, 0, 58), new Vector3(-22, 0, 44), new Vector3(-8, 0, 44));

            BuildHud(player);
            return Save(scene, M05);
        }

        /// <summary>Perimeter control hut: 7 x 5 m concrete, door in the east wall, server racks along the west wall.</summary>
        static void BuildPerimeterHut(Transform env, Vector3 c, Material concrete, Material floor)
        {
            var root = new GameObject("PerimeterControlHut").transform;
            root.SetParent(env, false);
            const float H = 3f;
            Box("Floor", root, c + new Vector3(0, 0.03f, 0), new Vector3(6.5f, 0.06f, 4.5f), floor);
            Box("Wall_W", root, c + new Vector3(-3.25f, H / 2, 0), new Vector3(0.5f, H, 5f), concrete);
            Box("Wall_N", root, c + new Vector3(0, H / 2, 2.25f), new Vector3(7f, H, 0.5f), concrete);
            Box("Wall_S", root, c + new Vector3(0, H / 2, -2.25f), new Vector3(7f, H, 0.5f), concrete);
            // east wall with a 1.4 m doorway (the agent's capsule needs ~0.9 m)
            Box("Wall_E_N", root, c + new Vector3(3.25f, H / 2, 1.6f), new Vector3(0.5f, H, 1.8f), concrete);
            Box("Wall_E_S", root, c + new Vector3(3.25f, H / 2, -1.6f), new Vector3(0.5f, H, 1.8f), concrete);
            Box("Lintel", root, c + new Vector3(3.25f, 2.6f, 0), new Vector3(0.5f, 0.8f, 1.4f), concrete);
            Box("Roof", root, c + new Vector3(0, H + 0.12f, 0), new Vector3(7.6f, 0.24f, 5.6f), concrete);
            foreach (var z in new[] { -1.4f, 1.4f })
                CampBuilder.PlaceFacing("ServerRack", root, c + new Vector3(-2.5f, 0.06f, z), Vector3.right, 1, CampBuilder.Col.Box, "BlackSite");
            var l = new GameObject("HutLight").AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.7f, 0.85f, 1f);
            l.range = 6f;
            l.intensity = 1.3f;
            l.transform.SetParent(root, false);
            l.transform.position = c + new Vector3(0, 2.7f, 0);
        }

        /// <summary>Vault bunker: 12 x 9 m (x -16..-4, z 72..81), vault door in the middle of the south wall.</summary>
        static void BuildVault(Transform env, Material concrete, Material floor, Material doorMat, out LockedGate door)
        {
            var root = new GameObject("Vault").transform;
            root.SetParent(env, false);
            const float H = 3.6f, T = 0.6f;
            Box("Floor", root, new Vector3(-10, 0.03f, 76.5f), new Vector3(11.6f, 0.06f, 8.6f), floor);
            Box("Wall_S_West", root, new Vector3(-14.15f, H / 2, 72), new Vector3(4.3f, H, T), concrete);
            Box("Wall_S_East", root, new Vector3(-5.85f, H / 2, 72), new Vector3(4.3f, H, T), concrete);
            Box("Wall_S_Lintel", root, new Vector3(-10, 3.15f, 72), new Vector3(4f, 0.9f, T), concrete);
            Box("Wall_N", root, new Vector3(-10, H / 2, 81), new Vector3(12.6f, H, T), concrete);
            Box("Wall_W", root, new Vector3(-16, H / 2, 76.5f), new Vector3(T, H, 9.6f), concrete);
            Box("Wall_E", root, new Vector3(-4, H / 2, 76.5f), new Vector3(T, H, 9.6f), concrete);
            Box("Roof", root, new Vector3(-10, H + 0.2f, 76.5f), new Vector3(13.4f, 0.4f, 10.4f), concrete);
            foreach (var x in new[] { -15f, -5f })
            {
                CampBuilder.PlaceFacing("ServerRack", root, new Vector3(x, 0.06f, 80f), Vector3.back, 1, CampBuilder.Col.Box, "BlackSite");
                CampBuilder.PlaceFacing("RadSign", root, new Vector3(x + (x < -10 ? 1.4f : -1.4f), 0.06f, 80.4f), Vector3.back, 1, CampBuilder.Col.None, "BlackSite");
            }
            foreach (var (x, col) in new[] { (-13f, new Color(1f, 0.15f, 0.1f)), (-7f, new Color(1f, 0.15f, 0.1f)), (-10f, new Color(0.8f, 0.9f, 1f)) })
            {
                var l = new GameObject("VaultLight").AddComponent<Light>();
                l.type = LightType.Point;
                l.color = col;
                l.range = 6f;
                l.intensity = 1.6f;
                l.transform.SetParent(root, false);
                l.transform.position = new Vector3(x, 3.1f, 77f);
            }
            // vault door: slides 2.8 m east behind the wall when the commander dies
            var dRoot = new GameObject("VaultDoor").transform;
            dRoot.position = new Vector3(-10, 0.06f, 72.1f);
            door = dRoot.gameObject.AddComponent<LockedGate>();
            var leaf = CampBuilder.Place("VaultDoor", dRoot, dRoot.position, 0, 1, CampBuilder.Col.Box, "BlackSite");
            if (!leaf)
            {
                leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leaf.name = "VaultDoor_Placeholder";
                leaf.transform.SetParent(dRoot, false);
                leaf.transform.localPosition = new Vector3(0, 1.3f, 0);
                leaf.transform.localScale = new Vector3(2.6f, 2.6f, 0.45f);
                leaf.GetComponent<Renderer>().sharedMaterial = doorMat;
            }
            foreach (var t in leaf.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            var bc = leaf.GetComponent<BoxCollider>();
            var obstacle = leaf.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = bc ? bc.center : Vector3.zero;
            obstacle.size = bc ? bc.size : Vector3.one;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
            door.leaf = leaf.transform;
            door.openOffset = new Vector3(2.8f, 0, 0);
            door.openSeconds = 3.5f;
        }
    }
}
#endif
