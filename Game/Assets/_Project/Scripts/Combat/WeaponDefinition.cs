using UnityEngine;

namespace Veilstrike.Combat
{
    /// <summary>Weapon family: decides how the gun is described and which slot rules apply.</summary>
    public enum WeaponClass { Pistol, SMG, AssaultRifle, Marksman, Sniper, Shotgun, LMG }

    [CreateAssetMenu(menuName = "Veilstrike/Weapon", fileName = "Weapon_")]
    public class WeaponDefinition : ScriptableObject
    {
        public string weaponId = "wpn_new";
        public string displayName = "New Weapon";
        public Sprite icon;
        public GameObject viewModelPrefab; // Meshy-generated gun model goes here

        [Header("Info")]
        public WeaponClass weaponClass = WeaponClass.AssaultRifle;
        public string caliber = "5.56mm";
        [TextArea] public string description;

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

        public string ClassName => weaponClass switch
        {
            WeaponClass.SMG => "Submachine gun", WeaponClass.AssaultRifle => "Assault rifle", WeaponClass.Marksman => "Marksman rifle",
            WeaponClass.Sniper => "Sniper rifle", WeaponClass.Shotgun => "Shotgun", WeaponClass.LMG => "Light machine gun", _ => "Pistol",
        };
        /// <summary>Scope magnifications the zoom steps through (empty = iron sights / red dot, no zoom).</summary>
        public float[] ScopeZooms => aimFov <= 20f ? new[] { 4f, 6f, 8f } : new float[0];
        public bool HasScope => aimFov <= 20f;

        public string FireMode => pelletsPerShot > 1 ? "PUMP" : automatic ? "AUTO" : fireRateRpm < 100 ? "BOLT" : "SINGLE";
    }
}
