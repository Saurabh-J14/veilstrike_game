using UnityEngine;

namespace Veilstrike.World
{
    /// <summary>
    /// Spins the main and tail rotors and drives the engine sound. Power 0..1 (spool up / down).
    /// Rotation axes come from the helicopter root (up for the main rotor, right for the tail rotor),
    /// so the model's own axes don't matter.
    /// </summary>
    public class HelicopterRotors : MonoBehaviour
    {
        [SerializeField] Transform mainRotor;
        [SerializeField] Transform tailRotor;
        [SerializeField] AudioSource engineAudio;
        [SerializeField] float mainRpm = 320f;
        [SerializeField] float tailRpm = 1500f;
        [Range(0, 1)] public float power = 1f;
        float shown;

        public void Setup(Transform main, Transform tail, AudioSource audio)
        {
            mainRotor = main; tailRotor = tail; engineAudio = audio;
        }

        void Update()
        {
            shown = Mathf.MoveTowards(shown, power, Time.deltaTime * 0.35f);
            if (mainRotor) mainRotor.Rotate(transform.up, mainRpm * 6f * shown * Time.deltaTime, Space.World);
            if (tailRotor) tailRotor.Rotate(transform.right, tailRpm * 6f * shown * Time.deltaTime, Space.World);
            if (engineAudio)
            {
                engineAudio.volume = Mathf.Clamp01(shown * 1.2f);
                engineAudio.pitch = 0.6f + 0.4f * shown;
                if (shown > 0.01f && !engineAudio.isPlaying) engineAudio.Play();
                if (shown <= 0.01f && engineAudio.isPlaying) engineAudio.Stop();
            }
        }
    }
}
