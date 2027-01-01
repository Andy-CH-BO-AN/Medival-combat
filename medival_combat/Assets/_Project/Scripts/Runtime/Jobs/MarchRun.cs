using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
using MedievalCombat.Modes;
using MedievalCombat.Sieges;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// The Roman cavalry rides out: from the plaza down the broad street, two abreast and past a cheering crowd, and out
    /// to the camps of the Germans far from the city, which he takes in any order. When they are all down he leads
    /// home whoever is left; it is done when he is in at the gate again.
    /// </summary>
    public sealed class MarchRun : SweepRun
    {
        /// <summary>The street of the gate they leave by.</summary>
        private const int Street = 0;
        /// <summary>They ride two abreast as far as this outside the wall (m).</summary>
        private const float Clear = 45f;
        /// <summary>The crowd stands so far from the houses, and one from the next (m).</summary>
        private const float FromTheHouses = 1.9f, Apiece = 2.4f;
        private const float CheersEvery = 3.2f, IsHome = 16f;
        private const int PerCamp = 15;
        /// <summary>On the plaza the first squads look across so much of it from the middle of the street, the next stand so far behind them, and this far out from the sand (m).</summary>
        private const float FirstBeside = 11f, NextBeside = 12f, DrawnUpD = 49f;

        /// <summary>Outside they draw up so many squads abreast, from the middle of one to the next, from one row to the next, and the first this far from the sand (m).</summary>
        private const int AbreastOutside = 3;
        private const float ApartOutside = 28f, RowsOutside = 15f, FrontD = 232f;
        /// <summary>
        /// They ride out two abreast, so far to either side of the middle of the street, which the arch at its mouth leaves room for (m), one
        /// pair so long after the other (s), and so fast (m/s).
        /// </summary>
        private const float Beside = 1.1f, PairsEvery = 0.8f, Pace = 6.5f;
        /// <summary>On the plaza they go round to the street this far from the sand, before whoever stands there. So near to the middle of the street they turn into it, and they are in line with the arch before this (m).</summary>
        private const float RoundD = 56f, TurnsIn = 7f, InLineD = 62f, LooksAhead = 9f;
        /// <summary>From here on each goes to his place in the line (m from the sand); and on the way he minds nobody further off than this (m).</summary>
        private const float FromTheGateD = RomanCityLayout.WallD + 12f, MindsWithin = 10f;

        /// <summary>Back in town he is once he is as near to the wall as this; and a squad stands where it is to when it is this close (m).</summary>
        private const float ComesBack = 15f, InPlace = 8f;

        /// <summary>Those who still wait on the plaza for their turn, with the place they keep, and those who are on their way or stand outside already.</summary>
        private readonly List<(Squad squad, Vector3 post)> _waiting = new List<(Squad, Vector3)>();
        private readonly List<(Squad squad, Vector3 post)> _outside = new List<(Squad, Vector3)>();
        /// <summary>He is at the gate this near to the wall (m); and for one who got lost on the way out they do not wait longer than this after the last has set out (s).</summary>
        private const float AtTheGate = 10f, LostAfter = 90f;
        /// <summary>Whoever is this near to a camp that fights already stays with it (m).</summary>
        private const float StaysWith = 150f;
        private Pack _camp;
        private int _sent;
        private float _sentAt;
        private readonly List<(DuelistBrain man, Squad squad)> _riding = new List<(DuelistBrain, Squad)>();
        private bool _saidSo;
        private Onlookers _crowd;
        private float _nextCheer;
        private bool _inTown, _goesHome;

        /// <summary>All who went out by themselves stand in their ranks before the gate.</summary>
        public bool AreDrawnUp => _waiting.Count == 0 && _outside.Count > 0 && _outside.All(s => !Keeps(s)
            || (Apart(s.squad.Centre, s.post) < InPlace + s.squad.Depth * 0.5f && RidersOf(s.squad).All(man => FarOf(PlaceOf(man.Self)) > RomanCityLayout.WallD)));

        /// <summary>He has come to the gate, and they ride from camp to camp by themselves.</summary>
        public bool HasSetOut { get; private set; }

        /// <summary>The camp they all go for; null: none is left.</summary>
        public Vector3? GoesFor => _camp != null && _camp.Standing > 0 ? _camp.Squad.Centre : (Vector3?)null;

        /// <summary>Just outside the gate.</summary>
        public Vector3 Gate => Country.On(InTheStreet(RomanCityLayout.WallD + 8f));

        /// <summary>Within the gate, where the crowd waits for them.</summary>
        public Vector3 Home => Country.On(InTheStreet(125f));

        private static Vector2 InTheStreet(float metres)
        {
            Vector3 p = L.Point(RomanCityLayout.MainStreets[Street].Theta, metres);
            return new Vector2(p.x, p.z);
        }

        // ------------------------------------------------------------------ who, and where

        protected override (int melee, int archers, int heavy) Shares(int riders)
        {
            int archers = riders / 3, heavy = Mathf.RoundToInt(riders / 6f);
            return (riders - archers - heavy, archers, heavy);
        }

        protected override int Split(int enemies) => Mathf.Clamp(Mathf.RoundToInt((float)enemies / PerCamp), 3, 5);

        /// <summary>All round the city, the last and farthest in the south-west.</summary>
        protected override IEnumerable<Vector2> Places(int bands)
        {
            IReadOnlyList<Vector2[]> roads = RomanCityLayout.Roads;
            Vector2[] camps = { roads[0][4], roads[4][4], new Vector2(590f, 60f), roads[3][3] };
            return camps.Take(bands - 1).Append(roads[2][4]);
        }

        protected override bool Camps => true;

        /// <summary>The arena lies behind him: they stand on the plaza to both sides of the street by turns, and look at it. The mouth of the street stays clear.</summary>
        protected override (Vector3 front, Vector3 facing)? DrawnUpAt(int number)
        {
            float side = number % 2 == 0 ? 1f : -1f, street = RomanCityLayout.MainStreets[Street].Theta;
            float theta = RomanCityLayout.Step(street, side * (FirstBeside + number / 2 * NextBeside), DrawnUpD);
            return (Country.On(new Vector2(L.Point(theta, DrawnUpD).x, L.Point(theta, DrawnUpD).z)), L.Tangent(theta) * -side);
        }

        /// <summary>From one camp to the next is a long way.</summary>
        protected override float WithoutHim => 900f;

        protected override IEnumerator Prepare()
        {
            yield return base.Prepare();
            Stock stock = Stock.Found;
            int[] looks = Bouts.MenOf(Country.Town).Select(stock.Soldiers.Find).ToArray();
            _crowd = gameObject.AddComponent<Onlookers>();
            float aside = RomanCityLayout.MainStreets[Street].Width * 0.5f - FromTheHouses;
            _crowd.Line(Ground, Country.On(InTheStreet(RomanCityLayout.PlazaD + 2f)), Country.On(InTheStreet(RomanCityLayout.OuterD)), aside, Apiece, stock.Soldiers, looks, stock.Materials.Shadow);
        }

        protected override void Begin()
        {
            RideInColumn(true);
            Orders.enabled = true;
            foreach (Squad squad in Troop)
            {
                if (squad.Order != SquadOrder.Hold)
                {
                    squad.Obey(SquadOrder.Hold, squad.Centre, Ahead); // whom he has hired
                }

                squad.WayTo = other => GoesAt(squad, other) ? other.Centre : (Vector3?)null; // whenever they see to it themselves
                _waiting.Add((squad, squad.Post));
            }

            SiegeSounds.Play(SoundId.Horn, PlaceOf(Player) + Vector3.up * 3f, 1f, CueTuning.HornOfOurs, matters: true);
            Tell("各隊自己走大街出東北門，在門外列陣，等你到門口就出征", 14f);
        }

        // ------------------------------------------------------------------ while it goes on

        protected override void Look()
        {
            Vector3 at = PlaceOf(Player);
            RomanCityLayout.Locate(at.x, at.z, out _, out float far);
            SendOut();
            LeadThemselves(far);
            if (!Player.IsDead && (_inTown ? far > RomanCityLayout.WallD + Clear && AreAllOut() : far < RomanCityLayout.WallD + ComesBack))
            {
                RideInColumn(!_inTown);
            }

            if (_inTown && far < RomanCityLayout.WallD && far > RomanCityLayout.PlazaD - 10f && Time.time > _nextCheer)
            {
                _nextCheer = Time.time + CheersEvery;
                _crowd.Shout(1f);
            }

            base.Look();
        }

        /// <summary>He still does as he was told when they set out, and nothing else since.</summary>
        private static bool Keeps((Squad squad, Vector3 post) his) =>
            his.squad.Standing > 0 && his.squad.Order == SquadOrder.Hold && Flat(his.squad.Post - his.post).sqrMagnitude < 1f;

        private static float FarOf(Vector3 place)
        {
            RomanCityLayout.Locate(place.x, place.z, out _, out float far);
            return far;
        }

        private static IEnumerable<DuelistBrain> RidersOf(Squad squad) => squad.Members.Where(man => man != null && IsStanding(man.Self));

        /// <summary>One of them on his way from the plaza through the arch, the street and the gate, in his lane.</summary>
        private sealed class WayOut : Errand
        {
            public float Aside;

            public override bool TryLead(Vector3 at, out Vector3 next)
            {
                float street = RomanCityLayout.MainStreets[Street].Theta;
                RomanCityLayout.Locate(at.x, at.z, out float theta, out float d);
                Vector3 right = Vector3.Cross(Vector3.up, (L.Point(street, RomanCityLayout.WallD) - L.Point(street, InLineD)).normalized);
                float off = Mathf.Abs(Vector3.Dot(at - L.Point(street, d), right) - Aside);
                if (d < InLineD && off > TurnsIn)
                {
                    float left = Vector3.Distance(L.Point(theta, RoundD), L.Point(street, RoundD));
                    float turn = Mathf.DeltaAngle(theta * Mathf.Rad2Deg, street * Mathf.Rad2Deg);
                    next = L.Point(RomanCityLayout.Step(theta, Mathf.Sign(turn) * Mathf.Min(LooksAhead, left), RoundD), RoundD);
                }
                else
                {
                    next = L.Point(street, d < InLineD && off > 0.7f ? InLineD : d + LooksAhead) + right * Aside;
                }

                next.y = at.y;
                return true;
            }
        }

        /// <summary>
        /// One squad after the other rides down the street two by two and out at the gate, without him, and draws up there. Each of them
        /// finds his own way in his lane (<see cref="WayOut"/>): in ranks they would push each other into the arch. Whoever gets another order from him does that instead.
        /// </summary>
        private void SendOut()
        {
            _waiting.RemoveAll(s => !Keeps(s));
            if (_waiting.Count > 0 && Time.time >= _sentAt + PairsEvery)
            {
                _sentAt = Time.time;
                Squad squad = _waiting[0].squad;
                Vector3 mouth = L.Point(RomanCityLayout.MainStreets[Street].Theta, InLineD);
                List<DuelistBrain> here = RidersOf(squad).Where(man => man.Errand == null).OrderBy(man => Apart(PlaceOf(man.Self), mouth)).ToList();
                for (int i = 0; i < Mathf.Min(2, here.Count); i++)
                {
                    here[i].Errand = new WayOut { Before = Gate, Place = Gate, Aside = i == 0 ? -Beside : Beside, Pace = Pace, Sight = MindsWithin };
                    _riding.Add((here[i], squad));
                }

                if (here.Count <= 2)
                {
                    _waiting.RemoveAt(0);
                    (Vector3 place, Vector3 facing) = Outside(_sent++);
                    squad.Obey(SquadOrder.Hold, place, facing);
                    _outside.Add((squad, place));
                }
            }

            _riding.RemoveAll(r =>
            {
                bool rides = r.man != null && IsStanding(r.man.Self);
                bool told = r.squad.Order == SquadOrder.Follow || (r.squad.Order == SquadOrder.Hold && !_waiting.Concat(_outside).Any(s => s.squad == r.squad && Keeps(s)));
                if (rides && !told && FarOf(PlaceOf(r.man.Self)) < FromTheGateD)
                {
                    return false;
                }

                if (rides)
                {
                    r.man.Errand = null; // he goes to his place among the others
                }

                return true;
            });

            if (!_saidSo && AreDrawnUp)
            {
                _saidSo = true;
                Tell("門外列好陣了，你到門口他們就出征", 18f);
            }
        }

        /// <summary>
        /// Once he is at the gate and they stand in line they go for the nearest camp, all of them together, and when that is down for
        /// the next, the one with the chief last. Whoever gets an order from him does that, until he is told to attack again.
        /// </summary>
        private void LeadThemselves(float far)
        {
            if (!HasSetOut && _waiting.Count == 0 && (AreDrawnUp || Time.time > _sentAt + LostAfter) && far > RomanCityLayout.WallD - AtTheGate && !Player.IsDead)
            {
                HasSetOut = true;
                foreach ((Squad squad, Vector3 post) his in _outside.Where(Keeps).ToList())
                {
                    his.squad.Gallops = true; // it is a long way
                    his.squad.Formed = Forming.AsItSees;
                    his.squad.Release();
                }

                SiegeSounds.Play(SoundId.Horn, PlaceOf(Player) + Vector3.up * 3f, 1f, CueTuning.HornOfOurs, matters: true);
                Tell("出征！他們自己一個一個營地打　　1 跟我走　2 守準心指的地方　3 讓他們自己打　4 楔形陣　Tab 換一群人", 18f);
            }

            if (_camp != null && _camp.Standing > 0 && !_camp.Beaten)
            {
                return;
            }

            bool hadOne = _camp != null;
            Vector3 from = Middle();
            _camp = Packs.Where(pack => pack.Standing > 0).OrderBy(pack => pack.Beaten ? 2 : pack == Packs[^1] ? 1 : 0).ThenBy(pack => Apart(pack.Squad.Centre, from)).FirstOrDefault();
            if (hadOne && HasSetOut && _camp != null && !_camp.Beaten && Troop.Any(LeadsItself))
            {
                Tell(_camp == Packs[^1] ? "這個營地清掉了，他們往最後一個去，頭子在那裡" : "這個營地清掉了，他們往下一個去", 8f);
            }
        }

        private static bool LeadsItself(Squad squad) => squad.Standing > 0 && squad.Order == SquadOrder.None;

        /// <summary>The middle of those who lead themselves, or before they do of all.</summary>
        private Vector3 Middle()
        {
            List<Squad> squads = Troop.FindAll(LeadsItself);
            squads = squads.Count > 0 ? squads : Troop.FindAll(squad => squad.Standing > 0);
            return squads.Count == 0 ? PlaceOf(Player) : squads.Aggregate(Vector3.zero, (sum, squad) => sum + squad.Centre) / squads.Count;
        }

        /// <summary>It goes for the camp they all go for, or for one that it has to do with already.</summary>
        private bool GoesAt(Squad squad, Squad other) =>
            (_camp != null && other == _camp.Squad) || Packs.Any(pack => pack.Squad == other && pack.Roused && !pack.Beaten && Apart(squad.Centre, other.Centre) < StaysWith);

        /// <summary>The place of this squad, by number, in the line before the gate: the first in the middle of the front, then right and left of it, then the next row.</summary>
        private (Vector3 place, Vector3 facing) Outside(int number)
        {
            Vector2 gate = InTheStreet(RomanCityLayout.WallD), front = InTheStreet(FrontD), on = (front - gate).normalized;
            int place = number % AbreastOutside;
            float aside = (place + 1) / 2 * (place % 2 == 0 ? -1f : 1f) * ApartOutside;
            Vector2 wanted = front - on * (number / AbreastOutside * RowsOutside) + new Vector2(on.y, -on.x) * aside;
            if (!Country.TryPlace(Ground, wanted, true, out Vector3 at))
            {
                Debug.LogWarning($"[{GetType().Name}] no squad can stand at {wanted} before the gate");
                at = Country.On(front);
            }

            return (at, new Vector3(on.x, 0f, on.y));
        }

        /// <summary>Nobody who follows him or is on his way out is still in the street or the gate.</summary>
        private bool AreAllOut() => _waiting.Count == 0 && Troop.All(squad =>
            squad.Standing == 0 || (squad.Order != SquadOrder.Follow && !_outside.Any(s => s.squad == squad && Keeps(s))) || FarOf(squad.Centre) > RomanCityLayout.WallD + squad.DepthIn(2));

        /// <summary>Through the street and the gate two by two; outside they spread, and the heavy ones close up in a wedge.</summary>
        private void RideInColumn(bool column)
        {
            _inTown = column;
            Orders.InColumn = column;
            foreach (Squad squad in Heavy.Where(squad => squad.Order != SquadOrder.None)) // the others see for themselves
            {
                squad.Formed = column ? Forming.Loose : Forming.Close;
            }
        }

        protected override void AllDown()
        {
            if (Player.IsDead)
            {
                End(true, "日耳曼人被趕走了", $"你倒下了，但你的人把他們打完了，{MatesStanding} 騎回到羅馬");
            }
            else if (Apart(PlaceOf(Player), Home) < IsHome)
            {
                _crowd.Shout(1f);
                End(true, "凱旋", $"{Bands} 個營地都清掉了，{MatesStanding + 1} 騎回到羅馬，全城的人都在喊你的名字");
            }
            else if (!_goesHome)
            {
                _goesHome = true;
                int place = 0;
                foreach (Squad squad in Troop.Where(LeadsItself))
                {
                    (Vector3 at, Vector3 facing) = Outside(place++);
                    squad.Obey(SquadOrder.Hold, at, facing);
                }

                Tell("都打完了，他們自己騎回東北門。你也回城裡，讓大家看看你們", 12f);
            }
        }

        protected override string Says(List<Vector3> goals)
        {
            if (!_goesHome)
            {
                return base.Says(goals);
            }

            goals.Add(Home);
            return $"回城裡去　　同伴 {MatesStanding} / {Mates.Count}";
        }
    }
}
