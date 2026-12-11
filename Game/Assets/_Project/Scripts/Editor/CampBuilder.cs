using UnityEditor;
using UnityEngine;
using Veilstrike.Combat;

namespace Veilstrike.EditorTools
{
    /// <summary>
    /// Places the base-camp models (Tools/Blender/build_camp.py -> Art/Models/Meshy/Camp) in a scene:
    /// each model sits on the ground and gets a simple box collider (cover, bullets, NavMesh).
    /// </summary>
    public static class CampBuilder
    {
        public enum Col { Box, None, Trunk }

        static Bounds Measure(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Instantiate a camp model. Returns the wrapper (yaw applied) or null if the model is missing.</summary>
        public static GameObject Place(string file, Transform parent, Vector3 pos, float yaw = 0f, float scale = 1f,
                                       Col collider = Col.Box, string folder = "Camp")
        {
            var src = MeshyArt.Find(folder, file);
            if (!src) return null;
            var wrap = new GameObject(file);
            wrap.transform.SetParent(parent, false);
            wrap.transform.position = pos;
            var m = (GameObject)PrefabUtility.InstantiatePrefab(src);
            m.transform.SetParent(wrap.transform, false);
            m.transform.localRotation = src.transform.rotation;   // keep the Blender axis conversion
            m.transform.localScale = src.transform.localScale * scale;
            foreach (var c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

            // sit on the ground, centred on pos (measured before the yaw so the collider fits the model)
            var b = Measure(m);
            m.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
            b = Measure(m);
            if (collider != Col.None)
            {
                var bc = wrap.AddComponent<BoxCollider>();
                if (collider == Col.Trunk)
                {
                    bc.center = new Vector3(0, 1.5f * scale, 0);
                    bc.size = new Vector3(0.5f, 3f, 0.5f) * scale;
                }
                else
                {
                    bc.center = b.center - pos;
                    bc.size = b.size;
                }
            }
            wrap.transform.rotation = Quaternion.Euler(0, yaw, 0);
            foreach (var t in wrap.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
            return wrap;
        }

        /// <summary>
        /// Place a model that has a "Front" marker (build_bridge.py) and turn it so its front faces <paramref name="face"/>.
        /// </summary>
        public static GameObject PlaceFacing(string file, Transform parent, Vector3 pos, Vector3 face, float scale = 1f,
                                             Col collider = Col.Box, string folder = "Camp")
        {
            var wrap = Place(file, parent, pos, 0f, scale, collider, folder);
            if (!wrap) return null;
            Transform front = null;
            foreach (var t in wrap.GetComponentsInChildren<Transform>(true)) if (t.name == "Front") front = t;
            if (!front) return wrap;
            var have = Vector3.ProjectOnPlane(front.position - wrap.transform.position, Vector3.up);
            face = Vector3.ProjectOnPlane(face, Vector3.up);
            if (have.sqrMagnitude > 1e-4f && face.sqrMagnitude > 1e-4f)
                wrap.transform.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(have, face, Vector3.up), Vector3.up);
            return wrap;
        }

        /// <summary>Chain-link fence from a to b, tiled with FenceSegment, one collider along the whole run.</summary>
        public static GameObject Fence(Transform parent, Vector3 a, Vector3 b, string name = "Fence")
        {
            var src = MeshyArt.Find("Camp", "FenceSegment");
            if (!src) return null;
            var dir = b - a; dir.y = 0;
            float len = dir.magnitude;
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = (a + b) * 0.5f;
            root.transform.rotation = Quaternion.LookRotation(Vector3.Cross(dir.normalized, Vector3.up)); // local X runs along the fence
            int count = Mathf.Max(1, Mathf.RoundToInt(len / 4f));
            float seg = len / count;
            for (int i = 0; i < count; i++)
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(src);
                m.transform.SetParent(root.transform, false);
                m.transform.localRotation = src.transform.rotation;
                foreach (var c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                var bb = Measure(m);
                float k = seg / Mathf.Max(0.01f, bb.size.x);
                var s = m.transform.localScale; s.x *= k; m.transform.localScale = s;
                bb = Measure(m);
                Vector3 target = root.transform.TransformPoint(new Vector3(-len / 2 + seg * (i + 0.5f), 0, 0));
                m.transform.position += new Vector3(target.x - bb.center.x, a.y - bb.min.y, target.z - bb.center.z);
            }
            // closing post at the far end
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "EndPost";
            Object.DestroyImmediate(post.GetComponent<Collider>());
            post.transform.SetParent(root.transform, false);
            post.transform.localPosition = new Vector3(len / 2, 1.4f, 0);
            post.transform.localScale = new Vector3(0.09f, 1.4f, 0.09f);
            var postMat = root.GetComponentInChildren<Renderer>().sharedMaterial;
            post.GetComponent<Renderer>().sharedMaterial = postMat;

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 1.5f, 0);
            col.size = new Vector3(len, 3f, 0.2f);
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
            return root;
        }

        /// <summary>Helmet / vest / bag lying on the ground (model from Resources/Pickups), glowing in its level colour.</summary>
        public static Pickup Gear(Transform parent, GearSlot slot, int level, Vector3 pos)
        {
            var p = Pickup(parent, PickupKind.Gear, pos, height: 0.2f,
                           resourceModel: Combat.Pickup.ModelName(PickupKind.Gear, default, slot, level));
            p.name = $"Pickup_{slot}_L{level}";
            p.gear = slot;
            p.gearLevel = level;
            var glow = p.GetComponentInChildren<Light>();
            if (glow) { glow.color = GearInfo.LevelColor(level); glow.intensity = 1.6f; }
            return p;
        }

        /// <summary>Medkit / bandage that goes into the bag.</summary>
        public static Pickup Item(Transform parent, ItemType type, int count, Vector3 pos)
        {
            var p = Pickup(parent, PickupKind.Item, pos, height: 0.15f,
                           resourceModel: Combat.Pickup.ModelName(PickupKind.Item, type, default, 1));
            p.name = "Pickup_" + type;
            p.item = type;
            p.itemCount = count;
            return p;
        }

        /// <summary>A pickup with a model (Camp/Medkit, Camp/AmmoBox, or the weapon's own model).</summary>
        public static Pickup Pickup(Transform parent, PickupKind kind, Vector3 pos, WeaponDefinition weapon = null,
                                    int ammo = 30, float heal = 50f, string modelFile = null, float height = 0.35f,
                                    string resourceModel = null)
        {
            var go = new GameObject("Pickup_" + (kind == PickupKind.Health ? "Medkit" : weapon ? weapon.weaponId : kind.ToString()));
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var p = go.AddComponent<Pickup>();
            p.kind = kind;
            p.weapon = weapon;
            p.ammo = ammo;
            p.heal = heal;
            GameObject model = null;
            var res = string.IsNullOrEmpty(resourceModel) ? null
                    : AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Resources/Pickups/{resourceModel}.fbx");
            if (res)
            {
                model = (GameObject)PrefabUtility.InstantiatePrefab(res);
                model.transform.SetParent(go.transform, false);
                model.transform.localRotation = Quaternion.Euler(0f, (pos.x * 37f + pos.z * 53f) % 360f, 0f);   // real size, set down at an angle
                p.animate = false;
            }
            else if (!string.IsNullOrEmpty(modelFile))
            {
                var src = MeshyArt.Find("Camp", modelFile);
                if (src)
                {
                    model = (GameObject)PrefabUtility.InstantiatePrefab(src);
                    model.transform.SetParent(go.transform, false);
                    model.transform.localRotation = src.transform.rotation;
                    model.transform.localScale = src.transform.localScale;   // real size
                }
            }
            else if (weapon && weapon.viewModelPrefab)
            {
                model = (GameObject)PrefabUtility.InstantiatePrefab(weapon.viewModelPrefab);
                model.transform.SetParent(go.transform, false);
                // a gun lying on its side on the ground, real size
                model.transform.localRotation = Quaternion.Euler(0, 90 + (pos.x * 29f) % 60f - 30f, 90);
            }
            if (model)
            {
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                var holder = new GameObject("Visual").transform;
                holder.SetParent(go.transform, false);
                var b = Measure(model);
                model.transform.SetParent(holder, true);
                // sit it on the ground (bottom of the model at the pickup's position), no floating
                model.transform.position += holder.position - new Vector3(b.center.x, b.min.y, b.center.z);
                p.visual = holder;
                p.animate = false;
            }
            // soft glow light so it can be spotted in shadows
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.transform.localPosition = Vector3.up * 0.8f;
            light.type = LightType.Point;
            light.range = 1.6f;      // faint, just enough to spot it in the dark
            light.intensity = 0.5f;
            light.color = kind == PickupKind.Health ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.8f, 0.4f);
            light.shadows = LightShadows.None;
            return p;
        }
    }
}
