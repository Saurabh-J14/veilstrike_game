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
    /// Mission 4 - RAIL YARD (scene M04_RailYard), Brannock rail yard at 19:30, last light.
    ///   The yard is fenced (120 x 56 m). Four tracks run east-west through it:
    ///     z 14 / 28 / 35  sidings with parked wagons (cover), buffer stops at the west end
    ///     z 21            the departure track: locomotive + five wagons; three are guarded (WAGON 07, 12, 19)
    ///   South: the road gate (open, boom barrier, booth, two guards). East: the tracks leave through a wide gap in
    ///   the fence. West: the signal box - its panel shuts down the seven yard cameras.
    ///   The train leaves after 20 minutes (countdown on screen); plant all three trackers before it does.
    ///   Extraction: helicopter in the field south-east of the yard, past the tracks.
    /// Objectives match Mission_m04: obj_1 enter the yard, obj_2 cameras, obj_3 trackers (3), obj_4 extract.
    /// </summary>
    public static partial class StarterSceneBuilder
    {
        const string M04 = "M04_RailYard";
        const float TrackY = -0.25f;            // tracks sunk into the ground: rails stand 0.37 m, easy to step over
        const float RailTop = TrackY + 0.62f;

        static string BuildMission04(MissionDatabase db)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---- dusk: low orange sun in the west, violet haze
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.55f, 0.32f);
            sun.intensity = 0.85f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(7f, 75f, 0f);   // setting behind the signal box
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.33f, 0.45f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.3f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.11f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.45f, 0.33f, 0.36f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 40f;
            RenderSettings.fogEndDistance = 300f;

            CreateBootstrap(db, "m04");

            var mMetal = Mat("M_Metal", new Color(0.3f, 0.33f, 0.36f));
            var mShed = Mat("M_GoodsShed", new Color(0.45f, 0.38f, 0.32f));
            var mEnemy = Mat("M_Enemy", new Color(0.55f, 0.15f, 0.12f));
            var mGun = Mat("M_Gun", new Color(0.12f, 0.12f, 0.13f));
            var mExtract = Mat("M_Extract", new Color(0.15f, 0.75f, 0.3f));

            var wPistol = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_pistol_sd.asset");
            var wRifle = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_rifle.asset");
            var wSmg = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_smg.asset");
            var wSniper = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_sniper.asset");
            var wCarbine = MeshyArt.EnsureWeapon("wpn_carbine");
            guardRifle = wRifle;

            // ---- terrain: wide flat valley floor, gravel over the whole yard, road from the south
            var env = new GameObject("Environment").transform;
            TerrainBuilder.Build(env, new TerrainBuilder.Settings
            {
                size = 800f, height = 120f, flatHalf = 125f, flatCenter = new Vector2(30, 10), seed = 44, name = M04,
                dirt = new[] { new Rect(-62, 2, 124, 52), new Rect(26.5f, -90, 7, 92), new Rect(60, 17, 130, 8), new Rect(-62, 8, 10, 40) },
            });

            // ---- fence: road gate (south, x 30), wide gap where the tracks leave (east, z 17..32)
            CampBuilder.Fence(env, new Vector3(-60, 0, 0), new Vector3(25.6f, 0, 0), "Fence_S_West");
            CampBuilder.Fence(env, new Vector3(34.4f, 0, 0), new Vector3(60, 0, 0), "Fence_S_East");
            CampBuilder.Fence(env, new Vector3(60, 0, 0), new Vector3(60, 0, 17), "Fence_E_South");
            CampBuilder.Fence(env, new Vector3(60, 0, 32), new Vector3(60, 0, 56), "Fence_E_North");
            CampBuilder.Fence(env, new Vector3(60, 0, 56), new Vector3(-60, 0, 56), "Fence_N");
            CampBuilder.Fence(env, new Vector3(-60, 0, 56), new Vector3(-60, 0, 0), "Fence_W");
            if (!BoomBarrier(env, new Vector3(31.2f, 0, -2f), 0))
                CampBuilder.Place("GateBarrier", env, new Vector3(31.6f, 0, -2f), 0, 1, CampBuilder.Col.Box);
            CampBuilder.PlaceFacing("GuardBooth", env, new Vector3(37.4f, 0, -1.6f), Vector3.left, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("JerseyBarrier", env, new Vector3(24.2f, 0, -3f), 90, 1, CampBuilder.Col.Box, "Bridge");

            // ---- tracks (sunk), buffer stops, signals
            var rail = new GameObject("Tracks").transform;
            rail.SetParent(env, false);
            foreach (var (z, x0, x1) in new[] { (14f, -54f, 54f), (21f, -54f, 186f), (28f, -54f, 102f), (35f, -54f, 54f) })
            {
                for (float x = x0 + 6f; x <= x1; x += 12f)
                    CampBuilder.Place("RailTrack", rail, new Vector3(x, TrackY, z), 0, 1, CampBuilder.Col.None, "Rail");
                CampBuilder.Place("BufferStop", rail, new Vector3(x0 - 0.4f, RailTop - 0.37f, z), 0, 1, CampBuilder.Col.Box, "Rail");
            }
            // the line leaves the valley through a tunnel: the departing train disappears into the dark
            var mTunnel = Mat("M_TunnelConcrete", new Color(0.32f, 0.31f, 0.3f));
            var mDark = Mat("M_TunnelDark", new Color(0.01f, 0.01f, 0.012f));
            Box("Tunnel_N", rail, new Vector3(204, 3.6f, 25.2f), new Vector3(112, 7.2f, 1.2f), mTunnel);
            Box("Tunnel_S", rail, new Vector3(204, 3.6f, 16.8f), new Vector3(112, 7.2f, 1.2f), mTunnel);
            Box("Tunnel_Roof", rail, new Vector3(204, 7.6f, 21f), new Vector3(112, 0.8f, 9.6f), mTunnel);
            Box("Tunnel_Portal", rail, new Vector3(148.4f, 8.6f, 21f), new Vector3(1.2f, 2.4f, 13f), mTunnel);
            Box("Tunnel_PortalN", rail, new Vector3(148.4f, 3.7f, 27.6f), new Vector3(1.2f, 7.4f, 3.6f), mTunnel);
            Box("Tunnel_PortalS", rail, new Vector3(148.4f, 3.7f, 14.4f), new Vector3(1.2f, 7.4f, 3.6f), mTunnel);
            Box("Tunnel_Inside", rail, new Vector3(205, 3.6f, 21f), new Vector3(110, 7.1f, 7.9f), mDark).GetComponent<Collider>().enabled = false;
            foreach (var (x, z, s) in new[] { (150f, 32f, 3.2f), (150f, 10f, 3.4f), (160f, 34f, 3.8f), (160f, 8f, 3.6f) })
                CampBuilder.Place("Rock", env, new Vector3(x, 0, z), x * 5f, s);
            foreach (var (x, z) in new[] { (46f, 18.4f), (46f, 25.4f), (-30f, 18.4f), (66f, 18.4f) })
                CampBuilder.PlaceFacing("SignalPost", rail, new Vector3(x, 0, z), Vector3.left, 1, CampBuilder.Col.Trunk, "Rail");

            // parked wagons on the sidings (cover)
            foreach (var (file, x, z) in new[] { ("BoxWagon", -20f, 28f), ("TankWagon", -7f, 28f), ("TankWagon", 6f, 28f),
                                                  ("FlatWagon", -35f, 35f), ("BoxWagon", 10f, 35f), ("BoxWagon", 23f, 35f),
                                                  ("FlatWagon", 0f, 14f), ("BoxWagon", 13f, 14f), ("TankWagon", -40f, 14f) })
                CampBuilder.Place(file, env, new Vector3(x, RailTop, z), 0, 1, CampBuilder.Col.Box, "Rail");

            // ---- yard buildings
            MeshyArt.DressProp(Box("GoodsShed_W", env, new Vector3(-22, 2f, 47), new Vector3(14, 4, 8), mShed), "Barracks", "Buildings");
            MeshyArt.DressProp(Box("GoodsShed_E", env, new Vector3(8, 2f, 47), new Vector3(14, 4, 8), mShed), "Barracks", "Buildings");
            CampBuilder.Place("CommandPost", env, new Vector3(44, 0, 46), 0, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("WaterTower", env, new Vector3(-55, 0, 6), 0, 1, CampBuilder.Col.Trunk);
            foreach (var (x, z, yaw) in new[] { (30f, 47f, 0f), (33f, 50.5f, 90f), (-38f, 4.5f, 0f), (50f, 6f, 90f), (-6f, 5f, 0f) })
                CampBuilder.Place("Container", env, new Vector3(x, 0, z), yaw, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("Truck", env, new Vector3(22, 0, 7), 90);
            CampBuilder.Place("Truck", env, new Vector3(40, 0, 9), 270);
            CampBuilder.Place("Generator", env, new Vector3(-33, 0, 50.5f), 0);
            CampBuilder.Place("BarrelGroup", env, new Vector3(-14, 0, 6), 40);
            CampBuilder.Place("BarrelGroup", env, new Vector3(52, 0, 40), 0);
            foreach (var (x, z) in new[] { (-26f, 4f), (14f, 4f), (36f, 31f), (-12f, 31f), (-52f, 38f), (20f, 41f), (56f, 10f) })
                CampBuilder.Place("Crate", env, new Vector3(x, 0, z), x * 11f, 1, CampBuilder.Col.Box, "Props");
            foreach (var (x, z, yaw) in new[] { (-40f, 10.5f, 0f), (-10f, 10.5f, 0f), (20f, 10.5f, 0f), (-25f, 24.5f, 180f), (15f, 24.5f, 180f),
                                                 (45f, 24.5f, 180f), (-35f, 40.5f, 0f), (0f, 40.5f, 0f), (36f, 40f, 0f), (27f, -6f, 0f) })
                LitLamp(env, new Vector3(x, 0, z), yaw);

            // ---- signal box (west): the camera control panel is inside
            var sbPos = new Vector3(-50f, 0, 46f);
            CampBuilder.PlaceFacing("SignalBox", env, sbPos, Vector3.back, 1, CampBuilder.Col.None, "Rail");
            Invisible("SB_Back", env, sbPos + new Vector3(0, 1.6f, 2.375f), new Vector3(7f, 3.2f, 0.25f));
            Invisible("SB_West", env, sbPos + new Vector3(-3.375f, 1.6f, 0), new Vector3(0.25f, 3.2f, 5f));
            Invisible("SB_East", env, sbPos + new Vector3(3.375f, 1.6f, 0), new Vector3(0.25f, 3.2f, 5f));
            Invisible("SB_FrontW", env, sbPos + new Vector3(-2.05f, 1.6f, -2.375f), new Vector3(2.9f, 3.2f, 0.25f));
            Invisible("SB_FrontE", env, sbPos + new Vector3(2.05f, 1.6f, -2.375f), new Vector3(2.9f, 3.2f, 0.25f));
            Invisible("SB_Roof", env, sbPos + new Vector3(0, 3.3f, 0), new Vector3(7f, 0.2f, 5f));
            Invisible("SB_Levers", env, sbPos + new Vector3(-0.6f, 0.6f, 1.8f), new Vector3(4.4f, 1.2f, 0.6f));
            Invisible("SB_Desk", env, sbPos + new Vector3(2.4f, 0.5f, 1.85f), new Vector3(1.6f, 1f, 0.8f));
            var sbLight = new GameObject("SignalBoxLight").AddComponent<Light>();
            sbLight.type = LightType.Point;
            sbLight.color = new Color(1f, 0.85f, 0.6f);
            sbLight.range = 6f;
            sbLight.intensity = 1.4f;
            sbLight.transform.position = sbPos + new Vector3(0, 2.8f, 0.3f);

            // ---- woods and rocks outside the fence (clear of the road, tracks, start and landing zone)
            Random.InitState(4404);
            int trees = 0;
            for (int tries = 0; tries < 800 && trees < 120; tries++)
            {
                var pt = new Vector3(Random.Range(-95f, 150f), 0, Random.Range(-90f, 100f));
                bool yard = pt.x > -68 && pt.x < 68 && pt.z > -8 && pt.z < 64;
                bool road = Mathf.Abs(pt.x - 30f) < 8f && pt.z < 0;
                bool line = pt.z > 12 && pt.z < 34 && pt.x > 55;
                bool start = (new Vector2(pt.x, pt.z) - new Vector2(-30, -62)).magnitude < 10;
                bool lz = (new Vector2(pt.x, pt.z) - new Vector2(84, -26)).magnitude < 17;
                if (yard || road || line || start || lz) continue;
                string kind = Random.value < 0.5f ? "BroadleafTree" : (Random.value < 0.5f ? "PineTree" : "PineTree_B");
                if (!CampBuilder.Place(kind, env, pt, Random.Range(0f, 360f), Random.Range(0.9f, 1.4f), CampBuilder.Col.Trunk)) continue;
                trees++;
                if (Random.value < 0.4f)
                    CampBuilder.Place("Bush", env, pt + new Vector3(Random.Range(-2.5f, 2.5f), 0, Random.Range(-2.5f, 2.5f)),
                                      Random.Range(0f, 360f), Random.Range(0.7f, 1.2f), CampBuilder.Col.None);
            }
            foreach (var (x, z, s) in new[] { (-24f, -55f, 2.4f), (-50f, -20f, 2.8f), (5f, -30f, 2f), (75f, -5f, 2.2f), (-80f, 40f, 2.6f), (90f, 60f, 2f) })
                CampBuilder.Place("Rock", env, new Vector3(x, 0, z), x * 7f, s);

            // ---- supplies
            var supplies = new GameObject("Supplies").transform;
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-25.8f, 0, -57.4f), wPistol, 24, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Bandage, 2, new Vector3(-26.6f, 0, -58.4f));
            CampBuilder.Gear(supplies, GearSlot.Vest, 1, new Vector3(-22.4f, 0, -58f));
            CampBuilder.Place("AmmoCrate", env, new Vector3(-51.5f, 0, -22.5f), 70);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(-51.5f, 0.5f, -22.5f), wSniper, wSniper ? wSniper.startingReserve : 15, height: 0.25f);
            CampBuilder.Place("AmmoCrate", env, new Vector3(-14f, 0, 42.2f), 0);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(-14f, 0.5f, 42.2f), wSmg, wSmg ? wSmg.startingReserve : 60, height: 0.25f);
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-12.6f, 0, 42.8f), wSmg, 60, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Place("AmmoCrate", env, new Vector3(40.5f, 0, 42.5f), 90);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(40.5f, 0.5f, 42.5f), wCarbine, wCarbine ? wCarbine.startingReserve : 90, height: 0.25f);
            CampBuilder.Gear(supplies, GearSlot.Helmet, 1, new Vector3(-48.4f, 0, 44.6f));            // in the signal box
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-51.6f, 0, 44.8f));
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(36.8f, 0, 31.6f));
            CampBuilder.Gear(supplies, GearSlot.Vest, 2, new Vector3(2.6f, 0, 42.4f));
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(56.4f, 0, 8.6f), wRifle, 60, modelFile: "AmmoBox", height: 0.15f);

            // ---- the train (outside the Environment: it moves; each car is a carving obstacle)
            var train = new GameObject("Train").transform;
            var cars = new[] { ("Locomotive", 34f), ("BoxWagon", 19.9f), ("TankWagon", 7f), ("FlatWagon", -5.9f), ("BoxWagon", -18.8f), ("BoxWagon", -31.7f) };
            var carObjects = new GameObject[cars.Length];
            for (int i = 0; i < cars.Length; i++)
            {
                var car = CampBuilder.Place(cars[i].Item1, train, new Vector3(cars[i].Item2, RailTop, 21f), 0, 1, CampBuilder.Col.Box, "Rail");
                if (!car) continue;
                carObjects[i] = car;
                foreach (var t in car.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
                var bc = car.GetComponent<BoxCollider>();
                var ob = car.AddComponent<NavMeshObstacle>();
                ob.shape = NavMeshObstacleShape.Box;
                ob.center = bc ? bc.center : Vector3.up * 2f;
                ob.size = bc ? bc.size : new Vector3(12, 4, 3);
                ob.carving = true;
            }
            var headlamp = new GameObject("Headlamp").AddComponent<Light>();
            headlamp.type = LightType.Spot;
            headlamp.color = new Color(1f, 0.92f, 0.75f);
            headlamp.range = 40f;
            headlamp.spotAngle = 40f;
            headlamp.intensity = 4f;
            headlamp.transform.SetParent(train, false);
            headlamp.transform.SetPositionAndRotation(new Vector3(41.8f, RailTop + 2.7f, 21f), Quaternion.Euler(4f, 90f, 0f));

            // ---- NavMesh
            var surface = env.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            string navPath = $"{ScenesDir}/{M04}_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            // ---- objectives (ids match Mission_m04)
            Trigger("Obj1_EnterYard", "obj_1", ObjectiveType.ReachLocation, new Vector3(0, 2, 28), new Vector3(118, 4, 54), null);
            var camPanel = AccessPanelAt("CameraControlPanel", sbPos + new Vector3(1.0f, 0, 1.55f), Vector3.back, null, "YARD CAMERAS",
                                         code: "7140", objectiveId: "obj_2", bypassSeconds: 14f);

            // trackers on the three guarded wagons (children of the train: they leave with it)
            foreach (var (car, side, label) in new[] { (1, 1f, "WAGON 07"), (3, -1f, "WAGON 12"), (5, 1f, "WAGON 19") })
            {
                var c = carObjects[car];
                float cx = c ? c.transform.position.x : cars[car].Item2;
                var tp = new GameObject($"Tracker_{label.Replace(' ', '_')}").transform;
                tp.SetParent(c ? c.transform : train, true);
                tp.position = new Vector3(cx + 2.5f, 0f, 21f + side * 2.2f);
                var point = tp.gameObject.AddComponent<TrackerPoint>();
                point.objectiveId = "obj_3";
                point.wagonName = label;
                var beacon = new GameObject("TrackerBeacon").AddComponent<Light>();
                beacon.type = LightType.Point;
                beacon.color = new Color(1f, 0.1f, 0.05f);
                beacon.range = 2.5f;
                beacon.intensity = 4f;
                beacon.transform.SetParent(tp, false);
                beacon.transform.position = new Vector3(cx + 2.5f, RailTop + 1.1f, 21f + side * 1.5f);
                point.beacon = beacon.gameObject;
                // stencilled number so the player can find the right wagon
                var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plate.name = "WagonNumberPlate";
                Object.DestroyImmediate(plate.GetComponent<Collider>());
                plate.transform.SetParent(tp, false);
                plate.transform.position = new Vector3(cx, RailTop + 2.1f, 21f + side * 1.47f);
                plate.transform.localScale = new Vector3(1.6f, 0.5f, 0.04f);
                plate.GetComponent<Renderer>().sharedMaterial = Mat("M_WagonPlate", new Color(0.92f, 0.85f, 0.2f));
            }
            var clock = new GameObject("TrainDeparture").AddComponent<TrainDeparture>();
            clock.train = train;
            clock.departSeconds = 1200f;
            clock.direction = Vector3.right;
            clock.travel = 205f;   // the last wagon is well inside the tunnel
            clock.hornClip = Sfx("Train_Horn");

            // yard cameras, all wired to the signal box panel
            foreach (var (x, z, fx, fz) in new[] { (-30f, 6f, 0f, 1f), (2f, 6f, 0f, 1f), (34f, 6f, -0.4f, 1f), (52f, 24.5f, -1f, 0f),
                                                   (-40f, 41f, 0.3f, -1f), (20f, 42.5f, 0f, -1f), (-38f, 30f, -1f, 0.6f) })
                YardCamera(env, new Vector3(x, 0, z), new Vector3(fx, 0, fz), camPanel);

            // extraction: helicopter in the field south-east of the yard
            var extract = Trigger("Obj4_ExtractLZ", "obj_4", ObjectiveType.Extract, new Vector3(84, 1.5f, -26), new Vector3(9, 3, 9), null);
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
            MeshyArt.DressExtraction(extract, new Vector3(84, padTop, -26), new Vector3(-1f, 0f, 0.4f).normalized, Sfx("Helicopter_Loop"));

            // ---- minimap
            var heli = GameObject.Find("ExtractionHelicopter");
            if (heli) heli.SetActive(false);
            MapBaker.Bake(M04, new Vector2(-95, -90), new Vector2(200, 190), "Brannock");
            if (heli) heli.SetActive(true);

            // ---- HQ radio
            var radio = new GameObject("RadioMessages").AddComponent<RadioMessages>();
            radio.lines = new[]
            {
                new RadioMessages.Line { delay = 4f, seconds = 7f, text = "HQ: Supplies behind the rock ahead of you. There's a scoped rifle in the trees to the west." },
                new RadioMessages.Line { delay = 8f, seconds = 7f, text = "HQ: The yard cameras sweep with a red light. If one locks on, the yard goes on alert." },
                new RadioMessages.Line { delay = 9f, seconds = 7f, text = "HQ: The trackers go on wagons zero-seven, twelve and nineteen. Look for the yellow number plates." },
                new RadioMessages.Line { delay = 9f, seconds = 7f, text = "HQ: The helicopter will set down in the field south-east of the yard, past the tracks." },
            };

            // ---- player
            var player = BuildPlayer(db, mGun);
            player.transform.position = new Vector3(-30, 0, -62);

            // ---- guards
            Guard("Guard_GateWest", new Vector3(27, 0, -4.5f), mEnemy, new Vector3(27, 0, -4.5f), new Vector3(27, 0, 4));
            Guard("Guard_GateEast", new Vector3(34, 0, 3), mEnemy, new Vector3(34, 0, 3), new Vector3(45, 0, 3), new Vector3(45, 0, 10));
            Guard("Guard_TrackGap", new Vector3(57, 0, 17), mEnemy, new Vector3(57, 0, 17.2f), new Vector3(57, 0, 31.5f));
            Guard("Guard_SignalBox", new Vector3(-46, 0, 40), mEnemy, new Vector3(-46, 0, 40), new Vector3(-55, 0, 40), new Vector3(-55, 0, 32));
            Guard("Guard_Wagon07", new Vector3(14, 0, 24.4f), mEnemy, new Vector3(13, 0, 24.4f), new Vector3(27, 0, 24.4f));
            Guard("Guard_Wagon12", new Vector3(-12, 0, 17.8f), mEnemy, new Vector3(-12, 0, 17.8f), new Vector3(0, 0, 17.8f));
            Guard("Guard_Wagon19", new Vector3(-38, 0, 24.4f), mEnemy, new Vector3(-38, 0, 24.4f), new Vector3(-25, 0, 24.4f));
            Guard("Guard_YardSouth", new Vector3(-45, 0, 8), mEnemy, new Vector3(-45, 0, 8), new Vector3(10, 0, 8));
            Guard("Guard_YardNorth", new Vector3(40, 0, 39), mEnemy, new Vector3(40, 0, 39), new Vector3(-30, 0, 40.5f));
            Guard("Guard_Sheds", new Vector3(-6, 0, 52), mEnemy, new Vector3(-6, 0, 52), new Vector3(-6, 0, 42), new Vector3(24, 0, 42));
            Guard("Guard_LZ", new Vector3(76, 0, -14), mEnemy, new Vector3(76, 0, -14), new Vector3(92, 0, -36));

            BuildHud(player);
            return Save(scene, M04);
        }

        /// <summary>Camera on a pole looking along <paramref name="face"/>; shuts down when <paramref name="panel"/> is granted.</summary>
        static void YardCamera(Transform env, Vector3 pos, Vector3 face, AccessPanel panel)
        {
            face.y = 0;
            face.Normalize();
            CampBuilder.PlaceFacing("CameraPole", env, pos, face, 1, CampBuilder.Col.Trunk, "Rail");
            var mount = pos + face * 0.6f + Vector3.up * 4.4f;
            var pivot = new GameObject("YardCamera").transform;
            pivot.position = mount;
            var head = CampBuilder.PlaceFacing("CameraHead", pivot, mount + Vector3.down * 0.42f, Vector3.forward, 1, CampBuilder.Col.None, "Rail");
            if (head) foreach (var t in head.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            var cone = new GameObject("Cone").AddComponent<Light>();
            cone.type = LightType.Spot;
            cone.color = new Color(1f, 0.35f, 0.3f);
            cone.range = 19f;
            cone.spotAngle = 46f;
            cone.innerSpotAngle = 30f;
            cone.intensity = 3f;
            cone.shadows = LightShadows.None;
            cone.transform.SetParent(pivot, false);
            cone.transform.localPosition = new Vector3(0, -0.3f, 0.45f);
            var cam = pivot.gameObject.AddComponent<SecurityCamera>();
            cam.head = pivot;
            cam.cone = cone;
            cam.controlPanel = panel;
            cam.centerYaw = Quaternion.LookRotation(face).eulerAngles.y;
            cam.sweepAngle = 40f;
            cam.sweepSeconds = Random.Range(6f, 9f);
            cam.pitch = 22f;
        }
    }
}
#endif
