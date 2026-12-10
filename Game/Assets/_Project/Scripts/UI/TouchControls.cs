using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Veilstrike.Controls;
using Veilstrike.Core;

namespace Veilstrike.UI
{
    public enum ControlKind { Button, Joystick }   // Button first: ControlDef defaults to a button

    /// <summary>One on-screen control and where it sits by default.</summary>
    public class ControlDef
    {
        public string id, label, icon;
        public ControlKind kind;
        public TouchAction action;
        public Vector2 anchor;   // 0..1 of the screen
        public float size;       // reference pixels (1920x1080 canvas, scaled by height)
        public bool primary;     // red FIRE button
    }

    /// <summary>
    /// Builds the touch controls from one definition list + the player's saved layout. Used by the
    /// in-mission HUD (live controls) and by the layout editor (draggable copies), so both always match.
    /// </summary>
    public static class TouchControls
    {
        public static readonly ControlDef[] Defaults =
        {
            new ControlDef { id = "move",   label = "",       kind = ControlKind.Joystick, anchor = new Vector2(0.13f, 0.27f), size = 300 },
            new ControlDef { id = "fire",   label = "FIRE",   icon = "Icon_Fire",   action = TouchAction.Fire,         anchor = new Vector2(0.885f, 0.25f), size = 200, primary = true },
            new ControlDef { id = "aim",    label = "AIM",    icon = "Icon_Aim",    action = TouchAction.Aim,          anchor = new Vector2(0.765f, 0.14f), size = 130 },
            new ControlDef { id = "reload", label = "RELOAD", icon = "Icon_Reload", action = TouchAction.Reload,       anchor = new Vector2(0.75f, 0.345f), size = 115 },
            new ControlDef { id = "crouch", label = "CROUCH", icon = "Icon_Crouch", action = TouchAction.Crouch,       anchor = new Vector2(0.84f, 0.47f), size = 115 },
            new ControlDef { id = "jump",   label = "JUMP",   icon = "Icon_Jump",   action = TouchAction.Jump,         anchor = new Vector2(0.94f, 0.47f), size = 115 },
            new ControlDef { id = "switch", label = "SWITCH", icon = "Icon_Switch", action = TouchAction.SwitchWeapon, anchor = new Vector2(0.655f, 0.16f), size = 105 },
            new ControlDef { id = "view",   label = "VIEW",   icon = "Icon_View",   action = TouchAction.ToggleView,   anchor = new Vector2(0.94f, 0.66f), size = 95 },
        };

        public static readonly Color ButtonBg = new Color(0.04f, 0.06f, 0.08f, 0.55f);
        public static readonly Color FireBg = new Color(0.78f, 0.16f, 0.12f, 0.75f);

        /// <summary>Current placement of a control: saved layout if any, otherwise the default.</summary>
        public static void Resolve(ControlDef d, out Vector2 anchor, out float size, out float opacity)
        {
            var s = GameSettings.V;
            var e = GameSettings.GetLayout(d.id);
            anchor = e != null ? e.anchor : d.anchor;
            size = d.size * s.controlsScale * (e != null ? e.size : 1f);
            opacity = e != null && e.opacity >= 0 ? e.opacity : s.controlsOpacity;
        }

        /// <summary>Create one control. In edit mode it has no input behaviour (the editor makes it draggable).</summary>
        public static RectTransform Create(RectTransform parent, ControlDef d, Vector2 anchor, float size, float opacity, bool editMode)
        {
            var rt = UIKit.Rect("Ctrl_" + d.id, parent, anchor, Vector2.zero, new Vector2(size, size));
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            group.alpha = opacity;

            if (d.kind == ControlKind.Joystick)
            {
                var bg = UIKit.Image(rt, new Color(0.04f, 0.06f, 0.08f, 0.4f), "Circle", true);
                var ring = UIKit.Stretch(UIKit.Rect("Ring", rt));
                UIKit.Image(ring, new Color(1, 1, 1, 0.55f), "Ring");
                var knob = UIKit.Rect("Knob", rt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.42f, size * 0.42f));
                UIKit.Image(knob, new Color(1, 1, 1, 0.75f), "Circle");
                if (!editMode) rt.gameObject.AddComponent<VirtualJoystick>().Init(knob, size * 0.36f);
                return rt;
            }

