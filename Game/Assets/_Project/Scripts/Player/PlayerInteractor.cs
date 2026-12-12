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
    ///   ammo / rounds for a gun you already carry / bag items (if there is room) - taken automatically
    ///   a helmet, vest or bag - put on automatically if you have none, otherwise EQUIP button (old one is dropped)
    ///   a new weapon - shows a TAKE (or SWAP when your hands are full) button; E key on PC
    /// Also shows a small "+30 RIFLE AMMO" / "+50 HEALTH" toast.
    /// </summary>
    [RequireComponent(typeof(PlayerWeapons))]
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] AudioClip pickupSound;

        PlayerWeapons weapons;
        PlayerInventory inventory;
        Health health;
        float bagFullToastAt;
        Image promptGlyph;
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
            inventory = GetComponent<PlayerInventory>();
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
            promptGlyph = UIKit.Image(ic, new Color(0.08f, 0.06f, 0.03f), "Icon_Weapon");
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
                if (p.WaitForLeave && d > p.radius * p.radius * 1.2f) p.WaitForLeave = false;   // walked away: fair game again
                if (!p.Armed) continue;
                if (d > p.radius * p.radius) continue;
                if (TryAutoCollect(p)) continue;
                if ((p.kind == PickupKind.Weapon || p.kind == PickupKind.Gear) && d < best) { best = d; nearest = p; }
            }
            Show(nearest);
            if (offered && GameInput.ConsumeInteract())
            {
                if (offered.kind == PickupKind.Gear) EquipGear(offered);
                else TakeWeapon(offered);
            }
            if (toast && toast.text.Length > 0 && Time.time > toastUntil) toast.text = "";
        }

        /// <summary>Ammo, medkits and rounds for a carried gun are taken without asking.</summary>
        bool TryAutoCollect(Pickup p)
        {
            switch (p.kind)
            {
                case PickupKind.Item:
                    return CollectItem(p, p.item, p.itemCount);
                case PickupKind.Gear:
                    if (!inventory || inventory.Level(p.gear) > 0) return false;   // already wearing one: ask first
                    EquipGear(p);
                    return true;
                case PickupKind.Health:
                    if (inventory && inventory.FreeSlots > 0) return CollectItem(p, ItemType.Medkit, 1);   // into the bag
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

        bool CollectItem(Pickup p, ItemType type, int count)
        {
            if (!inventory) return false;
            int took = inventory.Add(type, count);
            if (took <= 0)
            {
                if (Time.time > bagFullToastAt) { Toast("BAG FULL", UIKit.Danger); bagFullToastAt = Time.time + 4f; }
                return false;
            }
            Toast($"+{took} {ItemInfo.Name(type).ToUpper()}  <size=75%><color=#9AA6B0>BAG {inventory.Used}/{inventory.Capacity}</color></size>");
            if (took < count) { p.itemCount = count - took; p.kind = PickupKind.Item; p.item = type; if (audioSource && pickupSound) audioSource.PlayOneShot(pickupSound, 0.8f); return false; }
            Collected(p);
            return true;
        }

        void EquipGear(Pickup p)
        {
            if (!inventory) return;
            int old = inventory.Level(p.gear);
            inventory.Equip(p.gear, p.gearLevel, p.gearDurability);
            string name = $"{GearInfo.Name(p.gear).ToUpper()} LV.{p.gearLevel}";
            Toast(old > 0 ? $"EQUIPPED {name}  <size=75%><color=#9AA6B0>(DROPPED LV.{old})</color></size>" : $"EQUIPPED {name}",
                  GearInfo.LevelColor(p.gearLevel));
            Collected(p);
        }

        void TakeWeapon(Pickup p)
        {
            if (!p || !p.weapon) return;
            if (weapons.IsFull)
            {
                var old = weapons.RemoveForSwap(out int m, out int r);
                Pickup.SpawnWeapon(old, m, r, transform.position + transform.forward * 0.8f + Vector3.up * 0.1f).Rearm();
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
            if (p.kind == PickupKind.Gear)
            {
                promptAction.text = "TAP TO EQUIP";
                float dur = p.gearDurability < 0 ? 1f : p.gearDurability / Mathf.Max(1f, GearInfo.MaxDurability(p.gear, p.gearLevel));
                string state = p.gear == GearSlot.Bag ? $"{GearInfo.BagSlots[p.gearLevel]} SLOTS" : $"{Mathf.RoundToInt(dur * 100)}%";
                string col = ColorUtility.ToHtmlStringRGB(GearInfo.LevelColor(p.gearLevel));
                promptTitle.text = $"<color=#{col}>{p.DisplayName.ToUpper()}</color>  <size=70%><color=#9AA6B0>{GearInfo.LevelName(p.gearLevel).ToUpper()} | {state}</color></size>";
                if (promptGlyph) promptGlyph.sprite = UIKit.Sprite(GearInfo.Icon(p.gear));
            }
            else
            {
                promptAction.text = weapons.IsFull ? "TAP TO SWAP" : "TAP TO TAKE";
                int mag = p.magazine < 0 && p.weapon ? p.weapon.magazineSize : Mathf.Max(0, p.magazine);
                promptTitle.text = $"{p.DisplayName.ToUpper()}  <size=70%><color=#9AA6B0>{mag} / {p.ammo}</color></size>";
                if (promptGlyph) promptGlyph.sprite = UIKit.Sprite("Icon_Weapon");
            }
            if (!Application.isMobilePlatform) promptAction.text += "  [E]";
        }

        public void Toast(string text, Color? color = null)
        {
            if (!toast) return;
            toast.text = text;
            toast.color = color ?? UIKit.Success;
            toastUntil = Time.time + 2f;
        }

        /// <summary>Hidden during cutscenes with the rest of the HUD.</summary>
        public void SetUIVisible(bool v)
        {
            if (promptRoot) promptRoot.transform.parent.gameObject.SetActive(v);
        }
    }
}
