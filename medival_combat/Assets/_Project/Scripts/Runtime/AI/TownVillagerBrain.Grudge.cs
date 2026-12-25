using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// Whoever strikes one of the town has the whole town against him, wherever in it he goes: anybody he comes
    /// within <see cref="JoinsWithin"/> of goes for him, and whoever has joined stays at it. There is no limit to
    /// how many. It is over when he is down. (Raiders are another matter: the town has its guards for them.)
    /// </summary>
    public sealed partial class TownVillagerBrain
    {
        /// <summary>So near he has to come for somebody to join in (m, on the ground plan).</summary>
        public const float JoinsWithin = 30f;
        /// <summary>So often whoever is still at peace looks whether he is near (s).</summary>
        private const float LooksAboutEvery = 0.25f;

        private sealed class Grudge
        {
            public Transform Town, Enemy;
            public Health Health;

            public void Forget(Health dead, HitInfo hit)
            {
                Grudges.Remove(this);
                dead.Died -= Forget;
            }
        }

        private static readonly List<Grudge> Grudges = new List<Grudge>();
        private float _nextLookAbout;

        /// <summary>Whom the people of this town are after, or null.</summary>
        public static Transform EnemyOf(Transform town) => GrudgeOf(town)?.Enemy;

        private static Grudge GrudgeOf(Transform town)
        {
            for (int i = Grudges.Count - 1; i >= 0; i--)
            {
                if (Grudges[i].Enemy == null || Grudges[i].Health.IsDead)
                {
                    Grudges.RemoveAt(i); // he has left with his scene
                }
                else if (Grudges[i].Town == town)
                {
                    return Grudges[i];
                }
            }

            return null;
        }

        /// <summary>One of them was struck: from now on he is the enemy of all.</summary>
        private void BearGrudge(Health enemy)
        {
            Grudge grudge = GrudgeOf(_townScope);
            if (grudge != null && grudge.Health != enemy)
            {
                grudge.Forget(grudge.Health, default);
                grudge = null;
            }

            if (grudge == null)
            {
                grudge = new Grudge { Town = _townScope, Enemy = enemy.transform, Health = enemy };
                enemy.Died += grudge.Forget;
                Grudges.Add(grudge);
            }

            Provoke(grudge.Enemy);
            for (int i = 0; i < Active.Count; i++)
            {
                if (!Active[i].IsProvoked && Active[i]._townScope == _townScope)
                {
                    Active[i].JoinIfNear(grudge);
                }
            }
        }

        /// <summary>At peace: is somebody near whom the town is after?</summary>
        private void LookAbout()
        {
            if (Grudges.Count == 0 || Time.time < _nextLookAbout)
            {
                return;
            }

            _nextLookAbout = Time.time + LooksAboutEvery + InTurn;
            Grudge grudge = GrudgeOf(_townScope);
            if (grudge != null)
            {
                JoinIfNear(grudge);
            }
        }

        private void JoinIfNear(Grudge grudge)
        {
            Vector3 off = grudge.Enemy.position - transform.position;
            if (off.x * off.x + off.z * off.z <= JoinsWithin * JoinsWithin)
            {
                Provoke(grudge.Enemy);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetOnDomainLoad() => Grudges.Clear();
    }
}
