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
        /// <summary>Men on each side, the player among his. Not where the fortress is stormed.</summary>
        public int MySize, TheirSize;
        /// <summary>The storming of the fortress: who comes, who holds it, and who lives in it.</summary>
        public int Attackers, Defenders, Civilians;
        /// <summary>The knights who guard the door of the keep. Some are of the <see cref="Defenders"/>, the others come besides (<see cref="BattleSettings.FromGarrison"/>).</summary>
        public int KeepGuards;
        /// <summary>The player is one of those who storm it.</summary>
        public bool PlayerAttacks;
        /// <summary>The other side are bandits: one chief, and the rest with a sword or a bow.</summary>
        public bool AgainstBandits;
        /// <summary>How much of each <see cref="TroopKind"/> there is on each side.</summary>
        public int[] MyShares, TheirShares;
        public FighterPick Player;
        /// <summary>No battle but a trial of strength among friends; null: a battle.</summary>
        public FriendlyBout Bout;
        /// <summary>Whom the player has hired: they come besides, as his own squad, or in a siege with the squad he belongs to. Null: nobody. And who is told, by number, when one of them stands there.</summary>
        public Jobs.Foe[] Hired;
        public System.Action<int, MeleeCombatant> HiredCame;
        public GameObject FighterPrefab;
        public SoldierRoster Soldiers;
        public WeaponCatalog Weapons;
        public MountRoster Mounts;
        /// <summary>The same number gives the same armies and men; 0: another every time.</summary>
        public int Seed;

        public string Scene => BattleSettings.SceneOf(Field);
        /// <summary>A fortress is stormed: the sides are not of a size, and it is decided otherwise.</summary>
        public bool IsSiege => Bout == null && BattleSettings.IsSiege(Field);

        /// <summary>This side storms the fortress.</summary>
        public bool Storms(bool mine) => IsSiege && mine == PlayerAttacks;

        /// <summary>How many men this side has.</summary>
        public int Men(bool mine) => !IsSiege ? mine ? MySize : TheirSize : Storms(mine) ? Attackers : Defenders;

        /// <summary>How much of each kind this side has.</summary>
        public int[] SharesOf(bool mine) => mine ? MyShares : TheirShares;

        /// <summary>What was picked last, for this player.</summary>
        public static BattlePlan FromSettings(Picks picks, GameObject fighterPrefab)
        {
            DuelField field = BattleSettings.Field;
            return new BattlePlan
            {
                Field = field, Player = picks.Mine,
                MySize = BattleSettings.Size(true), TheirSize = BattleSettings.Size(false),
                MyShares = BattleSettings.Shares(true, field), TheirShares = BattleSettings.Shares(false, field),
                Attackers = BattleSettings.Attackers, Defenders = BattleSettings.Defenders, Civilians = BattleSettings.Civilians, KeepGuards = BattleSettings.KeepGuards(BattleSettings.Defenders), PlayerAttacks = BattleSettings.PlayerAttacks,
                FighterPrefab = fighterPrefab, Soldiers = picks.Soldiers, Weapons = picks.Weapons, Mounts = picks.Mounts,
            };
        }
    }
}
