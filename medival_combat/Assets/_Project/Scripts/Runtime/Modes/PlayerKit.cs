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
        public static FighterPick Theirs(SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts) => Duty.Foe != null
            ? Duty.Foe.Pick(soldiers, weapons, mounts)
            : new FighterPick
            {
                Look = DuelSettings.OpponentLook,
                Weapon = DuelSettings.OpponentWeapon,
                Shield = DuelSettings.OpponentShield,
                Mount = DuelSettings.OpponentMount,
                RandomGear = DuelSettings.OpponentRandom,
            };

        public static bool TheyRide => Duty.Foe != null ? !string.IsNullOrEmpty(Duty.Foe.Mount) : DuelSettings.OpponentMount > 0;

        /// <summary>He is as good as he has become, where that counts.</summary>
        /// <param name="strolls">He walks through a town for nothing: there it always counts. On the sand only if he wants it.</param>
        public static void Train(MeleeCombatant player, bool strolls = false)
        {
            Practice practice = strolls || PlayerCareer.OnDuty || DuelSettings.UseSkills ? Skills.At(PlayerCareer.Current.Level) : Practice.None;
            player.Practice = practice;
            if (player.Ride != null)
            {
                player.Ride.Motor.Practice = practice; // it was told when he got on
            }

            if (player.TryGetComponent(out Health health))
            {
                health.Growth = practice.Health;
            }

            if (player.TryGetComponent(out Stamina stamina))
            {
                stamina.Growth = practice.Stamina;
            }

            if (player.TryGetComponent(out HitReactions reactions))
            {
                reactions.Steadiness = practice.Steady;
            }
        }

        /// <summary>
        /// Arms him with it. On a job he can change only between the weapons he carries, and shoots his own arrows;
        /// in the arena, and with the borrowed bow of a lesson, there is no end of them.
        /// </summary>
        public static void Arm(MeleeCombatant player, WeaponCatalog weapons, FighterPick pick, bool strolls = false)
        {
            if (player == null)
            {
                return;
            }

            weapons.Arm(player, pick.Weapon, pick.Shield);
            player.Arrows = PlayerCareer.OnDuty && Duty.Job?.Kind != JobKind.Lesson ? PlayerCareer.Current.Quiver : Quiver.WithoutEnd(allKinds: true);
            Train(player, strolls);
            if (PlayerCareer.OnDuty && player.TryGetComponent(out PlayerCombatInput input))
            {
                input.Loadout = PlayerCareer.Current.Carried(weapons);
                Backpack.GiveTo(player);
            }
        }
    }
}
