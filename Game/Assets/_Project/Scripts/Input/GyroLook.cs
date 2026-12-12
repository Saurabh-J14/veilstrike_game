using UnityEngine;
using UnityEngine.InputSystem;
using Veilstrike.Core;
using Gyro = UnityEngine.InputSystem.Gyroscope;

namespace Veilstrike.Controls
{
    /// <summary>
    /// Gyroscope aiming (Settings > Controls > Gyroscope): turn or tilt the phone and the view follows, 1:1 in
    /// degrees at sensitivity 1. Modes: Off, When aiming (aim button held or scoped - fine sniper control), Always.
    /// Works with the touch look stick at the same time. Reads the phone's rotation speed (Input System Gyroscope)
    /// and turns it into look degrees for the game's landscape screen.
    /// </summary>
    public class GyroLook : MonoBehaviour
    {
        public static bool Available => Gyro.current != null;

        Player.PlayerController player;
        float nextFind;
        bool enabledDevice;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (!Application.isMobilePlatform && !Application.isEditor) return;
            var go = new GameObject("GyroLook");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<GyroLook>();
        }

        void Update()
        {
            var s = GameSettings.V;
            var gyro = Gyro.current;
            if (gyro == null) return;
            bool wanted = s.gyroMode != 0;
            if (wanted != enabledDevice)
            {
                if (wanted) InputSystem.EnableDevice(gyro); else InputSystem.DisableDevice(gyro);
                enabledDevice = wanted;
            }
            if (!wanted || Time.timeScale == 0f) return;

            if (!player && Time.unscaledTime >= nextFind)
            {
                player = FindAnyObjectByType<Player.PlayerController>();
                nextFind = Time.unscaledTime + 1f;
            }
            if (!player || !player.isActiveAndEnabled) return;
            if (s.gyroMode == 1 && !GameInput.AimHeld) return;

            // rotation speed in the phone's own axes (rad/s): x along the long edge's normal... mapped for landscape:
            // in landscape-left the screen's "up" is the phone's +x and the screen's "right" is the phone's -y.
            Vector3 w = gyro.angularVelocity.ReadValue() * Mathf.Rad2Deg * Time.unscaledDeltaTime;
            float yawRight, pitchUp;
            if (InputSystem.settings.compensateForScreenOrientation)
            {
                // the Input System already turned the values into screen axes (x right, y up, z out of the screen)
                yawRight = -w.y; pitchUp = w.x;
            }
            else
            {
                yawRight = -w.x; pitchUp = -w.y;   // raw phone axes, landscape-left
                if (Screen.orientation == ScreenOrientation.LandscapeRight) { yawRight = -yawRight; pitchUp = -pitchUp; }
                else if (Screen.orientation == ScreenOrientation.Portrait) { yawRight = -w.y; pitchUp = w.x; }
            }
            if (s.gyroInvertY) pitchUp = -pitchUp;
            var deg = new Vector2(yawRight, pitchUp) * s.gyroSensitivity;
            if (deg.sqrMagnitude < 0.0004f) return;   // ignore sensor noise when the phone is held still
            GameInput.AddGyro(deg);
        }

        void OnDestroy()
        {
            if (enabledDevice && Gyro.current != null) InputSystem.DisableDevice(Gyro.current);
        }
    }
}
