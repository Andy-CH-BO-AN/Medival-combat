using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Mounts;

namespace MedievalCombat.Modes
{
    /// <summary>
    /// What the player comes with, whoever asks: what he picked in the arena, or on a job
    /// (<see cref="PlayerCareer.OnDuty"/>) what he owns and took along. The one never changes the other.
    /// </summary>
    public static class PlayerKit
    {
        public static bool Rides => PlayerCareer.OnDuty ? PlayerCareer.Current.Rides : DuelSettings.PlayerMount > 0;

        /// <summary>By number in these lists; one that is not at hand may be null.</summary>
        public static FighterPick Pick(SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts) => PlayerCareer.OnDuty
            ? PlayerCareer.Current.Pick(soldiers, weapons, mounts)
            : new FighterPick
            {
                Look = DuelSettings.PlayerLook,
                Weapon = DuelSettings.PlayerWeapon,
                Shield = DuelSettings.PlayerShield,
                Mount = DuelSettings.PlayerMount,
            };

        /// <summary>Whom he meets in a duel: as picked in the arena, or whoever the job is about.</summary>
        public static FighterPick Theirs(SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts) => Duty.Job?.Foe != null
            ? Duty.Job.Foe.Pick(soldiers, weapons, mounts)
            : new FighterPick
            {
                Look = DuelSettings.OpponentLook,
                Weapon = DuelSettings.OpponentWeapon,
                Shield = DuelSettings.OpponentShield,
                Mount = DuelSettings.OpponentMount,
                RandomGear = DuelSettings.OpponentRandom,
            };

        public static bool TheyRide => Duty.Job?.Foe != null ? !string.IsNullOrEmpty(Duty.Job.Foe.Mount) : DuelSettings.OpponentMount > 0;

        /// <summary>Arms him with it. On a job he can change only between the weapons he carries.</summary>
        public static void Arm(MeleeCombatant player, WeaponCatalog weapons, FighterPick pick)
        {
            if (player == null)
            {
                return;
            }

            weapons.Arm(player, pick.Weapon, pick.Shield);
            player.Practice = PlayerCareer.OnDuty || DuelSettings.UseSkills ? Skills.At(PlayerCareer.Current.Level) : Practice.None;
            if (PlayerCareer.OnDuty && player.TryGetComponent(out PlayerCombatInput input))
            {
                input.Loadout = PlayerCareer.Current.Carried(weapons);
            }
        }
    }
}
