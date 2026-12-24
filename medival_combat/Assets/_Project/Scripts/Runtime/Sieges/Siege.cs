using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using UnityEngine;

namespace MedievalCombat.Sieges
{
    /// <summary>
    /// The storming of the fortress by an army. The gates are shut and the drawbridges up; until there is a way
    /// in, the attackers' squads wait out of the thick of the arrows while crews of theirs take the engines to
    /// the wall and their archers shoot at the walls. The defenders' archers stand on walls and towers, the
    /// others behind the gates, and go for whoever has got in.
    /// </summary>
    [DefaultExecutionOrder(-25)] // before the squads make their plans
    public sealed class Siege : MonoBehaviour
    {
        /// <summary>Who is needed at an engine is looked for this often (s).</summary>
        private const float RecruitEvery = 0.4f;
        /// <summary>Whoever waits at a place that does not get on goes in where others have, after this long (s).</summary>
        private const float OthersFirst = 20f;
        /// <summary>An archer goes in with the others once he has seen nobody to shoot at for this long (s).</summary>
        private const float ArcherWaits = 7f;

        /// <summary>One place that is stormed, and how far they have got there.</summary>
        private sealed class Storm
        {
            public Assault Place;
            public CastleGate Gate;
            public BridgeCart Cart;
            public Ram Ram;
            public bool IsOpen;
        }

        private readonly List<Storm> _storms = new List<Storm>();
        private readonly List<DuelistBrain> _attackers = new List<DuelistBrain>(), _defenders = new List<DuelistBrain>();
        private readonly Dictionary<Squad, Storm> _goes = new Dictionary<Squad, Storm>();
        private Fortress _fortress;
        private int _number;
        private bool _begun;
        private float _nextRecruit;
        private float _firstIn = float.PositiveInfinity;

        public IEnumerable<BridgeCart> Carts => _storms.Where(s => s.Cart != null).Select(s => s.Cart);
        public IEnumerable<Ram> Rams => _storms.Where(s => s.Ram != null).Select(s => s.Ram);

        /// <summary>There is a way in somewhere.</summary>
        public bool IsBreached => !float.IsPositiveInfinity(_firstIn);

        /// <summary>Shuts the gates and stands the engines ready. Before the ground is worked out.</summary>
        public void Prepare(Fortress fortress, int attackers)
        {
            _fortress = fortress;
            _number = attackers;
            fortress.MakeReadyForSiege();
            foreach (Assault place in SiegeLayout.Of(attackers))
            {
                var storm = new Storm { Place = place };
                FortressLayout.Side side = FortressLayout.Sides[place.Side];
                if (place.IsGate)
                {
                    storm.Gate = fortress.Gates[place.Gate];
                    storm.Gate.Gave += OnGave;
                    storm.Cart = BridgeCart.Build(fortress, side, place.Along, SiegeLayout.FirstEngine, FortressLayout.DrawTo, 3.2f, 1.6f);
                    storm.Ram = Ram.Build(fortress, side, place.Along, SiegeLayout.SecondEngine, storm.Gate);
                }

                _storms.Add(storm);
            }
        }

        /// <summary>Takes charge of the squads once they stand there, in the order in which they were drawn up.</summary>
        public void Take(Host host, int attackingSide)
        {
            int drawnUp = 0, drawnUpWithin = 0;
            foreach (Squad squad in host.Squads)
            {
                bool storms = squad.Side == attackingSide;
                int number = storms ? drawnUp++ : drawnUpWithin++;
                squad.Waits = SiegeLayout.Front(storms, number, _number).at;
                if (storms)
                {
                    Storm storm = _storms[number % _storms.Count];
                    _goes[squad] = storm;
                    squad.WayTo = other => MayGoIn(storm) ? NearestOf(other, squad.Centre) : null;
                }
                else
                {
                    squad.WayTo = other => FirstWithin(other, squad.Centre);
                }

                foreach (DuelistBrain man in squad.Members)
                {
                    (storms ? _attackers : _defenders).Add(man);
                }
            }

            PostTheAttackersArchers();
            PostTheDefendersArchers();
        }

