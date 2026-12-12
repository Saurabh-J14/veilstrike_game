#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Veilstrike.Combat;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Finds Meshy models by file name and fits them onto the grey-box placeholders.
    /// Every slot is optional: if a file is missing, the placeholder shape stays.
    ///
    ///   Art/Models/Meshy/Characters/Guard.fbx          rigged soldier (T-pose or any pose)
    ///   Art/Models/Meshy/Characters/Guard_Idle.fbx     animations (same rigged soldier)
    ///   Art/Models/Meshy/Characters/Guard_Walk.fbx
    ///   Art/Models/Meshy/Characters/Guard_Run.fbx
    ///   Art/Models/Meshy/Characters/Guard_Death.fbx    (optional)
    ///   Art/Models/Meshy/Weapons/Pistol.fbx
    ///   Art/Models/Meshy/Weapons/Rifle.fbx
    ///   Art/Models/Meshy/Props/Crate.fbx
    ///   Art/Models/Meshy/Props/IntelFolder.fbx
    /// </summary>
    public static class MeshyArt
    {
        const string Root = MeshyImportSettings.Root;
        const string ControllerPath = "Assets/_Project/Art/Animations/Guard.controller";
        const string WeaponPrefabDir = "Assets/_Project/Prefabs/Weapons";

        // If a model comes in facing the wrong way, change these (degrees) and rebuild the scenes.
        public static float GuardYaw = 0f;
        public static float PistolYaw = 0f;
        public static float RifleYaw = 0f;

        public static GameObject Find(string folder, string fileName)
        {
            string dir = $"{Root}/{folder}";
            if (!AssetDatabase.IsValidFolder(dir)) return null;
            foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { dir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (string.Equals(Path.GetFileNameWithoutExtension(p), fileName, System.StringComparison.OrdinalIgnoreCase))
                    return AssetDatabase.LoadAssetAtPath<GameObject>(p);
            }
            return null;
        }

        /// <summary>Lists which model slots are filled - shown in the menu dialog.</summary>
        public static string Report()
        {
            var slots = new[] { ("Characters", "Guard"), ("Characters", "Guard_Idle"), ("Characters", "Guard_Walk"),
                ("Characters", "Guard_Run"), ("Weapons", "Pistol"), ("Weapons", "Rifle"), ("Props", "Crate"),
                ("Props", "IntelFolder"), ("Buildings", "WallSegment"), ("Buildings", "Barracks"),
                ("Buildings", "RadarBuilding"), ("Buildings", "RadarDish"), ("Buildings", "Watchtower"),
                ("Buildings", "IntelTable"), ("Buildings", "Helipad") };
            var missing = slots.Where(x => !Find(x.Item1, x.Item2)).Select(x => x.Item2).ToList();
            return $"{slots.Length - missing.Count} of {slots.Length} models found." +
                   (missing.Count > 0 ? "\nStill placeholder: " + string.Join(", ", missing) : "");
        }

        static string ReportFull()
        {
            string Line(string folder, string file) => $"{(Find(folder, file) ? "[OK]" : "[ - ]")}  {folder}/{file}";
            return string.Join("\n", new[]
            {
                Line("Characters", "Guard"), Line("Characters", "Guard_Idle"), Line("Characters", "Guard_Walk"),
                Line("Characters", "Guard_Run"), Line("Characters", "Guard_Death"),
                Line("Weapons", "Pistol"), Line("Weapons", "Rifle"),
                Line("Props", "Crate"), Line("Props", "IntelFolder"),
                Line("Buildings", "WallSegment"), Line("Buildings", "Barracks"), Line("Buildings", "RadarBuilding"),
                Line("Buildings", "RadarDish"), Line("Buildings", "Watchtower"), Line("Buildings", "IntelTable"),
                Line("Buildings", "Helipad"),
            });
        }

        // ------------------------------------------------------------------ characters
        static GameObject GuardSource() =>
            Find("Characters", "Guard") ?? Find("Characters", "Guard_Idle") ?? Find("Characters", "Guard_Walk") ?? Find("Characters", "Guard_Run");

        /// <summary>Puts the soldier model on a guard capsule. Returns false if there is no model.</summary>
        public static bool DressGuard(GameObject capsule, float height = 1.85f, string file = null)
        {
            var src = (string.IsNullOrEmpty(file) ? null : Find("Characters", file)) ?? GuardSource();
            if (!src) return false;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            model.name = "Model";
            model.transform.SetParent(capsule.transform, false);
            model.transform.localRotation = Quaternion.identity;
            // Our Blender characters carry a "Front" marker in front of the chest: turn the model so it
            // faces the capsule's forward (+Z), which is the direction the NavMeshAgent walks.
            var front = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Front");
            if (front)
            {
                Vector3 dir = Vector3.ProjectOnPlane(front.position - model.transform.position, Vector3.up);
                if (dir.sqrMagnitude > 0.0001f)
                    model.transform.rotation = Quaternion.AngleAxis(
                        Vector3.SignedAngle(dir, capsule.transform.forward, Vector3.up), Vector3.up) * model.transform.rotation;
            }
            model.transform.rotation = Quaternion.Euler(0f, GuardYaw, 0f) * model.transform.rotation;
            FitHeight(model, height);
            // feet on the ground: capsule center is 1 m above its bottom
            var b = WorldBounds(model);
            var feet = capsule.transform.position + Vector3.down * 1f;
            model.transform.position += new Vector3(feet.x - b.center.x, feet.y - b.min.y, feet.z - b.center.z);
            StripColliders(model);

            // hide the capsule + head sphere, keep their colliders for hits
            foreach (var r in capsule.GetComponentsInChildren<MeshRenderer>(true))
                if (!r.transform.IsChildOf(model.transform)) r.enabled = false;

            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var ctrl = GuardController();
            if (ctrl) animator.runtimeAnimatorController = ctrl;
            AttachRifle(capsule, model, animator);
            capsule.AddComponent<AI.GuardAnimator>();
            capsule.AddComponent<AI.GuardAimIK>();      // bends the spine so the rifle points at the player
            return true;
        }

        /// <summary>
        /// Prisoner model (Characters/Prisoner.fbx: unarmed, with a kneeling "Captive" clip) on a capsule with
        /// a NavMeshAgent. Its own controller: Idle/Walk/Run by Speed, Captive (bool), Die (trigger).
        /// </summary>
        public static bool DressPrisoner(GameObject capsule, float height = 1.8f)
        {
            var src = Find("Characters", "Prisoner");
            if (!src) return false;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            model.name = "Model";
            model.transform.SetParent(capsule.transform, false);
            model.transform.localRotation = Quaternion.identity;
            var front = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Front");
            if (front)
            {
                Vector3 dir = Vector3.ProjectOnPlane(front.position - model.transform.position, Vector3.up);
                if (dir.sqrMagnitude > 0.0001f)
                    model.transform.rotation = Quaternion.AngleAxis(
                        Vector3.SignedAngle(dir, capsule.transform.forward, Vector3.up), Vector3.up) * model.transform.rotation;
            }
            FitHeight(model, height);
            var b = WorldBounds(model);
            var feet = capsule.transform.position + Vector3.down * 1f;
            model.transform.position += new Vector3(feet.x - b.center.x, feet.y - b.min.y, feet.z - b.center.z);
            StripColliders(model);
            foreach (var r in capsule.GetComponentsInChildren<MeshRenderer>(true))
                if (!r.transform.IsChildOf(model.transform)) r.enabled = false;
            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var ctrl = PrisonerController(src);
            if (ctrl) animator.runtimeAnimatorController = ctrl;
            return true;
        }

        const string AgentControllerPath = "Assets/_Project/Art/Animations/Agent.controller";

        /// <summary>
        /// The player's own body controller (Characters/Agent.fbx clips). Three locomotion blend trees picked by the int
        /// "Hold" (0 holstered, 1 rifle, 2 pistol), blended by "Speed" at the PLAYER's speeds (walk 3.5, sprint 6 m/s)
        /// with the clips sped up to match - borrowing the guard controller (walk 1.6) made the agent run-lean at walking
        /// pace. Null if the model has no hold clips (old Agent.fbx).
        /// </summary>
        static AnimatorController cachedAgentController;

        static AnimatorController AgentController(GameObject src)
        {
            if (cachedAgentController) return cachedAgentController;   // every mission shares one: never delete it mid-build
            var clips = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(src)).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToList();
            AnimationClip Get(string n) => clips.FirstOrDefault(c => Short(c.name).Equals(n, System.StringComparison.OrdinalIgnoreCase));
            if (!Get("Walk_Relaxed") || !Get("Walk_Pistol") || !Get("Walk")) return null;

            Directory.CreateDirectory(Path.GetDirectoryName(AgentControllerPath));
            AssetDatabase.DeleteAsset(AgentControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(AgentControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var hold = new AnimatorControllerParameter { name = "Hold", type = AnimatorControllerParameterType.Int, defaultInt = 1 };
            ctrl.AddParameter(hold);
            ctrl.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            var sm = ctrl.layers[0].stateMachine;
            var states = new AnimatorState[3];
            var crouchStates = new AnimatorState[3];
            foreach (var (index, suffix, name) in new[] { (0, "_Relaxed", "Holstered"), (1, "", "Rifle"), (2, "_Pistol", "Pistol") })
            {
                var tree = new BlendTree { name = name, blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
                AssetDatabase.AddObjectToAsset(tree, ctrl);
                tree.hideFlags = HideFlags.HideInHierarchy;
                var kids = new System.Collections.Generic.List<ChildMotion>();
                void Add(string clip, float threshold, float timeScale)
                {
                    var c = Get(clip + suffix) ?? Get(clip);
                    if (c) kids.Add(new ChildMotion { motion = c, threshold = threshold, timeScale = timeScale });
                }
                Add("Idle", 0f, 1f);
                Add("Walk", 3.5f, 1.45f);   // clip strides for 1.6 m/s: sped up for the player's walk
                Add("Run", 6f, 1.3f);
                tree.children = kids.ToArray();
                var st = sm.AddState(name);
                st.motion = tree;
                states[index] = st;

                // crouched: CrouchIdle / CrouchWalk at the player's crouch speed (1.8 m/s)
                var ctree = new BlendTree { name = name + "Crouch", blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
                AssetDatabase.AddObjectToAsset(ctree, ctrl);
                ctree.hideFlags = HideFlags.HideInHierarchy;
                var ckids = new System.Collections.Generic.List<ChildMotion>();
                var ci = Get("CrouchIdle" + suffix) ?? Get("CrouchIdle");
                var cw = Get("CrouchWalk" + suffix) ?? Get("CrouchWalk");
                if (ci) ckids.Add(new ChildMotion { motion = ci, threshold = 0f, timeScale = 1f });
                if (cw) ckids.Add(new ChildMotion { motion = cw, threshold = 1.8f, timeScale = 1.2f });
                if (ckids.Count == 0) continue;
                ctree.children = ckids.ToArray();
                var cst = sm.AddState(name + " Crouched");
                cst.motion = ctree;
                crouchStates[index] = cst;
            }
            sm.defaultState = states[1];
            for (int i = 0; i < 3; i++)
            {
                bool canCrouch = crouchStates[i] != null;
                var t = sm.AddAnyStateTransition(states[i]);
                t.AddCondition(AnimatorConditionMode.Equals, i, "Hold");
                if (canCrouch) t.AddCondition(AnimatorConditionMode.IfNot, 0, "Crouch");
                t.hasExitTime = false;
                t.duration = 0.2f;
                t.canTransitionToSelf = false;
                if (!canCrouch) continue;
                var c = sm.AddAnyStateTransition(crouchStates[i]);
                c.AddCondition(AnimatorConditionMode.Equals, i, "Hold");
                c.AddCondition(AnimatorConditionMode.If, 0, "Crouch");
                c.hasExitTime = false;
                c.duration = 0.25f;
                c.canTransitionToSelf = false;
            }
            AssetDatabase.SaveAssets();
            return ctrl;
        }

        static AnimatorController PrisonerController(GameObject src)
        {
            if (cachedPrisonerController) return cachedPrisonerController;
            var clips = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(src)).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToList();
            AnimationClip Get(string n) => clips.FirstOrDefault(c => Short(c.name).Equals(n, System.StringComparison.OrdinalIgnoreCase));
            AnimationClip idle = Get("Idle"), walk = Get("Walk"), run = Get("Run"), death = Get("Death"), captive = Get("Captive");
            if (!idle && !walk) return null;

            Directory.CreateDirectory(Path.GetDirectoryName(PrisonerControllerPath));
            AssetDatabase.DeleteAsset(PrisonerControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(PrisonerControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Captive", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            var loco = ctrl.CreateBlendTreeInController("Locomotion", out var tree);
            tree.blendParameter = "Speed";
            tree.blendType = BlendTreeType.Simple1D;
            tree.useAutomaticThresholds = false;
            if (idle) tree.AddChild(idle, 0f);
            if (walk) tree.AddChild(walk, 1.6f);
            if (run) tree.AddChild(run, 4.5f);
            var sm = ctrl.layers[0].stateMachine;
            if (captive)
            {
                var kneel = sm.AddState("Captive");
                kneel.motion = captive;
                var toKneel = loco.AddTransition(kneel);
                toKneel.AddCondition(AnimatorConditionMode.If, 0, "Captive");
                toKneel.hasExitTime = false;
                toKneel.duration = 0.1f;
                var up = kneel.AddTransition(loco);
                up.AddCondition(AnimatorConditionMode.IfNot, 0, "Captive");
                up.hasExitTime = false;
                up.duration = 0.6f;          // slow, stiff stand-up
                sm.defaultState = kneel;     // starts on his knees
            }
            else sm.defaultState = loco;
            if (death)
            {
                var dead = sm.AddState("Death");
                dead.motion = death;
                var t = sm.AddAnyStateTransition(dead);
                t.AddCondition(AnimatorConditionMode.If, 0, "Die");
                t.duration = 0.1f;
                t.canTransitionToSelf = false;
            }
            AssetDatabase.SaveAssets();
            cachedPrisonerController = ctrl;
            return ctrl;
        }

        /// <summary>
        /// Third-person body for the player (Characters/Agent.fbx). Feet at the player's root, facing its forward.
        /// Returns the body object (null if there is no model) and its rifle "Muzzle" marker.
        /// </summary>
        public static GameObject DressPlayer(GameObject player, out Transform muzzle, float height = 1.8f)
        {
            muzzle = null;
            // the look: the detailed soldier (Characters/AgentSkin.fbx, Mixamo-rigged); the moves: the clips in
            // Characters/Agent.fbx. Both are Humanoid, so Unity retargets the clips onto the soldier.
            var clipSource = Find("Characters", "Agent");
            var src = Find("Characters", "AgentSkin") ?? clipSource ?? GuardSource();
            if (!src) return null;
            var body = new GameObject("Body");
            body.transform.SetParent(player.transform, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            model.name = "Model";
            model.transform.SetParent(body.transform, false);
            var front = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Front");
            if (front)
            {
                Vector3 dir = Vector3.ProjectOnPlane(front.position - model.transform.position, Vector3.up);
                if (dir.sqrMagnitude > 0.0001f)
                    model.transform.rotation = Quaternion.AngleAxis(
                        Vector3.SignedAngle(dir, player.transform.forward, Vector3.up), Vector3.up) * model.transform.rotation;
            }
            FitHeight(model, height);
            var b = WorldBounds(model);
            var feet = player.transform.position;
            model.transform.position += new Vector3(feet.x - b.center.x, feet.y - b.min.y, feet.z - b.center.z);
            StripColliders(model);
            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            var agentCtrl = clipSource ? AgentController(clipSource) : null;
            if (agentCtrl)
            {
                // unarmed model with rifle / pistol / holstered clips: the carried gun is put in its hands at runtime
                animator.runtimeAnimatorController = agentCtrl;
                body.AddComponent<Player.PlayerBodyWeapon>();
            }
            else
            {
                var ctrl = GuardController();
                if (ctrl) animator.runtimeAnimatorController = ctrl;
                AttachRifle(body, model, animator);
            }
            body.AddComponent<Player.PlayerBodyAnimator>();
            muzzle = FindMuzzle(body);
            return body;
        }

        /// <summary>
        /// Mixamo-style characters come without a gun: put a copy of the rifle model in their hands
        /// (HeldRifle keeps it between the right and left hand at runtime). Models that already
        /// hold a rifle (our Blender soldiers have a "Rifle" part) are left alone.
        /// </summary>
        static void AttachRifle(GameObject owner, GameObject model, Animator animator)
        {
            if (model.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Rifle")) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WeaponPrefabDir}/VM_Rifle.prefab");
            if (!prefab) { Debug.LogWarning("[Meshy] VM_Rifle.prefab missing - characters will be unarmed."); return; }
            var rifle = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(rifle, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            rifle.name = "HeldRifle";
            rifle.transform.SetParent(owner.transform, false);
            foreach (var r in rifle.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            // rough first placement for the editor view; HeldRifle takes over in play mode
            var hand = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (hand) rifle.transform.SetPositionAndRotation(hand.position, owner.transform.rotation);
            owner.AddComponent<HeldRifle>().Setup(animator, rifle.transform);
        }

        /// <summary>
        /// Extraction helicopter (Vehicles/Helicopter.fbx) parked at its landing pose on the pad,
        /// plus HelicopterRotors and an ExtractionSequence on the Extract trigger. False if no model.
        /// </summary>
        public static bool DressExtraction(GameObject trigger, Vector3 padCenter, Vector3 forward, AudioClip engine)
        {
            var src = Find("Vehicles", "Helicopter");
            if (!src) return false;
            var root = new GameObject("ExtractionHelicopter");
            root.transform.SetPositionAndRotation(padCenter, Quaternion.LookRotation(forward));
            var model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            Transform Child(string n) => model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
            var front = Child("Front");
            if (front)
            {
                Vector3 dir = Vector3.ProjectOnPlane(front.position - model.transform.position, Vector3.up);
                if (dir.sqrMagnitude > 0.0001f)
                    model.transform.rotation = Quaternion.AngleAxis(
                        Vector3.SignedAngle(dir, root.transform.forward, Vector3.up), Vector3.up) * model.transform.rotation;
            }
            // rotor hub over the pad centre, skids on the pad
            var main = Child("MainRotor");
            var b = WorldBounds(model);
            Vector3 hub = main ? main.position : b.center;
            model.transform.position += new Vector3(padCenter.x - hub.x, padCenter.y - b.min.y, padCenter.z - hub.z);
            StripColliders(model);

            var audio = root.AddComponent<AudioSource>();
            audio.clip = engine;
            audio.loop = true;
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.rolloffMode = AudioRolloffMode.Linear;
            audio.minDistance = 10f;
            audio.maxDistance = 350f;
            audio.dopplerLevel = 0.6f;
            var rotors = root.AddComponent<World.HelicopterRotors>();
            rotors.Setup(main, Child("TailRotor"), audio);

            var seq = trigger.AddComponent<Missions.ExtractionSequence>();
            var so = new SerializedObject(seq);
            so.FindProperty("helicopter").objectReferenceValue = root.transform;
            so.FindProperty("door").objectReferenceValue = Child("Door");
            so.FindProperty("rotors").objectReferenceValue = rotors;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        /// <summary>The rifle "Muzzle" marker inside a dressed guard, for the muzzle flash and tracers.</summary>
        public static Transform FindMuzzle(GameObject root) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Muzzle");

        /// <summary>
        /// Finds a clip either as its own file (Guard_Walk.fbx) or by name inside any character FBX
        /// (packs like Quaternius ship all clips in one file: "Idle", "Walk", "Run", "Death"...).
        /// </summary>
        static AnimationClip Clip(string file, params string[] keywords)
        {
            var go = Find("Characters", file);
            if (go)
            {
                var own = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(go))
                    .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (own) return own;
            }
            string dir = $"{Root}/Characters";
            if (!AssetDatabase.IsValidFolder(dir)) return null;
            var all = AssetDatabase.FindAssets("t:GameObject", new[] { dir })
                .SelectMany(g => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(g)))
                .OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();
            foreach (var k in keywords)   // exact name first, then "contains", avoiding gun/shoot variants
            {
                var exact = all.FirstOrDefault(c => Short(c.name).Equals(k, System.StringComparison.OrdinalIgnoreCase));
                if (exact) return exact;
            }
            foreach (var k in keywords)
            {
                var hit = all.Where(c => Short(c.name).IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0)
                             .OrderBy(c => c.name.Length).FirstOrDefault();
                if (hit) return hit;
            }
            return null;
        }

        static string Short(string clipName)
        {
            int bar = clipName.LastIndexOf('|');   // Blender exports often name clips "Armature|Walk"
            return bar >= 0 ? clipName.Substring(bar + 1) : clipName;
        }

        static AnimatorController cachedController, cachedPrisonerController;
        const string PrisonerControllerPath = "Assets/_Project/Art/Animations/Prisoner.controller";

        /// <summary>Call once at the start of a scene build: forgets the controller built last time and
        /// extracts textures embedded in character FBX files (Mixamo) so materials are not white.</summary>
        public static void BeginBuild()
        {
            cachedController = null;
            cachedPrisonerController = null;
            cachedAgentController = null;
            PrepareCharacterTextures();
        }

        /// <summary>Mixamo FBX files carry their textures inside. Unity only uses them once extracted
        /// to a folder next to the model; after a reimport the materials pick them up by name.</summary>
        static void PrepareCharacterTextures()
        {
            foreach (var name in new[] { "Guard", "Agent", "AgentSkin" })
            {
                var src = Find("Characters", name);
                if (!src) continue;
                string path = AssetDatabase.GetAssetPath(src);
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (!mi) continue;
                if (mi.userData == "texturesExtracted") continue;
                // Unity searches a "Textures" folder next to the model when it builds the materials
                string dir = $"{Root}/Characters/Textures";
                Directory.CreateDirectory(dir);
                AssetDatabase.Refresh();
                if (mi.ExtractTextures(dir))
                {
                    AssetDatabase.Refresh();
                    mi.userData = "texturesExtracted";
                    mi.SaveAndReimport();
                    Debug.Log($"[Meshy] Extracted textures of {name}.fbx to {dir}");
                }
            }
        }

        static AnimatorController GuardController()
        {
            // one controller shared by every character in the build (rebuilding it per guard
            // deleted the file the earlier guards used -> they stood in a T-pose)
            if (cachedController) return cachedController;
            var idle = Clip("Guard_Idle", "Idle", "Idle_Gun", "Idle_Neutral");
            var walk = Clip("Guard_Walk", "Walk", "Walk_Gun", "Walking");
            var run = Clip("Guard_Run", "Run", "Run_Gun", "Running");
            var death = Clip("Guard_Death", "Death", "Die", "Dying");
            var aim = Clip("Guard_Aim", "Idle_Aiming", "Rifle_Aiming_Idle", "Aiming");
            if (!idle && !walk && !run) return null;

            Directory.CreateDirectory(Path.GetDirectoryName(ControllerPath));
            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var loco = ctrl.CreateBlendTreeInController("Locomotion", out var tree);
            tree.blendParameter = "Speed";
            tree.blendType = BlendTreeType.Simple1D;
            tree.useAutomaticThresholds = false;
            if (idle) tree.AddChild(idle, 0f);
            if (walk) tree.AddChild(walk, 1.6f);
            if (run) tree.AddChild(run, 4.5f);
            if (!idle) tree.AddChild(walk ? walk : run, 0f); // something to show when standing still

            if (aim)
            {
                // standing and shooting: rifle raised to the shoulder
                ctrl.AddParameter("Aim", AnimatorControllerParameterType.Bool);
                var sm0 = ctrl.layers[0].stateMachine;
                var aiming = sm0.AddState("Aim");
                aiming.motion = aim;
                var toAim = loco.AddTransition(aiming);
                toAim.AddCondition(AnimatorConditionMode.If, 0, "Aim");
                toAim.hasExitTime = false;
                toAim.duration = 0.15f;
                var back = aiming.AddTransition(loco);
                back.AddCondition(AnimatorConditionMode.IfNot, 0, "Aim");
                back.hasExitTime = false;
                back.duration = 0.2f;
            }

            if (death)
            {
                ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
                var sm = ctrl.layers[0].stateMachine;
                var dead = sm.AddState("Death");
                dead.motion = death;
                var t = sm.AddAnyStateTransition(dead);
                t.AddCondition(AnimatorConditionMode.If, 0, "Die");
                t.duration = 0.1f;
                t.canTransitionToSelf = false;
            }
            ctrl.layers[0].stateMachine.defaultState = loco;
            AssetDatabase.SaveAssets();
            cachedController = ctrl;
            return ctrl;
        }


        // ------------------------------------------------------------------ props
        /// <summary>
        /// Replaces a grey-box cube with a Meshy prop: the model is fitted inside the cube's size,
        /// then the cube shrinks to the model's bounds and stays as an invisible collider.
        /// </summary>
        public static bool DressProp(GameObject box, string file, string folder = "Props")
        {
            var src = Find(folder, file);
            if (!src) return false;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            model.name = box.name + "_Model";
            model.transform.SetParent(box.transform.parent, false);
            model.transform.position = box.transform.position;
            // keep the importer's axis-conversion rotation (Blender Z-up models carry a -90 X on the root)
            model.transform.rotation = box.transform.rotation * src.transform.rotation;
            FitInside(model, box.transform.lossyScale);
            var b = WorldBounds(model);
            float bottom = box.transform.position.y - box.transform.lossyScale.y * 0.5f;
            model.transform.position += new Vector3(box.transform.position.x - b.center.x, bottom - b.min.y, box.transform.position.z - b.center.z);
            StripColliders(model);
            SetStatic(model);

            b = WorldBounds(model);
            box.transform.position = b.center;
            box.transform.localScale = b.size;
            box.GetComponent<MeshRenderer>().enabled = false;
            if (file == "Watchtower") MakeTowerClimbable(box, model);
            return true;
        }

        /// <summary>
        /// Replaces a watch tower's solid block with the real shape (legs, platform, railings with a gap at the ladder,
        /// roof) and adds a climbable ladder, all placed from the model's PlatformTop / LadderBottom / LadderTop markers.
        /// </summary>
        static void MakeTowerClimbable(GameObject box, GameObject model)
        {
            Transform pt = null, lb = null, lt = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "PlatformTop") pt = t;
                else if (t.name == "LadderBottom") lb = t;
                else if (t.name == "LadderTop") lt = t;
            }
            if (!pt || !lb || !lt) { Debug.LogWarning($"[Veilstrike] {model.name}: no ladder markers - rebuild Watchtower.fbx"); return; }

            Vector3 top = pt.position, ladTop = lt.position, ladBot = lb.position;
            var fwd = top - ladTop; fwd.y = 0;
            float dist = fwd.magnitude;
            fwd /= dist;
            var side = Vector3.Cross(Vector3.up, fwd);
            float s = dist / 1.6f;                     // model scale (ladder top sits 1.6 m from the centre at full size)
            float h = 1.5f * s;                        // half the platform width
            var rot = Quaternion.LookRotation(fwd);
            var root = new GameObject(box.name + "_Collision").transform;
            root.SetParent(box.transform.parent, true);

            void Part(string name, Vector3 centre, Vector3 size)
            {
                var c = new GameObject(name).AddComponent<BoxCollider>();
                c.transform.SetParent(root, true);
                c.transform.SetPositionAndRotation(centre, rot);
                c.size = size;
                c.gameObject.isStatic = true;
            }
            float rail = 1.0f * s, thick = 0.1f * s, ground = ladBot.y;
            Part("Platform", top - Vector3.up * 0.08f * s, new Vector3(2 * h, 0.16f * s, 2 * h));
            Part("RailFar", top + fwd * (h - thick / 2) + Vector3.up * rail / 2, new Vector3(2 * h, rail, thick));
            Part("RailLeft", top - side * (h - thick / 2) + Vector3.up * rail / 2, new Vector3(thick, rail, 2 * h));
            Part("RailRight", top + side * (h - thick / 2) + Vector3.up * rail / 2, new Vector3(thick, rail, 2 * h));
            foreach (float k in new[] { -1f, 1f })   // the ladder side has a gap in the middle
                Part("RailNear", top - fwd * (h - thick / 2) + side * k * 1.0f * s + Vector3.up * rail / 2, new Vector3(1.0f * s, rail, thick));
            float legH = top.y - ground;
            foreach (float a in new[] { -1f, 1f })
            foreach (float c in new[] { -1f, 1f })
                Part("Leg", top + side * a * (h - 0.2f * s) + fwd * c * (h - 0.2f * s) - Vector3.up * legH / 2, new Vector3(0.3f * s, legH, 0.3f * s));
            Part("Roof", top + Vector3.up * 1.75f * s, new Vector3(2 * h + 0.4f * s, 0.14f * s, 2 * h + 0.4f * s));

            box.GetComponent<Collider>().enabled = false;   // the solid block is gone: you can walk under and climb up
            var exit = top - fwd * (h - 0.7f * s);
            World.Ladder.Create(root, ladBot - fwd * 0.05f, ladTop, exit);
        }

        /// <summary>Puts a small Meshy model (e.g. the intel folder) under a parent, fitted inside a size.</summary>
        public static GameObject SmallModel(string file, Transform parent, Vector3 size, string folder = "Props")
        {
            var src = Find(folder, file);
            if (!src) return null;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            model.transform.SetParent(parent, false);
            FitInside(model, size);
            var b = WorldBounds(model);
            model.transform.position += parent.position - b.center;
            StripColliders(model);
            return model;
        }

        // ------------------------------------------------------------------ buildings
        /// <summary>
        /// Tiles a wall module (built along its X axis) over a long grey-box wall. The cube stays as the
        /// invisible collider. Works for walls running along X or Z.
        /// </summary>
        public static bool DressWall(GameObject box, string file = "WallSegment")
        {
            var src = Find("Buildings", file);
            if (!src) return false;

            Vector3 size = box.transform.lossyScale;
            bool alongX = size.x >= size.z;
            float length = alongX ? size.x : size.z;
            float thick = alongX ? size.z : size.x;
            Vector3 dir = alongX ? Vector3.right : Vector3.forward;

            // measure one module at scale 1
            var probe = (GameObject)PrefabUtility.InstantiatePrefab(src);
            var pb = WorldBounds(probe);
            float modLen = Mathf.Max(0.01f, pb.size.x), modH = Mathf.Max(0.01f, pb.size.y), modT = Mathf.Max(0.01f, pb.size.z);
            Object.DestroyImmediate(probe);

            int count = Mathf.Max(1, Mathf.RoundToInt(length / modLen));
            float seg = length / count;
            float bottom = box.transform.position.y - size.y * 0.5f;
            var group = new GameObject(box.name + "_Model").transform;
            group.SetParent(box.transform.parent, false);
            for (int i = 0; i < count; i++)
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(src);
                m.transform.SetParent(group, false);
                m.transform.rotation = (alongX ? Quaternion.identity : Quaternion.Euler(0, 90f, 0)) * src.transform.rotation; // keep axis conversion: walls stand up
                m.transform.localScale = new Vector3(seg / modLen, size.y / modH, thick / modT);
                var b = WorldBounds(m);
                Vector3 target = box.transform.position + dir * (-length / 2 + seg * (i + 0.5f));
                m.transform.position += new Vector3(target.x - b.center.x, bottom - b.min.y, target.z - b.center.z);
                StripColliders(m);
            }
            SetStatic(group.gameObject);
            box.GetComponent<MeshRenderer>().enabled = false;
            return true;
        }

        /// <summary>Stands the radar dish on top of a building and makes its "Dish" part rotate.</summary>
        public static bool PlaceRoofDish(GameObject building, GameObject oldDishBox, float height = 3.2f)
        {
            var src = Find("Buildings", "RadarDish");
            if (!src) return false;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            model.name = "RadarDish_Model";
            model.transform.SetParent(building.transform.parent, false);
            FitHeight(model, height);
            var roof = new Bounds(building.transform.position, building.transform.lossyScale); // box may be hidden
            var b = WorldBounds(model);
            Vector3 spot = new Vector3(roof.center.x + roof.size.x * 0.18f, roof.max.y, roof.center.z);
            model.transform.position += new Vector3(spot.x - b.center.x, spot.y - b.min.y, spot.z - b.center.z);
            StripColliders(model);
            var dish = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Dish");
            if (dish) dish.gameObject.AddComponent<Core.Spinner>().degreesPerSecond = 25f;
            if (oldDishBox) Object.DestroyImmediate(oldDishBox);
            return true;
        }

        // ------------------------------------------------------------------ weapons
        /// <summary>
        /// Makes first-person view-model prefabs for the pistol and rifle and assigns them to the weapon data.
        /// Returns true if at least one gun model exists.
        /// </summary>
        /// <summary>
        /// All weapons: (id, model file in Weapons/, view-model length in metres). Missing weapon assets are created
        /// with sensible stats (shotgun, carbine), every weapon gets its own first-person model from
        /// Tools/Blender/build_weapons.py, and Resources/WeaponCatalog lists them for the Arsenal.
        /// </summary>
        static readonly (string id, string file, float length)[] WeaponModels =
        {
            ("wpn_pistol_sd", "Pistol", 0.3f), ("wpn_smg", "SMG", 0.6f), ("wpn_shotgun", "Shotgun", 0.95f),
            ("wpn_rifle", "Rifle", 0.86f), ("wpn_carbine", "Carbine", 0.8f), ("wpn_sniper", "Sniper", 1.05f),
        };

        public static bool BuildWeaponViewModels(WeaponDefinition pistol, WeaponDefinition rifle, Material fallback)
        {
            bool any = false;
            var all = new List<WeaponDefinition>();
            foreach (var (id, file, length) in WeaponModels)
            {
                var def = EnsureWeapon(id);
                if (!def) continue;
                any |= MakeViewModel(file, def, length, id == "wpn_pistol_sd" ? PistolYaw : RifleYaw);
                all.Add(def);
            }
            // anything without its own model borrows the rifle's
            foreach (var d in all)
                if (!d.viewModelPrefab && rifle && rifle.viewModelPrefab) { d.viewModelPrefab = rifle.viewModelPrefab; EditorUtility.SetDirty(d); }

            const string catPath = "Assets/_Project/Resources/WeaponCatalog.asset";
            var cat = AssetDatabase.LoadAssetAtPath<WeaponCatalog>(catPath);
            if (!cat)
            {
                Directory.CreateDirectory("Assets/_Project/Resources");
                cat = ScriptableObject.CreateInstance<WeaponCatalog>();
                AssetDatabase.CreateAsset(cat, catPath);
            }
            cat.weapons = all;
            cat.sidearms = new List<string> { "wpn_pistol_sd" };
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            return any;
        }

        /// <summary>Loads Data/Weapons/Weapon_[id].asset, creating the newer weapons if they don't exist yet.</summary>
        public static WeaponDefinition EnsureWeapon(string id)
        {
            string path = $"Assets/_Project/Data/Weapons/Weapon_{id}.asset";
            var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
            if (def) return def;
            def = ScriptableObject.CreateInstance<WeaponDefinition>();
            def.weaponId = id;
            switch (id)
            {
                case "wpn_shotgun":
                    def.displayName = "Pump Shotgun"; def.damage = 14; def.pelletsPerShot = 8; def.fireRateRpm = 70; def.automatic = false;
                    def.range = 35; def.hipSpread = 5f; def.aimSpread = 3.5f; def.magazineSize = 6; def.startingReserve = 24;
                    def.reloadSeconds = 3.2f; def.noiseRadius = 45; def.aimFov = 50;
                    break;
                case "wpn_carbine":
                    def.displayName = "Tactical Carbine"; def.damage = 26; def.fireRateRpm = 750; def.automatic = true;
                    def.range = 180; def.hipSpread = 2.6f; def.aimSpread = 0.3f; def.magazineSize = 30; def.startingReserve = 120;
                    def.reloadSeconds = 2.2f; def.noiseRadius = 40; def.aimFov = 38;
                    break;
                default:
                    return null;   // the original four ship with the project
            }
            AssetDatabase.CreateAsset(def, path);
            return def;
        }

        static bool MakeViewModel(string file, WeaponDefinition def, float length, float yaw)
        {
            if (!def) return false;
            var src = Find("Weapons", file);
            if (!src)
            {
                if (def.viewModelPrefab) { def.viewModelPrefab = null; EditorUtility.SetDirty(def); }
                return false;
            }

            var root = new GameObject("VM_" + file);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(src);
            model.transform.SetParent(root.transform, false);

            // point the gun's longest side forward (+Z)
            var b = WorldBounds(model);
            Vector3 s = b.size;
            if (s.x >= s.y && s.x >= s.z) model.transform.localRotation = Quaternion.Euler(0, 90f, 0);
            else if (s.y >= s.x && s.y >= s.z) model.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            // If the model has a "Muzzle" marker (our Blender guns do), make sure the barrel points forward.
            var muzzle = model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Muzzle");
            if (muzzle && muzzle.position.z < WorldBounds(model).center.z)
                model.transform.localRotation = Quaternion.Euler(0, 180f, 0) * model.transform.localRotation;
            model.transform.localRotation = Quaternion.Euler(0, yaw, 0) * model.transform.localRotation;

            b = WorldBounds(model);
            float k = length / Mathf.Max(0.0001f, b.size.z);
            model.transform.localScale *= k;
            b = WorldBounds(model);
            // grip near the socket, barrel extending forward
            model.transform.localPosition += new Vector3(-b.center.x, -b.center.y, -b.min.z - length * 0.35f);
            StripColliders(model);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Directory.CreateDirectory(WeaponPrefabDir);
            string path = $"{WeaponPrefabDir}/VM_{file}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            def.viewModelPrefab = prefab;
            EditorUtility.SetDirty(def);
            return true;
        }

        // ------------------------------------------------------------------ helpers
        static Bounds WorldBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.01f);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static void FitHeight(GameObject go, float height)
        {
            var b = WorldBounds(go);
            if (b.size.y > 0.0001f) go.transform.localScale *= height / b.size.y;
        }

        static void FitInside(GameObject go, Vector3 size)
        {
            var b = WorldBounds(go);
            float k = Mathf.Min(size.x / Mathf.Max(b.size.x, 0.0001f),
                                size.y / Mathf.Max(b.size.y, 0.0001f),
                                size.z / Mathf.Max(b.size.z, 0.0001f));
            go.transform.localScale *= k;
        }

        static void StripColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        }

        static void SetStatic(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
        }
    }
}
#endif
