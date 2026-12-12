using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Combat;
using Veilstrike.Controls;
using Veilstrike.Player;

namespace Veilstrike.UI
{
    /// <summary>
    /// Bag and equipment on the HUD:
    ///   - bag button (top right, shows "used / capacity"); Tab or I on PC
    ///   - helmet / vest / bag chips next to the health bar, coloured by level, with durability
    ///   - "APPLYING MEDKIT" progress while healing
    ///   - the bag screen: carried guns on the left (picture, calibre, ammo, attachment slots - tap one for its full
    ///     details) with helmet / vest / bag under them; the backpack list on the right (items, then spare rounds by
    ///     calibre); tap an item, then USE or DROP
    /// The game keeps running while the bag is open (like a real field check) - find cover first.
    /// </summary>
    [DefaultExecutionOrder(100)]   // after input scripts, so an open bag swallows movement / fire
    public class InventoryScreen : MonoBehaviour
    {
        public static InventoryScreen Instance { get; private set; }

        PlayerInventory inv;
        PlayerInteractor interactor;
        Canvas canvas;
        RectTransform hudRoot, screen;
        TextMeshProUGUI bagCount;
        readonly Image[] chipIcons = new Image[3], chipBars = new Image[3];
        readonly TextMeshProUGUI[] chipLevels = new TextMeshProUGUI[3];
        RectTransform healRoot;
        Image healFill;
        TextMeshProUGUI healLabel;

        // bag screen
        RectTransform gearList, grid, weaponList;
        PlayerWeapons weapons;
        TextMeshProUGUI bagTitle, detailName, detailText;
        Image capacityFill, detailIcon;
        Button useButton, dropButton;
        ItemType? selected;
        bool open;

        public static InventoryScreen Create(PlayerInventory inventory)
        {
            if (!inventory) return null;
            var c = UIKit.Canvas("InventoryUI", 21);
            var s = c.gameObject.AddComponent<InventoryScreen>();
            s.inv = inventory;
            s.interactor = inventory.GetComponent<PlayerInteractor>();
            s.canvas = c;
            s.Build();
            return s;
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (inv)
            {
                inv.Changed -= Refresh;
                inv.GearBroke -= OnGearBroke;
            }
        }

        /// <summary>Hidden during cutscenes.</summary>
        public void SetVisible(bool v)
        {
            if (!v && open) Close();
            hudRoot.gameObject.SetActive(v);
        }

        // ---------------------------------------------------------------- build
        void Build()
        {
            var root = (RectTransform)canvas.transform;
            hudRoot = UIKit.Stretch(UIKit.Rect("Hud", root));

            // bag button
            var bag = UIKit.IconButton(hudRoot, "Icon_Bag", Toggle, 100);
            var brt = (RectTransform)bag.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(1, 1);
            brt.anchoredPosition = new Vector2(-70, -190);
            bagCount = UIKit.Label(brt, "", 22, new Vector2(0.5f, 0), new Vector2(0, -16), new Vector2(120, 30),
                                   UIKit.Text, TextAlignmentOptions.Center, FontStyles.Bold);
            bagCount.outlineWidth = 0.2f;
            bagCount.outlineColor = new Color32(0, 0, 0, 200);

            // gear chips beside the health bar
            for (int i = 0; i < 3; i++)
            {
                // just above the left end of the loadout bar (bottom centre)
                var chip = UIKit.Rect("Gear_" + (GearSlot)i, hudRoot, new Vector2(0.5f, 0),
                                      new Vector2(-WeaponBar.RowWidth / 2f + 26 + i * 60, WeaponBar.TopEdge + 36), new Vector2(54, 54));
                UIKit.Panel(chip, new Color(0.03f, 0.05f, 0.07f, 0.55f), false);
                var ic = UIKit.Rect("Icon", chip, new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(32, 32));
                chipIcons[i] = UIKit.Image(ic, Color.white, GearInfo.Icon((GearSlot)i));
                chipLevels[i] = UIKit.Label(chip, "", 18, new Vector2(1, 1), new Vector2(-12, -12), new Vector2(30, 22),
                                            Color.white, TextAlignmentOptions.Right, FontStyles.Bold);
                var bar = UIKit.Rect("Durability", chip, new Vector2(0.5f, 0), new Vector2(0, 7), new Vector2(40, 4));
                chipBars[i] = UIKit.ProgressBar(bar, Color.white);
            }

            // healing progress (above the take/swap prompt)
            healRoot = UIKit.Rect("Healing", hudRoot, new Vector2(0.5f, 0), new Vector2(0, 390), new Vector2(460, 70));
            UIKit.Panel(healRoot, new Color(0.03f, 0.05f, 0.07f, 0.8f), false);
            healLabel = UIKit.Label(healRoot, "", 24, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(420, 30),
                                    UIKit.Success, TextAlignmentOptions.Center, FontStyles.Bold);
            healLabel.characterSpacing = 4;
            var hb = UIKit.Rect("Bar", healRoot, new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(400, 10));
            healFill = UIKit.ProgressBar(hb, UIKit.Success);
            healRoot.gameObject.SetActive(false);

            BuildScreen(root);
            inv.Changed += Refresh;
            inv.GearBroke += OnGearBroke;
            Refresh();
        }

