#if UNITY_EDITOR
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Veilstrike.Combat;
using Veilstrike.Missions;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Mission 2 - SILENT BRIDGE (scene M02_Bridge), at dawn.
    ///   South bank: you start on the road; containers, rocks and a sandbag post guard the bridge's south end.
    ///   River (east-west, z = -8..28): a 44 m steel truss bridge on one pier; the banks are walled off, so the
    ///   bridge is the only crossing. A guard patrols the deck.
    ///   North bank: the checkpoint - concrete chicane, boom gate, booth, watchtower, convoy trucks waiting to cross,
    ///   and the fenced convoy yard: locked sliding gate (code 4719 from the Mission 1 logs, or hack it), with the
    ///   command post and the terminal inside.
    ///   West, on the north bank: a jetty with the extraction boat.
    /// Objectives match Mission_m02: obj_1 reach the checkpoint, obj_2 hack the terminal, obj_3 extract by boat,
    /// bonus_stealth stay undetected.
    /// </summary>
    public static partial class StarterSceneBuilder
    {
        const float RiverZ = 10f, RiverHalf = 13f, RiverDepth = 4.5f, WaterY = -1.4f;
        const string M02 = "M02_Bridge";

        static string BuildMission02(MissionDatabase db)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---- dawn: low warm sun from the east, cool shadows, morning haze over the water
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.74f, 0.52f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(14f, -75f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.52f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.45f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.17f, 0.16f, 0.15f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.78f, 0.67f, 0.6f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 380f;

            CreateBootstrap(db, "m02");

            var mConcrete = Mat("M_Concrete", new Color(0.55f, 0.55f, 0.52f));
            var mMetal = Mat("M_Metal", new Color(0.3f, 0.33f, 0.36f));
            var mEnemy = Mat("M_Enemy", new Color(0.55f, 0.15f, 0.12f));
            var mGun = Mat("M_Gun", new Color(0.12f, 0.12f, 0.13f));
            var mRoad = Mat("M_Road", new Color(0.3f, 0.27f, 0.21f));
            var mWater = Mat("M_Water", new Color(0.1f, 0.19f, 0.2f));
            mWater.SetFloat("_Smoothness", 0.93f);
            mWater.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mWater);

            var wPistol = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_pistol_sd.asset");
            var wRifle = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_rifle.asset");
            var wSmg = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_smg.asset");
            var wSniper = AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/Weapon_wpn_sniper.asset");
            var wCarbine = MeshyArt.EnsureWeapon("wpn_carbine");
            guardRifle = wRifle;

            // ---- terrain with the river valley
            var env = new GameObject("Environment").transform;
            TerrainBuilder.Build(env, new TerrainBuilder.Settings
            {
                size = 760f, height = 140f, flatHalf = 80f, flatCenter = Vector2.zero, seed = 23, name = M02,
                riverHalfWidth = RiverHalf, riverZ = RiverZ, riverDepth = RiverDepth,
                dirt = new[] { new Rect(-3.5f, -80, 7, 68), new Rect(-3.5f, 32, 7, 48), new Rect(-24, 34, 48, 22), new Rect(-52, 28, 16, 10) },
            });

            // water surface (no collider - the banks are walled off) + roads
            var water = Box("River", env, new Vector3(0, WaterY, RiverZ), new Vector3(760, 0.02f, 34), mWater);
            Object.DestroyImmediate(water.GetComponent<Collider>());
            water.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var (z, len) in new[] { (-46f, 68f), (56f, 48f) })
                Object.DestroyImmediate(Box("Road", env, new Vector3(0, 0.03f, z), new Vector3(7, 0.01f, len), mRoad).GetComponent<Collider>());

            // ---- the bridge: one span on a centre pier; colliders for the deck and the two truss sides
            var bridge = CampBuilder.Place("Bridge", env, new Vector3(0, -1.14f, RiverZ), 0, 1, CampBuilder.Col.None, "Bridge");
            CampBuilder.Place("BridgePier", env, new Vector3(0, -7.14f, RiverZ), 0, 1, CampBuilder.Col.Box, "Bridge");
            Invisible("BridgeDeck_Col", env, new Vector3(0, -0.05f, RiverZ), new Vector3(8, 0.4f, 44));
            Invisible("BridgeSide_W_Col", env, new Vector3(-4.15f, 3f, RiverZ), new Vector3(0.5f, 6f, 44));
            Invisible("BridgeSide_E_Col", env, new Vector3(4.15f, 3f, RiverZ), new Vector3(0.5f, 6f, 44));
            if (!bridge) Box("Bridge_Placeholder", env, new Vector3(0, -0.05f, RiverZ), new Vector3(8, 0.4f, 44), mConcrete);

            // ---- bank walls (invisible): the bridge and the jetty are the only ways onto the water
            float south = RiverZ - RiverHalf - 4.5f, north = RiverZ + RiverHalf + 4.5f;
            BankWall("BankWall_S_W", -380f, -4.4f, south);
            BankWall("BankWall_S_E", 4.4f, 380f, south);
            BankWall("BankWall_N_W", -380f, -46.6f, north);
            BankWall("BankWall_N_Mid", -43.4f, -4.4f, north);
            BankWall("BankWall_N_E", 4.4f, 380f, north);
            void BankWall(string name, float x0, float x1, float z) =>
                Invisible(name, env, new Vector3((x0 + x1) / 2, 1.5f, z), new Vector3(x1 - x0, 6f, 1f));

            // ---- jetty + extraction boat (north bank, west)
            var dockPos = new Vector3(-45f, -2.5f, north - 5.5f);
            CampBuilder.Place("Dock", env, dockPos, 0, 1, CampBuilder.Col.None, "Bridge");
            Invisible("Dock_Col", env, new Vector3(-45f, -0.1f, north - 5.5f), new Vector3(3f, 0.4f, 12f));
            Invisible("Dock_Side_W", env, new Vector3(-46.6f, 1.5f, north - 5.5f), new Vector3(0.2f, 3f, 12f));
            Invisible("Dock_Side_E", env, new Vector3(-43.4f, 1.5f, north - 5.5f), new Vector3(0.2f, 3f, 12f));
            Invisible("Dock_End", env, new Vector3(-45f, 1.5f, north - 11.6f), new Vector3(3.4f, 3f, 0.2f));
            var boat = CampBuilder.PlaceFacing("PatrolBoat", env, new Vector3(-41.9f, WaterY - 0.45f, north - 6.5f), Vector3.left, 1,
                                               CampBuilder.Col.None, "Bridge");
            if (boat) boat.isStatic = false;

            // ---- south bank: approach cover and the bridge post
            CampBuilder.Place("Container", env, new Vector3(10, 0, -21), 80, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("Container", env, new Vector3(-12, 0, -25), 10, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("JerseyBarrier", env, new Vector3(-1.8f, 0, -17.5f), 90, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("JerseyBarrier", env, new Vector3(1.8f, 0, -20.5f), 90, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("SandbagWall", env, new Vector3(-6.5f, 0, -14), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(6.5f, 0, -14), 0);
            CampBuilder.Place("Rock", env, new Vector3(-15, 0, -41), 20, 2.2f);
            CampBuilder.Place("Rock", env, new Vector3(17, 0, -33), 70, 1.8f);
            CampBuilder.Place("Rock", env, new Vector3(-34, 0, -29), 140, 2.5f);
            CampBuilder.Place("BarrelGroup", env, new Vector3(13.5f, 0, -24), 30);
            foreach (var x in new[] { -5f, 5f })
                CampBuilder.Place("LampPost", env, new Vector3(x, 0, -12.5f), x < 0 ? 0 : 180, 1, CampBuilder.Col.Trunk);

            // ---- north bank: the checkpoint
            CampBuilder.Place("JerseyBarrier", env, new Vector3(-1.8f, 0, 35.5f), 90, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("JerseyBarrier", env, new Vector3(1.8f, 0, 38.5f), 90, 1, CampBuilder.Col.Box, "Bridge");
            if (!BoomBarrier(env, new Vector3(1.2f, 0, 42f), 0))
                CampBuilder.Place("GateBarrier", env, new Vector3(1.6f, 0, 42f), 0, 1, CampBuilder.Col.Box);
            CampBuilder.PlaceFacing("GuardBooth", env, new Vector3(-5.6f, 0, 42f), Vector3.right, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("SandbagWall", env, new Vector3(9, 0, 37), 0);
            CampBuilder.Place("SandbagWall", env, new Vector3(-10, 0, 37), 0);
            MeshyArt.DressProp(Box("Watchtower_N", env, new Vector3(-17, 3, 48), new Vector3(3, 6, 3), mMetal), "Watchtower", "Buildings");
            CampBuilder.Place("Container", env, new Vector3(21.5f, 0, 42.5f), 0, 1, CampBuilder.Col.Box, "Bridge");
            // convoy yard: fenced, the terminal inside; locked sliding gate on the road side
            CampBuilder.Fence(env, new Vector3(6, 0, 38), new Vector3(26, 0, 38), "YardFence_S");
            CampBuilder.Fence(env, new Vector3(26, 0, 38), new Vector3(26, 0, 58), "YardFence_E");
            CampBuilder.Fence(env, new Vector3(26, 0, 58), new Vector3(6, 0, 58), "YardFence_N");
            CampBuilder.Fence(env, new Vector3(6, 0, 58), new Vector3(6, 0, 54), "YardFence_W_North");
            CampBuilder.Fence(env, new Vector3(6, 0, 46), new Vector3(6, 0, 38), "YardFence_W_South");
            CampBuilder.Place("Container", env, new Vector3(-21, 0, 38.5f), 90, 1, CampBuilder.Col.Box, "Bridge");
            CampBuilder.Place("Truck", env, new Vector3(1.5f, 0, 55), 180);
            CampBuilder.Place("Truck", env, new Vector3(1.5f, 0, 66), 180);
            CampBuilder.Place("Generator", env, new Vector3(19.6f, 0, 50f), 90);
            CampBuilder.Place("BarrelGroup", env, new Vector3(-9, 0, 50), 0);
            CampBuilder.Place("Tent", env, new Vector3(-12, 0, 56), 90);
            foreach (var (x, z, yaw) in new[] { (-6f, 33.5f, 0f), (6f, 33.5f, 180f), (8.5f, 45f, 90f), (-8f, 46f, 0f) })
                CampBuilder.Place("LampPost", env, new Vector3(x, 0, z), yaw, 1, CampBuilder.Col.Trunk);

            // command post with the terminal (glowing screens + a little light so you can spot it)
            CampBuilder.Place("CommandPost", env, new Vector3(13, 0, 48), 0, 1, CampBuilder.Col.None, "Bridge");
            var terminal = CampBuilder.PlaceFacing("Terminal", env, new Vector3(13, 0, 48.6f), Vector3.back, 1, CampBuilder.Col.Box, "Bridge");
            if (!terminal) Box("Terminal_Placeholder", env, new Vector3(13, 0.5f, 48.6f), new Vector3(1.8f, 1f, 0.8f), mMetal);
            var screenLight = new GameObject("TerminalGlow").AddComponent<Light>();
            screenLight.type = LightType.Point;
            screenLight.color = new Color(0.35f, 1f, 0.6f);
            screenLight.range = 3.5f;
            screenLight.intensity = 1.6f;
            screenLight.transform.position = new Vector3(13, 1.4f, 47.8f);

            // jetty area: crates and barrels
            CampBuilder.Place("BarrelGroup", env, new Vector3(-40, 0, 32), 60);
            MeshyArt.DressProp(Box("Crate_Dock_1", env, new Vector3(-49, 0.6f, 32), new Vector3(2, 1.2f, 2), mMetal), "Crate");
            MeshyArt.DressProp(Box("Crate_Dock_2", env, new Vector3(-50.5f, 0.6f, 34.5f), new Vector3(2, 1.2f, 2), mMetal), "Crate");

            // ---- woods on both banks (clear of the road, the checkpoint, the jetty and the water)
            Random.InitState(4321);
            int trees = 0;
            for (int tries = 0; tries < 600 && trees < 90; tries++)
            {
                var pt = new Vector3(Random.Range(-76f, 76f), 0, Random.Range(-76f, 76f));
                bool river = Mathf.Abs(pt.z - RiverZ) < RiverHalf + 9f;
                bool road = Mathf.Abs(pt.x) < 10f;
                bool checkpoint = pt.x > -28 && pt.x < 28 && pt.z > 30 && pt.z < 72;
                bool jetty = pt.x > -56 && pt.x < -32 && pt.z > 26 && pt.z < 42;
                bool southPost = pt.x > -20 && pt.x < 22 && pt.z > -46 && pt.z < -10;
                bool start = (new Vector2(pt.x, pt.z) - new Vector2(0, -68)).magnitude < 10;
                if (river || road || checkpoint || jetty || southPost || start) continue;
                float pick = Random.value;
                string kind = pick < 0.45f ? "BroadleafTree" : pick < 0.75f ? "PineTree" : "PineTree_B";
                if (!CampBuilder.Place(kind, env, pt, Random.Range(0f, 360f), Random.Range(0.85f, 1.4f), CampBuilder.Col.Trunk)) continue;
                trees++;
                if (Random.value < 0.6f)
                    CampBuilder.Place("Bush", env, pt + new Vector3(Random.Range(-2.5f, 2.5f), 0, Random.Range(-2.5f, 2.5f)),
                                      Random.Range(0f, 360f), Random.Range(0.7f, 1.4f), CampBuilder.Col.None);
            }
            // reeds / bushes along the banks
            for (int i = 0; i < 40; i++)
            {
                float x = Random.Range(-75f, 75f);
                if (Mathf.Abs(x) < 7f || (x > -50 && x < -40)) continue;
                float z = Random.value < 0.5f ? south - Random.Range(0.5f, 3f) : north + Random.Range(0.5f, 3f);
                CampBuilder.Place("Bush", env, new Vector3(x, 0, z), Random.Range(0f, 360f), Random.Range(0.8f, 1.5f), CampBuilder.Col.None);
            }

            // ---- supplies
            var supplies = new GameObject("Supplies").transform;
            // scout's cache behind the big rock west of the road
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(-21.5f, 0, -42.5f), wPistol, 24, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Item(supplies, ItemType.Bandage, 2, new Vector3(-21f, 0, -44.2f));
            CampBuilder.Gear(supplies, GearSlot.Bag, 1, new Vector3(-22.8f, 0, -44.6f));
            // SMG on the container by the road, sniper rifle on the west rise covering the bridge
            CampBuilder.Place("AmmoCrate", env, new Vector3(12.5f, 0, -18.5f), 10);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(12.5f, 0.5f, -18.5f), wSmg, wSmg ? wSmg.startingReserve : 60, height: 0.25f);
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(14f, 0, -18.2f), wSmg, 60, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Place("AmmoCrate", env, new Vector3(-39.5f, 0, -24f), 60);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(-39.5f, 0.5f, -24f), wSniper, wSniper ? wSniper.startingReserve : 15, height: 0.25f);
            CampBuilder.Gear(supplies, GearSlot.Helmet, 1, new Vector3(-8.5f, 0, -29.5f));
            CampBuilder.Gear(supplies, GearSlot.Vest, 1, new Vector3(8.5f, 0, -24.5f));
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-8.5f, 0, -15.5f));
            // north bank: better gear inside the checkpoint
            CampBuilder.Item(supplies, ItemType.Medkit, 1, new Vector3(-7.4f, 0, 44.6f));
            CampBuilder.Gear(supplies, GearSlot.Helmet, 2, new Vector3(-15f, 0, 46.2f));
            CampBuilder.Gear(supplies, GearSlot.Vest, 2, new Vector3(10.4f, 0, 50.2f));
            CampBuilder.Place("AmmoCrate", env, new Vector3(18f, 0, 41f), 0);
            CampBuilder.Pickup(supplies, PickupKind.Weapon, new Vector3(18f, 0.5f, 41f), wCarbine, wCarbine ? wCarbine.startingReserve : 90, height: 0.25f);
            CampBuilder.Pickup(supplies, PickupKind.Ammo, new Vector3(4.2f, 0, 53.5f), wRifle, 60, modelFile: "AmmoBox", height: 0.15f);
            CampBuilder.Gear(supplies, GearSlot.Bag, 2, new Vector3(-38f, 0, 34f));
            CampBuilder.Item(supplies, ItemType.Bandage, 2, new Vector3(-47.5f, 0, 34.5f));

            // ---- NavMesh
            var surface = env.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            string navPath = $"{ScenesDir}/{M02}_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            // ---- objectives (ids match Mission_m02)
            Trigger("Obj1_CrossBridge", "obj_1", ObjectiveType.ReachLocation, new Vector3(0, 2, 33.5f), new Vector3(8, 4, 3), null);
            var yardGate = SlidingGate("YardGate", new Vector3(6.25f, 0, 50f), -90, slide: -8.1f, width: 8.3f);
            AccessPanelAt("YardGatePanel", new Vector3(4.9f, 0, 45.2f), Vector3.left, yardGate, "CONVOY YARD GATE",
                          code: "4719", intelId: "intel_checkpoint_code", objectiveId: "obj_2", bypassSeconds: 14f);
            var hack = Trigger("Obj3_HackTerminal", "obj_3", ObjectiveType.HackTerminal, new Vector3(13, 1.2f, 47.2f), new Vector3(3f, 2.4f, 2.6f), null);
            var ht = hack.GetComponent<ObjectiveTrigger>();
            ht.holdSeconds = 6f;
            ht.completeMessage = "Terminal hacked. Convoy route downloaded - get to the boat.";
            Trigger("Obj4_ExtractBoat", "obj_4", ObjectiveType.Extract, new Vector3(-45f, 1.2f, north - 9f), new Vector3(3f, 2.5f, 5f), null);

            // ---- river sound along the water
            var riverClip = Sfx("River_Loop");
            if (riverClip)
                foreach (var x in new[] { -40f, 0f, 40f })
                {
                    var a = new GameObject("RiverSound").AddComponent<AudioSource>();
                    a.transform.position = new Vector3(x, WaterY, RiverZ);
                    a.clip = riverClip;
                    a.loop = true;
                    a.playOnAwake = true;
                    a.spatialBlend = 1f;
                    a.volume = 0.55f;
                    a.rolloffMode = AudioRolloffMode.Linear;
                    a.minDistance = 8f;
                    a.maxDistance = 70f;
                }

            // ---- minimap
            MapBaker.Bake(M02, new Vector2(-80, -80), new Vector2(160, 160), "Silent Bridge");

            // ---- HQ radio
            var radio = new GameObject("RadioMessages").AddComponent<World.RadioMessages>();
            radio.lines = new[]
            {
                new World.RadioMessages.Line { delay = 4f, seconds = 7f, text = "HQ: Scout's cache is behind the big rock west of the road. A rifle with a scope is up on the west rise." },
                new World.RadioMessages.Line { delay = 8f, seconds = 6f, text = "HQ: Once you have the data, a boat is waiting at the jetty, west along the north bank." },
            };

            // ---- player
            var player = BuildPlayer(db, mGun);
            player.transform.position = new Vector3(0, 0, -68);

            // ---- guards
            Guard("Guard_BridgeSouth", new Vector3(-4, 0, -15.5f), mEnemy, new Vector3(-4, 0, -15.5f), new Vector3(4, 0, -15.5f));
            Guard("Guard_Bridge", new Vector3(0, 0, -9), mEnemy, new Vector3(-1.5f, 0.15f, -9), new Vector3(1.5f, 0.15f, 29));
            Guard("Guard_Gate", new Vector3(-3, 0, 40), mEnemy, new Vector3(-3, 0, 40.5f), new Vector3(4.5f, 0, 40.5f));
            Guard("Guard_Terminal", new Vector3(9, 0, 45), mEnemy,
                  new Vector3(9, 0, 45), new Vector3(17, 0, 45), new Vector3(17, 0, 53), new Vector3(9, 0, 53));
            Guard("Guard_Tower", new Vector3(-15, 0, 44), mEnemy, new Vector3(-15, 0, 44), new Vector3(-22, 0, 53), new Vector3(-12, 0, 52));
            Guard("Guard_Convoy", new Vector3(5, 0, 52), mEnemy,
                  new Vector3(5, 0, 51), new Vector3(5, 0, 69), new Vector3(-2.5f, 0, 69), new Vector3(-2.5f, 0, 51));
            Guard("Guard_Jetty", new Vector3(-40, 0, 33), mEnemy, new Vector3(-42, 0, 32.5f), new Vector3(-28, 0, 33), new Vector3(-36, 0, 38));

            BuildHud(player);
            return Save(scene, M02);
        }

        /// <summary>A collider with no visible mesh (walls along the river, the bridge deck).</summary>
        static GameObject Invisible(string name, Transform parent, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
            return go;
        }
    }
}
#endif
