using UnityEngine;

namespace Veilstrike.Combat
{
    [CreateAssetMenu(menuName = "Veilstrike/Weapon", fileName = "Weapon_")]
    public class WeaponDefinition : ScriptableObject
    {
        public string weaponId = "wpn_new";
        public string displayName = "New Weapon";
        public Sprite icon;
        public GameObject viewModelPrefab; // Meshy-generated gun model goes here

        [Header("Shooting")]
        public float damage = 25f;
        [Tooltip("Rounds per minute")] public float fireRateRpm = 450f;
        public bool automatic = true;
        public float range = 120f;
        [Tooltip("Degrees of random spread from the hip")] public float hipSpread = 3f;
        [Tooltip("Degrees of random spread while aiming")] public float aimSpread = 0.4f;
        public int pelletsPerShot = 1; // >1 = shotgun

        [Header("Ammo")]
        public int magazineSize = 30;
        public int startingReserve = 120;
        public float reloadSeconds = 2f;

        [Header("Stealth")]
        public bool suppressed;
        public float noiseRadius = 40f;          // unsuppressed gunshot
        public float suppressedNoiseRadius = 6f;

        [Header("Aim")]
        public float aimFov = 40f;               // sniper: 15

        [Header("Audio / FX")]
        public AudioClip fireSound;
        public AudioClip reloadSound;
        public GameObject impactEffect;

        public float SecondsBetweenShots => 60f / Mathf.Max(1f, fireRateRpm);
        public float EffectiveNoise => suppressed ? suppressedNoiseRadius : noiseRadius;
    }
}