        /// <summary>The fight is on.</summary>
        public void Begin()
        {
            _begun = true;
            SiegeSounds.Play(SoundId.Horn, _storms[0].Place.At(SiegeLayout.FirstSquad) + Vector3.up * 2f, 1f, 0.94f, matters: true);
        }

        private void OnDestroy()
        {
            foreach (Storm storm in _storms)
            {
                if (storm.Gate != null)
                {
                    storm.Gate.Gave -= OnGave;
                }
            }
        }

        // ------------------------------------------------------------------ archers

        /// <summary>To either side of what is pushed up to the wall, in a loose line.</summary>
        private void PostTheAttackersArchers()
        {
            var next = new Dictionary<Storm, int>();
            foreach (DuelistBrain man in _attackers)
            {
                if (!man.Self.HasBow)
                {
                    continue;
                }

                Storm storm = _goes[man.Squad];
                next.TryGetValue(storm, out int i);
                next[storm] = i + 1;
                float aside = (4.2f + i / 4 * 1.7f + i % 4 / 2 * 0.85f) * (i % 2 == 0 ? -1f : 1f); // the second row looks between the first
                float back = Mathf.Lerp(SiegeLayout.ArchersFrom, SiegeLayout.ArchersTo, i % 4 / 2 * 0.6f + (i % 3) * 0.15f);
                Vector3 at = storm.Place.At(back, aside);
                if (NavGround.Current.TryPlace(new Vector3(at.x, FortressLayout.TerrainHeight(at.x, at.z), at.z), false, out Vector3 place, 4f))
                {
                    man.Hold(new Station { Place = place, Facing = -storm.Place.Outwards, Rooted = true });
                }
            }
        }

        /// <summary>The nearest to where the wall is stormed first. Who finds no place up there stays with his squad.</summary>
        private void PostTheDefendersArchers()
        {
            var posts = new List<(Vector3 at, Vector3 facing, float far)>();
            foreach ((Vector3 at, Vector3 facing) in _fortress.ArcherPosts())
            {
                float far = float.PositiveInfinity;
                foreach (Storm storm in _storms)
                {
                    // Seen from where they come: whoever stands on the other side of the fortress is of no use.
                    far = Mathf.Min(far, Vector3.Distance(at, storm.Place.At(14f)));
                }

                posts.Add((at, facing, far));
            }

            posts.Sort((a, b) => a.far.CompareTo(b.far));
            int next = 0;
            foreach (DuelistBrain man in _defenders)
            {
                while (man.Self.HasBow && next < posts.Count)
                {
                    (Vector3 at, Vector3 facing, _) = posts[next++];
                    if (!NavGround.Current.TryPlace(at, false, out Vector3 place, 0.8f)
                        || !NavGround.Current.IsReachable(SiegeLayout.Anchor(false), place, false))
                    {
                        continue; // nobody could ever get at him there
                    }

                    man.Hold(new Station { Place = place, Facing = facing, Rooted = true });
                    // He is up there already.
                    man.GetComponent<Characters.FirstPersonMotor>().Teleport(place + Vector3.up * 0.05f, Quaternion.LookRotation(facing).eulerAngles.y);
                    break;
                }
            }
        }

        // ------------------------------------------------------------------ who goes where

        private bool MayGoIn(Storm storm) => storm.IsOpen || Time.time > _firstIn + OthersFirst;

        /// <summary>Within the walls, up on them too.</summary>
        private static bool IsWithin(Vector3 at) => FortressLayout.WallGap(at.x, at.z) < 0f;

        private static Vector3? NearestOf(Squad squad, Vector3 from) => Nearest(squad, from, within: false);

