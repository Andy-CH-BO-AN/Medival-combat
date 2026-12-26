using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Jobs;
using MedievalCombat.Sieges;
using UnityEngine;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The thirty senators whom the city is held for. They hide in four places and stay there; only when an enemy comes
    /// in to them do they draw the swords they have been given. A bell tolls once, low, for each who dies. For every
    /// full minute the player holds out he is credited with those who live still.
    /// </summary>
    public sealed class Senators : MonoBehaviour
    {
        private const float LookEvery = 0.25f, CalmAfter = 5f;
        /// <summary>An enemy is in with them when he is so near to their middle, on the same floor (m).</summary>
        private const float Within = 9f, SameFloor = 2.2f;
        private const float Apart = 1.1f, Minute = 60f;

        private static readonly List<MeleeCombatant> Around = new List<MeleeCombatant>();

        private readonly List<Refuge> _refuges = Refuge.All();
        private readonly Dictionary<Refuge, float> _fightUntil = new Dictionary<Refuge, float>();
        private Invasion _invasion;
        private float _next;
        private int _minutes;

        public IReadOnlyList<Refuge> Refuges => _refuges;
        /// <summary>How many live still.</summary>
        public int Left => _refuges.Sum(r => r.Left);
        /// <summary>For every full minute, as many as lived then.</summary>
        public int Score { get; private set; }
        /// <summary>Raised once, when the last of them has died.</summary>
        public event Action AllDied;

        public IEnumerator Hide(Levy levy, Citizens citizens, Invasion invasion)
        {
            foreach (Refuge refuge in _refuges)
            {
                Squad squad = levy.Host.Raise(Sides.First);
                (squad.WayTo, squad.Waits) = (_ => null, refuge.Place);
                foreach (Vector3 place in levy.Places(refuge.Place, refuge.Facing, refuge.Quota, Apart))
                {
                    DuelistBrain one = citizens.Stand(Look.Statesman, Romans.Sword, "", squad, place, refuge.Facing, transform)
                        ?? levy.Stand(new Foe("Soldier_RomanStatesman", Romans.Sword), squad, place, refuge.Facing, transform);
                    one.Hold(new Station { Place = place, Facing = refuge.Facing, Leash = 0f });
                    one.Self.Health.Died += (_, _) => OnDied(refuge);
                    refuge.Left++;
                    yield return null;
                }

                refuge.Senators = squad;
            }

            _invasion = invasion;
        }

        /// <summary>The horn is blown: they are on their guard.</summary>
        public void Rouse()
        {
            foreach (Refuge refuge in _refuges)
            {
                foreach (DuelistBrain one in refuge.Senators?.Members ?? Array.Empty<DuelistBrain>())
                {
                    one.enabled = true;
                }
            }
        }

        /// <summary>He has held out so long (s): any full minute that has not been counted yet counts now.</summary>
        public void Credit(float held)
        {
            for (; held >= (_minutes + 1) * Minute; _minutes++)
            {
                Score += Left;
            }
        }

        private void OnDied(Refuge refuge)
        {
            refuge.Left--;
            SiegeSounds.Play(SoundId.AlarmBell, refuge.Place + Vector3.up * 6f, 0.9f, 0.52f, matters: true);
            if (Left == 0)
            {
                AllDied?.Invoke();
            }
        }

        private void Update()
        {
            if (_invasion == null || Time.time < _next)
            {
                return;
            }

            _next = Time.time + LookEvery;
            if (_invasion.Current == Invasion.State.Fighting)
            {
                Credit(_invasion.Held);
            }

            foreach (Refuge refuge in _refuges)
            {
                if (refuge.Left > 0)
                {
                    LookOut(refuge);
                }
            }
        }

        private void LookOut(Refuge refuge)
        {
            Crowd.Near(refuge.Place, Within, Around);
            if (Around.Exists(one => one.Side == Sides.Second && !one.IsDead && IsInside(refuge, one.transform.position)))
            {
                _fightUntil[refuge] = Time.time + CalmAfter;
            }

            bool fights = _fightUntil.TryGetValue(refuge, out float until) && Time.time < until;
            foreach (DuelistBrain one in refuge.Senators.Members)
            {
                if (one != null && one.Station != null && fights != (one.Station.Only != null))
                {
                    one.Station.Only = fights ? at => IsInside(refuge, at) : (Func<Vector3, bool>)null; // otherwise his leash holds him, which is none
                }
            }
        }

        private static bool IsInside(Refuge refuge, Vector3 at)
        {
            Vector3 off = at - refuge.Place;
            return Mathf.Abs(off.y) < SameFloor && off.x * off.x + off.z * off.z < Within * Within;
        }
    }
}
