using UnityEngine;

namespace Veilstrike.Controls
{
    /// <summary>
    /// Single place gameplay reads input from. Touch controls (VirtualJoystick, TouchLookArea,
    /// TouchButton) write into it on phones; KeyboardMouseInput writes into it in the Editor/PC.
    /// </summary>
    public static class GameInput
    {
        public static Vector2 Move;          // -1..1
        static Vector2 lookAccum;             // pixels/degrees since last read

        public static bool FireHeld;
        public static bool AimHeld;
        public static bool SprintHeld;

        static bool crouchPressed, reloadPressed, interactPressed, switchWeaponPressed, toggleViewPressed, jumpPressed, pausePressed, inventoryPressed;

        public static void AddLook(Vector2 delta) => lookAccum += delta;

        public static Vector2 ConsumeLook()
        {
            var v = lookAccum;
            lookAccum = Vector2.zero;
            return v;
        }

        public static void PressCrouch()   => crouchPressed = true;
        public static void PressReload()   => reloadPressed = true;
        public static void PressInteract() => interactPressed = true;
        public static void PressSwitchWeapon() => switchWeaponPressed = true;
        public static void PressToggleView() => toggleViewPressed = true;
        public static void PressJump() => jumpPressed = true;
        public static void PressPause() => pausePressed = true;
        public static void PressInventory() => inventoryPressed = true;

        public static bool ConsumeCrouch()   { var v = crouchPressed;   crouchPressed = false;   return v; }
        public static bool ConsumeReload()   { var v = reloadPressed;   reloadPressed = false;   return v; }
        public static bool ConsumeInteract() { var v = interactPressed; interactPressed = false; return v; }
        public static bool ConsumeSwitchWeapon() { var v = switchWeaponPressed; switchWeaponPressed = false; return v; }
        public static bool ConsumeToggleView() { var v = toggleViewPressed; toggleViewPressed = false; return v; }
        public static bool ConsumeJump() { var v = jumpPressed; jumpPressed = false; return v; }
        public static bool ConsumePause() { var v = pausePressed; pausePressed = false; return v; }
        public static bool ConsumeInventory() { var v = inventoryPressed; inventoryPressed = false; return v; }

        public static void ResetAll()
        {
            Move = Vector2.zero; lookAccum = Vector2.zero;
            FireHeld = AimHeld = SprintHeld = false;
            crouchPressed = reloadPressed = interactPressed = switchWeaponPressed = toggleViewPressed = jumpPressed = pausePressed = inventoryPressed = false;
        }
    }
}