        void BuildScreen(RectTransform root)
        {
            screen = UIKit.Stretch(UIKit.Rect("BagScreen", root));
            var dim = UIKit.Image(screen, new Color(0, 0, 0, 0.6f), null, true);
            dim.gameObject.AddComponent<Button>().onClick.AddListener(Close);   // tap outside to close

            var panel = UIKit.Rect("Panel", screen, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1640, 900));
            UIKit.Panel(panel, new Color(0.06f, 0.08f, 0.1f, 0.97f));
            var close = UIKit.IconButton(panel, "Icon_Back", Close, 80, new Color(1, 1, 1, 0.08f));
            close.gameObject.AddComponent<Controls.BackAction>();   // Android Back presses it
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1, 1);
            crt.anchoredPosition = new Vector2(-56, -50);

            // left: the guns you carry (tap one for its details), then helmet / vest / bag
            UIKit.Label(panel, "WEAPONS", 28, new Vector2(0, 1), new Vector2(240, -48), new Vector2(400, 40), UIKit.Accent,
                        TextAlignmentOptions.Left, FontStyles.Bold).characterSpacing = 6;
            weaponList = UIKit.Rect("Weapons", panel, new Vector2(0, 1), new Vector2(420, -330), new Vector2(780, 510));
            UIKit.VList(weaponList, 12);
            UIKit.Label(panel, "GEAR", 24, new Vector2(0, 0), new Vector2(240, 230), new Vector2(400, 34), UIKit.Accent,
                        TextAlignmentOptions.Left, FontStyles.Bold).characterSpacing = 6;
            gearList = UIKit.Rect("Gear", panel, new Vector2(0, 0), new Vector2(420, 110), new Vector2(780, 190));
            var gh = gearList.gameObject.AddComponent<HorizontalLayoutGroup>();
            gh.spacing = 12;
            gh.childControlWidth = gh.childControlHeight = true;
            gh.childForceExpandWidth = gh.childForceExpandHeight = true;

            // right: backpack list
            bagTitle = UIKit.Label(panel, "", 28, new Vector2(0, 1), new Vector2(1240, -48), new Vector2(720, 40), UIKit.Accent,
                                   TextAlignmentOptions.Left, FontStyles.Bold);
            bagTitle.characterSpacing = 4;
            var cap = UIKit.Rect("Capacity", panel, new Vector2(0, 1), new Vector2(1210, -82), new Vector2(660, 8));
            capacityFill = UIKit.ProgressBar(cap, UIKit.Accent);
            grid = UIKit.Rect("Backpack", panel, new Vector2(0, 1), new Vector2(1210, -380), new Vector2(660, 560));
            UIKit.VList(grid, 8);

            // selected item: description + USE / DROP
            var detail = UIKit.Rect("Detail", panel, new Vector2(0, 0), new Vector2(1210, 95), new Vector2(660, 150));
            UIKit.Panel(detail, new Color(1, 1, 1, 0.05f), false);
            var di = UIKit.Rect("Icon", detail, new Vector2(0, 0.5f), new Vector2(62, 0), new Vector2(80, 80));
            detailIcon = UIKit.Image(di, Color.white, "Icon_Bag");
            detailName = UIKit.Label(detail, "", 25, new Vector2(0, 1), new Vector2(255, -32), new Vector2(240, 34), UIKit.Text,
                                     TextAlignmentOptions.Left, FontStyles.Bold);
            detailText = UIKit.Label(detail, "", 18, new Vector2(0, 0), new Vector2(255, 50), new Vector2(240, 80), UIKit.TextDim);
            useButton = UIKit.Button(detail, "USE", () => { if (selected != null && inv.Use(selected.Value)) Close(); },
                                     UIKit.Style.Primary, "Icon_Use", 24);
            Place(useButton, new Vector2(1, 0.5f), new Vector2(-215, 0), new Vector2(140, 84));
            dropButton = UIKit.Button(detail, "DROP", () => { if (selected != null) inv.Drop(selected.Value); },
                                      UIKit.Style.Ghost, "Icon_Drop", 24);
            Place(dropButton, new Vector2(1, 0.5f), new Vector2(-75, 0), new Vector2(124, 84));

