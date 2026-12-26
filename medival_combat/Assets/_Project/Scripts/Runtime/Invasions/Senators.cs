using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Arena;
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
    /// in to them do they draw the swords they have been given. The player may lead a few of them at a time to the arena,
    /// where they join the others. A bell tolls once, low, for each who dies. For every
    /// full minute the player holds out he is credited with those who live still.
    /// </summary>
    public sealed class Senators : MonoBehaviour
    {
        private const float LookEvery = 0.25f, CalmAfter = 5f;
        /// <summary>An enemy is in with them when he is so near to their middle, on the same floor (m).</summary>
        private const float Within = 9f, SameFloor = 2.2f;
        private const float Apart = 1.1f, Minute = 60f;
        /// <summary>So many go with him at once, one behind the other this far apart (m).</summary>
        public const int AtOnce = 5;
        private const float InLine = 1.4f, Step = 0.5f, Leap = 15f;
        private const int Longest = 160;

        private static readonly List<MeleeCombatant> Around = new List<MeleeCombatant>();

        private readonly List<Refuge> _refuges = Refuge.All();
        private readonly Dictionary<Refuge, float> _fightUntil = new Dictionary<Refuge, float>();
        /// <summary>Those who go with the player, and where he has gone, half a metre apart, the newest last.</summary>
        private readonly List<DuelistBrain> _led = new List<DuelistBrain>();
        private readonly List<Vector3> _trail = new List<Vector3>();
        private Levy _levy;
        private Invasion _invasion;
        private float _next;
        private int _minutes;

        public IReadOnlyList<Refuge> Refuges => _refuges;
        /// <summary>How many live still.</summary>
        public int Left => _refuges.Sum(r => r.Left) + _led.Count;
        /// <summary>How many go with the player.</summary>
        public int Led => _led.Count;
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
                    one.Self.Health.Died += (_, _) => OnDied(one);
                    refuge.There.Add(one);
                    yield return null;
                }

                refuge.Senators = squad;
                if (!refuge.IsLast)
                {
                    SenatorsCall.Take(this, refuge, transform);
                }
            }

            (_levy, _invasion) = (levy, invasion);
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

        /// <summary>As many as may go with him, the nearest first.</summary>
        public void Lead(Refuge from)
        {
            Vector3 him = _levy.Player.transform.position;
            foreach (DuelistBrain one in from.There.OrderBy(o => (o.transform.position - him).sqrMagnitude).Take(AtOnce - _led.Count).ToArray())
            {
                from.There.Remove(one);
                _led.Add(one);
                one.Hold(new Station { Place = one.transform.position, Facing = one.transform.forward, Leash = 0f });
            }
        }

        /// <summary>He who led them has fallen: they run on to the arena by themselves.</summary>
        public void LoseLeader()
        {
            foreach (DuelistBrain one in _led.ToArray())
            {
                _led.Remove(one);
                Settle(one, _refuges.Find(r => r.IsLast));
            }
        }

        /// <summary>They go where he has gone, each a little behind the one before him; once he has brought them into the arena they find the way up by themselves.</summary>
        private void Follow()
        {
            Transform him = _levy.Player.transform;
            if (_trail.Count > 0 && (him.position - _trail[_trail.Count - 1]).sqrMagnitude > Leap * Leap)
            {
                _trail.Clear(); // he has not walked there: he fell, and has come out of the arena
            }

            Vector3 last = _trail.Count > 0 ? _trail[_trail.Count - 1] : him.position + Vector3.down;
            while ((him.position - last).sqrMagnitude > Step * Step)
            {
                last = Vector3.MoveTowards(last, him.position, Step);
                _trail.Add(last);
            }

            if (_trail.Count > Longest)
            {
                _trail.RemoveRange(0, _trail.Count - Longest);
            }

            for (int i = _led.Count - 1; i >= 0; i--)
            {
                DuelistBrain one = _led[i];
                if (IsInTheArena(one.transform.position))
                {
                    _led.RemoveAt(i);
                    Settle(one, _refuges.Find(r => r.IsLast));
                    continue;
                }

                int at = _trail.Count - 1 - Mathf.RoundToInt((i + 1) * InLine / Step);
                if (at >= 0)
                {
                    one.Station.Place = _trail[at];
                    one.Station.Facing = him.forward;
                }
            }
        }

        /// <summary>He finds himself a place among the others there.</summary>
        private void Settle(DuelistBrain one, Refuge refuge)
        {
            List<Vector3> taken = refuge.There.Where(o => o.Station != null).Select(o => o.Station.Place).ToList();
            Vector3 place = _levy.Places(refuge.Place, refuge.Facing, 1, Apart, taken).Append(refuge.Place).First();
            one.Hold(new Station { Place = place, Facing = refuge.Facing, Leash = 0f });
            refuge.There.Add(one);
        }

        /// <summary>In one of the tunnels, or further in.</summary>
        private static bool IsInTheArena(Vector3 at)
        {
            RomanCityLayout.Locate(at.x, at.z, out _, out float d);
            return d < ColosseumLayout.OuterD - 2f;
        }

        private void OnDied(DuelistBrain one)
        {
            _led.Remove(one);
            _refuges.ForEach(r => r.There.Remove(one));
            SiegeSounds.Play(SoundId.AlarmBell, one.transform.position + Vector3.up * 6f, 0.9f, 0.52f, matters: true);
            if (Left == 0)
            {
                AllDied?.Invoke();
            }
        }

        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Squads);
            if (_invasion == null || Time.time < _next)
            {
                return;
            }

            _next = Time.time + LookEvery;
            Follow();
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
            foreach (DuelistBrain one in refuge.There)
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
