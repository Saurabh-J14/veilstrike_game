using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Veilstrike.Controls
{
    /// <summary>
    /// Lets you test in the Unity Editor with keyboard + mouse:
    /// WASD move, Shift sprint, C crouch, R reload, E interact, Q switch weapon, Space jump, V view,
    /// Left mouse fire, Right mouse aim, Esc pause menu.
    /// Disabled automatically on phones.
    /// </summary>
    public class KeyboardMouseInput : MonoBehaviour
    {
        [SerializeField] float mouseSensitivity = 0.1f;

        void Start()
        {
            if (Application.isMobilePlatform) { enabled = false; return; }
            Cursor.lockState = CursorLockMode.Locked;
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var m = Mouse.current;
            if (k == null || m == null) return;
            GameInput.Move = new Vector2(
                (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0),
                (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)).normalized;
            GameInput.SprintHeld = k.leftShiftKey.isPressed;
            if (k.cKey.wasPressedThisFrame) GameInput.PressCrouch();
            if (k.rKey.wasPressedThisFrame) GameInput.PressReload();
            if (k.eKey.wasPressedThisFrame) GameInput.PressInteract();
            if (k.qKey.wasPressedThisFrame) GameInput.PressSwitchWeapon();
            if (k.vKey.wasPressedThisFrame) GameInput.PressToggleView();
            if (k.hKey.wasPressedThisFrame) GameInput.PressHolster();
            if (k.bKey.wasPressedThisFrame) GameInput.BinocularsOn = !GameInput.BinocularsOn;
            if (k.nKey.wasPressedThisFrame) GameInput.NightVisionOn = !GameInput.NightVisionOn;
            if (k.fKey.wasPressedThisFrame) GameInput.PressStealthAction();
            if (k.capsLockKey.wasPressedThisFrame) GameInput.ToggleSprintLock();
            GameInput.FreeLookHeld = k.leftAltKey.isPressed;
            if (k.digit1Key.wasPressedThisFrame) GameInput.RequestSlot(0);
            if (k.digit2Key.wasPressedThisFrame) GameInput.RequestSlot(1);
            if (k.digit3Key.wasPressedThisFrame) GameInput.RequestSlot(2);
            if (k.spaceKey.wasPressedThisFrame) GameInput.PressJump();
            if (k.escapeKey.wasPressedThisFrame) GameInput.PressPause();
            if (k.tabKey.wasPressedThisFrame || k.iKey.wasPressedThisFrame) GameInput.PressInventory();
            if (Time.timeScale == 0f) return; // paused: leave the cursor free for the menu
            if (m.leftButton.wasPressedThisFrame)
            {
                var es = UnityEngine.EventSystems.EventSystem.current;
                if (es == null || !es.IsPointerOverGameObject()) Cursor.lockState = CursorLockMode.Locked;
            }
            GameInput.FireHeld = m.leftButton.isPressed;
            GameInput.AimHeld = m.rightButton.isPressed;
            float wheel = m.scroll.ReadValue().y;
            if (wheel > 0.01f) GameInput.AddZoom(1); else if (wheel < -0.01f) GameInput.AddZoom(-1);
            if (Cursor.lockState == CursorLockMode.Locked)
                GameInput.AddLook(m.delta.ReadValue() * mouseSensitivity);
#else
            GameInput.Move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")).normalized;
            GameInput.SprintHeld = Input.GetKey(KeyCode.LeftShift);
            if (Input.GetKeyDown(KeyCode.C)) GameInput.PressCrouch();
            if (Input.GetKeyDown(KeyCode.R)) GameInput.PressReload();
            if (Input.GetKeyDown(KeyCode.E)) GameInput.PressInteract();
            if (Input.GetKeyDown(KeyCode.Q)) GameInput.PressSwitchWeapon();
            if (Input.GetKeyDown(KeyCode.H)) GameInput.PressHolster();
            if (Input.GetKeyDown(KeyCode.CapsLock)) GameInput.ToggleSprintLock();
            GameInput.FreeLookHeld = Input.GetKey(KeyCode.LeftAlt);
            if (Input.GetKeyDown(KeyCode.Alpha1)) GameInput.RequestSlot(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) GameInput.RequestSlot(1);
            if (Input.GetKeyDown(KeyCode.Alpha3)) GameInput.RequestSlot(2);
            if (Input.GetKeyDown(KeyCode.Space)) GameInput.PressJump();
            if (Input.GetKeyDown(KeyCode.Escape)) GameInput.PressPause();
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I)) GameInput.PressInventory();
            if (Time.timeScale == 0f) return;
            if (Input.GetMouseButtonDown(0)) Cursor.lockState = CursorLockMode.Locked;
            GameInput.FireHeld = Input.GetMouseButton(0);
            GameInput.AimHeld = Input.GetMouseButton(1);
            float wheel = Input.mouseScrollDelta.y;
            if (wheel > 0.01f) GameInput.AddZoom(1); else if (wheel < -0.01f) GameInput.AddZoom(-1);
            if (Cursor.lockState == CursorLockMode.Locked)
                GameInput.AddLook(new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * mouseSensitivity * 20f);
#endif
        }
    }
}
