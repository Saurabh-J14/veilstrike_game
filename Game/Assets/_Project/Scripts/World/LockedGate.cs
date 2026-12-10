using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Veilstrike.Combat;

namespace Veilstrike.World
{
    /// <summary>
    /// A motorised gate that stays shut until an <see cref="AccessPanel"/> opens it. The moving leaf carries the
    /// blocking collider and a carving NavMeshObstacle, so neither the agent nor guards get through while it is shut.
    /// Opening slides (or swings) the leaf with the motor sound and a flashing beacon.
    /// </summary>
    public class LockedGate : MonoBehaviour
    {
        [Tooltip("The part that moves.")]
        public Transform leaf;
        [Tooltip("Local offset of the leaf when fully open (slide along the fence).")]
        public Vector3 openOffset = new Vector3(-7.6f, 0, 0);
        public float openSeconds = 3.2f;
        [Tooltip("Optional light that flashes while the gate moves.")]
        public Light beacon;

        public bool IsOpen { get; private set; }
        bool moving;

        void Awake()
        {
            if (beacon) beacon.enabled = false;
        }

        public void Open()
        {
            if (IsOpen || moving) return;
            if (!leaf) { Debug.LogWarning($"[LockedGate] {name} has no leaf to move", this); return; }
            Debug.Log($"[LockedGate] {name} opening");
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            moving = true;
            if (CombatAudio.Instance) CombatAudio.PlayAt(CombatAudio.Instance.gateMotor, leaf.position, 0.9f, 1f, 45f, 0f);
            Vector3 from = leaf.localPosition, to = from + openOffset;
            for (float t = 0; t < openSeconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / openSeconds);
                leaf.localPosition = Vector3.Lerp(from, to, k);
                if (beacon) beacon.enabled = Mathf.Repeat(t, 0.5f) < 0.25f;
                yield return null;
            }
            leaf.localPosition = to;
            if (beacon) beacon.enabled = false;
            // the opening is now clear for the NavMesh too
            foreach (var o in leaf.GetComponentsInChildren<NavMeshObstacle>()) o.carving = true;
            IsOpen = true;
            moving = false;
        }
    }
}
