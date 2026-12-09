namespace Veilstrike.Combat
{
    /// <summary>Consumables carried in the bag.</summary>
    public enum ItemType { Medkit, Bandage }

    /// <summary>Equipment slots. Each piece comes in level 1 (light), 2 (medium) and 3 (heavy).</summary>
    public enum GearSlot { Helmet, Vest, Bag }

    public static class ItemInfo
    {
        public static string Name(ItemType t) => t == ItemType.Medkit ? "Medkit" : "Bandage";
        public static string Icon(ItemType t) => t == ItemType.Medkit ? "Icon_Medkit" : "Icon_Bandage";
        public static float Heal(ItemType t) => t == ItemType.Medkit ? 75f : 20f;
        /// <summary>Seconds to apply (you can keep moving; taking a shot does not cancel it).</summary>
        public static float UseTime(ItemType t) => t == ItemType.Medkit ? 4f : 2f;
        public static string Description(ItemType t) => t == ItemType.Medkit
            ? "Field medical kit. Restores 75 health. Takes 4 s to apply."
            : "Pressure bandage. Restores 20 health. Takes 2 s to apply.";
    }

    public static class GearInfo
    {
        /// <summary>Bag slots without a bag, then with a level 1 / 2 / 3 bag.</summary>
        public static readonly int[] BagSlots = { 4, 8, 12, 16 };
        /// <summary>Share of a hit stopped by a level 1 / 2 / 3 helmet or vest (index 0 = none).</summary>
        public static readonly float[] Protection = { 0f, 0.3f, 0.4f, 0.55f };
        /// <summary>How much damage a piece can soak before it breaks.</summary>
        public static readonly float[] HelmetDurability = { 0f, 80f, 150f, 230f };
        public static readonly float[] VestDurability = { 0f, 100f, 170f, 250f };

        public static string Name(GearSlot s) => s == GearSlot.Helmet ? "Helmet" : s == GearSlot.Vest ? "Vest" : "Bag";
        public static string Icon(GearSlot s) => s == GearSlot.Helmet ? "Icon_Helmet" : s == GearSlot.Vest ? "Icon_Vest" : "Icon_Bag";
        public static string LevelName(int level) => level == 1 ? "Light" : level == 2 ? "Medium" : level == 3 ? "Heavy" : "";

        public static float MaxDurability(GearSlot s, int level) =>
            s == GearSlot.Helmet ? HelmetDurability[level] : s == GearSlot.Vest ? VestDurability[level] : 1f;

        /// <summary>Grey / blue / purple, like most shooters, so the level reads at a glance.</summary>
        public static UnityEngine.Color LevelColor(int level) => level switch
        {
            1 => new UnityEngine.Color(0.78f, 0.8f, 0.82f),
            2 => new UnityEngine.Color(0.3f, 0.62f, 1f),
            3 => new UnityEngine.Color(0.72f, 0.42f, 1f),
            _ => new UnityEngine.Color(1f, 1f, 1f, 0.3f),
        };

        public static string Describe(GearSlot s, int level)
        {
            if (level <= 0) return "";
            if (s == GearSlot.Bag) return $"Carries {BagSlots[level]} items (no bag: {BagSlots[0]}).";
            int pct = UnityEngine.Mathf.RoundToInt(Protection[level] * 100f);
            return s == GearSlot.Helmet ? $"Stops {pct}% of damage from head hits." : $"Stops {pct}% of damage from body hits.";
        }
    }
}
