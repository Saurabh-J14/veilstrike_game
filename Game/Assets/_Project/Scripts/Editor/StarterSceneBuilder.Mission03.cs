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
    /// Mission 3 - THE INFORMANT (scene M03_MountainBase), Hollow Peak at 02:15, snow on the ground.
    ///   You start in the pine woods south of the base. The base is fenced (64 x 62 m):
    ///     - south: main gate (locked sliding gate, hack its panel), boom barrier and booth outside
    ///     - west: a cut in the fence half-way along, hidden by bushes - the quiet way in
    ///     - four watchtowers with sweeping searchlights: stand in a beam and the base is alerted
    ///     - barracks, motor pool, command post, generator
    ///     - north wing: CELL BLOCK B - concrete building, steel door with a keypad (code 2086 from the Mission 2
    ///       terminal, or hack it), a corridor, a guard office and three barred cells. Kestrel kneels in the middle one.
    ///     - rear gate in the north fence (release panel inside) to the helicopter landing zone in the clearing.
    /// Objectives match Mission_m03: obj_1 infiltrate, obj_2 open cell block B, obj_3 free Kestrel, obj_4 escort him
    /// to extraction (he must be with you; if he dies the mission fails), bonus_stealth.
    /// </summary>
    public static partial class StarterSceneBuilder
    {
        const string M03 = "M03_MountainBase";

        static string BuildMission03(MissionDatabase db)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---- night: cold moonlight, dark blue haze; the base lights do the rest
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.72f, 0.95f);
            moon.intensity = 0.42f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.75f;
            moon.transform.rotation = Quaternion.Euler(38f, -30f, 0f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.2f, 0.3f);
            RenderSettings.ambientEquatorColor = new Color(0.11f, 0.13f, 0.18f);
            RenderSettings.ambientGroundColor = new Color(0.07f, 0.07f, 0.09f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.07f, 0.09f, 0.14f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 25f;
            RenderSettings.fogEndDistance = 190f;

            CreateBootstrap(db, "m03");

            var mConcrete = Mat("M_Concrete_Cold", new Color(0.5f, 0.51f, 0.52f));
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

            // ---- snowy mountain terrain, packed-snow roads
            var env = new GameObject("Environment").transform;
            TerrainBuilder.Build(env, new TerrainBuilder.Settings
            {
                size = 760f, height = 170f, flatHalf = 85f, flatCenter = new Vector2(0, 8), seed = 31, name = M03, snow = true,
                dirt = new[] { new Rect(-3.5f, -88, 7, 128), new Rect(-30, 23, 60, 5), new Rect(17, 56, 6, 30), new Rect(6, 8, 18, 30) },
            });

            // ---- perimeter fence: main gate (south), fence cut (west), rear gate (north)
            CampBuilder.Fence(env, new Vector3(-32, 0, 0), new Vector3(-4.4f, 0, 0), "Fence_S_West");
            CampBuilder.Fence(env, new Vector3(4.4f, 0, 0), new Vector3(32, 0, 0), "Fence_S_East");
            CampBuilder.Fence(env, new Vector3(32, 0, 0), new Vector3(32, 0, 62), "Fence_E");
            CampBuilder.Fence(env, new Vector3(32, 0, 62), new Vector3(24.4f, 0, 62), "Fence_N_East");
            CampBuilder.Fence(env, new Vector3(15.6f, 0, 62), new Vector3(-32, 0, 62), "Fence_N_West");
            CampBuilder.Fence(env, new Vector3(-32, 0, 62), new Vector3(-32, 0, 26.6f), "Fence_W_North");
            CampBuilder.Fence(env, new Vector3(-32, 0, 24f), new Vector3(-32, 0, 0), "Fence_W_South");   // gap = the cut
            foreach (var (x, z, s) in new[] { (-34.5f, 22.4f, 1.3f), (-35f, 28.4f, 1.1f), (-36.5f, 25.6f, 0.9f) })
                CampBuilder.Place("Bush", env, new Vector3(x, 0, z), x * 13f, s, CampBuilder.Col.None);
            CampBuilder.Place("Rock", env, new Vector3(-38f, 0, 21f), 40f, 1.6f);

            // main gate outside: boom barrier + booth; road lamps
            if (!BoomBarrier(env, new Vector3(1.2f, 0, -4f), 0))
                CampBuilder.Place("GateBarrier", env, new Vector3(1.6f, 0, -4f), 0, 1, CampBuilder.Col.Box);
            CampBuilder.PlaceFacing("GuardBooth", env, new Vector3(7.4f, 0, -3.6f), Vector3.left, 1, CampBuilder.Col.Box, "Bridge");

            // ---- watchtowers with searchlights at the corners
            foreach (var (x, z) in new[] { (-28f, 4f), (28f, 4f), (-28f, 58f), (28f, 58f) })
            {
                MeshyArt.DressProp(Box($"Watchtower_{x}_{z}", env, new Vector3(x, 3, z), new Vector3(3, 6, 3), mMetal), "Watchtower", "Buildings");
                SearchlightTower(new Vector3(x, 6.1f, z), new Vector3(0, 0, 30) - new Vector3(x, 0, z));
            }

            // ---- inside: barracks, motor pool, command post, stores
            MeshyArt.DressProp(Box("Barracks", env, new Vector3(-20, 1.5f, 14), new Vector3(8, 3, 10), mConcrete), "Barracks", "Buildings");
            MeshyArt.DressProp(Box("Barracks_2", env, new Vector3(-20, 1.5f, 34), new Vector3(8, 3, 10), mConcrete), "Barracks", "Buildings");
            CampBuilder.Place("CommandPost", env, new Vector3(19, 0, 31), 0, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("Truck", env, new Vector3(12, 0, 13), 90);
            CampBuilder.Place("Truck", env, new Vector3(12, 0, 20.5f), 90);
            CampBuilder.Place("Container", env, new Vector3(25, 0, 10), 0, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("Container", env, new Vector3(-25, 0, 47), 90, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("Container", env, new Vector3(25, 0, 47), 0, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("Generator", env, new Vector3(-13, 0, 46), 0);
            CampBuilder.Place("BarrelGroup", env, new Vector3(-13, 0, 49.5f), 30);
            CampBuilder.Place("BarrelGroup", env, new Vector3(26, 0, 22), 0);
            CampBuilder.Place("Tent", env, new Vector3(-9, 0, 24), 90);
            CampBuilder.Place("WaterTower", env, new Vector3(-24, 0, 56), 0, 1, CampBuilder.Col.Trunk);
            CampBuilder.Place("SandbagWall", env, new Vector3(-7, 0, 4.5f), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(7.5f, 0, 4.5f), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(-6.5f, 0, 36.5f), 0);
            foreach (var (x, z, yaw) in new[] { (-5.5f, -6f, 0f), (5.5f, 6f, 180f), (-5f, 30f, 0f), (5f, 37f, 180f), (14f, 40f, 90f),
                                                 (-15f, 25f, 0f), (20f, 56f, 180f), (22f, 70f, 90f) })
                LitLamp(env, new Vector3(x, 0, z), yaw);

            // ---- cell block B
            BuildCellBlock(env, mConcrete, mFloor, mDoor, out var cellDoor);

            // ---- woods, rocks and bushes outside the fence (clear of the road, the start and the landing zone)
            Random.InitState(7331);
            int trees = 0;
            for (int tries = 0; tries < 700 && trees < 110; tries++)
            {
                var pt = new Vector3(Random.Range(-82f, 82f), 0, Random.Range(-82f, 92f));
                bool baseArea = pt.x > -40 && pt.x < 40 && pt.z > -12 && pt.z < 70;
                bool road = Mathf.Abs(pt.x) < 8f && pt.z < 0;
                bool start = (new Vector2(pt.x, pt.z) - new Vector2(0, -74)).magnitude < 10;
                bool lz = (new Vector2(pt.x, pt.z) - new Vector2(26, 82)).magnitude < 16 || (pt.x > 14 && pt.x < 28 && pt.z > 60 && pt.z < 84);
                if (baseArea || road || start || lz) continue;
                string kind = Random.value < 0.55f ? "PineTree" : "PineTree_B";
                if (!CampBuilder.Place(kind, env, pt, Random.Range(0f, 360f), Random.Range(0.9f, 1.5f), CampBuilder.Col.Trunk)) continue;
                trees++;
                if (Random.value < 0.35f)
                    CampBuilder.Place("Bush", env, pt + new Vector3(Random.Range(-2.5f, 2.5f), 0, Random.Range(-2.5f, 2.5f)),
                                      Random.Range(0f, 360f), Random.Range(0.7f, 1.2f), CampBuilder.Col.None);
            }
            foreach (var (x, z, s) in new[] { (-14f, -58f, 2.4f), (16f, -44f, 2f), (-34f, -30f, 2.6f), (40f, 14f, 2.2f), (-46f, 40f, 2.8f), (38f, 64f, 1.8f) })
                CampBuilder.Place("Rock", env, new Vector3(x, 0, z), x * 7f, s);

            // ---- supplies
            var supplies = new GameObject("Supplies").transform;
            // insertion cache behind the rock on the approach
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-15.8f, 0, -60.4f), wPistol, 24, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Bandage, 2, new Vector3(-16.4f, 0, -61.6f));
            CampBuilder.Gear(supplies, GearSlot.Vest, 1, new Vector3(-12.6f, 0, -61f));
            CampBuilder.Place("AmmoCrate", env, new Vector3(-36.5f, 0, -27.5f), 70);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(-36.5f, 0.5f, -27.5f), wSniper, wSniper ? wSniper.startingReserve : 15, height: 0.25f);
            CampBuilder.Gear(supplies, GearSlot.Helmet, 1, new Vector3(9.5f, 0, -5.5f));
            // inside the base
            CampBuilder.Place("AmmoCrate", env, new Vector3(-15.5f, 0, 21f), 0);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(-15.5f, 0.5f, 21f), wSmg, wSmg ? wSmg.startingReserve : 60, height: 0.25f);
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-14f, 0, 20.4f), wSmg, 60, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Gear(supplies, GearSlot.Vest, 2, new Vector3(14.6f, 0, 26.4f));
            CampBuilder.Place("AmmoCrate", env, new Vector3(24f, 0, 25.6f), 90);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(24f, 0.5f, 25.6f), wCarbine, wCarbine ? wCarbine.startingReserve : 90, height: 0.25f);
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-22.5f, 0, 21.2f));
            // the guard office in the cell block: medkits for the way out
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-7.6f, 0, 47.4f));
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-6.6f, 0, 48.4f));
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-5.8f, 0, 46.2f), wRifle, 60, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Gear(supplies, GearSlot.Helmet, 2, new Vector3(-8f, 0, 45.6f));

            // ---- NavMesh (gates and the cell block door are carving obstacles outside the Environment)
            var surface = env.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            string navPath = $"{ScenesDir}/{M03}_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            // ---- objectives (ids match Mission_m03)
            Trigger("Obj1_Infiltrate", "obj_1", ObjectiveType.ReachLocation, new Vector3(0, 2, 31), new Vector3(62, 4, 60), null);
            var mainGate = SlidingGate("MainGate", new Vector3(0, 0, 0.3f), 0, slide: -8.8f, width: 8.8f);
            AccessPanelAt("MainGatePanel", new Vector3(-5.6f, 0, -1.6f), Vector3.back, mainGate, "MAIN GATE", code: "5530", bypassSeconds: 12f);
            AccessPanelAt("CellBlockPanel", new Vector3(-1.75f, 0, 39.5f), Vector3.back, cellDoor, "CELL BLOCK B",
                          code: "2086", intelId: "intel_cell_code", objectiveId: "obj_2", bypassSeconds: 16f);
            var rearGate = SlidingGate("RearGate", new Vector3(20, 0, 61.7f), 0, slide: -8.8f, width: 8.8f);
            AccessPanelAt("RearGatePanel", new Vector3(26f, 0, 60.2f), Vector3.back, rearGate, "REAR GATE");

            // Kestrel, on his knees in the middle cell, facing the bars
            var kestrel = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            kestrel.name = "Kestrel";
            kestrel.transform.SetPositionAndRotation(new Vector3(2.05f, 1f, 47.2f), Quaternion.Euler(0, 180, 0));
            var kAgent = kestrel.AddComponent<NavMeshAgent>();
            kAgent.baseOffset = 1f;
            kAgent.radius = 0.35f;
            kAgent.height = 1.8f;
            kAgent.angularSpeed = 420f;
            kAgent.acceleration = 14f;
            kAgent.avoidancePriority = 30;
            var kHealth = kestrel.AddComponent<Health>();
            var hso = new SerializedObject(kHealth);
            hso.FindProperty("maxHealth").floatValue = 70f;       // he's been beaten - he won't take much
            hso.ApplyModifiedPropertiesWithoutUndo();
            MeshyArt.DressPrisoner(kestrel);
            kestrel.AddComponent<Hostage>();

            // extraction: helicopter in the clearing beyond the rear gate
            var extract = Trigger("Obj4_ExtractLZ", "obj_4", ObjectiveType.Extract, new Vector3(26, 1.5f, 82), new Vector3(9, 3, 9), null);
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
            MeshyArt.DressExtraction(extract, new Vector3(26, padTop, 82), new Vector3(-0.3f, 0f, -1f).normalized, Sfx("Helicopter_Loop"));
            foreach (var (x, z) in new[] { (21f, 77f), (31f, 77f), (21f, 87f), (31f, 87f) })   // landing lights
            {
                var l = new GameObject("LZ_Light").AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.4f, 1f, 0.5f);
                l.range = 5f;
                l.intensity = 2f;
                l.transform.position = new Vector3(x, 0.4f, z);
            }

            // ---- minimap (helicopter hidden: it only appears when called)
            var heli = GameObject.Find("ExtractionHelicopter");
            if (heli) heli.SetActive(false);
            MapBaker.Bake(M03, new Vector2(-90, -85), new Vector2(180, 180), "Hollow Peak");
            if (heli) heli.SetActive(true);

            // ---- HQ radio
            var radio = new GameObject("RadioMessages").AddComponent<RadioMessages>();
            radio.lines = new[]
            {
                new RadioMessages.Line { delay = 4f, seconds = 7f, text = "HQ: Supplies behind the big rock on your left. There's a scoped rifle on the west slope." },
                new RadioMessages.Line { delay = 8f, seconds = 7f, text = "HQ: Watch the searchlights on the towers - if a beam holds on you, the whole base wakes up." },
                new RadioMessages.Line { delay = 9f, seconds = 7f, text = "HQ: The west fence has been cut half-way along. That's your quiet way in." },
                new RadioMessages.Line { delay = 9f, seconds = 7f, text = "HQ: Once Kestrel is out, leave by the north gate. The helicopter will land in the clearing." },
            };

            // ---- player, with falling snow around them
            var player = BuildPlayer(db, mGun);
            player.transform.position = new Vector3(0, 0, -74);
            var cam = player.GetComponentInChildren<Camera>();
            if (cam)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.05f, 0.07f, 0.11f);
            }
            Snowfall(player.transform);

            // ---- guards
            Guard("Guard_GateOutside", new Vector3(-3, 0, -6.5f), mEnemy, new Vector3(-3, 0, -6.5f), new Vector3(5, 0, -6.5f));
            Guard("Guard_GateInside", new Vector3(-6, 0, 3), mEnemy, new Vector3(-6, 0, 3), new Vector3(6, 0, 3));
            Guard("Guard_FenceWest", new Vector3(-29, 0, 8), mEnemy, new Vector3(-29, 0, 8), new Vector3(-29, 0, 54));
            Guard("Guard_FenceEast", new Vector3(29, 0, 54), mEnemy, new Vector3(29, 0, 54), new Vector3(29, 0, 8));
            Guard("Guard_Barracks", new Vector3(-14, 0, 10), mEnemy, new Vector3(-14, 0, 10), new Vector3(-14, 0, 38), new Vector3(-25, 0, 40));
            Guard("Guard_MotorPool", new Vector3(8, 0, 16), mEnemy,
                  new Vector3(8, 0, 16), new Vector3(20, 0, 16), new Vector3(20, 0, 26), new Vector3(8, 0, 26));
            Guard("Guard_CellFront", new Vector3(-6, 0, 37.8f), mEnemy, new Vector3(-6, 0, 37.8f), new Vector3(7, 0, 37.8f));
            Guard("Guard_CellCorridor", new Vector3(-3, 0, 42.4f), mEnemy, new Vector3(-3.5f, 0, 42.4f), new Vector3(7.8f, 0, 42.4f));
            Guard("Guard_North", new Vector3(-20, 0, 55.5f), mEnemy, new Vector3(-20, 0, 55.5f), new Vector3(12, 0, 55.5f));
            Guard("Guard_LZ", new Vector3(18, 0, 70), mEnemy, new Vector3(18, 0, 70), new Vector3(32, 0, 72), new Vector3(26, 0, 92));

            BuildHud(player);
            return Save(scene, M03);
        }

        /// <summary>
        /// Cell block B: an 18.4 x 10.4 m concrete building (x -9.2..9.2, z 40..50.4), steel door in the middle of the
        /// south wall. Inside: a corridor along the south wall, the guard office in the west corner, three barred cells.
        /// The walls are part of the Environment (baked into the NavMesh); the door is a carving obstacle.
        /// </summary>
        static void BuildCellBlock(Transform env, Material concrete, Material floor, Material doorMat, out LockedGate door)
        {
            var root = new GameObject("CellBlockB").transform;
            root.SetParent(env, false);
            const float H = 3.4f, T = 0.4f;
            Box("Floor", root, new Vector3(0, 0.03f, 45.2f), new Vector3(18, 0.06f, 10), floor);
            Box("Wall_S_West", root, new Vector3(-5.05f, H / 2, 40.2f), new Vector3(8.3f, H, T), concrete);
            Box("Wall_S_East", root, new Vector3(5.05f, H / 2, 40.2f), new Vector3(8.3f, H, T), concrete);
            Box("Wall_S_Lintel", root, new Vector3(0, 2.9f, 40.2f), new Vector3(1.8f, 1f, T), concrete);
            Box("Wall_N", root, new Vector3(0, H / 2, 50.2f), new Vector3(18.4f, H, T), concrete);
            Box("Wall_W", root, new Vector3(-9f, H / 2, 45.2f), new Vector3(T, H, 10.4f), concrete);
            Box("Wall_E", root, new Vector3(9f, H / 2, 45.2f), new Vector3(T, H, 10.4f), concrete);
            Box("Roof", root, new Vector3(0, H + 0.12f, 45.2f), new Vector3(19.2f, 0.24f, 11.2f), concrete);
            // cell dividers (office | cell 1 | cell 2 | cell 3), 5 m deep from the bars to the back wall
            foreach (var x in new[] { -4.7f, -0.2f, 4.3f })
                Box($"Divider_{x}", root, new Vector3(x, H / 2, 47.4f), new Vector3(0.2f, H, 5.2f), concrete);

            // barred fronts at z = 44.8, doorway in the middle of each; Kestrel's (middle) door stands open
            float barZ = 44.8f;
            foreach (var cx in new[] { -2.45f, 2.05f, 6.55f })
            {
                bool open = Mathf.Approximately(cx, 2.05f);
                CampBuilder.Place("CellFront", root, new Vector3(cx, 0.06f, barZ), 0, 1, CampBuilder.Col.None, "Prison");
                // the NavMesh keeps 0.5 m from walls: the open cell needs a wider walkable gap than its 1 m doorway
                float gap = open ? 0.85f : 0.5f, len = 2.25f - gap;
                Invisible($"Bars_{cx}_L", root, new Vector3(cx - gap - len / 2f, 1.35f, barZ), new Vector3(len, 2.7f, 0.15f));
                Invisible($"Bars_{cx}_R", root, new Vector3(cx + gap + len / 2f, 1.35f, barZ), new Vector3(len, 2.7f, 0.15f));
                if (open)   // swung into the cell
                    CampBuilder.Place("CellDoor", root, new Vector3(cx - 0.5f, 0.06f, barZ + 0.55f), 90, 1, CampBuilder.Col.None, "Prison");
                else
                {
                    CampBuilder.Place("CellDoor", root, new Vector3(cx, 0.06f, barZ), 0, 1, CampBuilder.Col.None, "Prison");
                    Invisible($"CellDoor_{cx}", root, new Vector3(cx, 1.1f, barZ), new Vector3(1f, 2.2f, 0.12f));
                }
                CampBuilder.Place("Bunk", root, new Vector3(cx + (open ? 0.9f : 0f), 0.06f, 49.4f), 0, 1, CampBuilder.Col.Box, "Prison");
                var lamp = new GameObject("CellLight").AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.color = new Color(1f, 0.82f, 0.6f);
                lamp.range = 5f;
                lamp.intensity = open ? 0.9f : 0.5f;
                lamp.transform.SetParent(root, false);
                lamp.transform.position = new Vector3(cx, 3f, 47.6f);
            }
            // guard office: desk, monitors, locker
            CampBuilder.PlaceFacing("Terminal", root, new Vector3(-6.8f, 0.06f, 49.3f), Vector3.back, 1, CampBuilder.Col.Box, "Bridge");
            Box("Locker", root, new Vector3(-8.45f, 1f, 46f), new Vector3(0.5f, 2f, 0.9f), Mat("M_Locker", new Color(0.24f, 0.3f, 0.27f)));
            // corridor lights: cold strip lights, red light over the door outside
            foreach (var x in new[] { -5.5f, 0f, 5.5f })
            {
                var l = new GameObject("CorridorLight").AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.8f, 0.9f, 1f);
                l.range = 6.5f;
                l.intensity = 1.3f;
                l.transform.SetParent(root, false);
                l.transform.position = new Vector3(x, 3.05f, 42.6f);
            }
            var doorLight = new GameObject("DoorLight").AddComponent<Light>();
            doorLight.type = LightType.Point;
            doorLight.color = new Color(1f, 0.2f, 0.12f);
            doorLight.range = 6f;
            doorLight.intensity = 2f;
            doorLight.transform.SetParent(root, false);
            doorLight.transform.position = new Vector3(0, 3.0f, 39.4f);

            door = SecurityDoorAt("CellBlockDoor", new Vector3(0, 0.06f, 40.5f), 0, doorMat);
        }

        /// <summary>Steel security door (Prison/SecurityDoor) that slides 1.9 m along +X behind the wall when unlocked.</summary>
        static LockedGate SecurityDoorAt(string name, Vector3 pos, float yaw, Material fallback)
        {
            var root = new GameObject(name).transform;
            root.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            var gate = root.gameObject.AddComponent<LockedGate>();
            var leaf = CampBuilder.Place("SecurityDoor", root, pos, yaw, 1, CampBuilder.Col.Box, "Prison");
            if (!leaf)
            {
                leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leaf.name = "SecurityDoor_Placeholder";
                leaf.transform.SetParent(root, false);
                leaf.transform.localPosition = new Vector3(0, 1.15f, 0);
                leaf.transform.localScale = new Vector3(1.75f, 2.3f, 0.1f);
                leaf.GetComponent<Renderer>().sharedMaterial = fallback;
            }
            foreach (var t in leaf.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            var bc = leaf.GetComponent<BoxCollider>();
            var obstacle = leaf.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = bc ? bc.center : Vector3.zero;
            obstacle.size = bc ? bc.size : Vector3.one;
            obstacle.carving = true;
            obstacle.carveOnlyStationary = false;
            gate.leaf = leaf.transform;
            gate.openOffset = new Vector3(1.9f, 0, 0);
            gate.openSeconds = 2.2f;
            return gate;
        }

        /// <summary>Searchlight on a tower top, sweeping across <paramref name="face"/>.</summary>
        static void SearchlightTower(Vector3 pos, Vector3 face, AccessPanel panel = null)
        {
            face.y = 0;
            var pivot = new GameObject("Searchlight").transform;
            pivot.position = pos;
            var model = CampBuilder.PlaceFacing("Searchlight", pivot, pos, Vector3.forward, 1.3f, CampBuilder.Col.None, "Prison");
            if (model) foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            var beam = new GameObject("Beam").AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.color = new Color(1f, 0.96f, 0.85f);
            beam.range = 48f;
            beam.spotAngle = 18f;
            beam.innerSpotAngle = 10f;
            beam.intensity = 9f;
            beam.shadows = LightShadows.None;
            beam.transform.SetParent(pivot, false);
            beam.transform.localPosition = new Vector3(0, 0.72f, 0.45f);
            var sl = pivot.gameObject.AddComponent<Searchlight>();
            sl.head = pivot;
            sl.beam = beam;
            sl.centerYaw = Quaternion.LookRotation(face.normalized).eulerAngles.y;
            sl.sweepAngle = 48f;
            sl.sweepSeconds = Random.Range(8f, 11f);
            sl.pitch = 16f;
            sl.controlPanel = panel;
        }

        /// <summary>Lamp post with a real light (sodium orange) - the base is lit at night.</summary>
        static void LitLamp(Transform env, Vector3 pos, float yaw)
        {
            var lamp = CampBuilder.Place("LampPost", env, pos, yaw, 1, CampBuilder.Col.Trunk);
            var l = new GameObject("LampLight").AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.72f, 0.42f);
            l.range = 15f;
            l.intensity = 2.2f;
            l.shadows = LightShadows.None;
            l.transform.position = pos + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 5.7f, -0.9f);
            if (lamp) l.transform.SetParent(lamp.transform, true);
        }

        /// <summary>Snow falling in a 50 m box around the player (follows them, particles stay in the world).</summary>
        static void Snowfall(Transform player)
        {
            var go = new GameObject("Snowfall");
            go.transform.SetParent(player, false);
            go.transform.localPosition = new Vector3(0, 14f, 0);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 9f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.075f);
            main.startColor = new Color(1f, 1f, 1f, 0.85f);
            main.maxParticles = 2500;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = 260f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(50f, 1f, 50f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);   // a light wind from the west
            vel.y = new ParticleSystem.MinMaxCurve(-1.9f, -1.3f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.4f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Resources/FX/FX_Alpha.mat");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
#endif
