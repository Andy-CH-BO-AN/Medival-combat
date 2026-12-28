using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Raids
{
    /// <summary>The town's side of a raid: who goes where when the bell rings, and how all is as before afterwards.</summary>
    public sealed partial class TownRaids
    {
        /// <summary>Gets to know who lives here. Those who came since (the town was built anew) are found the next time.</summary>
        private void Meet()
        {
            _people.RemoveAll(p => p.Brain == null);
            foreach (TownVillagerBrain brain in GetComponentsInChildren<TownVillagerBrain>())
            {
                if (_people.Exists(p => p.Brain == brain))
                {
                    continue;
                }

                var self = brain.GetComponent<MeleeCombatant>();
                var one = new Townsman
                {
                    Brain = brain, Self = self, Home = brain.transform.position, Facing = brain.transform.rotation, Mount = self.Ride, Rode = self.Ride != null,
                };
                self.Health.Died += (_, _) => one.FellAt = Current == State.Quiet ? float.PositiveInfinity : Time.time;
                _people.Add(one);
            }
        }

        /// <summary>Nobody of the town is after the player, and he is on his feet.</summary>
        private bool IsCalm()
        {
            if (_player == null || _player.IsDead || TownVillagerBrain.EnemyOf(transform) == _player.transform)
            {
                return false;
            }

            foreach (Townsman one in _people)
            {
                if (one.Brain != null && !one.Self.IsDead && one.Brain.IsProvoked)
                {
                    return false;
                }
            }

            return true;
        }

        // ------------------------------------------------------------------ to arms

        /// <summary>
        /// Archers on a tower stay there; those on the ground go up the nearest deck that has the fewest.
        /// The others share the gates among them, each as near as possible: the foot stand inside, across the
        /// way, the riders outside before them. Who cannot get to a gate keeps his own place.
        /// </summary>
        private void CallToArms()
        {
            var foot = new List<Townsman>();
            var riders = new List<Townsman>();
            var archers = new List<Townsman>();
            var lone = new List<Townsman>();
            Guards = 0;
            _defenders.Clear();
            foreach (Townsman one in _people)
            {
                if (one.Self.IsDead)
                {
                    continue;
                }

                if (one.Brain.Errand != null)
                {
                    (one.Home, one.Facing) = (one.Self.transform.position, one.Self.transform.rotation); // he goes on from here afterwards
                }

                if (!one.Brain.IsArmed)
                {
                    continue;
                }

                Guards++;
                _defenders.Add(one.Self);
                one.OnDuty = true;

                bool reaches = _ground.IsReachable(one.Self.transform.position, _plan.Entrances[0].Inside, one.Self.Ride != null);
                (one.Self.IsArcher ? archers : !reaches ? lone : one.Self.Ride != null ? riders : foot).Add(one);
            }

            var squads = new Squad[_plan.Entrances.Length];
            var mounted = new Squad[_plan.Entrances.Length];
            var taken = new List<Vector3>();
            for (int i = 0; i < squads.Length; i++)
            {
                squads[i] = _host.Raise(Sides.Townsfolk);
                mounted[i] = _host.Raise(Sides.Townsfolk);
            }

            List<Townsman>[] atGate = Share(foot), before = Share(riders);
            for (int i = 0; i < squads.Length; i++)
            {
                Entrance entrance = _plan.Entrances[i];
                Post(atGate[i], squads[i], entrance.Inside, Flat(entrance.Gate - entrance.Inside).normalized, FootLeash, false, taken);
                Post(before[i], mounted[i], entrance.Gate + entrance.Outward * 10f, entrance.Outward, RidingLeash, true, taken);
            }

            PostArchers(archers, squads);
            Squad scattered = _host.Raise(Sides.Townsfolk); // apart, or a gate's squad would seem to stand half way to them
            foreach (Townsman one in lone)
            {
                Arm(one, scattered, new Station { Place = one.Home, Facing = one.Facing * Vector3.forward, Leash = LoneLeash });
            }
        }

        private int Nearest(Vector3 at)
        {
            int best = 0;
            for (int i = 1; i < _plan.Entrances.Length; i++)
            {
                if ((_plan.Entrances[i].Gate - at).sqrMagnitude < (_plan.Entrances[best].Gate - at).sqrMagnitude)
                {
                    best = i;
                }
            }

            return best;
        }

        /// <summary>As many to each gate, whoever is nearest to it first.</summary>
        private List<Townsman>[] Share(List<Townsman> men)
        {
            int gates = _plan.Entrances.Length;
            var shares = new List<Townsman>[gates];
            var ways = new List<(float far, Townsman man, int gate)>();
            for (int i = 0; i < gates; i++)
            {
                shares[i] = new List<Townsman>();
                foreach (Townsman one in men)
                {
                    ways.Add((Flat(one.Self.transform.position - _plan.Entrances[i].Gate).magnitude, one, i));
                }
            }

            ways.Sort((a, b) => a.far.CompareTo(b.far));
            var given = new HashSet<Townsman>();
            int most = (men.Count + gates - 1) / gates;
            foreach ((float _, Townsman man, int gate) in ways)
            {
                if (shares[gate].Count < most && given.Add(man))
                {
                    shares[gate].Add(man);
                }
            }

            return shares;
        }

        private void Post(List<Townsman> men, Squad squad, Vector3 front, Vector3 facing, float leash, bool riding, List<Vector3> taken)
        {
            if (men.Count == 0)
            {
                return;
            }

            List<Vector3> places = BattleGround.Ranks(_ground, front, facing, _plan.Middle, men.Count, riding, taken);
            for (int i = 0; i < men.Count; i++)
            {
                Arm(men[i], squad, new Station { Place = places[i], Facing = facing, Leash = leash });
            }
        }

        private void PostArchers(List<Townsman> archers, Squad[] squads)
        {
            var told = new Dictionary<Ladder, int>();
            foreach (Townsman one in archers)
            {
                Ladder deck = Ladder.Under(one.Self.transform.position);
                if (deck != null)
                {
                    told[deck] = told.TryGetValue(deck, out int n) ? n + 1 : 1;
                }
            }

            foreach (Townsman one in archers)
            {
                Vector3 at = one.Self.transform.position;
                Ladder deck = Ladder.Under(at);
                if (deck == null)
                {
                    float least = float.PositiveInfinity;
                    foreach (Ladder ladder in Ladder.All)
                    {
                        if (_plan.Camp.Holds(ladder.Foot))
                        {
                            continue; // the lookout of the bandits
                        }

                        told.TryGetValue(ladder, out int others);
                        float cost = Flat(ladder.Foot - at).magnitude + others * 60f;
                        if (cost < least && _ground.IsReachable(at, ladder.Foot, false))
                        {
                            (least, deck) = (cost, ladder);
                        }
                    }

                    if (deck != null)
                    {
                        told[deck] = told.TryGetValue(deck, out int n) ? n + 1 : 1;
                    }
                }

                Vector3 place = deck != null ? deck.Deck : one.Home;
                Vector3 outward = Flat(place - _plan.Middle).normalized;
                Arm(one, squads[Nearest(place)], new Station { Place = place, Facing = outward, Tower = deck, Leash = BowLeash });
            }
        }

        /// <summary>On the ground, on his way to the tower or thrown down from it, he shoots no further than this from it (m).</summary>
        private const float BowLeash = 45f;

        private void Arm(Townsman one, Squad squad, Station station)
        {
            one.Brain.enabled = false;
            one.Fighter = Fighter(one.Self.gameObject, raider: false);
            squad.Add(one.Fighter);
            one.Fighter.enabled = true;
            one.Fighter.Hold(station);
        }

        private void Hide()
        {
            var free = new List<(Vector3 at, Vector3 facing)>();
            foreach ((Vector3 at, Vector3 facing) in _plan.Refuges)
            {
                if (_ground.TryPlace(at, false, out Vector3 place, 1f) && _ground.IsReachable(place, _plan.Middle, false))
                {
                    free.Add((place, facing));
                }
            }

            int next = 0;
            TryGetComponent(out IWeatherScenery town);
            foreach (Townsman one in _people)
            {
                if (!one.Self.IsDead && !one.Brain.IsArmed && town != null && town.Sheltered(one.Self.transform.position))
                {
                    Refuge.Of(one.Brain).Flee(one.Self.transform.position, one.Self.transform.forward); // nobody runs out of a house now
                    continue;
                }

                if (one.Self.IsDead || one.Brain.IsArmed || next >= free.Count || !_ground.IsReachable(one.Self.transform.position, _plan.Middle, false))
                {
                    continue; // out on a pier: he stays where he is
                }

                (Vector3 at, Vector3 facing) = free[next++];
                Refuge.Of(one.Brain).Flee(at, facing);
            }
        }

        private void CountGuards()
        {
            GuardsStanding = 0;
            foreach (Townsman one in _people)
            {
                GuardsStanding += one.OnDuty && one.Self != null && !one.Self.IsDead ? 1 : 0;
            }
        }

        // ------------------------------------------------------------------ all clear

        /// <summary>Everybody goes home, and there he is again who he was before.</summary>
        private IEnumerator StandDown()
        {
            Current = State.StandingDown;
            foreach (Townsman one in _people)
            {
                if (one.Self == null)
                {
                    continue;
                }

                if (!one.OnDuty)
                {
                    if (!one.Self.IsDead && one.Brain.TryGetComponent(out Refuge refuge))
                    {
                        refuge.GoBack();
                    }
                }
                else if (one.Self.IsDead)
                {
                    one.Fighter.enabled = false;
                    one.OnDuty = false;
                }
                else
                {
                    one.Fighter.Hold(new Station { Place = one.Home, Facing = one.Facing * Vector3.forward, Leash = LoneLeash, Tower = DeckAt(one.Home) });
                }
            }

            float until = Time.time + HomeAfter;
            for (bool waits = true; waits;)
            {
                waits = false;
                foreach (Townsman one in _people)
                {
                    if (!one.OnDuty || one.Self == null)
                    {
                        continue;
                    }

                    bool late = Time.time > until && OutOfSight(one.Self.transform.position) && OutOfSight(one.Home);
                    if (one.Self.IsDead || one.Fighter.AtStation || late)
                    {
                        HandOver(one, late);
                    }
                    else
                    {
                        waits |= Time.time < until + HomeAfter; // one who is lost in plain sight is left where he is
                        if (!waits)
                        {
                            HandOver(one, false);
                        }
                    }
                }

                yield return new WaitForSeconds(0.5f);
            }
        }

        private static Ladder DeckAt(Vector3 home) => Ladder.Under(home + Vector3.up * 0.1f);

        private static void HandOver(Townsman one, bool lost)
        {
            one.OnDuty = false;
            one.Fighter.Hold(null);
            one.Fighter.enabled = false;
            if (one.Self.IsDead)
            {
                return;
            }

            if (lost)
            {
                GoHome(one);
            }

            one.Self.GetComponent<FirstPersonMotor>().SetMoveInput(Vector2.zero, false);
            one.Brain.enabled = true;
        }

        private static void GoHome(Townsman one)
        {
            if (one.Self.OnLadder != null)
            {
                Climber.Of(one.Self).LetGo();
            }

            if (one.Self.Ride != null)
            {
                one.Self.Ride.Motor.Place(one.Home + Vector3.up * 0.3f, one.Facing.eulerAngles.y);
            }
            else
            {
                one.Self.GetComponent<FirstPersonMotor>().Teleport(one.Home + Vector3.up * 0.05f, one.Facing.eulerAngles.y);
            }
        }

        /// <summary>
        /// Another takes the place of one who fell in the raid, where the player sees neither the dead man nor
        /// the place; and a rider who lost his horse gets one. One at a time.
        /// </summary>
        private void ReplaceOne()
        {
            foreach (Townsman one in _people)
            {
                if (one.Self == null)
                {
                    continue;
                }

                if (!one.Self.IsDead && one.Rode && one.Self.Ride == null && !one.Brain.IsProvoked && OutOfSight(one.Self.transform.position))
                {
                    GiveHorse(one, one.Self.transform.position, one.Self.transform.rotation);
                    return;
                }

                if (!one.Self.IsDead || Time.time < one.FellAt + settings.replacedAfter
                    || !OutOfSight(one.Self.transform.position) || !OutOfSight(one.Home))
                {
                    continue;
                }

                one.FellAt = float.PositiveInfinity;
                if (one.Self.TryGetComponent(out Stamina stamina))
                {
                    stamina.Refill();
                }

                one.Self.Health.Revive();
                GoHome(one);
                if (one.Rode)
                {
                    GiveHorse(one, one.Home, one.Facing);
                }

                if (one.Brain.TryGetComponent(out Refuge refuge))
                {
                    refuge.Forget();
                }

                one.Brain.enabled = true;
                return;
            }
        }

        /// <summary>A new horse, and the old one is taken away, unless somebody rides it or the player sees it.</summary>
        private void GiveHorse(Townsman one, Vector3 at, Quaternion facing)
        {
            if (settings.horse == null || one.Self.OnLadder != null)
            {
                one.Rode = false;
                return;
            }

            if (one.Mount != null && one.Mount.Rider == null && OutOfSight(one.Mount.transform.position))
            {
                Destroy(one.Mount.gameObject);
            }

            one.Mount = TownFighter.Mount(one.Self, settings.horse, transform, at, facing);
        }
    }
}
