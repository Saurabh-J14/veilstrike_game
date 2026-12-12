using UnityEngine;
using UnityEngine.UI;
using Veilstrike.Controls;
using Veilstrike.Core;

namespace Veilstrike.UI
{
    // Own file: Unity can only save a component in a scene when its class name matches the file name.
    // (In TouchControls.cs it showed up as a "missing script" in phone builds - no touch controls.)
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

        /// <summary>Hidden by the HUD (result card, extraction cutscene): nothing else may bring the controls back.</summary>
        public bool HiddenByHud { get; private set; }

        public void SetHiddenByHud(bool hidden)
        {
            HiddenByHud = hidden;
            if (root) root.gameObject.SetActive(!hidden);
        }

        public void Rebuild()
        {
            if (root) Destroy(root.gameObject);
            root = UIKit.Stretch(UIKit.Rect("TouchControls", transform));
            if (HiddenByHud) root.gameObject.SetActive(false);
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
            if (GameInput.ConsumePause() && !HiddenByHud)
            {
                if (AccessTerminalUI.IsOpen) AccessTerminalUI.Close();          // Esc / back leaves a panel first
                else if (InventoryScreen.IsOpen) InventoryScreen.Instance.Close();   // ...or closes the bag
                else PauseMenu.Toggle();
            }
        }

        public void SetVisible(bool visible)
        {
            if (root) root.gameObject.SetActive(visible && !HiddenByHud);
        }
    }
}
