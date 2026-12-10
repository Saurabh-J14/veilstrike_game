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
    /// Mission 7 - COLD STORAGE (scene M07_Dam), Halden hydro dam at 05:40, snow. Chapter 2.
    ///   A gorge (26 m deep) runs east-west through the map. The reservoir sits high on the west side, the river far below on
    ///   the east. The only crossing is the dam crest (8 m wide, 88 m long): parapets, lamps, two gate-hoist houses on piers.
    ///   South bank: the road in, the fenced switchyard (transformers, gantry, control booth - obj_1 hack: kills the two
    ///   searchlights and three cameras watching the crest), the south checkpoint.
    ///   North bank: the plant compound - north checkpoint (obj_2 reach), turbine hall, barracks, the COLD STORE bunker
    ///   (door code 5830 from Mission 6's manifest, or hack it - obj_3; search it - obj_4), helipad (obj_5).
    /// Objectives match Mission_m07.
    /// </summary>
    public static partial class StarterSceneBuilder
    {
        const string M07 = "M07_Dam";

        static string BuildMission07(MissionDatabase db)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            const float GorgeHalf = 34f, GorgeDepth = 26f, Reservoir = -2.5f, River = -23.5f, CrestHalf = 44f;

            // ---- 05:40: blue hour before dawn, snow on the ground, cold mist in the gorge
            var sky = new GameObject("Moon").AddComponent<Light>();
            sky.type = LightType.Directional;
            sky.color = new Color(0.66f, 0.74f, 0.92f);
            sky.intensity = 0.5f;
            sky.shadows = LightShadows.Soft;
            sky.shadowStrength = 0.65f;
            sky.transform.rotation = Quaternion.Euler(22f, 110f, 0f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.22f, 0.26f, 0.34f);
            RenderSettings.ambientEquatorColor = new Color(0.15f, 0.17f, 0.21f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.08f, 0.1f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.16f, 0.19f, 0.24f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 22f;
            RenderSettings.fogEndDistance = 175f;

            CreateBootstrap(db, "m07");

            var mConcrete = Mat("M_Concrete_Dam", new Color(0.5f, 0.5f, 0.48f));
            var mFloor = Mat("M_Floor_Concrete", new Color(0.36f, 0.36f, 0.35f));
            var mMetal = Mat("M_Metal", new Color(0.3f, 0.33f, 0.36f));
            var mEnemy = Mat("M_Enemy", new Color(0.55f, 0.15f, 0.12f));
            var mGun = Mat("M_Gun", new Color(0.12f, 0.12f, 0.13f));
            var mExtract = Mat("M_Extract", new Color(0.15f, 0.75f, 0.3f));
            var mDoor = Mat("M_SecurityDoor", new Color(0.3f, 0.32f, 0.31f));
            var mWater = Mat("M_Reservoir", new Color(0.07f, 0.12f, 0.15f));
            mWater.SetFloat("_Smoothness", 0.94f);
            mWater.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mWater);

            var wPistol = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_pistol_sd.asset");
            var wRifle = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_rifle.asset");
            var wSmg = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_smg.asset");
            var wSniper = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_sniper.asset");
            var wCarbine = MeshyArt.EnsureWeapon("wpn_carbine");
            guardRifle = wRifle;

            // ---- snowy hills cut by the gorge
            var env = new GameObject("Environment").transform;
            TerrainBuilder.Build(env, new TerrainBuilder.Settings
            {
                size = 760f, height = 170f, flatHalf = 90f, flatCenter = new Vector2(0, 0), seed = 77, name = M07, snow = true,
                riverHalfWidth = GorgeHalf, riverZ = 0f, riverDepth = GorgeDepth,
                dirt = new[] { new Rect(-3.5f, -125, 7, 80), new Rect(-3.5f, 44, 7, 62), new Rect(-24, -66, 22, 5), new Rect(-36, 96, 44, 8) },
            });
            Box("Reservoir", env, new Vector3(-192f, Reservoir, 0), new Vector3(376f, 0.02f, 80f), mWater);
            Box("RiverBelow", env, new Vector3(192f, River, 0), new Vector3(376f, 0.02f, 80f), mWater);

            // ---- the dam: crest walkway, body, stepped downstream face, gate piers with hoist houses, penstocks
            var dam = new GameObject("Dam").transform;
            dam.SetParent(env, false);
            Box("Crest", dam, new Vector3(0, -0.45f, 0), new Vector3(8f, 1f, CrestHalf * 2), mConcrete);
            Box("Body", dam, new Vector3(0, -14f, 0), new Vector3(8f, 26f, 80f), mConcrete);
            foreach (var (x0, top) in new[] { (4f, -4f), (7f, -9f), (10f, -15f), (13f, -20f) })
                Box($"Step_{x0}", dam, new Vector3(x0 + 1.5f, (top - 28f) / 2, 0), new Vector3(3f, top + 28f, 78f), mConcrete);
            foreach (var s in new[] { -1f, 1f })
            {
                Box($"Parapet_{s}", dam, new Vector3(s * 4.2f, 0.6f, 0), new Vector3(0.4f, 1.1f, CrestHalf * 2), mConcrete);
                Invisible($"ParapetGuard_{s}", dam, new Vector3(s * 4.2f, 1.8f, 0), new Vector3(0.4f, 2.4f, CrestHalf * 2));
            }
            foreach (var z in new[] { -14f, 14f })
            {
                Box($"GatePier_{z}", dam, new Vector3(-6.6f, -13f, z), new Vector3(5f, 26.1f, 4.6f), mConcrete);
                if (!CampBuilder.Place("GateHoist", dam, new Vector3(-6.6f, 0.05f, z), 90, 1, CampBuilder.Col.Box, "Dam"))
                    Box($"Hoist_{z}", dam, new Vector3(-6.6f, 3f, z), new Vector3(4, 3, 5), mMetal);
            }
            // smooth downstream face over the steps: crest edge (x 4, y -1) down to the toe (x 18, y -27); the penstocks lie on it
            var faceTop = new Vector2(4f, -1f);
            var faceToe = new Vector2(18f, -27f);
            var down = (faceToe - faceTop).normalized;                  // along the slope, downhill
            var outward = new Vector2(-down.y, down.x);                 // away from the dam, up and out
            if (outward.y < 0) outward = -outward;
            float faceLen = (faceToe - faceTop).magnitude, slopeDeg = Mathf.Atan2(down.y, down.x) * Mathf.Rad2Deg;
            var faceMid = (faceTop + faceToe) / 2 - outward * 1.5f;
            var face = Box("DownstreamFace", dam, new Vector3(faceMid.x, faceMid.y, 0), new Vector3(faceLen, 3f, 78f), mConcrete);
            face.transform.rotation = Quaternion.Euler(0, 0, slopeDeg);
            var pipeBottom = faceToe + outward * 1.0f;                  // pipe radius 0.9 + a hair, resting on the face
            float tilt = Mathf.Atan2(down.x, -down.y) * Mathf.Rad2Deg;   // pipe built upright: lean its top back up the slope
            foreach (var z in new[] { -12f, 0f, 12f })
            {
                var pipe = CampBuilder.Place("Penstock", env, new Vector3(pipeBottom.x, pipeBottom.y, z), 0, 1, CampBuilder.Col.None, "Dam");
                if (!pipe) continue;
                pipe.transform.rotation = Quaternion.Euler(0, 0, tilt);
                for (float t = 4f; t < 26f; t += 7f)                     // concrete anchor blocks between pipe and face
                {
                    var at = pipeBottom - down * t - outward * 0.7f;
                    var block = Box("PenstockAnchor", dam, new Vector3(at.x, at.y, z), new Vector3(1.4f, 1.0f, 2.2f), mConcrete);
                    block.transform.rotation = Quaternion.Euler(0, 0, slopeDeg);
                }
            }
            foreach (var (x, z, yaw) in new[] { (3.4f, -32f, 270f), (-3.4f, -10f, 90f), (3.4f, 10f, 270f), (-3.4f, 32f, 90f) })
                LitLamp(env, new Vector3(x, 0.05f, z), yaw);

            // ---- gorge edges: rails (visible near the dam, invisible the rest of the way)
            foreach (var s in new[] { -1f, 1f })
            {
                CampBuilder.Fence(env, new Vector3(-62, 0, s * 41.5f), new Vector3(-4.6f, 0, s * 41.5f), $"GorgeFence_W_{s}");
                CampBuilder.Fence(env, new Vector3(4.6f, 0, s * 41.5f), new Vector3(62, 0, s * 41.5f), $"GorgeFence_E_{s}");
                Invisible($"GorgeEdge_W_{s}", env, new Vector3(-192.3f, 2f, s * 41f), new Vector3(375.4f, 6f, 1f));
                Invisible($"GorgeEdge_E_{s}", env, new Vector3(192.3f, 2f, s * 41f), new Vector3(375.4f, 6f, 1f));
            }

            // ---- south bank: switchyard (obj_1) and the south checkpoint
            var yard = new GameObject("Switchyard").transform;
            yard.SetParent(env, false);
            CampBuilder.Fence(env, new Vector3(-46, 0, -70), new Vector3(-22, 0, -70), "Switchyard_S");
            CampBuilder.Fence(env, new Vector3(-46, 0, -56), new Vector3(-22, 0, -56), "Switchyard_N");
            CampBuilder.Fence(env, new Vector3(-46, 0, -70), new Vector3(-46, 0, -56), "Switchyard_W");
            CampBuilder.Fence(env, new Vector3(-22, 0, -70), new Vector3(-22, 0, -66), "Switchyard_E_S");
            CampBuilder.Fence(env, new Vector3(-22, 0, -62), new Vector3(-22, 0, -56), "Switchyard_E_N");
            foreach (var x in new[] { -41f, -35f })
                if (!CampBuilder.Place("Transformer", yard, new Vector3(x, 0, -66.5f), 0, 1, CampBuilder.Col.Box, "Dam"))
                    Box($"Transformer_{x}", yard, new Vector3(x, 1.3f, -66.5f), new Vector3(3, 2.6f, 2), mMetal);
            CampBuilder.Place("SwitchGantry", yard, new Vector3(-36f, 0, -59.5f), 0, 1, CampBuilder.Col.None, "Dam");
            foreach (var x in new[] { -42f, -30f })
                Invisible($"GantryTower_{x}", yard, new Vector3(x, 5f, -59.5f), new Vector3(1.4f, 10f, 1.4f));
            CampBuilder.PlaceFacing("GuardBooth", yard, new Vector3(-26f, 0, -59f), Vector3.right, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.PlaceFacing("GuardBooth", env, new Vector3(7.4f, 0, -48f), Vector3.left, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("SandbagWall", env, new Vector3(-6.5f, 0, -50f), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(-12f, 0, -54f), 30);
            CampBuilder.Place("Truck", env, new Vector3(-10f, 0, -80f), 10);

            // ---- north bank: the plant compound
            CampBuilder.Fence(env, new Vector3(-62, 0, 41.5f), new Vector3(-62, 0, 116), "Compound_W");
            CampBuilder.Fence(env, new Vector3(-62, 0, 116), new Vector3(62, 0, 116), "Compound_N");
            CampBuilder.Fence(env, new Vector3(62, 0, 116), new Vector3(62, 0, 41.5f), "Compound_E");
            CampBuilder.PlaceFacing("GuardBooth", env, new Vector3(7.4f, 0, 48.5f), Vector3.left, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("SandbagWall", env, new Vector3(-6.5f, 0, 50f), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(6.5f, 0, 52.5f), 0);
            var towers = new[] { (-14f, 46f), (14f, 46f) };
            foreach (var (x, z) in towers)
                MeshyArt.DressProp(Box($"Watchtower_{x}", env, new Vector3(x, 3, z), new Vector3(3, 6, 3), mMetal), "Watchtower", "Buildings");
            if (!CampBuilder.PlaceFacing("Warehouse", env, new Vector3(34f, 0, 78f), Vector3.left, 1, CampBuilder.Col.Box, "Harbour"))
                Box("TurbineHall", env, new Vector3(34f, 3.5f, 78f), new Vector3(16, 7, 30), mConcrete);
            MeshyArt.DressProp(Box("Barracks", env, new Vector3(4, 1.5f, 102), new Vector3(8, 3, 10), mConcrete), "Barracks", "Buildings");
            CampBuilder.Place("Generator", env, new Vector3(22f, 0, 58f), 90);
            CampBuilder.Place("Truck", env, new Vector3(14f, 0, 66f), 0);
            CampBuilder.Place("Truck", env, new Vector3(-12f, 0, 92f), 90);
            foreach (var (x, z) in new[] { (-10f, 62f), (-14f, 60f), (18f, 96f), (-44f, 64f), (44f, 104f) })
                CampBuilder.Place("Crate", env, new Vector3(x, 0, z), x * 9f, 1, CampBuilder.Col.Box, "Props");
            CampBuilder.Place("BarrelGroup", env, new Vector3(24f, 0, 61f), 0);
            CampBuilder.Place("Tent", env, new Vector3(-48f, 0, 96f), 90);
            foreach (var (x, z, yaw) in new[] { (-5.5f, 56f, 0f), (5.5f, 70f, 180f), (-18f, 70f, 0f), (20f, 88f, 270f), (-5.5f, 96f, 0f), (-40f, 90f, 90f), (5.5f, -56f, 180f), (-20f, -62f, 90f) })
                LitLamp(env, new Vector3(x, 0, z), yaw);
            BuildColdStore(env, mConcrete, mFloor, mDoor, out var coldDoor);

            // ---- snowy woods outside the fences
            Random.InitState(7707);
            int trees = 0;
            for (int tries = 0; tries < 800 && trees < 130; tries++)
            {
                var pt = new Vector3(Random.Range(-95f, 95f), 0, Random.Range(-130f, 140f));
                bool gorge = Mathf.Abs(pt.z) < 46f;
                bool compound = pt.x > -66 && pt.x < 66 && pt.z > 40 && pt.z < 120;
                bool switchyard = pt.x > -50 && pt.x < -18 && pt.z > -74 && pt.z < -52;
                bool road = Mathf.Abs(pt.x) < 9f && pt.z < -40;
                bool start = (new Vector2(pt.x, pt.z) - new Vector2(0, -115)).magnitude < 10;
                if (gorge || compound || switchyard || road || start) continue;
                string kind = Random.value < 0.6f ? "PineTree" : "PineTree_B";
                if (!CampBuilder.Place(kind, env, pt, Random.Range(0f, 360f), Random.Range(0.9f, 1.5f), CampBuilder.Col.Trunk)) continue;
                trees++;
            }
            foreach (var (x, z, s) in new[] { (-16f, -96f, 2.2f), (20f, -86f, 2f), (-56f, -84f, 2.6f), (60f, -60f, 2.4f), (-75f, 70f, 2.6f) })
                CampBuilder.Place("Rock", env, new Vector3(x, 0, z), x * 7f, s);

            // ---- supplies
            var supplies = new GameObject("Supplies").transform;
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-17f, 0, -97.4f), wPistol, 24, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Bandage, 2, new Vector3(-17.6f, 0, -98.6f));
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-14.4f, 0, -98f));
            CampBuilder.Gear(supplies, GearSlot.Vest, 2, new Vector3(-15.4f, 0, -99.2f));
            CampBuilder.Place("AmmoCrate", env, new Vector3(58f, 0, -61f), 250);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(58f, 0.5f, -61f), wSniper, wSniper ? wSniper.startingReserve : 15, height: 0.25f);
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(56.8f, 0, -62.2f), wSniper, 10, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-27.4f, 0, -60.5f));
            CampBuilder.Place("AmmoCrate", env, new Vector3(-50f, 0, 70f), 0);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(-50f, 0.5f, 70f), wCarbine, wCarbine ? wCarbine.startingReserve : 90, height: 0.25f);
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-48.6f, 0, 70.6f), wCarbine, 60, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Place("AmmoCrate", env, new Vector3(24f, 0, 95f), 90);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(24f, 0.5f, 95f), wSmg, wSmg ? wSmg.startingReserve : 60, height: 0.25f);
            CampBuilder.Gear(supplies, GearSlot.Helmet, 2, new Vector3(9.6f, 0, 50.6f));
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-23.4f, 0, 79.6f));                // in the cold store

            // ---- NavMesh (the cold store door is a carving obstacle outside the Environment)
            var surface = env.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            string navPath = $"{ScenesDir}/{M07}_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            // ---- obj_1: switchyard alarm (hack) - the crest searchlights and cameras go dark
            var alarm = AccessPanelAt("SwitchyardControlPanel", new Vector3(-24.2f, 0, -61.6f), Vector3.right, null, "DAM ALARM",
                                      code: "3307", objectiveId: "obj_1", bypassSeconds: 14f);
            foreach (var (x, z) in towers)
                SearchlightTower(new Vector3(x, 6.1f, z), new Vector3(-x * 0.05f, 0, -1f), alarm);
            foreach (var (x, z, fx, fz) in new[] { (3.6f, -36f, -0.2f, 1f), (-3.6f, 36f, 0.2f, -1f), (-12f, -48f, 1f, 0.6f) })
                YardCamera(env, new Vector3(x, 0.05f, z), new Vector3(fx, 0, fz), alarm);

            // ---- obj_2: across the dam
            Trigger("Obj2_CrossDam", "obj_2", ObjectiveType.ReachLocation, new Vector3(0, 2, 51), new Vector3(14, 4, 6), null);

            // ---- obj_3: cold store door (code 5830 from the Mission 6 manifest, or hack it); obj_4: search inside
            AccessPanelAt("ColdStorePanel", new Vector3(-25.6f, 0.05f, 70.6f), Vector3.back, coldDoor, "COLD STORE",
                          code: "5830", intelId: "intel_coldstore_code", objectiveId: "obj_3", bypassSeconds: 20f);
            var log = Trigger("Obj4_FlightLog", "obj_4", ObjectiveType.CollectIntel, new Vector3(-31f, 1.5f, 78.4f), new Vector3(2.6f, 3f, 2.4f), null);
            var folder = MeshyArt.SmallModel("IntelFolder", log.transform, new Vector3(0.5f, 0.3f, 0.5f));
            if (folder)
            {
                folder.name = "FlightLog";
                folder.transform.localPosition += new Vector3(0, -0.2f, 0);
                log.GetComponent<ObjectiveTrigger>().spinVisual = folder.transform;
            }

            // ---- obj_5: extraction from the plant helipad
            var padPos = new Vector3(-30f, 0, 102f);
            var extract = Trigger("Obj5_ExtractPad", "obj_5", ObjectiveType.Extract, padPos + new Vector3(0, 1.5f, 0), new Vector3(9, 3, 9), null);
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
            MeshyArt.DressExtraction(extract, new Vector3(padPos.x, padTop, padPos.z), new Vector3(1f, 0f, -0.3f), Sfx("Helicopter_Loop"));

            // ---- river roar from the bottom of the gorge
            var riverClip = Sfx("River_Loop");
            if (riverClip)
                foreach (var x in new[] { 22f, 60f })
                {
                    var a = new GameObject("RiverSound").AddComponent<AudioSource>();
                    a.transform.position = new Vector3(x, River, 0);
                    a.clip = riverClip;
                    a.loop = true;
                    a.playOnAwake = true;
                    a.spatialBlend = 1f;
                    a.volume = 0.8f;
                    a.minDistance = 15f;
                    a.maxDistance = 70f;
                }

            // ---- minimap
            var heli = GameObject.Find("ExtractionHelicopter");
            if (heli) heli.SetActive(false);
            MapBaker.Bake(M07, new Vector2(-95, -130), new Vector2(190, 260), "Halden Dam");
            if (heli) heli.SetActive(true);

            // ---- HQ radio
            var radio = new GameObject("RadioMessages").AddComponent<RadioMessages>();
            radio.lines = new[]
            {
                new RadioMessages.Line { delay = 4f, seconds = 7f, text = "HQ: Supplies behind the rock on your left. There's a scoped rifle on the east ridge, if you want to cover the crossing." },
                new RadioMessages.Line { delay = 8f, seconds = 7f, text = "HQ: Two searchlights and three cameras watch the dam. All of them run through the switchyard." },
                new RadioMessages.Line { delay = 9f, seconds = 7f, text = "HQ: The cold store is the bunker on the west side of the plant. The manifest code was 5830." },
            };

            // ---- player
            var player = BuildPlayer(db, mGun);
            player.transform.position = new Vector3(0, 0, -115);

            // ---- guards
            Guard("Guard_Road", new Vector3(-4, 0, -72), mEnemy, new Vector3(-4, 0, -72), new Vector3(4, 0, -86));
            Guard("Guard_Switchyard", new Vector3(-28, 0, -68), mEnemy, new Vector3(-28, 0, -68), new Vector3(-44, 0, -68), new Vector3(-44, 0, -58), new Vector3(-28, 0, -58));
            Guard("Guard_SouthCheckpoint", new Vector3(-4, 0, -46), mEnemy, new Vector3(-4, 0, -46), new Vector3(4, 0, -46));
            Guard("Guard_SouthRim", new Vector3(-50, 0, -45), mEnemy, new Vector3(-50, 0, -45), new Vector3(50, 0, -45));
            Guard("Guard_Crest", new Vector3(1.5f, 0.05f, -38), mEnemy, new Vector3(1.5f, 0.05f, -38), new Vector3(1.5f, 0.05f, 38));
            Guard("Guard_Hoist", new Vector3(-2, 0.05f, 12), mEnemy, new Vector3(-2, 0.05f, 12), new Vector3(-2, 0.05f, 17));
            Guard("Guard_NorthCheckpoint", new Vector3(-4, 0, 47), mEnemy, new Vector3(-4, 0, 47), new Vector3(4, 0, 47));
            Guard("Guard_NorthRim", new Vector3(-56, 0, 45), mEnemy, new Vector3(-56, 0, 45), new Vector3(56, 0, 45));
            Guard("Guard_ColdStore", new Vector3(-30, 0, 68.5f), mEnemy, new Vector3(-30, 0, 68.5f), new Vector3(-20, 0, 68.5f));
            Guard("Guard_ColdStoreBack", new Vector3(-38, 0, 72), mEnemy, new Vector3(-38, 0, 72), new Vector3(-38, 0, 84), new Vector3(-18, 0, 84));
            Guard("Guard_TurbineHall", new Vector3(24, 0, 64), mEnemy, new Vector3(24, 0, 64), new Vector3(24, 0, 92));
            Guard("Guard_Barracks", new Vector3(-4, 0, 96), mEnemy, new Vector3(-4, 0, 96), new Vector3(12, 0, 96));
            Guard("Guard_Helipad", new Vector3(-40, 0, 108), mEnemy, new Vector3(-40, 0, 108), new Vector3(-20, 0, 108), new Vector3(-20, 0, 96));
            Guard("Guard_Ring", new Vector3(56, 0, 60), mEnemy, new Vector3(56, 0, 60), new Vector3(56, 0, 110), new Vector3(-56, 0, 110), new Vector3(-56, 0, 60));

            BuildHud(player);
            return Save(scene, M07);
        }

        /// <summary>Cold store bunker: 12 x 9 m (x -34..-22, z 71.5..80.5), steel door in the south wall, frost-blue light.</summary>
        static void BuildColdStore(Transform env, Material concrete, Material floor, Material doorMat, out LockedGate door)
        {
            var root = new GameObject("ColdStore").transform;
            root.SetParent(env, false);
            const float H = 3.4f, T = 0.5f;
            Box("Floor", root, new Vector3(-28, 0.03f, 76), new Vector3(11.6f, 0.06f, 8.6f), floor);
            Box("Wall_S_West", root, new Vector3(-31.5f, H / 2, 71.5f), new Vector3(5f, H, T), concrete);
            Box("Wall_S_East", root, new Vector3(-24.5f, H / 2, 71.5f), new Vector3(5f, H, T), concrete);
            Box("Wall_S_Lintel", root, new Vector3(-28, 2.95f, 71.5f), new Vector3(2f, 0.9f, T), concrete);
            Box("Wall_N", root, new Vector3(-28, H / 2, 80.5f), new Vector3(12.5f, H, T), concrete);
            Box("Wall_W", root, new Vector3(-34, H / 2, 76), new Vector3(T, H, 9.5f), concrete);
            Box("Wall_E", root, new Vector3(-22, H / 2, 76), new Vector3(T, H, 9.5f), concrete);
            Box("Roof", root, new Vector3(-28, H + 0.2f, 76), new Vector3(13.2f, 0.4f, 10.2f), concrete);
            MeshyArt.DressProp(Box("LogDesk", root, new Vector3(-31f, 0.5f, 78.4f), new Vector3(1.6f, 1, 1), concrete), "IntelTable", "Buildings");
            CampBuilder.PlaceFacing("ServerRack", root, new Vector3(-33.2f, 0.06f, 74f), Vector3.right, 1, CampBuilder.Col.Box, "BlackSite");
            foreach (var (x, z, yaw) in new[] { (-24f, 78.6f, 0f), (-24f, 76.4f, 12f), (-26f, 79f, 80f) })
                CampBuilder.Place("Crate", root, new Vector3(x, 0.06f, z), yaw, 1, CampBuilder.Col.Box, "Props");
            foreach (var x in new[] { -31f, -25f })
            {
                var l = new GameObject("FrostLight").AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.6f, 0.85f, 1f);
                l.range = 7f;
                l.intensity = 1.5f;
                l.transform.SetParent(root, false);
                l.transform.position = new Vector3(x, 3f, 76f);
            }
            door = SecurityDoorAt("ColdStoreDoor", new Vector3(-28f, 0.06f, 71.5f), 0, doorMat);
        }
    }
}
#endif
