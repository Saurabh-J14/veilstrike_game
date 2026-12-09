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
    ///   - the bag screen: equipment on the left (level, protection, durability, drop), bag slots on the
    ///     right; tap an item, then USE or DROP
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
        RectTransform gearList, grid;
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
                var chip = UIKit.Rect("Gear_" + (GearSlot)i, hudRoot, new Vector2(0, 1), new Vector2(510 + i * 74, -60), new Vector2(64, 64));
                UIKit.Panel(chip, new Color(0.03f, 0.05f, 0.07f, 0.55f), false);
                var ic = UIKit.Rect("Icon", chip, new Vector2(0.5f, 0.5f), new Vector2(0, 4), new Vector2(38, 38));
                chipIcons[i] = UIKit.Image(ic, Color.white, GearInfo.Icon((GearSlot)i));
                chipLevels[i] = UIKit.Label(chip, "", 18, new Vector2(1, 1), new Vector2(-12, -12), new Vector2(30, 22),
                                            Color.white, TextAlignmentOptions.Right, FontStyles.Bold);
                var bar = UIKit.Rect("Durability", chip, new Vector2(0.5f, 0), new Vector2(0, 8), new Vector2(48, 5));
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
            var dim = UIKit.Image(screen, new Color(0, 0, 0, 0.55f), null, true);
            dim.gameObject.AddComponent<Button>().onClick.AddListener(Close);   // tap outside to close

            var panel = UIKit.Rect("Panel", screen, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 820));
            UIKit.Panel(panel, new Color(0.06f, 0.08f, 0.1f, 0.96f));
            UIKit.Label(panel, "EQUIPMENT", 30, new Vector2(0, 1), new Vector2(260, -50), new Vector2(440, 40), UIKit.Accent,
                        TextAlignmentOptions.Left, FontStyles.Bold).characterSpacing = 6;
            var close = UIKit.IconButton(panel, "Icon_Back", Close, 84, new Color(1, 1, 1, 0.08f));
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(1, 1);
            crt.anchoredPosition = new Vector2(-60, -55);

            gearList = UIKit.Rect("Gear", panel, new Vector2(0, 1), new Vector2(260, -420), new Vector2(460, 650));
            UIKit.VList(gearList, 14);

            // bag side
            bagTitle = UIKit.Label(panel, "", 30, new Vector2(0, 1), new Vector2(960, -50), new Vector2(860, 40), UIKit.Accent,
                                   TextAlignmentOptions.Left, FontStyles.Bold);
            bagTitle.characterSpacing = 6;
            var cap = UIKit.Rect("Capacity", panel, new Vector2(0, 1), new Vector2(960, -86), new Vector2(860, 8));
            capacityFill = UIKit.ProgressBar(cap, UIKit.Accent);

            grid = UIKit.Rect("Slots", panel, new Vector2(0, 1), new Vector2(960, -310), new Vector2(860, 420));
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(124, 124);
            g.spacing = new Vector2(10, 10);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 6;
            g.childAlignment = TextAnchor.UpperLeft;

            // selected item details
            var detail = UIKit.Rect("Detail", panel, new Vector2(0, 0), new Vector2(960, 115), new Vector2(860, 170));
            UIKit.Panel(detail, new Color(1, 1, 1, 0.05f), false);
            var di = UIKit.Rect("Icon", detail, new Vector2(0, 0.5f), new Vector2(80, 0), new Vector2(96, 96));
            detailIcon = UIKit.Image(di, Color.white, "Icon_Bag");
            detailName = UIKit.Label(detail, "", 30, new Vector2(0, 1), new Vector2(330, -40), new Vector2(330, 40), UIKit.Text,
                                     TextAlignmentOptions.Left, FontStyles.Bold);
            detailText = UIKit.Label(detail, "", 22, new Vector2(0, 0), new Vector2(330, 60), new Vector2(330, 80), UIKit.TextDim);
            useButton = UIKit.Button(detail, "USE", () => { if (selected != null && inv.Use(selected.Value)) Close(); },
                                     UIKit.Style.Primary, "Icon_Use", 28);
            Place(useButton, new Vector2(1, 0.5f), new Vector2(-250, 0), new Vector2(170, 96));
            dropButton = UIKit.Button(detail, "DROP", () => { if (selected != null) inv.Drop(selected.Value); },
                                      UIKit.Style.Ghost, "Icon_Drop", 28);
            Place(dropButton, new Vector2(1, 0.5f), new Vector2(-85, 0), new Vector2(150, 96));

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
            foreach (Transform c in gearList) Destroy(c.gameObject);
            for (int i = 0; i < 3; i++) GearRow((GearSlot)i);

            bagTitle.text = $"BAG  <color=#FFFFFF>{inv.Used}</color><color=#9AA6B0> / {inv.Capacity}</color>" +
                            (inv.Level(GearSlot.Bag) == 0 ? "  <size=70%><color=#9AA6B0>(POCKETS ONLY - FIND A BAG)</color></size>" : "");
            capacityFill.fillAmount = inv.Capacity > 0 ? (float)inv.Used / inv.Capacity : 0f;

            foreach (Transform c in grid) Destroy(c.gameObject);
            var stacks = new List<PlayerInventory.Stack>(inv.Items);
            if (selected != null && inv.Count(selected.Value) == 0) selected = null;
            if (selected == null && stacks.Count > 0) selected = stacks[0].type;
            int cells = 0;
            foreach (var s in stacks) { ItemCell(s); cells++; }
            for (int e = 0; e < inv.FreeSlots && cells < 18; e++, cells++) EmptyCell();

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
                detailName.text = "BAG IS EMPTY";
                detailText.text = "Medkits and bandages you find go here. A bigger bag carries more.";
            }
        }

        void GearRow(GearSlot slot)
        {
            int lv = inv.Level(slot);
            var col = GearInfo.LevelColor(lv);
            var row = UIKit.Rect("Row_" + slot, gearList);
            UIKit.Layout(row, 200);
            UIKit.Panel(row, new Color(1, 1, 1, 0.05f), false);
            var tile = UIKit.Rect("Tile", row, new Vector2(0, 0.5f), new Vector2(85, 0), new Vector2(130, 130));
            UIKit.Panel(tile, lv > 0 ? new Color(col.r, col.g, col.b, 0.18f) : new Color(1, 1, 1, 0.04f), false);
            var ic = UIKit.Rect("Icon", tile, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84, 84));
            UIKit.Image(ic, lv > 0 ? col : new Color(1, 1, 1, 0.2f), GearInfo.Icon(slot));

            string title = lv > 0 ? $"{GearInfo.Name(slot).ToUpper()}  <color=#{ColorUtility.ToHtmlStringRGB(col)}>LV.{lv} {GearInfo.LevelName(lv).ToUpper()}</color>"
                                  : $"<color=#9AA6B0>NO {GearInfo.Name(slot).ToUpper()}</color>";
            UIKit.Label(row, title, 26, new Vector2(0, 1), new Vector2(330, -38), new Vector2(240, 36), UIKit.Text,
                        TextAlignmentOptions.Left, FontStyles.Bold);
            string desc = lv > 0 ? GearInfo.Describe(slot, lv) : slot == GearSlot.Bag ? "Find a bag to carry more items." : "Find one to take less damage.";
            UIKit.Label(row, desc, 20, new Vector2(0, 1), new Vector2(330, -95), new Vector2(240, 64), UIKit.TextDim);
            if (lv > 0 && slot != GearSlot.Bag)
            {
                var bar = UIKit.Rect("Durability", row, new Vector2(0, 0), new Vector2(330, 34), new Vector2(240, 10));
                var f = UIKit.ProgressBar(bar, col);
                float d = inv.Durability01(slot);
                f.fillAmount = d;
                if (d < 0.3f) f.color = UIKit.Danger;
            }
            if (lv > 0)
            {
                var drop = UIKit.IconButton(row, "Icon_Drop", () => inv.DropGear(slot), 64, new Color(1, 1, 1, 0.08f));
                var drt = (RectTransform)drop.transform;
                drt.anchorMin = drt.anchorMax = new Vector2(1, 0);
                drt.anchoredPosition = new Vector2(-44, 44);
            }
        }

        void ItemCell(PlayerInventory.Stack s)
        {
            var cell = UIKit.Rect("Item_" + s.type, grid);
            bool sel = selected == s.type;
            var bg = UIKit.Panel(cell, sel ? new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.3f) : new Color(1, 1, 1, 0.08f));
            var b = cell.gameObject.AddComponent<Button>();
            b.targetGraphic = bg;
            var type = s.type;
            b.onClick.AddListener(() => { selected = type; RefreshScreen(); });
            cell.gameObject.AddComponent<PressScale>();
            var ic = UIKit.Rect("Icon", cell, new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(66, 66));
            UIKit.Image(ic, s.type == ItemType.Medkit ? new Color(1f, 0.45f, 0.4f) : UIKit.Text, ItemInfo.Icon(s.type));
            UIKit.Label(cell, $"x{s.count}", 22, new Vector2(1, 0), new Vector2(-30, 20), new Vector2(60, 28), UIKit.Text,
                        TextAlignmentOptions.Right, FontStyles.Bold);
        }

        void EmptyCell()
        {
            var cell = UIKit.Rect("Empty", grid);
            UIKit.Panel(cell, new Color(1, 1, 1, 0.025f), false);
        }
    }
}