            var img = UIKit.Image(rt, d.primary ? FireBg : ButtonBg, "Circle", true);
            var ringRt = UIKit.Stretch(UIKit.Rect("Ring", rt));
            UIKit.Image(ringRt, new Color(1, 1, 1, d.primary ? 0.7f : 0.45f), "Ring");
            var icon = UIKit.Rect("Icon", rt, new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(size * 0.42f, size * 0.42f));
            UIKit.Image(icon, Color.white, d.icon);
            var label = UIKit.Label(rt, d.label, Mathf.Max(14f, size * 0.13f), new Vector2(0.5f, 0.24f), Vector2.zero,
                                    new Vector2(size, size * 0.2f), new Color(1, 1, 1, 0.85f), TextAlignmentOptions.Center, FontStyles.Bold);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            if (!editMode) rt.gameObject.AddComponent<TouchButton>().Init(d.action, img);
            return rt;
        }
    }

    /// <summary>
    /// In-mission touch controls (and the pause button). Rebuilds itself when settings change, so the layout
    /// editor / opacity / size sliders take effect immediately. Hidden on PC unless forced.
    /// </summary>
    public class TouchControlsHUD : MonoBehaviour
    {
        [SerializeField] bool showInEditor = true;
        RectTransform root;

        public static TouchControlsHUD Instance { get; private set; }

        void Awake() => Instance = this;
        void OnEnable() => GameSettings.Changed += Rebuild;
        void OnDisable() => GameSettings.Changed -= Rebuild;
        void Start() => Rebuild();

        public void Rebuild()
        {
            if (root) Destroy(root.gameObject);
            root = UIKit.Stretch(UIKit.Rect("TouchControls", transform));
            root.SetAsFirstSibling(); // behind HUD text / panels
            bool touch = Application.isMobilePlatform || (Application.isEditor && showInEditor);

            if (touch)
            {
                // look: drag anywhere that isn't a button
                var look = UIKit.Stretch(UIKit.Rect("TouchLookArea", root));
                look.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
                look.gameObject.AddComponent<TouchLookArea>();

                foreach (var d in TouchControls.Defaults)
                {
                    TouchControls.Resolve(d, out var a, out var size, out var op);
                    TouchControls.Create(root, d, a, size, op, editMode: false);
                }
            }

            // pause button, top right (always shown, also on PC)
            var pause = UIKit.IconButton(root, "Icon_Pause", PauseMenu.Open, 84);
            var prt = (RectTransform)pause.transform;
            prt.anchorMin = prt.anchorMax = new Vector2(1, 1);
            prt.anchoredPosition = new Vector2(-70, -70);
        }

        void Update()
        {
            if (GameInput.ConsumePause())
            {
                if (AccessTerminalUI.IsOpen) AccessTerminalUI.Close();          // Esc / back leaves a panel first
                else if (InventoryScreen.IsOpen) InventoryScreen.Instance.Close();   // ...or closes the bag
                else PauseMenu.Toggle();
            }
        }

        public void SetVisible(bool visible)
        {
            if (root) root.gameObject.SetActive(visible);
        }
    }

    /// <summary>
    /// Full-screen editor: drag controls to move them, tap one to change its size / opacity. Works from the
    /// main menu (Settings > Controls) and in a mission (Pause > Customize controls).
    /// </summary>
    public class HudLayoutEditor : MonoBehaviour
    {
        class Item
        {
            public ControlDef def;
            public RectTransform rt;
            public Image ring;
            public Vector2 anchor;
            public float sizeMul = 1f, opacity = -1f;
        }

        readonly List<Item> items = new List<Item>();
        RectTransform area;
        Item selected;
        TextMeshProUGUI selectedName;
        Slider sizeSlider, opacitySlider;
        GameObject selectedPanel;
        Action onClosed;
        bool updatingSliders;

        public static void Open(Action onClosed = null)
        {
            var canvas = UIKit.Canvas("HudLayoutEditor", 300);
            var ed = canvas.gameObject.AddComponent<HudLayoutEditor>();
            ed.onClosed = onClosed;
            ed.Build();
        }

        void Build()
        {
            var root = (RectTransform)transform;
            bool inMission = FindAnyObjectByType<HUD>() != null;
            var bg = UIKit.Stretch(UIKit.Rect("Background", root));
            UIKit.Image(bg, inMission ? new Color(0, 0, 0, 0.55f) : UIKit.Bg, null, true);
            if (!inMission)
            {
                // fake scene: horizon gradient so the layout is easy to judge
                var sky = UIKit.Stretch(UIKit.Rect("Sky", bg));
                UIKit.Image(sky, new Color(0.25f, 0.35f, 0.45f, 0.5f), "Gradient");
            }
            var cross = UIKit.Rect("Crosshair", root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48, 48));
            UIKit.Image(cross, new Color(1, 1, 1, 0.6f), "Icon_Aim");

            area = UIKit.Stretch(UIKit.Rect("Controls", root));
            foreach (var d in TouchControls.Defaults)
            {
                var e = GameSettings.GetLayout(d.id);
                var it = new Item
                {
                    def = d,
                    anchor = e != null ? e.anchor : d.anchor,
                    sizeMul = e != null ? e.size : 1f,
                    opacity = e != null ? e.opacity : -1f,
                };
                items.Add(it);
                CreateItem(it);
            }

            // top bar
            var title = UIKit.Label(root, "CUSTOMIZE CONTROLS", 44, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(1200, 60),
                                    UIKit.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            title.characterSpacing = 8;
            UIKit.Label(root, "Drag a button to move it.  Tap a button to change its size and opacity.", 28,
                        new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(1400, 40), UIKit.TextDim, TextAlignmentOptions.Center);

            // action buttons, top corners
            var bar = UIKit.Rect("Actions", root, new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(900, 90));
            UIKit.HList(bar, 24);
            UIKit.Layout(UIKit.Button(bar, "RESET", ResetAll, UIKit.Style.Ghost, "Icon_Reload", 28), 84, 260);
            UIKit.Layout(UIKit.Button(bar, "CANCEL", Close, UIKit.Style.Secondary, null, 28), 84, 260);
            UIKit.Layout(UIKit.Button(bar, "SAVE", SaveAndClose, UIKit.Style.Primary, null, 28), 84, 260);

            // selected control panel
            var panel = UIKit.Rect("Selected", root, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(760, 330));
            UIKit.Panel(panel);
            selectedPanel = panel.gameObject;
            var list = UIKit.Stretch(UIKit.Rect("List", panel), 24, 24, 20, 20);
            UIKit.VList(list, 10);
            selectedName = UIKit.Label(list, "", 34, UIKit.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
            UIKit.Layout(selectedName, 50);
            sizeSlider = UIKit.SliderRow(list, "Size", 0.6f, 1.6f, 1f, v => $"{Mathf.RoundToInt(v * 100)}%", v =>
            {
                if (updatingSliders || selected == null) return;
                selected.sizeMul = v;
                Place(selected);
            });
            opacitySlider = UIKit.SliderRow(list, "Opacity", 0.15f, 1f, 0.6f, v => $"{Mathf.RoundToInt(v * 100)}%", v =>
            {
                if (updatingSliders || selected == null) return;
                selected.opacity = v;
                Place(selected);
            });
            selectedPanel.SetActive(false);
        }

        void CreateItem(Item it)
        {
            if (it.rt) Destroy(it.rt.gameObject);
            it.rt = TouchControls.Create(area, it.def, it.anchor, 100, 1, editMode: true);
            it.ring = it.rt.Find("Ring")?.GetComponent<Image>();
            var drag = it.rt.gameObject.AddComponent<LayoutDragHandle>();
            drag.editor = this;
            drag.item = it;
            Place(it);
        }

        void Place(Item it)
        {
            float size = it.def.size * GameSettings.V.controlsScale * it.sizeMul;
            it.rt.anchorMin = it.rt.anchorMax = it.anchor;
            it.rt.anchoredPosition = Vector2.zero;
            it.rt.sizeDelta = new Vector2(size, size);
            // children were laid out for size 100: scale them with the control
            foreach (RectTransform c in it.rt)
            {
                if (c.anchorMin == c.anchorMax) c.localScale = Vector3.one * (size / 100f);
            }
            it.rt.GetComponent<CanvasGroup>().alpha = it.opacity >= 0 ? it.opacity : GameSettings.V.controlsOpacity;
            if (it.ring) it.ring.color = it == selected ? UIKit.Accent : new Color(1, 1, 1, 0.45f);
        }

        void Select(Item it)
        {
            var prev = selected;
            selected = it;
            if (prev != null) Place(prev);
            Place(it);
            selectedPanel.SetActive(true);
            // keep the panel away from the control being edited
            ((RectTransform)selectedPanel.transform).anchoredPosition = new Vector2(it.anchor.x > 0.5f ? -330 : 330, 40);
            selectedName.text = it.def.kind == ControlKind.Joystick ? "MOVE STICK" : it.def.label;
            updatingSliders = true;
            sizeSlider.value = it.sizeMul;
            opacitySlider.value = it.opacity >= 0 ? it.opacity : GameSettings.V.controlsOpacity;
            updatingSliders = false;
        }

        class LayoutDragHandle : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
        {
            public HudLayoutEditor editor;
            public Item item;
            Vector2 grabOffset;

            Vector2 ToAnchor(PointerEventData e)
            {
                var parent = editor.area;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, e.pressEventCamera, out var lp);
                var r = parent.rect;
                return new Vector2((lp.x - r.xMin) / r.width, (lp.y - r.yMin) / r.height);
            }

            public void OnPointerDown(PointerEventData e)
            {
                grabOffset = item.anchor - ToAnchor(e);
                editor.Select(item);
            }

            public void OnDrag(PointerEventData e)
            {
                var a = ToAnchor(e) + grabOffset;
                item.anchor = new Vector2(Mathf.Clamp(a.x, 0.04f, 0.96f), Mathf.Clamp(a.y, 0.06f, 0.94f));
                editor.Place(item);
            }

            public void OnPointerUp(PointerEventData e) { }
        }

        void ResetAll()
        {
            foreach (var it in items)
            {
                it.anchor = it.def.anchor;
                it.sizeMul = 1f;
                it.opacity = -1f;
                Place(it);
            }
            selected = null;
            selectedPanel.SetActive(false);
            foreach (var it in items) Place(it);
        }

        void SaveAndClose()
        {
            var layout = GameSettings.V.layout;
            layout.Clear();
            foreach (var it in items)
                layout.Add(new ControlLayoutEntry { id = it.def.id, anchor = it.anchor, size = it.sizeMul, opacity = it.opacity });
            GameSettings.Save();
            GameSettings.ApplyAll();
            Close();
        }

        void Close()
        {
            Destroy(gameObject);
            onClosed?.Invoke();
        }
    }
}
