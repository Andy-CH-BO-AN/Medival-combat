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
    /// knights before the door of the keep, the others behind the gates, and go for whoever has got in.
    /// </summary>
    [DefaultExecutionOrder(-25)] // before the squads make their plans
    public sealed class Siege : MonoBehaviour
    {
        /// <summary>Who is needed at an engine is looked for this often (s).</summary>
        private const float RecruitEvery = 0.4f;
        /// <summary>Whoever waits at a place that does not get on goes in where others have, after this long (s).</summary>
        private const float OthersFirst = 20f;
        /// <summary>Those before a gate give the ram much longer: it is only a matter of time until it is through (s).</summary>
        private const float RamFirst = 100f;
        /// <summary>Behind a gate that is being battered they go only for whoever comes this near to their place (m), and for so long after the last blow that somebody could strike (s).</summary>
        private const float GateLeash = 9f, GateQuiet = 15f;
        /// <summary>An archer on the wall goes down to the enemies in the yard once he has seen nobody to shoot at for this long (s).</summary>
        private const float ArcherWaits = 7f;
        /// <summary>No archer stands on the wall this near to the middle of a breach (m): the guards need the room.</summary>
        private const float GuardsHalf = 5.4f;
        /// <summary>A bridge cart that has come no nearer than this does not hinder those who come out of the gate (m).</summary>
        private const float OutOfTheWay = 14f;
        /// <summary>At most so many guard a breach.</summary>
        private const int GuardsEach = 10;
        /// <summary>Who guards a stretch of wall goes for whoever is this near to his place (m), and leaves it once nobody has come near for so long while there are enemies in the yard (s).</summary>
        private const float WallLeash = 7f, GuardWaits = 12f;
        /// <summary>After so long the crews are at the engines, and it is plain who is left to close up behind them (s).</summary>
        private const float CrewsFirst = 3f;
        /// <summary>With so many squads who could close up at one place two of them do, otherwise one.</summary>
        private const int EnoughForTwo = 3;
        /// <summary>One who goes under his shield is called to an engine only when nobody else is so much nearer (m).</summary>
        private const float ShellsAreWorth = 30f;
        /// <summary>Whoever is higher than this is up on the walls, or on his way there (m).</summary>
        private const float AboveTheYard = 2f;

        /// <summary>One place that is stormed, and how far they have got there.</summary>
        private sealed class Storm
        {
            public Assault Place;
            public CastleGate Gate;
            /// <summary>One crossing before a gate; before a breach one for each ladder.</summary>
            public readonly List<BridgeCart> Carts = new List<BridgeCart>();
            public Ram Ram;
            public readonly List<AssaultLadder> Ladders = new List<AssaultLadder>();
            public bool IsOpen;
            /// <summary>When somebody last had to do with its engines.</summary>
            public float WorkedAt;
            /// <summary>Who goes before the others under their shields.</summary>
            public readonly List<Squad> Shells = new List<Squad>();

            /// <summary>How far from the wall the last of the engines is that are still on their way (m).</summary>
            public float LastEngine
            {
                get
                {
                    float last = Ram != null ? Ram.Out : 0f;
                    Carts.ForEach(c => last = Mathf.Max(last, c.IsLaid ? 0f : c.Out));
                    Ladders.ForEach(l => last = Mathf.Max(last, l.Stands != null ? 0f : l.Out));
                    return last;
                }
            }

            public void Dismiss()
            {
                Carts.ForEach(c => c.DismissCrew());
                Ladders.ForEach(l => l.DismissCrew());
                if (Ram != null)
                {
                    Ram.DismissCrew();
                }
            }
        }

        private readonly List<Storm> _storms = new List<Storm>();
        private readonly List<DuelistBrain> _attackers = new List<DuelistBrain>(), _defenders = new List<DuelistBrain>();
        private readonly List<DuelistBrain> _gateKnights = new List<DuelistBrain>();
        private List<Squad> _defenderSquads = new List<Squad>();
        private readonly Dictionary<Squad, Storm> _goes = new Dictionary<Squad, Storm>();
        /// <summary>The attackers' squads that are all archers.</summary>
        private readonly HashSet<Squad> _archers = new HashSet<Squad>();
        private Fortress _fortress;
        private int _number;
        private readonly Dictionary<Squad, Vector3> _fronts = new Dictionary<Squad, Vector3>();
        private bool _begun;
        private float _beganAt;
        private float _nextRecruit;
        private float _firstIn = float.PositiveInfinity;
        private MeleeCombatant _player;   // where he is one of the attackers
        private Squad _withPlayer;        // whom the others take him to go with
        private bool _comeOut;

        public IEnumerable<BridgeCart> Carts => _storms.SelectMany(s => s.Carts);
        public IEnumerable<Ram> Rams => _storms.Where(s => s.Ram != null).Select(s => s.Ram);

        public IEnumerable<AssaultLadder> Ladders => _storms.SelectMany(s => s.Ladders);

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
                    storm.Gate.Opened += OnOpened;
                    storm.Carts.Add(BridgeCart.Build(fortress, side, place.Along, SiegeLayout.FirstEngine, FortressLayout.DrawTo, 3.2f, 1.6f));
                    storm.Ram = Ram.Build(fortress, side, place.Along, SiegeLayout.SecondEngine, storm.Gate);
                }
                else
                {
                    // Every ladder has a crossing of its own; laid side by side they make one broad bridge.
                    List<float> gaps = fortress.CrenelsAt(new FortressLayout.Breach(place.Side, place.Along), FortressLayout.LaddersEach);
                    float half = (gaps.Count > 1 ? (gaps[gaps.Count - 1] - gaps[0]) / (gaps.Count - 1) : FortressLayout.LadderApart) * 0.5f - 0.03f;
                    foreach (float along in gaps)
                    {
                        storm.Carts.Add(BridgeCart.Build(fortress, side, along, SiegeLayout.FirstEngine, FortressLayout.DitchTo, 2.6f, half));
                        storm.Ladders.Add(AssaultLadder.Build(fortress, side, along, SiegeLayout.Ladders));
                    }
                }

                _storms.Add(storm);
            }
        }

        /// <summary>Takes charge of the squads once they stand there, in the order in which they were drawn up.</summary>
        /// <param name="player">He goes where he likes; the others only have to know of him.</param>
        public void Take(Host host, int attackingSide, MeleeCombatant player)
        {
            _player = player != null && player.Side == attackingSide ? player : null;
            _withPlayer = _player != null ? host.Squads.FirstOrDefault(s => s.Side == attackingSide) : null;
            int drawnUp = 0, drawnUpWithin = 0;
            foreach (Squad squad in host.Squads)
            {
                bool storms = squad.Side == attackingSide;
                int number = storms ? drawnUp++ : drawnUpWithin++;
                (Vector3 frontAt, Vector3 frontFacing) = SiegeLayout.Front(storms, number, _number);
                squad.Waits = frontAt;
                if (!storms)
                {
                    squad.WaitsFacing = frontFacing;
                }
                if (storms)
                {
                    Storm storm = _storms[number % _storms.Count];
                    _goes[squad] = storm;
                    _fronts[squad] = squad.Waits.Value;
                    bool archers = squad.Members.All(m => m.Self.IsArcher);
                    if (archers)
                    {
                        _archers.Add(squad);
                    }

                    squad.WayTo = other => MayGoIn(squad, storm) ? NearestOf(other, squad.Centre) : null;
                }
                else
                {
                    Storm gate = SiegeLayout.IsBehindAGate(number, _number) ? _storms[number % _storms.Count] : null;
                    squad.GuardsGate = gate != null;
                    Vector3 post = squad.Waits.Value;
                    squad.Ignores = at => Waits(squad, gate) && (at.y > AboveTheYard || Flat(at - post).sqrMagnitude > GateLeash * GateLeash);
                    squad.WayTo = other => gate != null && gate.Gate.IsOpen ? NearestOf(other, squad.Centre) : FirstWithin(other, squad.Centre, squad.Ignores);
                }

                foreach (DuelistBrain man in squad.Members)
                {
                    (storms ? _attackers : _defenders).Add(man);
                }
            }

            _defenderSquads = host.Squads.Where(s => s.Side != attackingSide).ToList();
            PostTheAttackersArchers();
            PostTheDefendersArchers();
        }

        /// <summary>The fight is on.</summary>
        public void Begin()
        {
            _begun = true;
            _beganAt = Time.time;
            SiegeSounds.Play(SoundId.Horn, _storms[0].Place.At(SiegeLayout.FirstSquad) + Vector3.up * 2f, 1f, 0.94f, matters: true);
        }

        private void OnDestroy()
        {
            foreach (Storm storm in _storms)
            {
                if (storm.Gate != null)
                {
                    storm.Gate.Gave -= OnGave;
                    storm.Gate.Opened -= OnOpened;
                }
            }
        }

        // ------------------------------------------------------------------ archers

        /// <summary>To either side of what is pushed up to the wall, in a loose line.</summary>
        private void PostTheAttackersArchers()
        {
            var next = new Dictionary<Storm, int>();
            var taken = new List<Vector3>();
            foreach (DuelistBrain man in _attackers)
            {
                if (!man.Self.IsArcher)
                {
                    continue;
                }

                Storm storm = _goes[man.Squad];
                next.TryGetValue(storm, out int i);
                for (int tries = 0; tries < 60; tries++, i++)
                {
                    float aside = (4.2f + i / 4 * 1.7f + i % 4 / 2 * 0.85f) * (i % 2 == 0 ? -1f : 1f); // the second row looks between the first
                    float back = Mathf.Lerp(SiegeLayout.ArchersFrom, SiegeLayout.ArchersTo, i % 4 / 2 * 0.6f + i % 3 * 0.15f);
                    Vector3 at = storm.Place.At(back, aside);
                    if (FortressLayout.LaneGap(at.x, at.z) > 0.6f && !taken.Exists(t => Flat(t - at).sqrMagnitude < 0.8f * 0.8f)
                        && NavGround.Current.TryPlace(new Vector3(at.x, FortressLayout.TerrainHeight(at.x, at.z), at.z), false, out Vector3 place, 0.8f))
                    {
                        taken.Add(place);
                        man.Hold(new Station { Place = place, Facing = -storm.Place.Outwards, Rooted = true });
                        i++;
                        break;
                    }
                }

                next[storm] = i;
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>
        /// Concentrates the defenders' archers on the two gates' watchtowers and battlements (gatehouse towers first,
        /// then the flanking corner watchtowers, then the crenels along the two gate walls), overflowing to the nearest
        /// other wall crenels only when those are full. Nobody stands on the keep.
        /// </summary>
        private void PostTheDefendersArchers()
        {
            var gateSides = new HashSet<int>(FortressLayout.Gates.Select(g => g.Side));
            var stormedSides = new HashSet<int>(_storms.Select(s => s.Place.Side));
            var posts = new List<(Vector3 at, Vector3 facing, bool tower)>();

            // 1. Gatehouse flanking towers and adjacent corner watchtowers (stormed gates first).
            //    Narrow spiral tower stairs do not always bake into the yard NavMesh, so tower decks do not require IsReachable.
            foreach (var p in _fortress.GateTowerArcherPosts()
                .OrderBy(p => stormedSides.Contains(p.side) ? 0 : 1)
                .ThenBy(p => FromTheStorms(p.at)))
            {
                if (!posts.Exists(o => (o.at - p.at).sqrMagnitude < 0.7f * 0.7f))
                {
                    posts.Add((p.at, p.facing, true));
                }
            }

            // 2. Battlements (crenels) on the two gate walls first, then overflow to other walls if needed.
            var crenels = _fortress.CrenelPosts()
                .Where(p => !_storms.Exists(s => !s.Place.IsGate && s.Place.Side == p.side && Mathf.Abs(s.Place.Along - p.along) < GuardsHalf)
                    && NavGround.Current.TryPlace(p.at, false, out Vector3 place, 0.8f) && NavGround.Current.IsReachable(SiegeLayout.Anchor(false), place, false))
                .OrderBy(p => gateSides.Contains(p.side) ? 0 : 1)
                .ThenBy(p => stormedSides.Contains(p.side) ? 0 : 1)
                .ThenBy(p => FromTheStorms(p.at) - SeesOfTheField(p.at) * SightIsWorth)
                .ToList();
            foreach (var p in crenels)
            {
                if (!posts.Exists(o => (o.at - p.at).sqrMagnitude < ArchersApart * ArchersApart))
                {
                    posts.Add((p.at, p.facing, false));
                }
            }

            var used = new List<Vector3>();
            int next = 0;
            foreach (DuelistBrain man in _defenders)
            {
                while (man.Self.IsArcher && next < posts.Count)
                {
                    (Vector3 at, Vector3 facing, bool tower) = posts[next++];
                    Vector3 place;
                    if (tower)
                    {
                        // Stand on the tower deck itself, even if NavMesh shrinks away from the parapet or spiral stairs.
                        if (NavGround.Current.TryPlace(at, false, out Vector3 near, 1.2f) && Mathf.Abs(near.y - at.y) < 0.6f)
                        {
                            place = near;
                        }
                        else if (Physics.Raycast(at + Vector3.up * 0.8f, Vector3.down, out RaycastHit hit, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        {
                            place = hit.point;
                        }
                        else
                        {
                            continue;
                        }

                        if (used.Exists(u => (u - place).sqrMagnitude < 0.7f * 0.7f))
                        {
                            continue;
                        }
                    }
                    else if (!NavGround.Current.TryPlace(at, false, out place, 0.8f)
                        || !NavGround.Current.IsReachable(SiegeLayout.Anchor(false), place, false))
                    {
                        continue; // nobody could ever get at him there
                    }

                    used.Add(place);
                    man.Hold(new Station { Place = place, Facing = facing, Rooted = true });
                    // He is up there already.
                    man.GetComponent<Characters.FirstPersonMotor>().Teleport(place + Vector3.up * 0.05f, Quaternion.LookRotation(facing).eulerAngles.y);
                    break;
                }
            }
        }

        private float FromTheStorms(Vector3 at) => _storms.Min(s => Vector3.Distance(at, s.Place.At(14f)));

        /// <summary>From one archer on the wall to the next (m), at least.</summary>
        private const float ArchersApart = 1.3f;
        /// <summary>Seeing one more of the places looked at from the wall makes up for being so much further from them (m).</summary>
        private const float SightIsWorth = 4f;

        /// <summary>How many places before the wall, on the attackers' ways to it, can be shot at from there.</summary>
        private int SeesOfTheField(Vector3 post)
        {
            Vector3 eye = post + Vector3.up * 1.6f;
            int seen = 0;
            foreach (Storm storm in _storms)
            {
                for (float outwards = 14f; outwards <= 38f; outwards += 6f)
                {
                    for (float aside = -6f; aside <= 6f; aside += 6f)
                    {
                        Vector3 at = storm.Place.At(outwards, aside);
                        at.y = FortressLayout.TerrainHeight(at.x, at.z) + 1.2f;
                        seen += Physics.Linecast(eye, at, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? 0 : 1;
                    }
                }
            }

            return seen;
        }

        /// <summary>
        /// Splits the knights between the main gate doorway and the ladder breaches on the wall (half to each when
        /// there are breaches, otherwise all at the main gate), then fills any remaining breach slots with garrison infantry.
        /// </summary>
        public void GuardTheKeep(Host host, int side, IReadOnlyList<DuelistBrain> men)
        {
            var breachKnights = new Dictionary<Storm, int>();
            if (men.Count > 0)
            {
                List<Storm> breaches = _storms.Where(s => s.Gate == null).ToList();
                var front = men.Where(m => m.Self.Shield != null).ToList();
                var back = men.Where(m => m.Self.Shield == null).ToList();
                int wallFront = breaches.Count > 0 ? front.Count / 2 : 0;
                int wallBack = breaches.Count > 0 ? back.Count / 2 : 0;

                List<DuelistBrain> gateKnights = InterleavePairs(front.Skip(wallFront).ToList(), back.Skip(wallBack).ToList());
                PostGateKnights(host, side, _storms[0], gateKnights);

                if (breaches.Count > 0)
                {
                    List<DuelistBrain> wallFrontMen = front.Take(wallFront).ToList();
                    List<DuelistBrain> wallBackMen = back.Take(wallBack).ToList();
                    Squad wallSquad = host.Raise(side);
                    wallSquad.WayTo = other => FirstWithin(other, wallSquad.Centre, null);
                    for (int b = 0; b < breaches.Count; b++)
                    {
                        var hereFront = new List<DuelistBrain>();
                        for (int i = b; i < wallFrontMen.Count; i += breaches.Count)
                        {
                            hereFront.Add(wallFrontMen[i]);
                        }

                        var hereBack = new List<DuelistBrain>();
                        for (int i = b; i < wallBackMen.Count; i += breaches.Count)
                        {
                            hereBack.Add(wallBackMen[i]);
                        }

                        List<DuelistBrain> here = InterleavePairs(hereFront, hereBack);
                        foreach (DuelistBrain man in here)
                        {
                            wallSquad.Add(man);
                            _defenders.Add(man);
                        }

                        PostOnTheWall(here, breaches[b].Place);
                        breachKnights[breaches[b]] = here.Count;
                    }

                    wallSquad.Waits = breaches[0].Place.At(-1.5f);
                }
            }

            PostGuardsOnTheWall(_defenderSquads, breachKnights);
            HoldWhereTheyStand(_defenderSquads);
        }

        /// <summary>Each defender squad waits where its remaining ground men already stand, instead of marching across the yard at the start.</summary>
        private static void HoldWhereTheyStand(List<Squad> squads)
        {
            foreach (Squad squad in squads)
            {
                Vector3 sum = Vector3.zero;
                int count = 0;
                foreach (DuelistBrain man in squad.Members)
                {
                    if (man != null && !man.Self.IsDead && man.Station == null)
                    {
                        sum += man.transform.position;
                        count++;
                    }
                }

                if (count > 0)
                {
                    squad.Waits = sum / count;
                }
            }
        }

        /// <summary>Orders front-rank and back-rank knights in alternating pairs (2 front, 2 back) to match <see cref="SiegeLayout.IsInFrontRank"/> and <see cref="PostOnTheWall"/>.</summary>
        private static List<DuelistBrain> InterleavePairs(List<DuelistBrain> front, List<DuelistBrain> back)
        {
            var result = new List<DuelistBrain>(front.Count + back.Count);
            int fi = 0, bi = 0;
            while (fi < front.Count || bi < back.Count)
            {
                for (int k = 0; k < 2 && fi < front.Count; k++)
                {
                    result.Add(front[fi++]);
                }

                for (int k = 0; k < 2 && bi < back.Count; k++)
                {
                    result.Add(back[bi++]);
                }
            }

            return result;
        }

        private void PostGateKnights(Host host, int side, Storm mainGate, List<DuelistBrain> knights)
        {
            if (knights.Count == 0)
            {
                return;
            }

            Squad squad = host.Raise(side);
            squad.GuardsGate = true;
            Vector3 post = mainGate.Place.At(-4.8f);
            squad.Waits = post;
            squad.Ignores = at => Waits(squad, mainGate) && (at.y > AboveTheYard || Flat(at - post).sqrMagnitude > GateLeash * GateLeash);
            squad.WayTo = other => mainGate.Gate.IsOpen ? NearestOf(other, squad.Centre) : FirstWithin(other, squad.Centre, squad.Ignores);

            for (int i = 0; i < knights.Count; i++)
            {
                DuelistBrain man = knights[i];
                (Vector3 at, Vector3 facing) = SiegeLayout.KeepGuard(i);
                Vector3 stand = NavGround.Current.TryPlace(at, false, out Vector3 near, 1f) ? near : at;
                squad.Add(man);
                _defenders.Add(man);
                _gateKnights.Add(man);
                man.Hold(new Station { Place = stand, Facing = facing, Leash = GateLeash });
                man.GetComponent<Characters.FirstPersonMotor>().Teleport(stand + Vector3.up * 0.05f, Quaternion.LookRotation(facing).eulerAngles.y);
            }
        }

        /// <summary>Some to every breach, from the squad that was drawn up for it if it has enough who are no archers. Others stay in the yard.</summary>
        private void PostGuardsOnTheWall(List<Squad> squads, Dictionary<Storm, int> alreadyPosted)
        {
            var free = _defenders.Where(m => !m.Self.IsArcher && m.Station == null).ToList();
            int each = Mathf.Min(GuardsEach, free.Count / _storms.Count);
            for (int i = 0; i < _storms.Count; i++)
            {
                if (_storms[i].Gate != null)
                {
                    continue;
                }

                alreadyPosted.TryGetValue(_storms[i], out int taken);
                int need = Mathf.Max(0, Mathf.Min(each, GuardsEach - taken));
                if (need == 0)
                {
                    continue;
                }

                Squad own = squads.ElementAtOrDefault(i);
                List<DuelistBrain> guards = free.OrderBy(m => m.Squad == own ? 0 : m.Squad.GuardsGate ? 2 : 1).Take(need).ToList();
                PostOnTheWall(guards, _storms[i].Place, taken);
                free.RemoveAll(guards.Contains);
            }
        }

        /// <summary>In two ranks along the wall-walk where the ladders will come.</summary>
        private static void PostOnTheWall(List<DuelistBrain> guards, Assault place, int start = 0)
        {
            const float apart = 0.95f, front = 1.05f, back = 1.95f;
            int posted = start;
            foreach (DuelistBrain man in guards)
            {
                float aside = (posted % 2 == 0 ? 1f : -1f) * ((posted + 1) / 2) * apart;
                Vector3 at = place.At(posted / 2 % 2 == 0 ? -front : -back, aside);
                posted++;
                if (NavGround.Current.TryPlace(at + Vector3.up * FortressLayout.WallTop, false, out Vector3 stand, 0.9f)
                    && stand.y > FortressLayout.WallTop - 0.5f && NavGround.Current.IsReachable(SiegeLayout.Anchor(false), stand, false))
                {
                    man.Hold(new Station { Place = stand, Facing = place.Outwards, Leash = WallLeash });
                    man.GetComponent<Characters.FirstPersonMotor>().Teleport(stand + Vector3.up * 0.05f, Quaternion.LookRotation(place.Outwards).eulerAngles.y);
                }
            }
        }

        // ------------------------------------------------------------------ under their shields

        /// <summary>This squad may close up without being told: it storms the fortress and is outside it still.</summary>
        public bool MayCloseUp(Squad squad) => _goes.TryGetValue(squad, out Storm storm) && !MayGoIn(storm) && !IsWithin(squad.Centre);

        /// <summary>Told to, a squad on foot of either side closes up wherever there is room, within the walls too. In a gateway it opens up, and closes up again beyond.</summary>
        public static bool HasRoom(Squad squad) => !squad.Riding && FortressLayout.IsRoomy(squad.Mustered);

        /// <summary>It is one of those that go before the others under their shields.</summary>
        public bool WantsClosed(Squad squad) => _goes.TryGetValue(squad, out Storm storm) && storm.Shells.Contains(squad) && MayCloseUp(squad);

        /// <summary>
        /// While there is no way in, the first squad or two at every place that have shields enough go after the
        /// engines and stand to either side of their way. Once there is one they run for it like everybody else.
        /// </summary>
        private void SendShells(Storm storm)
        {
            storm.Shells.Clear();
            if (Time.time < _beganAt + CrewsFirst || MayGoIn(storm))
            {
                return;
            }

            List<Squad> able = _goes.Where(p => p.Value == storm && p.Key.Order == SquadOrder.None && (p.Key.Shell != null || p.Key.Shields >= Testudo.LeastShields))
                .Select(p => p.Key).OrderBy(s => s.Shell != null ? 0 : 1).ToList();
            storm.Shells.AddRange(able.Take(able.Count >= EnoughForTwo ? 2 : 1));
            float outwards = Mathf.Max(SiegeLayout.ShellsTo, storm.LastEngine + SiegeLayout.BehindEngines);
            foreach (Squad squad in _goes.Where(p => p.Value == storm).Select(p => p.Key))
            {
                Vector3 front = _fronts[squad];
                if (squad.Shell != null && storm.Shells.Contains(squad))
                {
                    float side = storm.Shells.IndexOf(squad) == 1 ? -1f : 1f;
                    Vector3 at = storm.Place.At(outwards, side * SiegeLayout.ShellsAside);
                    at.y = FortressLayout.TerrainHeight(at.x, at.z);
                    front = NavGround.Current.TryPlace(at, false, out Vector3 place, 2f) ? place : front;
                }

                squad.Waits = front;
            }
        }

        // ------------------------------------------------------------------ who goes where

        /// <summary>Archers are of no use to the ram: those before a gate wait no longer than anybody else before they go in where there is a way.</summary>
        private bool MayGoIn(Squad squad, Storm storm) => MayGoIn(storm) || (_archers.Contains(squad) && Time.time > _firstIn + OthersFirst);

        private bool MayGoIn(Storm storm) => storm.IsOpen || Time.time > _firstIn + (storm.Gate != null ? RamFirst : OthersFirst);

        /// <summary>
        /// This squad of the defenders stays behind its gate, whatever goes on up on the wall: the ram is at it.
        /// They do so until the gate breaks.
        /// </summary>
        private static bool Waits(Squad squad, Storm gate) =>
            gate != null && squad.GuardsGate && !gate.IsOpen && !(gate.Gate != null && gate.Gate.IsOpen) && Time.time <= gate.WorkedAt + GateQuiet;

        /// <summary>Within the walls, up on them too.</summary>
        private static bool IsWithin(Vector3 at) => FortressLayout.WallGap(at.x, at.z) < 0f;

        private Vector3? NearestOf(Squad squad, Vector3 from) => Nearest(squad, from, within: false, null);

        /// <summary>The nearest of these who has got in; null: they are all outside.</summary>
        private Vector3? FirstWithin(Squad squad, Vector3 from, System.Func<Vector3, bool> ignored) => Nearest(squad, from, within: true, ignored);

        private Vector3? Nearest(Squad squad, Vector3 from, bool within, System.Func<Vector3, bool> ignored)
        {
            Vector3? best = null;
            float least = float.PositiveInfinity;
            if (squad == _withPlayer && _player != null && !_player.IsDead && (!within || IsWithin(_player.transform.position))
                && !(ignored != null && ignored(_player.transform.position)))
            {
                best = _player.transform.position;
                least = (best.Value - from).sqrMagnitude;
            }

            foreach (DuelistBrain man in squad.Members)
            {
                if (man == null || man.Self.IsDead)
                {
                    continue;
                }

                Vector3 at = man.transform.position;
                float far = (at - from).sqrMagnitude;
                if (far < least && (!within || IsWithin(at)) && !(ignored != null && ignored(at)))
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
            if (_withPlayer != null && _withPlayer.Standing == 0)
            {
                _withPlayer = _goes.Keys.Where(s => s.Standing > 0).OrderBy(s => (s.Centre - _player.transform.position).sqrMagnitude).FirstOrDefault() ?? _withPlayer;
            }

            if (_player != null && !_player.IsDead && !_attackers.Exists(a => a != null && !a.Self.IsDead))
            {
                ComeOut();
                return;
            }

            foreach (Storm storm in _storms)
            {
                if (!storm.IsOpen && storm.Gate == null && MayGoIn(storm))
                {
                    storm.Dismiss(); // they go in elsewhere: nobody is to be called back out for this. A ram goes on to the end
                    continue;
                }

                if (!IsBreached || storm.Carts.Exists(c => c.Crew > 0) || (storm.Ram != null && storm.Ram.Crew > 0))
                {
                    storm.WorkedAt = Time.time;
                }

                foreach (BridgeCart cart in storm.Carts)
                {
                    Man(cart, storm);
                }

                if (storm.Ram != null)
                {
                    storm.Ram.Goes = storm.Carts[0].IsLaid;
                    Man(storm.Ram, storm);
                }

                for (int i = 0; i < storm.Ladders.Count; i++)
                {
                    storm.Ladders[i].Goes = storm.Carts[i].IsLaid;
                    Man(storm.Ladders[i], storm);
                }

                bool wayIn = storm.Ram != null ? storm.Ram.IsThrough : storm.Ladders.Exists(l => l.Stands != null);
                if (!storm.IsOpen && wayIn && !NavGround.Current.IsWorking)
                {
                    Opened(storm);
                }
            }

            _storms.ForEach(SendShells);
            if (IsBreached)
            {
                SendTheArchersIn();
                CallTheGuardsDown();
                foreach (KeyValuePair<Squad, Storm> pair in _goes)
                {
                    if (MayGoIn(pair.Key, pair.Value))
                    {
                        pair.Key.Waits = null; // from now on it looks for the last man, and does not go back
                    }
                }
            }
        }

        /// <summary>
        /// The player is the last of the attackers. Alone he could push no engine to the wall, and nobody would
        /// ever get at him outside: those within open a gate, if none is, and go for him.
        /// </summary>
        private void ComeOut()
        {
            if (_comeOut)
            {
                return;
            }

            _comeOut = true;
            foreach (DuelistBrain man in _defenders)
            {
                if (man == null || man.Self.IsDead)
                {
                    continue;
                }

                man.Squad.Waits = null; // from now on it looks for him
                man.Squad.GuardsGate = false;
                if (man.Station != null && !man.Self.IsArcher)
                {
                    man.Hold(null);
                }
            }

            if (_storms.Exists(s => s.Gate != null && s.Gate.IsOpen))
            {
                return; // over the wall nobody gets out again
            }

            // One that nothing stands before, if there is one: its bridge has room to come down.
            Storm free = _storms.Find(s => s.Gate != null && s.Ram.Out > SiegeLayout.FirstEngine && (s.Carts[0].IsLaid || s.Carts[0].Out > OutOfTheWay));
            if (free != null)
            {
                free.Ram.Goes = false;
                SiegeSounds.Play(SoundId.CartCreak, free.Gate.transform.position + Vector3.up * 2f, 1f, 0.7f, matters: true);
                free.Gate.OpenFromWithin();
                return;
            }

            // Otherwise what stands there goes on by itself: the crossing falls over the ditch, and the ram through the gate.
            Storm first = _storms.Find(s => s.Gate != null);
            first.Carts[0].GoesByItself = true;
            while (!first.Gate.IsOpen)
            {
                first.Gate.Strike(100f);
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

        /// <summary>They attack like everybody else: as soon as there is a way in for their squad they go with it, and shoot on the way.</summary>
        private void SendTheArchersIn()
        {
            foreach (DuelistBrain man in _attackers)
            {
                if (man != null && man.Station is { Rooted: true } && !man.Self.IsDead && MayGoIn(man.Squad, _goes[man.Squad]))
                {
                    man.Hold(null);
                }
            }
        }

        private readonly Dictionary<DuelistBrain, float> _quietSince = new Dictionary<DuelistBrain, float>();

        /// <summary>Whoever is on the wall, guard or archer, and has nobody to fight there any more goes down to where the enemies are.</summary>
        private void CallTheGuardsDown()
        {
            bool intruders = _attackers.Exists(a => a != null && !a.Self.IsDead && IsWithin(a.transform.position))
                || (_player != null && !_player.IsDead && IsWithin(_player.transform.position));
            foreach (DuelistBrain man in _defenders)
            {
                if (man == null || man.Self.IsDead || man.Station == null)
                {
                    continue;
                }

                if (!man.Station.Rooted && man.Station.Place.y < AboveTheYard)
                {
                    continue; // posted at a gate on the ground, not on the wall
                }

                if (man.Station.Rooted)
                {
                    if (intruders && man.Opponent == null && man.SeesNobodyFor > ArcherWaits
                        && NavGround.Current.IsReachable(man.transform.position, SiegeLayout.Anchor(false), false))
                    {
                        man.Hold(null);
                    }

                    continue;
                }

                if (!intruders || man.Opponent != null || !_quietSince.TryGetValue(man, out float since))
                {
                    _quietSince[man] = Time.time;
                }
                else if (Time.time > since + GuardWaits)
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
                        || IsWithin(man.transform.position) || (IsBreached && IsFighting(man)))
                    {
                        continue;
                    }

                    float cost = Vector3.Distance(man.transform.position, engine.transform.position) + (_goes[man.Squad] == storm ? 0f : 40f)
                        + (man.Self.IsArcher ? 1000f : 0f) + (man.InTestudo ? ShellsAreWorth : 0f);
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

        /// <summary>An enemy is near him, on the same ground.</summary>
        private static bool IsFighting(DuelistBrain man)
        {
            if (man.Opponent == null)
            {
                return false;
            }

            Vector3 to = man.Opponent.transform.position - man.transform.position;
            return Mathf.Abs(to.y) < 1.5f && to.sqrMagnitude < 8f * 8f;
        }

        private static void OnOpened(CastleGate gate)
        {
            SiegeSounds.Play(SoundId.WoodCrash, gate.transform.position + gate.transform.forward * FortressLayout.DrawTo, 0.6f, 0.8f, matters: true); // the bridge comes down on the bank
            NavGround.Current?.Refresh();
        }

        private void OnGave(CastleGate gate, CastleGate.Barrier barrier)
        {
            bool iron = barrier == CastleGate.Barrier.Portcullis;
            SiegeSounds.Play(iron ? SoundId.HitMetal : SoundId.WoodCrash, gate.transform.position + Vector3.up * 2f, 1f, iron ? 0.6f : 1f, matters: true);
            if (gate.IsOpen)
            {
                NavGround.Current?.Refresh(); // whoever takes a fallen man's place at the ram has to get through
                if (_storms.Count > 0 && _storms[0].Gate == gate)
                {
                    foreach (DuelistBrain man in _gateKnights)
                    {
                        if (man != null && !man.Self.IsDead && man.Station != null)
                        {
                            man.Hold(null);
                        }
                    }
                }
            }
        }
    }
}
