using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Veilstrike.Controls
{
    public enum TouchAction { Fire, Aim, Crouch, Reload, Interact, SwitchWeapon, ToggleView, Jump, Holster, FreeLook, SprintLock, Binoculars, NightVision }

    /// <summary>On-screen button. Fire and FreeLook also let you look while holding (drag on the button).</summary>
    public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        [SerializeField] TouchAction action;
        [SerializeField] float dragLookSensitivity = 0.15f;

        Graphic bg;
        Color baseColor;
        bool held;

        public TouchAction Action => action;

        /// <summary>Used when the controls are created in code.</summary>
        public void Init(TouchAction a, Graphic background)
        {
            action = a;
            bg = background;
            if (bg) baseColor = bg.color;
        }

        static bool AimIsToggle => Core.GameSettings.V.aimToggle;

        public void OnPointerDown(PointerEventData e)
        {
            held = true;
            switch (action)
            {
                case TouchAction.Fire: GameInput.FireHeld = true; break;
                case TouchAction.Aim: GameInput.AimHeld = AimIsToggle ? !GameInput.AimHeld : true; break;
                case TouchAction.Crouch: GameInput.PressCrouch(); break;
                case TouchAction.Reload: GameInput.PressReload(); break;
                case TouchAction.Interact: GameInput.PressInteract(); break;
                case TouchAction.SwitchWeapon: GameInput.PressSwitchWeapon(); break;
                case TouchAction.ToggleView: GameInput.PressToggleView(); break;
                case TouchAction.Holster: GameInput.PressHolster(); break;
                case TouchAction.Binoculars: GameInput.BinocularsOn = !GameInput.BinocularsOn; break;
                case TouchAction.NightVision: GameInput.NightVisionOn = !GameInput.NightVisionOn; break;
                case TouchAction.Jump: GameInput.PressJump(); break;
                case TouchAction.FreeLook: GameInput.FreeLookHeld = true; break;
                case TouchAction.SprintLock: GameInput.ToggleSprintLock(); break;
            }
        }

        public void OnPointerUp(PointerEventData e)
        {
            held = false;
            if (action == TouchAction.Fire) GameInput.FireHeld = false;
            if (action == TouchAction.Aim && !AimIsToggle) GameInput.AimHeld = false;
            if (action == TouchAction.FreeLook) GameInput.FreeLookHeld = false;
        }

        public void OnDrag(PointerEventData e)
        {
            if (action == TouchAction.Fire || action == TouchAction.FreeLook) GameInput.AddLook(e.delta * dragLookSensitivity);
        }

        void Update()
        {
            // pressed look; AIM stays lit while aiming
            bool lit = held || (action == TouchAction.Aim && GameInput.AimHeld) || (action == TouchAction.SprintLock && GameInput.SprintLocked);
            if (bg) bg.color = lit ? new Color(Mathf.Min(1, baseColor.r + 0.25f), Mathf.Min(1, baseColor.g + 0.25f),
                                               Mathf.Min(1, baseColor.b + 0.25f), Mathf.Min(1f, baseColor.a + 0.25f)) : baseColor;
            float s = Mathf.MoveTowards(transform.localScale.x, held ? 0.92f : 1f, Time.unscaledDeltaTime * 2f);
            transform.localScale = new Vector3(s, s, 1);
        }

        void OnDisable()
        {
            if (held) OnPointerUp(null);
        }
    }
}
