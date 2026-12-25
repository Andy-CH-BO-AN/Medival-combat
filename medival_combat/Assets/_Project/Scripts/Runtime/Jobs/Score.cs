using System;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>What the player has done to his enemies.</summary>
    public sealed class Score
    {
        /// <summary>Hit points taken from enemies and from the mounts under them.</summary>
        public float Damage;
        /// <summary>Enemies who fell by his hand. A mount is none.</summary>
        public int Kills;
    }

    /// <summary>Keeps the <see cref="Score"/> while it is switched on.</summary>
    public sealed class Tally : MonoBehaviour
    {
        private MeleeCombatant _player;
        private Func<MeleeCombatant, bool> _isEnemy;
        private Score _score;

        public void Keep(Score score, MeleeCombatant player, Func<MeleeCombatant, bool> isEnemy) =>
            (_score, _player, _isEnemy) = (score, player, isEnemy);

        private void OnEnable() => Health.AnyDamaged += OnDamaged;

        private void OnDisable() => Health.AnyDamaged -= OnDamaged;

        private void OnDamaged(Health health, HitInfo hit)
        {
            if (_player == null || hit.Attacker != _player.gameObject)
            {
                return;
            }

            if (health.TryGetComponent(out MeleeCombatant man))
            {
                if (man != _player && _isEnemy(man))
                {
                    _score.Damage += health.LastLoss;
                    _score.Kills += health.IsDead ? 1 : 0;
                }
            }
            else if (health.TryGetComponent(out Mount mount) && mount.Rider != null && _isEnemy(mount.Rider.GetComponent<MeleeCombatant>()))
            {
                _score.Damage += health.LastLoss;
            }
        }
    }
}
