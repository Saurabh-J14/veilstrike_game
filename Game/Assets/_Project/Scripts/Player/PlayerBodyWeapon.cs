using System.Collections.Generic;
using UnityEngine;
using Veilstrike.Combat;

namespace Veilstrike.Player
{
    /// <summary>
    /// Third-person body: puts the gun the agent actually carries in its hands and picks the matching arm pose.
    ///  - Animator int "Hold": 0 = holstered (empty hands), 1 = rifle grip, 2 = pistol grip.
    ///  - Rifles: grip in the right hand, barrel toward the left hand. Pistols: in the right hand, pointing where the
    ///    body faces. Holstered: no gun shown.
    ///  - <see cref="Muzzle"/> is the shown gun's "Muzzle" marker (third-person muzzle flash).
    /// One copy of each weapon's model is made on first use and kept.
    /// </summary>
    public class PlayerBodyWeapon : MonoBehaviour
    {
        static readonly int HoldId = Animator.StringToHash("Hold");

        [SerializeField] PlayerWeapons weapons;
        [Tooltip("Gun origin relative to the right hand, in gun space (x right, y up, z forward).")]
        [SerializeField] Vector3 rifleGrip = new Vector3(0f, 0.04f, 0.07f);
        [SerializeField] Vector3 pistolGrip = new Vector3(0f, 0.03f, 0.03f);

        Animator animator;
        Transform rightHand, leftHand;
        CameraViewToggle view;
        readonly Dictionary<WeaponDefinition, GameObject> models = new Dictionary<WeaponDefinition, GameObject>();
        GameObject shown;
        WeaponDefinition shownDef;
        bool pistol, lastThird, shownHolstered = true;

        public Transform Muzzle { get; private set; }

        public static bool IsPistol(WeaponDefinition d) => d && d.weaponId.Contains("pistol");

        void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            if (animator && animator.isHuman)
            {
                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            }
            if (!weapons) weapons = GetComponentInParent<PlayerWeapons>();
            view = GetComponentInParent<CameraViewToggle>();
        }

        void Start()
        {
            if (weapons) weapons.WeaponChanged += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (weapons) weapons.WeaponChanged -= Refresh;
        }

        void Refresh()
        {
            if (shown) shown.SetActive(false);
            shown = null;
            Muzzle = null;
            var def = weapons ? weapons.Current : null;
            bool holstered = !weapons || weapons.Holstered || !def;
            shownDef = def;
            shownHolstered = holstered;
            pistol = IsPistol(def);
            if (animator) animator.SetInteger(HoldId, holstered ? 0 : pistol ? 2 : 1);
            if (holstered || !def.viewModelPrefab) return;

            if (!models.TryGetValue(def, out var m) || !m)
            {
                m = Instantiate(def.viewModelPrefab, transform, false);
                m.name = "BodyGun_" + def.weaponId;
                foreach (var c in m.GetComponentsInChildren<Collider>(true)) Destroy(c);
                SetLayer(m, gameObject.layer);
                models[def] = m;
                lastThird = !lastThird;   // force the shadow mode to be applied below
            }
            shown = m;
            shown.SetActive(true);
            foreach (var t in shown.GetComponentsInChildren<Transform>(true))
                if (t.name == "Muzzle") { Muzzle = t; break; }
            if (!Muzzle) Muzzle = shown.transform;
            ApplyShadowMode(true);
        }

        void LateUpdate()
        {
            // also catches changes made before this component subscribed (script start order)
            if (weapons && (weapons.Current != shownDef || weapons.Holstered != shownHolstered)) Refresh();
            bool third = view && view.ThirdPerson;
            if (third != lastThird) ApplyShadowMode(false);
            if (!shown || !rightHand) return;

            Vector3 grip = rightHand.position;
            Vector3 fwd;
            if (pistol || !leftHand) fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up) + Vector3.down * 0.15f;
            else fwd = leftHand.position - grip;
            if (fwd.sqrMagnitude < 0.0004f) return;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, fwd.normalized);
            if (up.sqrMagnitude < 0.0001f) up = transform.up;
            var rot = Quaternion.LookRotation(fwd.normalized, up.normalized);
            shown.transform.SetPositionAndRotation(grip + rot * (pistol ? pistolGrip : rifleGrip), rot);
        }

        /// <summary>First person: the body gun only casts a shadow (the view model is what you see).</summary>
        void ApplyShadowMode(bool force)
        {
            bool third = view && view.ThirdPerson;
            if (!force && third == lastThird) return;
            lastThird = third;
            var mode = third ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            foreach (var m in models.Values)
                if (m) foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = mode;
        }

        static void SetLayer(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
