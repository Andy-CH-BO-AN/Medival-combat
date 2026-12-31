using System;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>What the player has done to his enemies, and what those who fight beside him have.</summary>
    public sealed class Score
    {
        /// <summary>Hit points taken from enemies and from the mounts under them.</summary>
        public float Damage;
        /// <summary>Enemies who fell by his hand. A mount is none.</summary>
        public int Kills;
        /// <summary>Those who went with him, the fallen too; whoever has been cleared away is null. None where he fights alone.</summary>
        public readonly List<MeleeCombatant> Mates = new List<MeleeCombatant>();
        /// <summary>What they have done between them, counted as his own is.</summary>
        public float MatesDamage;
        public int MatesKills;
        /// <summary>Whom he has hired and brought along, each with his body in the field.</summary>
        public readonly List<(HiredMan man, MeleeCombatant body)> Hired = new List<(HiredMan, MeleeCombatant)>();
        /// <summary>How much of what the job pays he has earned: the winner of a race all of it.</summary>
        public float Share = 1f;
        /// <summary>Of an invasion: for every minute he held out, as many as there were senators alive.</summary>
        public int Senators;
        /// <summary>What he has practised, by the number of the <see cref="Skill"/>.</summary>
        public readonly float[] Practice = new float[Skills.Count];

        public int MatesStanding => Mates.Count(man => man != null && !man.IsDead);
    }

    /// <summary>Keeps the <see cref="Score"/> while it is switched on.</summary>
    public sealed class Tally : MonoBehaviour
    {
        private MeleeCombatant _player;
        private Func<MeleeCombatant, bool> _isEnemy;
        private Func<IEnumerable<MeleeCombatant>> _findMates;
        private Score _score;

        public Tally Keep(Score score, MeleeCombatant player, Func<MeleeCombatant, bool> isEnemy)
        {
            (_score, _player, _isEnemy) = (score, player, isEnemy);
            return this;
        }

        /// <summary>
        /// Counts what these do too. They are asked for until there are some, and are the same ones from then on:
        /// who takes the place of the fallen later is not one of them.
        /// </summary>
        public Tally With(Func<IEnumerable<MeleeCombatant>> mates)
        {
            _findMates = mates;
            return this;
        }

        private void Update()
        {
            if (_findMates == null || _score.Mates.Count > 0)
            {
                return;
            }

            IEnumerable<MeleeCombatant> found = _findMates();
            if (found != null)
            {
                _score.Mates.AddRange(found.Where(man => man != null && man != _player));
            }
        }

        private void OnEnable()
        {
            Health.AnyDamaged += OnDamaged;
            MeleeCombatant.AnyContact += OnContact;
        }

        private void OnDisable()
        {
            Health.AnyDamaged -= OnDamaged;
            MeleeCombatant.AnyContact -= OnContact;
        }

        /// <summary>A blow of an enemy caught on his shield.</summary>
        private void OnContact(CombatContact contact)
        {
            if (_player != null && contact.Defender == _player && contact.Type == ContactType.Blocked && _player.ShieldActive
                && contact.Attacker != null && _isEnemy(contact.Attacker))
            {
                _score.Practice[(int)Skill.Shield] += Skills.PerBlock;
            }
        }

        private void Count(Health health, HitInfo hit)
        {
            _score.Damage += health.LastLoss;
            Skill? skill = Skills.Of(hit.Weapon, hit.Kind);
            if (skill != null)
            {
                _score.Practice[(int)skill.Value] += health.LastLoss;
            }

            if (_player.Ride != null && skill != Skill.Riding)
            {
                _score.Practice[(int)Skill.Riding] += health.LastLoss;
            }
        }

        private void OnDamaged(Health health, HitInfo hit)
        {
            if (_player == null || hit.Attacker == null)
            {
                return;
            }

            bool his = hit.Attacker == _player.gameObject;
            if (!his && (_score.Mates.Count == 0 || !hit.Attacker.TryGetComponent(out MeleeCombatant mate) || !_score.Mates.Contains(mate)))
            {
                return;
            }

            bool isMan = health.TryGetComponent(out MeleeCombatant man);
            if (!isMan && health.TryGetComponent(out Mount mount) && mount.Rider != null)
            {
                man = mount.Rider.GetComponent<MeleeCombatant>();
            }

            if (man == null || man == _player || !_isEnemy(man))
            {
                return;
            }

            int kills = isMan && health.IsDead ? 1 : 0;
            if (his)
            {
                Count(health, hit);
                _score.Kills += kills;
            }
            else
            {
                _score.MatesDamage += health.LastLoss;
                _score.MatesKills += kills;
            }
        }
    }
}
