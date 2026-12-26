using System;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;

namespace MedievalCombat.App
{
    /// <summary>
    /// What you and your opponent take into the next fight: one place that every way of picking
    /// (by hand in the arena, or on the quick list) goes through. A pick is made possible (see
    /// <see cref="FighterPick.Checked"/>), remembered between runs, and then told to whoever shows it.
    /// </summary>
    public sealed class Picks
    {
        /// <summary>To a sellsword the training ground only lends its arms: what he takes there is neither his nor remembered for the arena.</summary>
        private readonly bool _lent;

        public Picks(SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts)
        {
            Soldiers = soldiers;
            Weapons = weapons;
            Mounts = mounts;
            _lent = PlayerCareer.OnDuty;
            Mine = PlayerKit.Pick(soldiers, weapons, mounts).Checked(soldiers, weapons, mounts);
            Theirs = new FighterPick
            {
                Look = DuelSettings.OpponentLook,
                Weapon = DuelSettings.OpponentWeapon,
                Shield = DuelSettings.OpponentShield,
                RandomGear = DuelSettings.OpponentRandom,
                Mount = DuelSettings.OpponentMount,
            }.Checked(soldiers, weapons, mounts);
        }

        public SoldierRoster Soldiers { get; }
        public WeaponCatalog Weapons { get; }
        public MountRoster Mounts { get; }

        public FighterPick Mine { get; private set; }
        public FighterPick Theirs { get; private set; }

        /// <summary>Raised after a pick of yours or your opponent's, also when it changed nothing.</summary>
        public event Action MineChanged;
        public event Action TheirsChanged;

        public void SetMine(FighterPick pick)
        {
            pick.Look = Math.Max(0, pick.Look); // you always know who you are
            pick.RandomGear = false;
            Mine = pick.Checked(Soldiers, Weapons, Mounts);
            if (!_lent)
            {
                DuelSettings.PlayerLook = Mine.Look;
                DuelSettings.PlayerWeapon = Mine.Weapon;
                DuelSettings.PlayerShield = Mine.Shield;
                DuelSettings.PlayerMount = Mine.Mount;
            }

            MineChanged?.Invoke();
        }

        public void SetTheirs(FighterPick pick)
        {
            Theirs = pick.Checked(Soldiers, Weapons, Mounts);
            if (!_lent)
            {
                DuelSettings.OpponentLook = Theirs.Look;
                DuelSettings.OpponentWeapon = Theirs.Weapon;
                DuelSettings.OpponentShield = Theirs.Shield;
                DuelSettings.OpponentRandom = Theirs.RandomGear;
                DuelSettings.OpponentMount = Theirs.Mount;
            }

            TheirsChanged?.Invoke();
        }

        /// <summary>His name, or that nobody knows it.</summary>
        public string TheirName => Theirs.Look < 0 ? "隨機對手" : Soldiers.Name(Theirs.Look);

        /// <summary>What a fighter carries, in one line.</summary>
        public string Gear(FighterPick pick)
        {
            if (pick.RandomGear)
            {
                return "武器隨機";
            }

            string gear = Weapons.Get(pick.Weapon).DisplayName;
            return pick.Shield > 0 ? gear + "＋" + Weapons.Shield(pick.Shield).DisplayName : gear;
        }
    }
}