            screen.gameObject.SetActive(false);
        }

        static void Place(Component c, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            var rt = (RectTransform)c.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        // ---------------------------------------------------------------- open / close
        public void Toggle() { if (open) Close(); else Open(); }

        public void Open()
        {
            if (open || PauseMenu.IsOpen) return;
            open = true;
            GameInput.ResetAll();   // stop firing / moving while you look in the bag
            if (TouchControlsHUD.Instance) TouchControlsHUD.Instance.SetVisible(false);
            screen.gameObject.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Refresh();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            screen.gameObject.SetActive(false);
            if (TouchControlsHUD.Instance) TouchControlsHUD.Instance.SetVisible(true);
        }

        public static bool IsOpen => Instance && Instance.open;

        void Update()
        {
            if (GameInput.ConsumeInventory()) Toggle();
            if (open) GameInput.ResetAll();

            bool healing = inv && inv.Using != null;
            if (healRoot.gameObject.activeSelf != healing) healRoot.gameObject.SetActive(healing);
            if (healing)
            {
                healLabel.text = $"APPLYING {ItemInfo.Name(inv.Using.Value).ToUpper()}";
                healFill.fillAmount = inv.UseProgress;
            }
        }

        void OnGearBroke(GearSlot slot)
        {
            if (interactor) interactor.Toast($"{GearInfo.Name(slot).ToUpper()} BROKEN", UIKit.Danger);
        }

        // ---------------------------------------------------------------- refresh
        void Refresh()
        {
            if (!inv) return;
            bagCount.text = $"{inv.Used}/{inv.Capacity}";
            bagCount.color = inv.FreeSlots == 0 ? UIKit.Danger : UIKit.Text;
            for (int i = 0; i < 3; i++)
            {
                var slot = (GearSlot)i;
                int lv = inv.Level(slot);
                var col = GearInfo.LevelColor(lv);
                chipIcons[i].color = lv > 0 ? col : new Color(1, 1, 1, 0.25f);
                chipLevels[i].text = lv > 0 ? lv.ToString() : "";
                chipLevels[i].color = col;
                chipBars[i].transform.parent.gameObject.SetActive(lv > 0 && slot != GearSlot.Bag);
                float d = inv.Durability01(slot);
                chipBars[i].fillAmount = d;
                chipBars[i].color = d > 0.3f ? col : UIKit.Danger;
            }
            if (open) RefreshScreen();
        }

        void RefreshScreen()
        {
            if (!weapons) weapons = inv.GetComponent<PlayerWeapons>();
            foreach (Transform c in weaponList) Destroy(c.gameObject);
            int n = weapons ? weapons.WeaponCount : 0;
            for (int i = 0; i < n; i++) WeaponRow(i);
            if (n == 0) UIKit.Label(weaponList, "No weapons", 24, UIKit.TextDim);

            foreach (Transform c in gearList) Destroy(c.gameObject);
            for (int i = 0; i < 3; i++) GearTile((GearSlot)i);

            bagTitle.text = $"BACKPACK  <color=#FFFFFF>{inv.Used}</color><color=#9AA6B0> / {inv.Capacity}</color>" +
                            (inv.Level(GearSlot.Bag) == 0 ? "  <size=65%><color=#9AA6B0>(POCKETS - FIND A BAG)</color></size>" : "");
            capacityFill.fillAmount = inv.Capacity > 0 ? (float)inv.Used / inv.Capacity : 0f;

            foreach (Transform c in grid) Destroy(c.gameObject);
            var stacks = new List<PlayerInventory.Stack>(inv.Items);
            if (selected != null && inv.Count(selected.Value) == 0) selected = null;
            if (selected == null && stacks.Count > 0) selected = stacks[0].type;
            foreach (var s in stacks) ItemRow(s);
            // spare rounds for each carried gun, grouped by calibre (they don't take bag slots)
            var ammo = new Dictionary<string, (int count, string guns)>();
            for (int i = 0; i < n; i++)
            {
                weapons.GetSlot(i, out var def, out _, out int reserve, out _);
                string cal = string.IsNullOrEmpty(def.caliber) ? def.displayName : def.caliber;
                ammo.TryGetValue(cal, out var a);
                ammo[cal] = (a.count + reserve, string.IsNullOrEmpty(a.guns) ? def.displayName : a.guns + ", " + def.displayName);
            }
            foreach (var kv in ammo) AmmoRow(kv.Key, kv.Value.count, kv.Value.guns);
            if (stacks.Count == 0 && ammo.Count == 0) UIKit.Label(grid, "Empty", 24, UIKit.TextDim);

            bool has = selected != null;
            detailIcon.gameObject.SetActive(has);
            useButton.gameObject.SetActive(has);
            dropButton.gameObject.SetActive(has);
            if (has)
            {
                var t = selected.Value;
                detailIcon.sprite = UIKit.Sprite(ItemInfo.Icon(t));
                detailIcon.color = t == ItemType.Medkit ? new Color(1f, 0.45f, 0.4f) : UIKit.Text;
                detailName.text = $"{ItemInfo.Name(t).ToUpper()}  <color=#9AA6B0>x{inv.Count(t)}</color>";
                string why = inv.CannotUse(t);
                detailText.text = ItemInfo.Description(t) + (why != null && why.Length > 0 ? $"\n<color=#E8A33D>{why}</color>" : "");
                useButton.interactable = why == null;
            }
            else
            {
                detailName.text = "NOTHING TO USE";
                detailText.text = "Medkits and bandages you pick up go in the backpack.";
            }
        }

        /// <summary>One carried gun: picture, name, calibre, ammo and its attachment slots. Tap for the full details.</summary>
        void WeaponRow(int slot)
        {
            weapons.GetSlot(slot, out var def, out int mag, out int reserve, out bool sel);
            var row = UIKit.Rect("Weapon_" + slot, weaponList);
            UIKit.Layout(row, 160);
            var bg = UIKit.Panel(row, sel ? new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.14f) : new Color(1, 1, 1, 0.05f));
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            b.onClick.AddListener(() => WeaponDetailsScreen.Open(weapons, slot));
            row.gameObject.AddComponent<PressScale>();
            UIKit.Label(row, def.displayName.ToUpperInvariant() + (sel ? "  <size=70%><color=#5BCB73>EQUIPPED</color></size>" : ""), 22,
                        new Vector2(0, 1), new Vector2(200, -22), new Vector2(380, 30), sel ? UIKit.Accent : UIKit.Text,
                        TextAlignmentOptions.Left, FontStyles.Bold);
            UIKit.Label(row, $"{def.caliber}   <color=#FFFFFF>{mag}</color>/{reserve}", 20, new Vector2(1, 1), new Vector2(-110, -22),
                        new Vector2(200, 30), UIKit.TextDim, TextAlignmentOptions.Right, FontStyles.Bold);
            var pic = UIKit.Rect("Picture", row, new Vector2(0, 0.5f), new Vector2(170, -12), new Vector2(300, 110));
            var img = UIKit.Image(pic, Color.white, "Weapon_" + def.weaponId);
            img.preserveAspect = true;
            var slots = AttachmentInfo.For(def);
            for (int i = 0; i < slots.Length; i++)
            {
                var (name, fitted) = slots[i];
                var tile = UIKit.Rect(name, row, new Vector2(0, 0), new Vector2(375 + i * 82, 55), new Vector2(76, 70));
                bool on = fitted != null && fitted != "-";
                UIKit.Panel(tile, on ? new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.22f) : new Color(1, 1, 1, fitted == "-" ? 0.02f : 0.06f), false);
                UIKit.Label(tile, fitted == "-" ? "" : name, 13, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72, 60),
                            on ? UIKit.Text : new Color(1, 1, 1, 0.35f), TextAlignmentOptions.Center, FontStyles.Bold);
            }
        }

        void GearTile(GearSlot slot)
        {
            int lv = inv.Level(slot);
            var col = GearInfo.LevelColor(lv);
            var tile = UIKit.Rect("Gear_" + slot, gearList);
            UIKit.Panel(tile, lv > 0 ? new Color(col.r, col.g, col.b, 0.14f) : new Color(1, 1, 1, 0.04f), false);
            var ic = UIKit.Rect("Icon", tile, new Vector2(0, 0.5f), new Vector2(60, 8), new Vector2(72, 72));
            UIKit.Image(ic, lv > 0 ? col : new Color(1, 1, 1, 0.2f), GearInfo.Icon(slot));
            UIKit.Label(tile, lv > 0 ? $"{GearInfo.Name(slot).ToUpper()}\n<color=#{ColorUtility.ToHtmlStringRGB(col)}>LV.{lv} {GearInfo.LevelName(lv).ToUpper()}</color>"
                                     : $"<color=#9AA6B0>NO {GearInfo.Name(slot).ToUpper()}</color>",
                        19, new Vector2(0, 1), new Vector2(180, -50), new Vector2(130, 60), UIKit.Text, TextAlignmentOptions.Left, FontStyles.Bold);
            if (lv > 0 && slot != GearSlot.Bag)
            {
                var bar = UIKit.Rect("Durability", tile, new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(200, 8));
                var f = UIKit.ProgressBar(bar, col);
                float d = inv.Durability01(slot);
                f.fillAmount = d;
                if (d < 0.3f) f.color = UIKit.Danger;
            }
            if (lv > 0)
            {
                var drop = UIKit.IconButton(tile, "Icon_Drop", () => inv.DropGear(slot), 48, new Color(1, 1, 1, 0.08f));
                var drt = (RectTransform)drop.transform;
                drt.anchorMin = drt.anchorMax = new Vector2(1, 1);
                drt.anchoredPosition = new Vector2(-30, -30);
            }
        }

        void ItemRow(PlayerInventory.Stack s)
        {
            var row = UIKit.Rect("Item_" + s.type, grid);
            UIKit.Layout(row, 92);
            bool sel = selected == s.type;
            var bg = UIKit.Panel(row, sel ? new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.28f) : new Color(1, 1, 1, 0.07f));
            var b = row.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            var type = s.type;
            b.onClick.AddListener(() => { selected = type; RefreshScreen(); });
            row.gameObject.AddComponent<PressScale>();
            var tile = UIKit.Rect("Tile", row, new Vector2(0, 0.5f), new Vector2(50, 0), new Vector2(80, 80));
            UIKit.Panel(tile, new Color(1, 1, 1, 0.85f), false);
            var ic = UIKit.Rect("Icon", tile, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(58, 58));
            UIKit.Image(ic, s.type == ItemType.Medkit ? new Color(0.8f, 0.15f, 0.12f) : new Color(0.2f, 0.25f, 0.3f), ItemInfo.Icon(s.type));
            UIKit.Label(row, ItemInfo.Name(s.type), 24, new Vector2(0, 0.5f), new Vector2(260, 12), new Vector2(300, 32), UIKit.Text,
                        TextAlignmentOptions.Left, FontStyles.Bold);
            UIKit.Label(row, $"Restores {ItemInfo.Heal(s.type):0} health - {ItemInfo.UseTime(s.type):0} s", 17, new Vector2(0, 0.5f),
                        new Vector2(260, -18), new Vector2(300, 24), UIKit.TextDim, TextAlignmentOptions.Left);
            UIKit.Label(row, s.count.ToString(), 30, new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(60, 40), UIKit.Text,
                        TextAlignmentOptions.Right, FontStyles.Bold);
        }

        void AmmoRow(string caliber, int count, string guns)
        {
            var row = UIKit.Rect("Ammo_" + caliber, grid);
            UIKit.Layout(row, 92);
            UIKit.Panel(row, new Color(1, 1, 1, 0.04f), false);
            var tile = UIKit.Rect("Tile", row, new Vector2(0, 0.5f), new Vector2(50, 0), new Vector2(80, 80));
            UIKit.Panel(tile, new Color(0.85f, 0.65f, 0.25f, 0.2f), false);
            var ic = UIKit.Rect("Icon", tile, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54, 54));
            UIKit.Image(ic, UIKit.Accent, "Icon_Ammo");
            UIKit.Label(row, $"{caliber} rounds", 24, new Vector2(0, 0.5f), new Vector2(260, 12), new Vector2(300, 32), UIKit.Text,
                        TextAlignmentOptions.Left, FontStyles.Bold);
            UIKit.Label(row, "For " + guns, 17, new Vector2(0, 0.5f), new Vector2(260, -18), new Vector2(300, 24), UIKit.TextDim,
                        TextAlignmentOptions.Left);
            UIKit.Label(row, count.ToString(), 30, new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(80, 40), UIKit.Text,
                        TextAlignmentOptions.Right, FontStyles.Bold);
        }
    }
}
