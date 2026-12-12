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
        /// <summary>Binoculars up (toggle). Firing or aiming puts them away.</summary>
        public static bool BinocularsOn;
        /// <summary>Night vision goggles on (toggle).</summary>
        public static bool NightVisionOn;
        static bool stealthPressed;
        static float stealthTime;
        /// <summary>TAKEDOWN / CARRY BODY / DROP BODY (prompt button, F key). Expires after 0.2 s like Interact.</summary>
        public static void PressStealthAction() { stealthPressed = true; stealthTime = Time.unscaledTime; }
        public static bool ConsumeStealthAction()
        {
            bool v = stealthPressed && Time.unscaledTime - stealthTime < 0.2f;
            stealthPressed = false;
            return v;
        }
        public static bool SprintHeld;
        /// <summary>Auto-run: keep sprinting forward without holding the stick (Caps Lock, or slide the stick up onto the lock).</summary>
        public static bool SprintLocked;
        /// <summary>Held: look around the agent (360 in third person) without turning the body (Left Alt, the 360 button).</summary>
        public static bool FreeLookHeld;

        static bool crouchPressed, reloadPressed, interactPressed, switchWeaponPressed, toggleViewPressed, jumpPressed, pausePressed, inventoryPressed, holsterPressed;
        static int slotRequested = -1;

        public static void AddLook(Vector2 delta) => lookAccum += delta;

        static Vector2 gyroAccum;             // degrees since last read (x = turn right, y = look up)
        public static void AddGyro(Vector2 degrees) => gyroAccum += degrees;
        public static Vector2 ConsumeGyro() { var v = gyroAccum; gyroAccum = Vector2.zero; return v; }

        public static Vector2 ConsumeLook()
        {
            var v = lookAccum;
            lookAccum = Vector2.zero;
            return v;
        }

        public static void PressCrouch()   => crouchPressed = true;
        public static void PressReload()   => reloadPressed = true;
        static float interactAt;
        /// <summary>Use / interact. A press nobody takes within 0.2 s is forgotten (no surprise swap later).</summary>
        public static void PressInteract() { interactPressed = true; interactAt = Time.unscaledTime; }
        public static void PressSwitchWeapon() => switchWeaponPressed = true;
        public static void PressToggleView() => toggleViewPressed = true;
        public static void PressJump() => jumpPressed = true;
        public static void PressPause() => pausePressed = true;
        public static void PressInventory() => inventoryPressed = true;
        /// <summary>Put the gun away / draw it (H key, HOLSTER button).</summary>
        public static void PressHolster() => holsterPressed = true;
        /// <summary>Pick a carried weapon by slot (keys 1-3, tapping the weapon bar).</summary>
        public static void RequestSlot(int slot) => slotRequested = slot;
        public static void ToggleSprintLock() => SprintLocked = !SprintLocked;

        // scope zoom: +1 = zoom in one step, -1 = out (mouse wheel or the scope's + / - buttons)
        static int zoomSteps;
        public static void AddZoom(int steps) => zoomSteps += steps;
        public static int ConsumeZoom() { var v = zoomSteps; zoomSteps = 0; return v; }
        /// <summary>Look speed multiplier while zoomed in (set by PlayerWeapons): aiming gets finer as the scope zooms.</summary>
        public static float ZoomLookScale = 1f;

        public static bool ConsumeCrouch()   { var v = crouchPressed;   crouchPressed = false;   return v; }
        public static bool ConsumeReload()   { var v = reloadPressed;   reloadPressed = false;   return v; }
        public static bool ConsumeInteract()
        {
            var v = interactPressed && Time.unscaledTime - interactAt < 0.2f;
            interactPressed = false;
            return v;
        }
        public static bool ConsumeSwitchWeapon() { var v = switchWeaponPressed; switchWeaponPressed = false; return v; }
        public static bool ConsumeToggleView() { var v = toggleViewPressed; toggleViewPressed = false; return v; }
        public static bool ConsumeJump() { var v = jumpPressed; jumpPressed = false; return v; }
        public static bool ConsumePause() { var v = pausePressed; pausePressed = false; return v; }
        public static bool ConsumeInventory() { var v = inventoryPressed; inventoryPressed = false; return v; }
        public static bool ConsumeHolster() { var v = holsterPressed; holsterPressed = false; return v; }
        /// <summary>The slot asked for since the last call, or -1.</summary>
        public static int ConsumeSlot() { var v = slotRequested; slotRequested = -1; return v; }

        public static void ResetAll()
        {
            Move = Vector2.zero; lookAccum = Vector2.zero; gyroAccum = Vector2.zero;
            FireHeld = AimHeld = SprintHeld = SprintLocked = FreeLookHeld = BinocularsOn = NightVisionOn = stealthPressed = false;
            crouchPressed = reloadPressed = interactPressed = switchWeaponPressed = toggleViewPressed = jumpPressed = pausePressed = inventoryPressed = holsterPressed = false;
            slotRequested = -1;
            zoomSteps = 0;
        }
    }
}
