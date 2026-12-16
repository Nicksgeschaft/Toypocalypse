using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Weapons;
using Unity.Mathematics;

namespace Toypocalypse.Game
{
    /// <summary>
    /// Rolls level-up cards per player (host only): upgrades of owned weapons and passives, new ones while slots
    /// are free (start pool only), and heal or gold when nothing can be upgraded. Deterministic from the run seed.
    /// </summary>
    public sealed class LevelUpService
    {
        private readonly BalanceConfig balance;
        private readonly List<WeaponDefinition> weaponPool = new List<WeaponDefinition>();
        private readonly List<PassiveDefinition> passivePool = new List<PassiveDefinition>();
        private readonly List<LevelUpOffer> candidates = new List<LevelUpOffer>(32);
        private readonly uint runSeed;
        private uint rolls;

        public LevelUpService(ContentDatabase database, BalanceConfig balance, WeaponBehaviorRegistry behaviors, uint runSeed)
        {
            this.balance = balance;
            this.runSeed = runSeed;

            var weapons = new List<WeaponDefinition>();
            database.GetAll(weapons);
            foreach (WeaponDefinition weapon in weapons)
            {
                if (weapon.InStartPool && !weapon.IsSignature && !weapon.IsEvolution && behaviors.IsSupported(weapon.Behavior))
                {
                    weaponPool.Add(weapon);
                }
            }

            var passives = new List<PassiveDefinition>();
            database.GetAll(passives);
            foreach (PassiveDefinition passive in passives)
            {
                if (passive.InStartPool)
                {
                    passivePool.Add(passive);
                }
            }
        }

        public void Roll(PlayerRunState player, List<LevelUpOffer> results)
        {
            results.Clear();
            candidates.Clear();
            Loadout loadout = player.Loadout;

            foreach (WeaponInstance weapon in loadout.Weapons)
            {
                if (!weapon.Definition.IsEvolution && weapon.Level < weapon.Definition.LevelCount)
                {
                    candidates.Add(new LevelUpOffer { Kind = OfferKind.Weapon, Content = weapon.Definition, NewLevel = weapon.Level + 1 });
                }
            }

            if (loadout.HasFreeWeaponSlot)
            {
                foreach (WeaponDefinition weapon in weaponPool)
                {
                    if (loadout.Find(weapon) == null)
                    {
                        candidates.Add(new LevelUpOffer { Kind = OfferKind.Weapon, Content = weapon, NewLevel = 1 });
                    }
                }
            }

            foreach (PassiveInstance passive in loadout.Passives)
            {
                if (passive.Level < PassiveDefinition.MaxLevel)
                {
                    candidates.Add(new LevelUpOffer { Kind = OfferKind.Passive, Content = passive.Definition, NewLevel = passive.Level + 1 });
                }
            }

            if (loadout.HasFreePassiveSlot)
            {
                foreach (PassiveDefinition passive in passivePool)
                {
                    if (loadout.Find(passive) == null)
                    {
                        candidates.Add(new LevelUpOffer { Kind = OfferKind.Passive, Content = passive, NewLevel = 1 });
                    }
                }
            }

            Random random = SeedUtility.CreateRandom(runSeed, SeedUtility.Streams.LevelUpOffers, rolls++);
            int count = math.min(balance.CardsPerLevelUp, candidates.Count);
            for (int i = 0; i < count; i++)
            {
                int pick = random.NextInt(i, candidates.Count);
                (candidates[i], candidates[pick]) = (candidates[pick], candidates[i]);
                results.Add(candidates[i]);
            }

            if (results.Count == 0)
            {
                results.Add(new LevelUpOffer { Kind = OfferKind.Heal });
                results.Add(new LevelUpOffer { Kind = OfferKind.Gold });
            }
        }
    }
}
