using UnityEngine;

namespace Veilstrike.Core
{
    /// <summary>Rotates an object around its up axis at a constant speed (radar dishes, fans, beacons).</summary>
    public class Spinner : MonoBehaviour
    {
        public float degreesPerSecond = 30f;
        public Vector3 localAxis = Vector3.up;

        void Update() => transform.Rotate(localAxis, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
