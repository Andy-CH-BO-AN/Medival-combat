using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The archer's arrows and his side arm. He brings a sheaf, the best some bodkins too, and takes the kind that
    /// goes through what the other wears. Somebody at his throat on foot he meets with his sword, and takes the bow
    /// up again once he has room; without arrows he fights on with the sword. Whoever shoots from a post, or rides
    /// in a band that only skirmishes, is brought new arrows: there he would be of no use without.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>An enemy this near he meets with his side arm, and with nobody within the other for so long (s) he takes up his bow again (m).</summary>
        private const float SideArmWithin = 3.8f, BowAgainFrom = 8f, BowAgainAtPost = 5f, BowAgainAfter = 1.2f;

        private float _clearSince = float.PositiveInfinity;
        private float _nextClose;

        /// <summary>He has room and arrows, and takes up his bow in a moment: running after his man he would lose that room again.</summary>
        private bool IsAboutToTakeUpBow => _self.HasSlungBow && !float.IsPositiveInfinity(_clearSince);

        /// <summary>He is brought new arrows where he stands.</summary>
        private bool IsSupplied => Station is { Rooted: true } || Station?.Tower != null || (Mine != null && Squad != null && Squad.Skirmishes);

        /// <summary>New life, new arrows.</summary>
        private void OnRevived(Health health)
        {
            _self.Arrows.Refill();
            _self.TryTakeUpBow();
        }

        /// <summary>Sees to his arrows, and to which weapon is in his hand when there are none or nobody is near any more.</summary>
        private void MindsArrows()
        {
            if (!_self.IsArcher && !_self.HasSlungBow)
            {
                return;
            }

            if (!_self.HasOwnArrows)
            {
                _self.Arrows = Quiver.Of(_self.Tier);
            }

            if (_self.Arrows.IsEmpty)
            {
                if (IsSupplied)
                {
                    _self.Arrows.Refill();
                }
                else
                {
                    _clearSince = float.PositiveInfinity;
                    if (_self.HasBow && !IsLoosing)
                    {
                        _self.TryDrawSideArm();
                    }

                    return;
                }
            }

            if (!_self.HasSlungBow)
            {
                return;
            }

            float room = Station is { Rooted: true } ? BowAgainAtPost : BowAgainFrom;
            if (IsUponHim(room, out _))
            {
                _clearSince = float.PositiveInfinity;
            }
            else
            {
                _clearSince = Mathf.Min(_clearSince, Time.time);
                if (Time.time > _clearSince + BowAgainAfter && !_self.IsAttacking && _self.TryTakeUpBow())
                {
                    LowerBlock();
                }
            }
        }

        /// <summary>Somebody has got at him: away with the bow. A shot that is as good as loosed he still looses.</summary>
        private void MeetsWithSideArm()
        {
            if (!_self.HasBow || Mine != null || _self.OnLadder != null || Time.time < _nextClose || _self.Weapon.SideArm == null)
            {
                return;
            }

            _nextClose = Time.time + 0.15f;
            if (IsLoosing || (_self.IsAttacking && _self.CurrentAttack == AttackKind.Kick) || !IsUponHim(SideArmWithin, out MeleeCombatant one) || one.Ride != null)
            {
                return; // whoever rides by is gone before the sword is out
            }

            if (_self.TryDrawSideArm())
            {
                _clearSince = float.PositiveInfinity;
                _kickPlanned = false;
                if (Squad != null)
                {
                    Engage(one);
                    _behindSomething = false;
                }
            }
        }

        private bool IsLoosing => _self.CurrentAttack == AttackKind.Shot
            && ((_self.IsDrawing && _self.Draw > 0.7f && _inSight) || _self.CurrentPhase == MeleeCombatant.Phase.Release);

        private bool IsUponHim(float within, out MeleeCombatant one)
        {
            one = opponent != null && !opponent.IsDead && Distance < within && Mathf.Abs(opponent.transform.position.y - transform.position.y) < SameLevel
                ? opponent
                : Squad != null ? Attacker(within) : null;
            return one != null;
        }

        /// <returns>True: he takes another kind of arrow first.</returns>
        private bool TakesBetterArrow() => _self.Arrows.HasChoice && _self.TryNock(ArrowRules.BestAgainst(opponent.Armour.torso, _self.Arrows));
    }
}
