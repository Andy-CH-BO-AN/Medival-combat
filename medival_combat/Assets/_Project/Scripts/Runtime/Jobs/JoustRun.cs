using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A joust: two riders come at each other along a low rail, each with it on his left, and the lances are blunt. One
    /// point for the shield, two for the body, three for the head; whoever is thrown has lost at once. After three
    /// passes the points count, and if they are even there is another. Several opponents, one after the other, on lent
    /// horses. Nobody is hurt.
    /// </summary>
    public sealed class JoustRun : Venture
    {
        /// <summary>From the middle to where each of them starts, and to the end of the rail (m).</summary>
        private const float RunUp = 50f, Rail = 34f;
        /// <summary>Each rides so far from the rail (m).</summary>
        private const float Lane = 0.95f;
        private const float RailTop = 0.85f, RailPiece = 4f;
        private const int Passes = 3;
        /// <summary>A pass is over so long after they have met (s), or after so long if they never do.</summary>
        private const float AfterMeeting = 2.2f, PassSeconds = 16f, CountsFrom = 3f;
        /// <summary>Whoever strikes a horse for the second time has lost.</summary>
        private const int Fouls = 2;
        /// <summary>A blow on the body throws less easily than one on the head.</summary>
        private const float OnTheBody = 0.8f;
        /// <summary>What he learns about riding for every point.</summary>
        private const float PracticePerPoint = 25f;
        private const string Lance = "W_BannerLance", Shield = "S_Shield", Horse = "Horse";

        /// <summary>One he meets, and how good he is.</summary>
        public sealed class Knight
        {
            public string Name, Look, Shield;
            /// <summary>How often he strikes the head, and how often he misses.</summary>
            public float Heads, Misses;
            /// <summary>So hard he has to be struck to be thrown, and so hard he has to strike the player: as fast as they meet (m/s), less for the body. Two at full gallop come to 24 on the head and 19 on the body.</summary>
            public float Sits, Throws;
        }

        public static readonly Knight[] Knights =
        {
            new Knight { Name = "鄉下來的侍從", Look = "Soldier_RomanSoldierB", Shield = "S_Shield", Heads = 0.05f, Misses = 0.45f, Sits = 15f, Throws = 26f },
            new Knight { Name = "小鎮的騎兵", Look = "Soldier_RomanInfantry", Shield = "S_EagleShield", Heads = 0.12f, Misses = 0.3f, Sits = 18f, Throws = 23f },
            new Knight { Name = "流浪騎士", Look = "Soldier_DragonOathguard", Shield = "S_DragonShield", Heads = 0.2f, Misses = 0.2f, Sits = 20.5f, Throws = 21.5f },
            new Knight { Name = "聖十字騎士", Look = "Soldier_PlateKnight", Shield = "S_PaladinShield", Heads = 0.3f, Misses = 0.1f, Sits = 22.5f, Throws = 18.5f },
        };

        private WeaponDefinition _lance;
        private Onlookers _crowd;
        private Jouster _him;
        private MeleeCombatant _man;
        private Mount _mine, _his;
        private int _round, _pass;
        private readonly int[] _points = new int[2], _fouls = new int[2];
        /// <summary>The player starts from the far end.</summary>
        private bool _turned;
        private float _startsAt = float.PositiveInfinity, _tellsUntil;
        private bool _rides, _struck;
        private MeleeCombatant _thrown;
        private string _tells = string.Empty;

        /// <summary>Which opponent this is, from 0, and which pass, from 1.</summary>
        public int Round => _round;
        public int Pass => _pass;
        public (int mine, int his) Points => (_points[0], _points[1]);
        public MeleeCombatant Opponent => _man;
        /// <summary>The gong has gone, and they have not been turned round yet.</summary>
        public bool IsRiding => _rides;

        protected override bool OnHisOwnMount => false;

        // ------------------------------------------------------------------ the place

        /// <summary>A place in the lists: so many metres along the rail from its middle, and to the right of it.</summary>
        private Vector3 At(float along, float aside)
        {
            Vector2 right = new Vector2(Country.Facing.y, -Country.Facing.x), p = Country.Square + Country.Facing * along + right * aside;
            return Country.On(p);
        }

        protected override IEnumerator Prepare()
        {
            Stock stock = Stock.Found;
            _lance = stock.Weapons.Get(stock.Weapons.Find(Lance)).InOneHand();
            BuildRail(stock.Materials.Wood);
            _crowd = gameObject.AddComponent<Onlookers>();
            string[] looks = Bouts.MenOf(Country.Town);
            _crowd.Line(Ground, At(-Rail, 0f), At(Rail, 0f), 7f, 4f, stock.Soldiers, looks.Select(stock.Soldiers.Find).ToArray(), stock.Materials.Shadow);
            _mine = Player.Ride;
            Arm(Player, Shield);
            Player.GetComponent<PlayerCombatInput>().Loadout = new[] { _lance };
            Player.Blunt = (owner, hit) => Judge(Player, owner, hit);
            Rider.Of(Player).Dismounted += (_, _) => _thrown = _rides && _thrown == null ? Player : _thrown;
            yield return null;
        }

        private void Arm(MeleeCombatant man, string shield)
        {
            Stock stock = Stock.Found;
            man.SetShield(stock.Weapons.Shield(stock.Weapons.FindShield(shield)));
            man.Equip(_lance);
        }

        private void OnDestroy() => Destroy(_lance);

        /// <summary>It follows the ground, piece by piece.</summary>
        private void BuildRail(Material wood)
        {
            Transform rail = new GameObject("Rail").transform;
            rail.SetParent(transform, false);
            for (float at = -Rail; at < Rail; at += RailPiece)
            {
                Vector3 from = At(at, 0f), to = At(at + RailPiece, 0f);
                Beam(rail, from + Vector3.up * (RailTop - 0.08f), to + Vector3.up * (RailTop - 0.08f), 0.16f, wood);
                Beam(rail, from + Vector3.up * 0.42f, to + Vector3.up * 0.42f, 0.12f, wood);
                Beam(rail, from + Vector3.down * 0.2f, from + Vector3.up * RailTop, 0.2f, wood);
            }

            Vector3 end = At(Rail, 0f);
            Beam(rail, end + Vector3.down * 0.2f, end + Vector3.up * RailTop, 0.2f, wood);
        }

        private static void Beam(Transform parent, Vector3 from, Vector3 to, float thick, Material wood)
        {
            Transform beam = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            beam.SetParent(parent, false);
            beam.SetPositionAndRotation((from + to) * 0.5f, Quaternion.LookRotation(to - from, Mathf.Abs((to - from).normalized.y) > 0.9f ? Vector3.forward : Vector3.up));
            beam.localScale = new Vector3(thick, thick, (to - from).magnitude);
            beam.GetComponent<Renderer>().sharedMaterial = wood;
        }

        // ------------------------------------------------------------------ pass by pass

        protected override void Begin() => StartCoroutine(Joust());

        private IEnumerator Joust()
        {
            for (_round = 0; _round < Knights.Length; _round++)
            {
                Knight knight = Knights[_round];
                (_points[0], _points[1], _fouls[0], _fouls[1], _turned) = (0, 0, 0, 0, false);
                yield return Meet(knight);
                MeleeCombatant loser = null;
                for (_pass = 1; loser == null; _pass++)
                {
                    yield return Ride(knight);
                    loser = _thrown != null ? _thrown : _fouls[0] >= Fouls ? Player : _fouls[1] >= Fouls ? _man : null;
                    if (loser == null && _pass >= Passes && _points[0] != _points[1])
                    {
                        loser = _points[0] > _points[1] ? _man : Player;
                    }

                    if (loser == null)
                    {
                        yield return TurnRound();
                    }
                }

                _crowd.Shout(1f);
                if (loser == Player)
                {
                    Finish(knight);
                    yield break;
                }

                Tell($"你贏了{knight.Name}！", 5f);
                yield return new WaitForSeconds(4f);
            }

            Duty.Score.Share = 1f;
            PlayerCareer.Current.Beat(Knights.Select(knight => knight.Look));
            End(true, "騎槍比武冠軍", "聖十字騎士把手伸給你。看台上的人喊你的名字");
        }

        private void Finish(Knight knight)
        {
            Duty.Score.Share = (float)_round / Knights.Length;
            string how = _thrown == Player ? "你被撞下馬" : _fouls[0] >= Fouls ? "你第二次刺到馬，被判輸" : $"{_points[0]} 比 {_points[1]}";
            End(false, $"輸給{knight.Name}", how + (_round > 0 ? $"。你贏了 {_round} 個人，照人數給錢" : "。至少贏一個人才有錢"));
        }

        /// <summary>The next one comes, and both are at their ends.</summary>
        private IEnumerator Meet(Knight knight)
        {
            yield return Behind(() =>
            {
                if (_man != null)
                {
                    FighterPick.Remove(_man);
                }

                if (_his != null)
                {
                    Destroy(_his.gameObject); // he may have left it without him
                }

                Stock stock = Stock.Found;
                FighterPick pick = new Foe(knight.Look, "W_ArmingSword", knight.Shield, Horse).Pick(stock.Soldiers, stock.Weapons, stock.Mounts);
                _man = pick.Stand(stock.FighterPrefab, stock.Soldiers, stock.Weapons, Host.transform, At(RunUp, 0f), Quaternion.LookRotation(-Ahead), stock.Mounts);
                _man.name = knight.Name;
                _man.Side = Sides.Raiders;
                _his = _man.Ride;
                Arm(_man, knight.Shield);
                _man.Blunt = (owner, hit) => Judge(_man, owner, hit);
                MeleeCombatant one = _man;
                Rider.Of(one).Dismounted += (_, _) => _thrown = _rides && _thrown == null && one == _man ? one : _thrown;
                _him = _man.gameObject.AddComponent<Jouster>();
                PutAtTheirEnds();
            });
            Tell($"第 {_round + 1} 場：{knight.Name}", 6f);
        }

        /// <summary>They have ridden past each other, and come back from the other end.</summary>
        private IEnumerator TurnRound()
        {
            yield return Behind(() =>
            {
                _turned = !_turned;
                PutAtTheirEnds();
            });
        }

        private static IEnumerator Behind(System.Action change)
        {
            while (Blink.IsBusy)
            {
                yield return null;
            }

            bool done = false;
            Blink.Over(() =>
            {
                change();
                done = true;
            });
            while (!done)
            {
                yield return null;
            }
        }

        private void PutAtTheirEnds()
        {
            float end = _turned ? RunUp : -RunUp;
            Put(Player, end);
            Put(_man, -end);
        }

        /// <summary>Whoever rides has the rail on his left.</summary>
        private void Put(MeleeCombatant man, float end)
        {
            Vector3 way = end < 0f ? Ahead : -Ahead, place = At(end, end < 0f ? Lane : -Lane);
            float yaw = Quaternion.LookRotation(way).eulerAngles.y;
            if (man.Ride == null)
            {
                Mount left = man == Player ? _mine : _his;
                left.Motor.Place(place + Vector3.up * 0.05f, yaw);
                Rider.Of(man).Mount(left, atOnce: true);
            }

            man.LowerLance();
            if (man.Ride != null)
            {
                man.Ride.Motor.Place(place + Vector3.up * 0.05f, yaw);
            }
        }

        private IEnumerator Ride(Knight knight)
        {
            Hold(true);
            (_thrown, _struck, _startsAt) = (null, false, Time.time + CountsFrom);
            _him.Wait();
            var gong = new FightSignals(); // a new one for every pass: it counts down once
            while (Time.time < _startsAt)
            {
                gong.CountDown(_startsAt - Time.time, PlaceOf(Player));
                yield return null;
            }

            gong.CountDown(0f, PlaceOf(Player));
            Hold(false);
            _rides = true;
            _him.Go(Player, At(_turned ? RunUp : -RunUp, _turned ? Lane : -Lane), knight, Rng);
            float until = Time.time + PassSeconds;
            bool met = false;
            while (Time.time < until && _thrown == null)
            {
                float mine = Along(Player), his = Along(_man);
                if (!met && (_turned ? mine < his : mine > his))
                {
                    met = true;
                    until = Mathf.Min(until, Time.time + AfterMeeting);
                }

                yield return null;
            }

            if (_thrown == null && !_struck)
            {
                Tell("兩邊都沒刺中", 3f);
            }

            if (_thrown != null)
            {
                _crowd.Shout(1f);
                Tell(_thrown == Player ? "你落馬了！" : $"{knight.Name}落馬了！", 4f);
                yield return new WaitForSeconds(2.5f); // everybody wants to see that
            }

            _rides = false;
            _him.Wait();
            Hold(true);
        }

        /// <summary>How far along the rail he is, from its middle (m).</summary>
        private float Along(MeleeCombatant man) => Vector3.Dot(PlaceOf(man) - At(0f, 0f), Ahead);

        // ------------------------------------------------------------------ the judge

        /// <summary>What a lance has struck, and what that is worth.</summary>
        /// <returns>True: it throws him.</returns>
        private bool Judge(MeleeCombatant who, Health owner, HitInfo hit)
        {
            int side = who == Player ? 0 : 1;
            if (!_rides || _man == null)
            {
                return false;
            }

            _struck = true;
            if (!owner.TryGetComponent(out MeleeCombatant struck))
            {
                _fouls[side]++;
                _points[side]--;
                Tell(side == 0 ? "你刺到馬了，扣一分" : "他刺到你的馬，扣一分", 4f);
                return false;
            }

            Vector3 local = struck.transform.InverseTransformPoint(hit.Point);
            bool shield = hit.Zone is BodyZone.Arm or BodyZone.Leg || (hit.Zone == BodyZone.Torso && struck.ShieldActive && local.x < -0.1f);
            int worth = shield ? 1 : hit.Zone == BodyZone.Head ? 3 : 2;
            _points[side] += worth;
            if (side == 0)
            {
                Duty.Score.Practice[(int)Skill.Riding] += PracticePerPoint * worth;
            }

            Knight knight = Knights[_round];
            bool thrown = !shield && Force(who, struck) * (worth == 3 ? 1f : OnTheBody) >= (side == 0 ? knight.Sits : knight.Throws);
            _crowd.Shout(worth > 1 ? 1f : 0.7f);
            string what = shield ? "盾" : worth == 3 ? "頭" : "身體";
            Tell(side == 0 ? $"刺中他的{what}，{worth} 分" : $"他刺中你的{what}，{worth} 分", 4f);
            return thrown;
        }

        /// <summary>How fast the two of them come together (m/s).</summary>
        private static float Force(MeleeCombatant one, MeleeCombatant other) =>
            ((one.Ride != null ? one.Ride.Velocity : Vector3.zero) - (other.Ride != null ? other.Ride.Velocity : Vector3.zero)).magnitude;

        private void Tell(string what, float seconds) => (_tells, _tellsUntil) = (what, Time.time + seconds);

        // ------------------------------------------------------------------ the rest of it

        protected override void Look()
        {
        }

        protected override void Lose() => End(false, "比武中斷了", "你倒在場上");

        protected override string Says(List<Vector3> goals) =>
            _man == null ? "騎槍比武" : $"{Knights[Mathf.Min(_round, Knights.Length - 1)].Name}　　{(_pass <= Passes ? $"第 {_pass} / {Passes} 趟" : "加賽")}　　你 {_points[0]} ： {_points[1]} 他";

        protected override void Draw(GUIStyle line)
        {
            if (Time.time < _tellsUntil)
            {
                MenuStyle.Word(new Rect(0f, 78f, MenuStyle.Width, 32f), _tells, line, MenuStyle.Gold);
            }

            if (!_rides && Time.time < _startsAt && !Blink.IsBusy)
            {
                MenuStyle.Word(new Rect(0f, MenuStyle.Height * 0.3f, MenuStyle.Width, 60f), Mathf.CeilToInt(_startsAt - Time.time).ToString(), line, MenuStyle.Gold);
                MenuStyle.Word(new Rect(0f, MenuStyle.Height - 80f, MenuStyle.Width, 36f), "沿著欄杆右邊全速衝，放平長槍，準心對著他。盾 1 分、身體 2 分、頭 3 分", line, 0.7f);
            }
        }
    }
}
