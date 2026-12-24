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
        /// <summary>Men a side, the player among his.</summary>
        public int Size;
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

        /// <summary>What was picked last, for this player.</summary>
        public static BattlePlan FromSettings(Picks picks, GameObject fighterPrefab)
        {
            var shares = new int[BattleSettings.Kinds.Length];
            foreach (TroopKind kind in BattleSettings.Kinds)
            {
                shares[(int)kind] = BattleSettings.Share(kind);
            }

            return new BattlePlan
            {
                Field = BattleSettings.Field, Size = BattleSettings.Size, Shares = shares, Player = picks.Mine,
                FighterPrefab = fighterPrefab, Soldiers = picks.Soldiers, Weapons = picks.Weapons, Mounts = picks.Mounts,
            };
        }
    }
}
