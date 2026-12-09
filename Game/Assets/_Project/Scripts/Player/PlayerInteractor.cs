using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Combat;
using Veilstrike.Controls;
using Veilstrike.UI;

namespace Veilstrike.Player
{
    /// <summary>
    /// Collects pickups near the agent:
    ///   ammo / medkits / rounds for a gun you already carry - taken automatically
    ///   a new weapon - shows a TAKE (or SWAP when your hands are full) button; E key on PC
    /// Also shows a small "+30 RIFLE AMMO" / "+50 HEALTH" toast.
    /// </summary>
    [RequireComponent(typeof(PlayerWeapons))]
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] AudioClip pickupSound;

        PlayerWeapons weapons;
        Health health;
        AudioSource audioSource;
        Pickup offered;

        // UI
        GameObject promptRoot;
        TextMeshProUGUI promptTitle, promptAction;
        TextMeshProUGUI toast;
        float toastUntil;

        void Awake()
        {
            weapons = GetComponent<PlayerWeapons>();
            health = GetComponent<Health>();
            audioSource = GetComponent<AudioSource>();
        }

        void Start() => BuildUI();
        void OnDisable() { if (promptRoot) promptRoot.SetActive(false); offered = null; }

        void BuildUI()
        {
            var canvas = UIKit.Canvas("InteractUI", 20);
            var root = (RectTransform)canvas.transform;

            var rt = UIKit.Rect("Prompt", root, new Vector2(0.5f, 0), new Vector2(0, 250), new Vector2(560, 120));
            var bg = UIKit.Panel(rt, new Color(0.04f, 0.06f, 0.08f, 0.85f));
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(GameInput.PressInteract);
            rt.gameObject.AddComponent<PressScale>();
            var icon = UIKit.Rect("Icon", rt, new Vector2(0, 0.5f), new Vector2(70, 0), new Vector2(84, 84));
            UIKit.Image(icon, UIKit.Accent, "Circle");
            var ic = UIKit.Rect("Glyph", icon, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48, 48));
            UIKit.Image(ic, new Color(0.08f, 0.06f, 0.03f), "Icon_Weapon");
            promptAction = UIKit.Label(rt, "TAKE", 24, new Vector2(0, 0.5f), new Vector2(330, 22), new Vector2(400, 34),
                                       UIKit.Accent, TextAlignmentOptions.Left, FontStyles.Bold);
            promptAction.characterSpacing = 6;
            promptTitle = UIKit.Label(rt, "", 32, new Vector2(0, 0.5f), new Vector2(330, -16), new Vector2(400, 44),
                                      UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            promptRoot = rt.gameObject;
            promptRoot.SetActive(false);

            toast = UIKit.Label(root, "", 30, new Vector2(0.5f, 0.5f), new Vector2(0, -120), new Vector2(900, 50),
                                UIKit.Success, TextAlignmentOptions.Center, FontStyles.Bold);
            toast.outlineWidth = 0.2f;
            toast.outlineColor = new Color32(0, 0, 0, 180);
        }

        void Update()
        {
            if (health && health.IsDead) { Show(null); return; }
            Pickup nearest = null;
            float best = float.MaxValue;
            var pos = transform.position + Vector3.up * 0.5f;
            var list = Pickup.All;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var p = list[i];
                if (!p) continue;
                float d = (p.Position - pos).sqrMagnitude;
                if (d > p.radius * p.radius) continue;
                if (TryAutoCollect(p)) continue;
                if (p.kind == PickupKind.Weapon && d < best) { best = d; nearest = p; }
            }
            Show(nearest);
            if (GameInput.ConsumeInteract() && offered) TakeWeapon(offered);
            if (toast && toast.text.Length > 0 && Time.time > toastUntil) toast.text = "";
        }

        /// <summary>Ammo, medkits and rounds for a carried gun are taken without asking.</summary>
        bool TryAutoCollect(Pickup p)
        {
            switch (p.kind)
            {
                case PickupKind.Health:
                    if (!health || health.Current >= health.Max - 0.5f) return false;
                    float before = health.Current;
                    health.Heal(p.heal);
                    Toast($"+{Mathf.RoundToInt(health.Current - before)} HEALTH");
                    Collected(p);
                    return true;
                case PickupKind.Ammo:
                {
                    string id = p.weapon ? p.weapon.weaponId : weapons.Current ? weapons.Current.weaponId : null;
                    if (id == null) return false;
                    int took = weapons.TakeAmmo(id, p.ammo);
                    if (took <= 0) return false;
                    Toast($"+{took} {(p.weapon ? p.weapon.displayName : weapons.Current.displayName).ToUpper()} AMMO");
                    Collected(p);
                    return true;
                }
                case PickupKind.Weapon:
                {
                    if (!p.weapon || !weapons.HasWeapon(p.weapon.weaponId)) return false;
                    int rounds = Mathf.Max(0, p.ammo) + Mathf.Max(0, p.magazine);
                    int took = weapons.TakeAmmo(p.weapon.weaponId, rounds);
                    if (took <= 0) return false; // already full: leave it lying there
                    Toast($"+{took} {p.weapon.displayName.ToUpper()} AMMO");
                    Collected(p);
                    return true;
                }
            }
            return false;
        }

        void TakeWeapon(Pickup p)
        {
            if (!p || !p.weapon) return;
            if (weapons.IsFull)
            {
                var old = weapons.RemoveForSwap(out int m, out int r);
                Pickup.SpawnWeapon(old, m, r, transform.position + transform.forward * 0.8f + Vector3.up * 0.1f);
                Toast($"SWAPPED {old.displayName.ToUpper()} FOR {p.weapon.displayName.ToUpper()}");
            }
            else Toast($"TOOK {p.weapon.displayName.ToUpper()}");
            int mag = p.magazine < 0 ? p.weapon.magazineSize : p.magazine;
            weapons.Give(p.weapon, mag, p.ammo);
            Collected(p);
        }

        void Collected(Pickup p)
        {
            if (audioSource && pickupSound) audioSource.PlayOneShot(pickupSound, 0.8f);
            p.Consume();
        }

        void Show(Pickup p)
        {
            offered = p;
            if (!promptRoot) return;
            promptRoot.SetActive(p != null);
            if (!p) return;
            promptAction.text = weapons.IsFull ? "TAP TO SWAP" : "TAP TO TAKE";
            if (!Application.isMobilePlatform) promptAction.text += "  [E]";
            int mag = p.magazine < 0 && p.weapon ? p.weapon.magazineSize : Mathf.Max(0, p.magazine);
            promptTitle.text = $"{p.DisplayName.ToUpper()}  <size=70%><color=#9AA6B0>{mag} / {p.ammo}</color></size>";
        }

        void Toast(string text)
        {
            if (!toast) return;
            toast.text = text;
            toastUntil = Time.time + 2f;
        }

        /// <summary>Hidden during cutscenes with the rest of the HUD.</summary>
        public void SetUIVisible(bool v)
        {
            if (promptRoot) promptRoot.transform.parent.gameObject.SetActive(v);
        }
    }
}
