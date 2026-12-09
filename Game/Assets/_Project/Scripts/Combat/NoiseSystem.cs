using System;
using UnityEngine;

namespace Veilstrike.Combat
{
    public enum NoiseKind { Footstep, Gunshot, SuppressedShot, Explosion, Alarm }

    /// <summary>
    /// Stealth core: anything that makes a sound calls Emit(); enemies and civilians
    /// listen and react if they are inside the radius.
    /// </summary>
    public static class NoiseSystem
    {
        public static event Action<Vector3, float, NoiseKind, GameObject> NoiseEmitted;

        public static void Emit(Vector3 position, float radius, NoiseKind kind, GameObject source)
        {
            if (radius <= 0f) return;
            NoiseEmitted?.Invoke(position, radius, kind, source);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => NoiseEmitted = null; // safe with "Enter Play Mode Options"
    }
}
