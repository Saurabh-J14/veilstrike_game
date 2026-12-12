#if UNITY_EDITOR
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Veilstrike.Combat;
using Veilstrike.Missions;
using Veilstrike.World;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Mission 6 - DEAD HARBOUR (scene M06_Harbour), Port Kelvane container terminal at 01:30. Chapter 2 opener.
    ///   South: the road in and the port gate (boom barrier, booth). The fence has been cut on the west side (z 10..14).
    ///   Harbour office just inside the gate on the left: the shipping manifest is on the desk (obj_1).
    ///   Container yard (six blocks of 4 x 4 stacks, 1-3 high, five lanes): three containers bound for the Saltreach
    ///   carry red beacons and number plates - tag each one (obj_2, TrackerPoint x3).
    ///   Quay (z 34..62): two gantry cranes on rails loading the MV Saltreach, moored along the quay. Their floodlights sweep
    ///   the yard. Crane control booth between them: code 4471 from Mission 5's intel, or hack it (obj_3). That freezes the
    ///   cranes and switches the floodlights off.
    ///   West jetty: the extraction boat (obj_4).
    /// Objectives match Mission_m06.
    /// </summary>
    public static partial class StarterSceneBuilder
    {
        const string M06 = "M06_Harbour";

        static string BuildMission06(MissionDatabase db)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            const float WaterY = -1.6f, Edge = 62.5f, SeaZ = 122f, SeaHalf = 58f;

            // ---- 01:30: overcast night, sodium-lit port, sea mist
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.63f, 0.8f);
            moon.intensity = 0.32f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.7f;
            moon.transform.rotation = Quaternion.Euler(35f, 200f, 0f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.14f, 0.17f, 0.24f);
            RenderSettings.ambientEquatorColor = new Color(0.12f, 0.12f, 0.14f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.05f, 0.06f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.09f, 0.11f, 0.15f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 25f;
            RenderSettings.fogEndDistance = 190f;

            CreateBootstrap(db, "m06");

            var mConcrete = Mat("M_Concrete_Quay", new Color(0.4f, 0.4f, 0.39f));
            var mAsphalt = Mat("M_Asphalt", new Color(0.13f, 0.13f, 0.14f));
            var mRail = Mat("M_Metal", new Color(0.3f, 0.33f, 0.36f));
            var mEnemy = Mat("M_Enemy", new Color(0.55f, 0.15f, 0.12f));
            var mGun = Mat("M_Gun", new Color(0.12f, 0.12f, 0.13f));
            var mWater = Mat("M_Sea", new Color(0.05f, 0.1f, 0.13f));
            mWater.SetFloat("_Smoothness", 0.95f);
            mWater.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mWater);
            var mPlate = Mat("M_WagonPlate", new Color(0.92f, 0.85f, 0.2f));
            var mFloor = Mat("M_Floor_Concrete", new Color(0.36f, 0.36f, 0.35f));
            var containerMats = new[]
            {
                Mat("M_Container_Red", new Color(0.5f, 0.13f, 0.09f)), Mat("M_Container_Blue", new Color(0.12f, 0.24f, 0.36f)),
                Mat("M_Container_Green", new Color(0.16f, 0.31f, 0.2f)), Mat("M_Container_Grey", new Color(0.42f, 0.43f, 0.43f)),
                Mat("M_Container_Orange", new Color(0.66f, 0.32f, 0.08f)), Mat("M_Container_White", new Color(0.7f, 0.7f, 0.68f)),
            };

            var wPistol = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_pistol_sd.asset");
            var wRifle = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_rifle.asset");
            var wSmg = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_smg.asset");
            var wSniper = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_sniper.asset");
            var wCarbine = MeshyArt.EnsureWeapon("wpn_carbine");
            guardRifle = wRifle;

            // ---- coast: the sea runs east-west along the north edge of the port
            var env = new GameObject("Environment").transform;
            TerrainBuilder.Build(env, new TerrainBuilder.Settings
            {
                size = 760f, height = 120f, flatHalf = 95f, flatCenter = new Vector2(0, -10), seed = 66, name = M06,
                riverHalfWidth = SeaHalf, riverZ = SeaZ, riverDepth = 6f,
                dirt = new[] { new Rect(-3.5f, -110, 7, 66), new Rect(-82, 6, 12, 12) },
            });
            Box("Sea", env, new Vector3(0, WaterY, SeaZ + 20), new Vector3(760, 0.02f, 160), mWater);
            Box("YardPaving", env, new Vector3(0, -0.46f, -4), new Vector3(144, 1, 76), mAsphalt);
            Box("QuayApron", env, new Vector3(0, -0.45f, 48.25f), new Vector3(144, 1, 28.5f), mConcrete);
            Box("QuayWall", env, new Vector3(0, -3.95f, Edge), new Vector3(144, 8, 1), mConcrete);
            foreach (var z in new[] { 44f, 58f })
                Box($"CraneRail_{z}", env, new Vector3(0, 0.07f, z), new Vector3(144, 0.06f, 0.3f), mRail);
            for (int x = -60; x <= 60; x += 6)
                Box($"LaneMark_{x}", env, new Vector3(x, 0.06f, 30f), new Vector3(3f, 0.02f, 0.18f), mPlate);

            // the quay edge: an invisible rail, with a gap onto the jetty; the natural shore beyond the port is walled too
            Invisible("QuayEdge_W", env, new Vector3(-66.8f, 1.2f, Edge + 0.2f), new Vector3(10.4f, 2.4f, 0.4f));
            Invisible("QuayEdge_E", env, new Vector3(5.7f, 1.2f, Edge + 0.2f), new Vector3(128.6f, 2.4f, 0.4f));
            Invisible("Shore_W", env, new Vector3(-226f, 2f, 56f), new Vector3(308f, 6f, 1f));
            Invisible("Shore_E", env, new Vector3(226f, 2f, 56f), new Vector3(308f, 6f, 1f));
            for (int x = -66; x <= 66; x += 11)
                if (x < -63 || x > -57)
                    CampBuilder.Place("Bollard", env, new Vector3(x, 0.05f, Edge - 0.7f), 0, 1, CampBuilder.Col.Box, "Harbour");

            // ---- port fence: gate on the road, cut section in the west fence (z 10..14)
            CampBuilder.Fence(env, new Vector3(-72, 0, -42), new Vector3(-4.4f, 0, -42), "Fence_S_West");
            CampBuilder.Fence(env, new Vector3(4.4f, 0, -42), new Vector3(72, 0, -42), "Fence_S_East");
            CampBuilder.Fence(env, new Vector3(72, 0, -42), new Vector3(72, 0, 58), "Fence_E");
            CampBuilder.Fence(env, new Vector3(-72, 0, 58), new Vector3(-72, 0, 14), "Fence_W_North");
            CampBuilder.Fence(env, new Vector3(-72, 0, 10), new Vector3(-72, 0, -42), "Fence_W_South");
            if (!BoomBarrier(env, new Vector3(1.2f, 0, -46f), 0))
                CampBuilder.Place("GateBarrier", env, new Vector3(1.6f, 0, -46f), 0, 1, CampBuilder.Col.Box);
            CampBuilder.PlaceFacing("GuardBooth", env, new Vector3(7.4f, 0, -45.6f), Vector3.left, 1, CampBuilder.Col.Box, "Bridge");
            foreach (var (x, z, s) in new[] { (-76f, 8f, 1.6f), (-77f, 16.5f, 1.3f), (-80f, 12f, 2f) })
                CampBuilder.Place("Rock", env, new Vector3(x, 0, z), x * 5f, s);

            // ---- harbour office (manifest) and the warehouses
            var officePos = new Vector3(-30f, 0, -32f);
            BuildHarbourOffice(env, officePos, mConcrete, mFloor);
            foreach (var z in new[] { -20f, 14f })
            {
                if (!CampBuilder.PlaceFacing("Warehouse", env, new Vector3(56f, 0, z), Vector3.left, 1, CampBuilder.Col.Box, "Harbour"))
                    Box($"Warehouse_{z}", env, new Vector3(56f, 3.5f, z), new Vector3(16, 7, 30), mConcrete);
            }

            // ---- container yard: 6 blocks x 4 columns x 4 rows, stacked 1-3 high
            var yard = new GameObject("ContainerYard").transform;
            yard.SetParent(env, false);
            float[] blockX = { -58f, -42f, -26f, -10f, 6f, 22f };
            float[] rowZ = { -12f, -5f, 12f, 19f };
            // the three containers bound for the Saltreach: (block, column, row) - always on the outside of a block
            var tagged = new[] { (1, 0, 2, "GTX-114"), (4, 3, 1, "GTX-207"), (5, 0, 3, "GTX-351") };
            Random.InitState(6606);
            for (int b = 0; b < blockX.Length; b++)
                for (int col = 0; col < 4; col++)
                    for (int row = 0; row < rowZ.Length; row++)
                    {
                        bool isTagged = System.Array.Exists(tagged, t => t.Item1 == b && t.Item2 == col && t.Item3 == row);
                        if (!isTagged && Random.value < 0.1f) continue;                       // gaps to hide in
                        int height = isTagged ? 1 : Random.Range(1, 4);
                        var p = new Vector3(blockX[b] + col * 2.6f + 1.3f, 0.05f, rowZ[row]);
                        for (int tier = 0; tier < height; tier++)
                        {
                            var box = CampBuilder.Place("Container", yard, p + Vector3.up * (tier * 2.6f), Random.value < 0.5f ? 0 : 180, 1,
                                                        CampBuilder.Col.Box, "Bridge");
                            if (!box) { Box("Container_Placeholder", yard, p + Vector3.up * (tier * 2.6f + 1.3f), new Vector3(2.45f, 2.6f, 6f), containerMats[0]); continue; }
                            var cm = isTagged ? containerMats[3] : containerMats[Random.Range(0, containerMats.Length)];
                            foreach (var r in box.GetComponentsInChildren<Renderer>())
                            {
                                var mats = r.sharedMaterials;
                                for (int k = 0; k < mats.Length; k++)
                                    if (mats[k] && mats[k].name.Contains("Container")) mats[k] = cm;
                                r.sharedMaterials = mats;
                            }
                        }
                    }
            CampBuilder.Place("Truck", env, new Vector3(-20, 0, 27), 90);
            CampBuilder.Place("Truck", env, new Vector3(30, 0, 26), 270);
            CampBuilder.Place("Truck", env, new Vector3(40, 0, -36), 0);
            foreach (var (x, z, yaw) in new[] { (44f, 32f, 0f), (-50f, 30f, 60f), (36f, -2f, 0f) })
                CampBuilder.Place("BarrelGroup", env, new Vector3(x, 0, z), yaw);
            foreach (var (x, z) in new[] { (-36f, 36f), (-34f, 38f), (46f, 40f), (-6f, -24f), (24f, -26f) })
                CampBuilder.Place("Crate", env, new Vector3(x, 0, z), x * 11f, 1, CampBuilder.Col.Box, "Props");
            foreach (var (x, z, yaw) in new[] { (-5.5f, -44f, 0f), (5.5f, -40f, 180f), (-44.8f, -20f, 0f), (-12.8f, 26f, 0f), (19.2f, -20f, 0f),
                                                 (-28.8f, 4f, 90f), (38f, 4f, 270f), (-30f, 34f, 0f), (40f, 34f, 0f), (-62f, 44f, 0f), (-26f, -40f, 0f) })
                LitLamp(env, new Vector3(x, 0, z), yaw);

            // ---- quay: two gantry cranes and the MV Saltreach alongside
            var craneX = new[] { -8f, 24f };
            foreach (var x in craneX)
            {
                var crane = CampBuilder.PlaceFacing("QuayCrane", env, new Vector3(x, 0.05f, 51f), Vector3.forward, 1, CampBuilder.Col.None, "Harbour");
                if (!crane) Box($"Crane_Placeholder_{x}", env, new Vector3(x, 8, 51), new Vector3(16, 16, 16), mRail);
                foreach (var lx in new[] { -7f, 7f })
                    foreach (var lz in new[] { 44f, 58f })
                    {
                        Invisible($"CraneLeg_{x}_{lx}_{lz}", env, new Vector3(x + lx, 8.8f, lz), new Vector3(1.3f, 17f, 1.3f));
                        Invisible($"CraneBogie_{x}_{lx}_{lz}", env, new Vector3(x + lx, 0.75f, lz), new Vector3(2.3f, 1.5f, 3.7f));
                    }
            }
            var ship = CampBuilder.Place("CargoShip", env, new Vector3(8f, WaterY - 3f, Edge + 8f), 0, 1, CampBuilder.Col.None, "Harbour");
            if (!ship) Box("Ship_Placeholder", env, new Vector3(8f, WaterY + 0.75f, Edge + 8f), new Vector3(84, 7.5f, 13), mRail);
            Invisible("ShipHull_Col", env, new Vector3(8f, WaterY + 0.75f, Edge + 8f), new Vector3(84f, 7.5f, 13f));
            var shipLight = new GameObject("ShipDeckLight").AddComponent<Light>();
            shipLight.type = LightType.Point;
            shipLight.color = new Color(1f, 0.85f, 0.6f);
            shipLight.range = 26f;
            shipLight.intensity = 1.4f;
            shipLight.transform.position = new Vector3(8f, 9f, Edge + 8f);

            // ---- west jetty and the boat out
            float jz = Edge + 6f;
            CampBuilder.Place("Dock", env, new Vector3(-60f, -2.5f, jz), 0, 1, CampBuilder.Col.None, "Bridge");
            Invisible("Dock_Col", env, new Vector3(-60f, -0.1f, jz), new Vector3(3f, 0.4f, 12f));
            Invisible("Dock_Side_W", env, new Vector3(-61.6f, 1.5f, jz), new Vector3(0.2f, 3f, 12f));
            Invisible("Dock_Side_E", env, new Vector3(-58.4f, 1.5f, jz), new Vector3(0.2f, 3f, 12f));
            Invisible("Dock_End", env, new Vector3(-60f, 1.5f, jz + 6.1f), new Vector3(3.4f, 3f, 0.2f));
            var boat = CampBuilder.PlaceFacing("PatrolBoat", env, new Vector3(-56.9f, WaterY - 0.45f, jz + 1f), Vector3.right, 1,
                                               CampBuilder.Col.None, "Bridge");
            if (boat) boat.isStatic = false;

            // ---- supplies
            var supplies = new GameObject("Supplies").transform;
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-6.4f, 0, -92f), wPistol, 24, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Bandage, 2, new Vector3(-7f, 0, -93.2f));
            CampBuilder.Gear(supplies, GearSlot.Vest, 2, new Vector3(-5.2f, 0, -93.6f));
            CampBuilder.Place("AmmoCrate", env, new Vector3(-79f, 0, 4f), 20);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(-79f, 0.5f, 4f), wSmg, wSmg ? wSmg.startingReserve : 60, height: 0.25f);
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-78f, 0, 2.6f), wSmg, 60, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-27.6f, 0, -33.6f));              // in the office
            CampBuilder.Place("AmmoCrate", env, new Vector3(45f, 0, -4f), 90);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(45f, 0.5f, -4f), wCarbine, wCarbine ? wCarbine.startingReserve : 90, height: 0.25f);
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(46.4f, 0, -3.2f), wRifle, 60, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(3.2f, 0, 3.5f));
            CampBuilder.Gear(supplies, GearSlot.Helmet, 2, new Vector3(-45f, 0, 36.5f));
            CampBuilder.Place("AmmoCrate", env, new Vector3(-48f, 0, 40f), 0);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(-48f, 0.5f, 40f), wSniper, wSniper ? wSniper.startingReserve : 15, height: 0.25f);
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-58f, 0, 55f));

            // ---- NavMesh
            var surface = env.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            string navPath = $"{ScenesDir}/{M06}_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            // ---- obj_1: the manifest on the office desk
            var manifest = Trigger("Obj1_Manifest", "obj_1", ObjectiveType.CollectIntel, officePos + new Vector3(-2.2f, 1.5f, 1.2f), new Vector3(2.6f, 2.8f, 2.6f), null);
            var folder = MeshyArt.SmallModel("IntelFolder", manifest.transform, new Vector3(0.5f, 0.3f, 0.5f));
            if (folder)
            {
                folder.name = "Manifest";
                folder.transform.localPosition += new Vector3(0, -0.2f, 0);
                manifest.GetComponent<ObjectiveTrigger>().spinVisual = folder.transform;
            }

            // ---- obj_2: tag the three containers (beacon, plate with the number)
            foreach (var (b, col, row, label) in tagged)
            {
                float side = col == 0 ? -1f : 1f;
                float cx = blockX[b] + col * 2.6f + 1.3f;
                var tp = new GameObject($"Tracker_{label}").transform;
                tp.position = new Vector3(cx + side * 1.9f, 0.05f, rowZ[row]);
                var point = tp.gameObject.AddComponent<TrackerPoint>();
                point.objectiveId = "obj_2";
                point.wagonName = $"CONTAINER {label}";
                var beacon = new GameObject("TrackerBeacon").AddComponent<Light>();
                beacon.type = LightType.Point;
                beacon.color = new Color(1f, 0.1f, 0.05f);
                beacon.range = 3f;
                beacon.intensity = 4f;
                beacon.transform.SetParent(tp, false);
                beacon.transform.position = new Vector3(cx + side * 1.45f, 2.9f, rowZ[row]);
                point.beacon = beacon.gameObject;
                var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plate.name = "ContainerNumberPlate";
                Object.DestroyImmediate(plate.GetComponent<Collider>());
                plate.transform.SetParent(tp, false);
                plate.transform.position = new Vector3(cx + side * 1.27f, 1.9f, rowZ[row]);
                plate.transform.localScale = new Vector3(0.04f, 0.5f, 1.8f);
                plate.GetComponent<Renderer>().sharedMaterial = mPlate;
            }

            // ---- obj_3: crane control (code from Mission 5's notebook, or hack it); freezes the cranes, kills their floodlights
            CampBuilder.PlaceFacing("GuardBooth", env, new Vector3(8f, 0.05f, 38.5f), Vector3.back, 1, CampBuilder.Col.Box, "Bridge");
            var cranePanel = AccessPanelAt("CraneControlPanel", new Vector3(4.6f, 0.05f, 36.6f), Vector3.back, null, "CRANE CONTROL",
                                           code: "4471", intelId: "intel_crane_code", objectiveId: "obj_3", bypassSeconds: 16f);
            foreach (var x in craneX)
            {
                SearchlightTower(new Vector3(x - 7f, 17.6f, 43.2f), new Vector3(-0.3f, 0, -1f), cranePanel);
                SearchlightTower(new Vector3(x + 7f, 17.6f, 43.2f), new Vector3(0.3f, 0, -1f), cranePanel);
            }
            foreach (var (x, z, fx, fz) in new[] { (-36f, -38f, 0.6f, 1f), (-66f, 30f, 1f, 0f), (66f, 0f, -1f, 0.2f) })
                YardCamera(env, new Vector3(x, 0, z), new Vector3(fx, 0, fz), null);

            // ---- obj_4: the boat at the west jetty
            Trigger("Obj4_ExtractBoat", "obj_4", ObjectiveType.Extract, new Vector3(-60f, 1.2f, jz + 3f), new Vector3(3f, 2.5f, 5f), null);

            // ---- sea sound along the quay
            var sea = Sfx("River_Loop");
            if (sea)
                foreach (var x in new[] { -50f, 0f, 50f })
                {
                    var a = new GameObject("SeaSound").AddComponent<AudioSource>();
                    a.transform.position = new Vector3(x, WaterY, Edge + 4f);
                    a.clip = sea;
                    a.loop = true;
                    a.playOnAwake = true;
                    a.spatialBlend = 1f;
                    a.volume = 0.5f;
                    a.minDistance = 8f;
                    a.maxDistance = 45f;
                }

            // ---- minimap
            MapBaker.Bake(M06, new Vector2(-95, -110), new Vector2(190, 190), "Port Kelvane");

            // ---- HQ radio
            var radio = new GameObject("RadioMessages").AddComponent<RadioMessages>();
            radio.lines = new[]
            {
                new RadioMessages.Line { delay = 4f, seconds = 7f, text = "HQ: Supplies by the road on your left. Someone cut the west fence for us - there's an SMG stashed outside it." },
                new RadioMessages.Line { delay = 8f, seconds = 7f, text = "HQ: The crane floodlights sweep the yard. Stay out of the beams, or shut the cranes down early." },
                new RadioMessages.Line { delay = 9f, seconds = 7f, text = "HQ: Crane control is the booth on the quay between the two cranes. The commander's code was 4471." },
            };

            // ---- player
            var player = BuildPlayer(db, mGun);
            player.transform.position = new Vector3(0, 0, -95);

            // ---- guards
            Guard("Guard_GateOutside", new Vector3(-3, 0, -48), mEnemy, new Vector3(-3, 0, -48), new Vector3(5, 0, -48));
            Guard("Guard_GateInside", new Vector3(-6, 0, -38), mEnemy, new Vector3(-6, 0, -38), new Vector3(6, 0, -38));
            Guard("Guard_Office", new Vector3(-23, 0, -36), mEnemy, new Vector3(-23, 0, -36), new Vector3(-23, 0, -26), new Vector3(-38, 0, -24));
            Guard("Guard_LaneMid", new Vector3(-62, 0, 3.5f), mEnemy, new Vector3(-62, 0, 3.5f), new Vector3(34, 0, 3.5f));
            Guard("Guard_LaneWest", new Vector3(-28.8f, 0, -17), mEnemy, new Vector3(-28.8f, 0, -17), new Vector3(-28.8f, 0, 25));
            Guard("Guard_LaneEast", new Vector3(19.2f, 0, 25), mEnemy, new Vector3(19.2f, 0, 25), new Vector3(19.2f, 0, -17));
            Guard("Guard_GTX114", new Vector3(-45.2f, 0, 9f), mEnemy, new Vector3(-45.2f, 0, 9f), new Vector3(-45.2f, 0, 16f));
            Guard("Guard_GTX207", new Vector3(18.4f, 0, -8f), mEnemy, new Vector3(18.4f, 0, -8f), new Vector3(18.4f, 0, -1f));
            Guard("Guard_GTX351", new Vector3(21f, 0, 24f), mEnemy, new Vector3(21f, 0, 24f), new Vector3(30f, 0, 24f));
            Guard("Guard_Warehouses", new Vector3(45, 0, -32), mEnemy, new Vector3(45, 0, -32), new Vector3(45, 0, 28));
            Guard("Guard_QuayFront", new Vector3(-40, 0, 40), mEnemy, new Vector3(-40, 0, 40), new Vector3(40, 0, 40));
            Guard("Guard_QuayEdge", new Vector3(30, 0, 60.5f), mEnemy, new Vector3(30, 0, 60.5f), new Vector3(-30, 0, 60.5f));
            Guard("Guard_CraneBooth", new Vector3(11.5f, 0, 36.5f), mEnemy, new Vector3(11.5f, 0, 36.5f), new Vector3(2, 0, 36.5f));
            Guard("Guard_Jetty", new Vector3(-56, 0, 56), mEnemy, new Vector3(-56, 0, 56), new Vector3(-66, 0, 48));
            Guard("Guard_WestFence", new Vector3(-68, 0, -38), mEnemy, new Vector3(-68, 0, -38), new Vector3(-68, 0, 52));

            BuildHud(player);
            return Save(scene, M06);
        }

        /// <summary>Harbour office: 9 x 6 m, door in the east wall, desk with the manifest in the north-west corner.</summary>
        static void BuildHarbourOffice(Transform env, Vector3 c, Material concrete, Material floor)
        {
            var root = new GameObject("HarbourOffice").transform;
            root.SetParent(env, false);
            const float H = 3f;
            Box("Floor", root, c + new Vector3(0, 0.08f, 0), new Vector3(8.5f, 0.06f, 5.5f), floor);
            Box("Wall_W", root, c + new Vector3(-4.25f, H / 2, 0), new Vector3(0.5f, H, 6f), concrete);
            Box("Wall_N", root, c + new Vector3(0, H / 2, 2.75f), new Vector3(9f, H, 0.5f), concrete);
            Box("Wall_S", root, c + new Vector3(0, H / 2, -2.75f), new Vector3(9f, H, 0.5f), concrete);
            // east wall with a 1.5 m doorway (the agent's capsule needs ~0.9 m)
            Box("Wall_E_N", root, c + new Vector3(4.25f, H / 2, 1.875f), new Vector3(0.5f, H, 2.25f), concrete);
            Box("Wall_E_S", root, c + new Vector3(4.25f, H / 2, -1.875f), new Vector3(0.5f, H, 2.25f), concrete);
            Box("Lintel", root, c + new Vector3(4.25f, 2.6f, 0), new Vector3(0.5f, 0.8f, 1.5f), concrete);
            Box("Roof", root, c + new Vector3(0, H + 0.12f, 0), new Vector3(9.6f, 0.24f, 6.6f), concrete);
            MeshyArt.DressProp(Box("Desk", root, c + new Vector3(-2.2f, 0.5f, 1.2f), new Vector3(1.6f, 1, 1), concrete), "IntelTable", "Buildings");
            CampBuilder.Place("Crate", root, c + new Vector3(2.8f, 0.1f, -1.6f), 20, 1, CampBuilder.Col.Box, "Props");
            var l = new GameObject("OfficeLight").AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.9f, 0.7f);
            l.range = 7f;
            l.intensity = 1.3f;
            l.transform.SetParent(root, false);
            l.transform.position = c + new Vector3(0, 2.7f, 0);
        }
    }
}
#endif
