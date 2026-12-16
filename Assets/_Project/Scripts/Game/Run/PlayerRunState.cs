using System.Collections.Generic;
using Toypocalypse.Core;
using Toypocalypse.Player;
using Toypocalypse.Weapons;

namespace Toypocalypse.Game
{
    public enum OfferKind : byte
    {
        Weapon = 0,
        Passive = 1,
        Heal = 2,
        Gold = 3,
    }

    /// <summary>One level-up card on the host.</summary>
    public struct LevelUpOffer
    {
        public OfferKind Kind;
        public ContentDefinition Content;
        public int NewLevel;
    }

    /// <summary>Host-side state of one player in a run: stats, loadout, abilities, health, level-up cards.</summary>
    public sealed class PlayerRunState
    {
        public PlayerRunState(int index, PlayerAvatar avatar, CharacterDefinition character, StatBlock stats, Loadout loadout, PlayerAbilities abilities)
        {
            Index = index;
            Avatar = avatar;
            Character = character;
            Stats = stats;
            Loadout = loadout;
            Abilities = abilities;
            Health = stats.Final.MaxHealth;
        }

        public int Index { get; }
        public PlayerAvatar Avatar { get; }
        public CharacterDefinition Character { get; }
        public StatBlock Stats { get; }
        public Loadout Loadout { get; }
        public PlayerAbilities Abilities { get; }

        public float Health { get; set; }
        public bool IsDead { get; set; }
        public bool Invulnerable { get; set; }
        public int Deaths { get; set; }

        public List<LevelUpOffer> Offers { get; } = new List<LevelUpOffer>(4);
        public bool HasChosen { get; set; }
    }
}
