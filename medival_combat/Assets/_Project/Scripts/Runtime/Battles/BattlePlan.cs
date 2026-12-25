using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>A battle as picked, with everything needed to put it on the field it is fought on.</summary>
    public sealed class BattlePlan
    {
        public DuelField Field;
        /// <summary>Men a side, the player among his. Not where the fortress is stormed.</summary>
        public int Size;
        /// <summary>The storming of the fortress: who comes, who holds it, and who lives in it.</summary>
        public int Attackers, Defenders, Civilians;
        /// <summary>The player is one of those who storm it.</summary>
        public bool PlayerAttacks;
        /// <summary>How much of each <see cref="TroopKind"/>, the same for both sides.</summary>
        public int[] Shares;
        public FighterPick Player;
        public GameObject FighterPrefab;
        public SoldierRoster Soldiers;
        public WeaponCatalog Weapons;
        public MountRoster Mounts;
        /// <summary>The same number gives the same armies and men; 0: another every time.</summary>
        public int Seed;

        public string Scene => BattleSettings.SceneOf(Field);
        /// <summary>A fortress is stormed: the sides are not of a size, and it is decided otherwise.</summary>
        public bool IsSiege => BattleSettings.IsSiege(Field);

        /// <summary>This side storms the fortress.</summary>
        public bool Storms(bool mine) => IsSiege && mine == PlayerAttacks;

        /// <summary>How many men this side has.</summary>
        public int Men(bool mine) => !IsSiege ? Size : Storms(mine) ? Attackers : Defenders;

        /// <summary>What was picked last, for this player.</summary>
        public static BattlePlan FromSettings(Picks picks, GameObject fighterPrefab)
        {
            var shares = new int[BattleSettings.Kinds.Length];
            foreach (TroopKind kind in BattleSettings.Kinds)
            {
                shares[(int)kind] = BattleSettings.Share(kind);
            }

            if (BattleSettings.MostRiders(BattleSettings.Field) == 0)
            {
                shares[(int)TroopKind.Rider] = 0; // or they would come as swordsmen nobody asked for
            }

            return new BattlePlan
            {
                Field = BattleSettings.Field, Size = BattleSettings.Size, Shares = shares, Player = picks.Mine,
                Attackers = BattleSettings.Attackers, Defenders = BattleSettings.Defenders, Civilians = BattleSettings.Civilians, PlayerAttacks = BattleSettings.PlayerAttacks,
                FighterPrefab = fighterPrefab, Soldiers = picks.Soldiers, Weapons = picks.Weapons, Mounts = picks.Mounts,
            };
        }
    }
}
