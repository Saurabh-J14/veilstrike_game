using System;
using UnityEngine;
using Veilstrike.Save;

namespace Veilstrike.Progression
{
    /// <summary>Player XP, levels, credits and the wardrobe shop.</summary>
    public class ProgressionService
    {
        readonly PlayerSession session;
        public event Action<int> LeveledUp;

        public ProgressionService(PlayerSession session) { this.session = session; }

        PlayerProfile P => session.Profile;

        public static int XpForNextLevel(int level) => Mathf.RoundToInt(100f * Mathf.Pow(level, 1.5f));

        public void AddXp(int amount)
        {
            if (P == null || amount <= 0) return;
            P.xp += amount;
            while (P.xp >= XpForNextLevel(P.level))
            {
                P.xp -= XpForNextLevel(P.level);
                P.level++;
                LeveledUp?.Invoke(P.level);
            }
            session.NotifyChanged();
        }

        public void AddCredits(int amount)
        {
            if (P == null) return;
            P.credits = Mathf.Max(0, P.credits + amount);
            session.NotifyChanged();
        }

        public bool Owns(OutfitDefinition o) => P != null && P.ownedOutfits.Contains(o.outfitId);

        public bool CanBuy(OutfitDefinition o) =>
            P != null && !Owns(o) && P.level >= o.requiredLevel && P.credits >= o.price;

        public bool TryBuy(OutfitDefinition o)
        {
            if (!CanBuy(o)) return false;
            P.credits -= o.price;
            P.ownedOutfits.Add(o.outfitId);
            session.NotifyChanged();
            session.SaveAll();
            return true;
        }

        public bool Equip(OutfitDefinition o)
        {
            if (!Owns(o)) return false;
            P.equippedOutfit = o.outfitId;
            session.NotifyChanged();
            session.SaveAll();
            return true;
        }

        public void Unlock(string outfitOrWeaponId, bool isWeapon)
        {
            var list = isWeapon ? P.ownedWeapons : P.ownedOutfits;
            if (!list.Contains(outfitOrWeaponId)) list.Add(outfitOrWeaponId);
        }
    }
}
