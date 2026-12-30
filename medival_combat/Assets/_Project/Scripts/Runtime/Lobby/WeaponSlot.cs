using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>A weapon on the rack. One that can be held two ways (the spear) hangs there once.</summary>
    public sealed class WeaponSlot : PickSlot
    {
        private IReadOnlyList<int> _grips;

        /// <param name="grips">The weapon's places in the catalog, one for each way to hold it.</param>
        public void Configure(Picks picks, IReadOnlyList<int> grips, GameObject model, Vector3 point)
        {
            _grips = grips;
            Place(picks, model, point);
        }

        public override bool IsMine => Has(Picks.Mine);
        public override bool IsTheirs => !Picks.Theirs.RandomGear && Has(Picks.Theirs);
        public override float Size => 0.24f;
        public override float Reach => 9.7f; // from where he starts, to the ends of the rack
        public override float NameHeight => 0.45f;

        private bool Has(FighterPick pick) => Holds(pick.Weapon);

        /// <summary>This place in the catalog is a grip of the weapon that hangs here.</summary>
        public bool Holds(int index)
        {
            foreach (int grip in _grips)
            {
                if (grip == index)
                {
                    return true;
                }
            }

            return false;
        }

        private WeaponDefinition Weapon => Picks.Weapons.Get(_grips[0]);

        public override string Title
        {
            get
            {
                // Held, or his: by the grip it is held with.
                int shown = IsMine ? Picks.Mine.Weapon : IsTheirs ? Picks.Theirs.Weapon : _grips[0];
                return Picks.Weapons.Get(shown).DisplayName;
            }
        }

        public override string Trait
        {
            get
            {
                if (Weapon.IsBareHanded)
                {
                    return IsMine ? "你現在空手" : IsTheirs ? "對手空手" : "只用拳腳";
                }

                if (IsMine)
                {
                    return IsTheirs ? "你跟對手都拿這個" : "在你手上";
                }

                if (IsTheirs)
                {
                    return "對手拿這個";
                }

                bool costsShield = Picks.Mine.Shield > 0 && Weapon.IsTwoHanded;
                return Weapon.IsBow ? costsShield ? "按住拉弓，要放下盾牌" : "按住拉弓，放開射箭"
                    : _grips.Count > 1 ? "單手或雙手"
                    : costsShield ? "雙手，要放下盾牌"
                    : Weapon.IsTwoHanded ? "雙手" : "單手";
            }
        }

        public override string MineVerb => IsMine ? null : Weapon.IsBareHanded ? "空手上" : "拿起來";

        public override string TheirVerb =>
            !IsTheirs ? Weapon.IsBareHanded ? "讓對手空手" : "給對手"
            : _grips.Count > 1 && Picks.Theirs.Shield == 0 ? "讓對手換握法" : null;

        public override void UseMine()
        {
            FighterPick pick = Picks.Mine;
            pick.TakeWeapon(Picks.Weapons, _grips[0]);
            Picks.SetMine(pick);
        }

        public override void UseTheirs()
        {
            FighterPick pick = Picks.Theirs;
            pick.TakeWeapon(Picks.Weapons, IsTheirs && _grips.Count > 1 && pick.Weapon == _grips[0] ? _grips[1] : _grips[0]);
            Picks.SetTheirs(pick);
        }
    }
}