        /// <summary>The nearest of these who has got in; null: they are all outside.</summary>
        private static Vector3? FirstWithin(Squad squad, Vector3 from) => Nearest(squad, from, within: true);

        private static Vector3? Nearest(Squad squad, Vector3 from, bool within)
        {
            Vector3? best = null;
            float least = float.PositiveInfinity;
            foreach (DuelistBrain man in squad.Members)
            {
                if (man == null || man.Self.IsDead)
                {
                    continue;
                }

                Vector3 at = man.transform.position;
                float far = (at - from).sqrMagnitude;
                if (far < least && (!within || IsWithin(at)))
                {
                    least = far;
                    best = at;
                }
            }

            return best;
        }

        private void Update()
        {
            if (!_begun || Time.time < _nextRecruit)
            {
                return;
            }

            _nextRecruit = Time.time + RecruitEvery;
            foreach (Storm storm in _storms)
            {
                if (storm.Gate == null)
                {
                    continue;
                }

                if (!storm.IsOpen && MayGoIn(storm) && !storm.Gate.IsOpen)
                {
                    // They go in elsewhere: nobody is to be called back out for this.
                    storm.Cart.DismissCrew();
                    storm.Ram.DismissCrew();
                    continue;
                }

                Man(storm.Cart, storm);
                storm.Ram.Goes = storm.Cart.IsLaid;
                Man(storm.Ram, storm);
                if (!storm.IsOpen && storm.Ram.IsThrough && !NavGround.Current.IsWorking)
                {
                    Opened(storm);
                }
            }

            if (IsBreached)
            {
                SendTheArchersIn();
                foreach (KeyValuePair<Squad, Storm> pair in _goes)
                {
                    if (MayGoIn(pair.Value))
                    {
                        pair.Key.Waits = null; // from now on it looks for the last man, and does not go back
                    }
                }
            }
        }

        private void Opened(Storm storm)
        {
            storm.IsOpen = true;
            if (!IsBreached)
            {
                _firstIn = Time.time;
            }
        }

        private void SendTheArchersIn()
        {
            foreach (DuelistBrain man in _attackers)
            {
                if (man != null && man.Station is { Rooted: true } && !man.Self.IsDead && man.SeesNobodyFor > ArcherWaits && MayGoIn(_goes[man.Squad]))
                {
                    man.Hold(null);
                }
            }
        }

        /// <summary>Whoever is nearest and has nothing better to do lends a hand, those of this place first; archers only when nobody else is left.</summary>
        private void Man(SiegeEngine engine, Storm storm)
        {
            while (engine.NeedsCrew && engine.Crew < engine.Places)
            {
                DuelistBrain best = null;
                float least = float.PositiveInfinity;
                foreach (DuelistBrain man in _attackers)
                {
                    if (man == null || man.Self.IsDead || man.Station?.Work != null || man.Self.OnLadder != null
                        || IsWithin(man.transform.position) || (IsBreached && man.Opponent != null))
                    {
                        continue;
                    }

                    float cost = Vector3.Distance(man.transform.position, engine.transform.position) + (_goes[man.Squad] == storm ? 0f : 40f)
                        + (man.Self.HasBow ? 1000f : 0f);
                    if (cost < least)
                    {
                        least = cost;
                        best = man;
                    }
                }

                if (best == null)
                {
                    return;
                }

                engine.TakeOn(best);
            }
        }

        private void OnGave(CastleGate gate, CastleGate.Barrier barrier)
        {
            bool iron = barrier == CastleGate.Barrier.Portcullis;
            SiegeSounds.Play(iron ? SoundId.HitMetal : SoundId.WoodCrash, gate.transform.position + Vector3.up * 2f, 1f, iron ? 0.6f : 1f, matters: true);
            if (gate.IsOpen)
            {
                NavGround.Current?.Refresh(); // whoever takes a fallen man's place at the ram has to get through
            }
        }
    }
}
