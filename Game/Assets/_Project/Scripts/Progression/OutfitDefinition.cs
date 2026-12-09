using UnityEngine;

namespace Veilstrike.Progression
{
    /// <summary>A dress / gear set for the player avatar (and reused by NPCs as they level up).</summary>
    [CreateAssetMenu(menuName = "Veilstrike/Outfit", fileName = "Outfit_")]
    public class OutfitDefinition : ScriptableObject
    {
        public string outfitId = "outfit_new";
        public string displayName = "New Outfit";
        [TextArea] public string description;
        public Sprite icon;
        public int price = 500;
        public int requiredLevel = 1;

        [Header("Visuals (Meshy model or material swap)")]
        public GameObject outfitPrefab;
        public Material bodyMaterial;

        [Header("Gameplay")]
        [Range(0, 0.5f)] public float damageReduction;
        [Range(0.5f, 1.5f)] public float noiseMultiplier = 1f; // stealth suits are quieter
    }
}
