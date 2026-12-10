using UnityEngine;
using Veilstrike.Combat;

namespace Veilstrike.World
{
    /// <summary>
    /// Opens <see cref="gate"/> when <see cref="target"/> dies - e.g. the vault keyed to the commander's pass
    /// (Mission 5): kill him and the vault unlocks.
    /// </summary>
    public class OpenOnDeath : MonoBehaviour
    {
        public Health target;
        public LockedGate gate;

        void OnEnable() { if (target) target.Died += OnDied; }
        void OnDisable() { if (target) target.Died -= OnDied; }

        void OnDied(Health h)
        {
            if (gate) gate.Open();
        }
    }
}
