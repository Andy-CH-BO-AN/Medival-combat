using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A shooting match: four stand in a row, each with a target before him and two arrows, and after every round the
    /// targets are further off and worth more. The nearer the middle the more it counts. Paid by place, like a race.
    /// </summary>
    public sealed class ButtsRun : Venture
    {
        /// <summary>How far off the targets are in each round (m), and how large. What an arrow is worth is multiplied by the number of the round.</summary>
        private static readonly float[] Far = { 12f, 25f, 40f, 55f, 70f }, Radii = { 0.75f, 0.82f, 0.95f, 1.1f, 1.27f };
        private const int Shots = 2;
        /// <summary>From one lane to the next, and from him to the line he may not step over (m).</summary>
        private const float Lane = 3.4f, Line = 1.2f;
        /// <summary>Nobody is waited for longer than this in a round (s).</summary>
        private const float RoundSeconds = 45f;
        private const float PracticePerPoint = 2f;
        private static readonly float[] Prizes = { 1f, 0.5f, 0.25f };

        /// <summary>One who shoots against him; no arrow of his is further off than this (degrees).</summary>
        public sealed class Rival
        {
            public string Name, Look, Bow;
            public float Spread;
        }

        public static readonly Rival[] Rivals =
        {
            new Rival { Name = "新兵", Look = "Soldier_RomanSoldierB", Bow = "W_Bow", Spread = 1.5f },
            new Rival { Name = "獵人", Look = "Soldier_Bandit", Bow = "W_Bow", Spread = 0.95f },
            new Rival { Name = "神射手", Look = "Soldier_RomanSoldierA", Bow = "W_Bow", Spread = 0.55f },
        };

        /// <summary>The player has the second lane; the others the rest of them.</summary>
        private const int His = 1;

        private readonly List<(int lane, Arrow arrow, bool counts)> _flying = new List<(int lane, Arrow arrow, bool counts)>();
        private readonly MeleeCombatant[] _men = new MeleeCombatant[Rivals.Length + 1];
        private readonly ArcheryButt[] _butts = new ArcheryButt[Rivals.Length + 1];
        private readonly int[] _points = new int[Rivals.Length + 1], _shot = new int[Rivals.Length + 1];
        private Onlookers _crowd;
        private int _round;
        private bool _open;
        private float _tellsUntil;
        private string _tells = string.Empty;

        /// <summary>Which round this is, from 0; they may shoot; what somebody in a lane has.</summary>
        public int Round => _round;
        public bool IsOpen => _open;
        public int PointsOf(int lane) => _points[lane];
        public int PlayersLane => His;
        public ArcheryButt TargetOf(int lane) => _butts[lane];
        private string NameOf(int lane) => lane == His ? "你" : Rivals[lane < His ? lane : lane - 1].Name;
        /// <summary>His place as it is now, the first being 1. Who has as many as he is not before him.</summary>
        public int Place => 1 + _points.Count(points => points > _points[His]);

        public static IEnumerable<Foe> Each() => Rivals.Select(one => new Foe(one.Look, one.Bow));

        private Vector3 At(int lane, float ahead)
        {
            Vector2 side = new Vector2(Country.Facing.y, -Country.Facing.x);
            return Country.On(Country.Square + Country.Facing * ahead + side * ((lane - His) * Lane));
        }

        protected override IEnumerator Prepare()
        {
            Stock stock = Stock.Found;
            var mark = new MeshBuilder { Vary = new System.Random(4), Spread = 0.05f };
            for (int lane = 0; lane < _men.Length; lane++)
            {
                Vector3 middle = At(lane, Line);
                mark.Box(middle + Vector3.up * 0.04f, new Vector3(Lane - 0.3f, 0.1f, 0.1f), Quaternion.LookRotation(Ahead));
            }

            Props.Piece(transform, "Line", mark, stock.Materials.Wood);
            for (int lane = 0; lane < _men.Length; lane++)
            {
                if (lane == His)
                {
                    continue;
                }

                Rival rival = Rivals[lane < His ? lane : lane - 1];
                FighterPick pick = new Foe(rival.Look, rival.Bow).Pick(stock.Soldiers, stock.Weapons, stock.Mounts);
                MeleeCombatant man = pick.Stand(stock.FighterPrefab, stock.Soldiers, stock.Weapons, Host.transform, At(lane, 0f) + Vector3.up * 0.05f, Quaternion.LookRotation(Ahead), stock.Mounts);
                (man.name, man.Side) = (rival.Name, Sides.Townsfolk);
                man.Arrows = Quiver.WithoutEnd();
                man.gameObject.AddComponent<Marksman>();
                _men[lane] = man;
                yield return null;
            }

            _men[His] = Player;
            BowDuelRun.Lend(Player, stock, endless: false);
            Player.GetComponent<Characters.FirstPersonMotor>().Teleport(At(His, 0f) + Vector3.up * 0.05f, Quaternion.LookRotation(Ahead).eulerAngles.y);
            _crowd = gameObject.AddComponent<Onlookers>();
            string[] looks = Bouts.MenOf(Country.Town);
            _crowd.Line(Ground, At(His, -3f), At(His, 10f), Lane * 2f + 4f, 2.6f, stock.Soldiers, looks.Select(stock.Soldiers.Find).ToArray(), stock.Materials.Shadow);
            MeleeCombatant.AnyShot += OnShot;
            SetUpButts();
        }

        private void OnDestroy() => MeleeCombatant.AnyShot -= OnShot;

        /// <summary>The targets of this round; what was there is gone, with the arrows in it.</summary>
        private void SetUpButts()
        {
            for (int lane = 0; lane < _butts.Length; lane++)
            {
                if (_butts[lane] != null)
                {
                    Destroy(_butts[lane].gameObject);
                }

                Vector3 foot = At(lane, Far[_round]), eye = At(lane, 0f) + Vector3.up * 1.5f;
                float lifted = 0f;
                while (lifted < 3f && AI.DuelistBrain.Blocked(eye, foot + Vector3.up * (lifted + 0.5f) - eye))
                {
                    lifted += 0.25f; // a rise in the ground lies before it
                }

                _butts[lane] = ArcheryButt.Make(transform, Stock.Found.Materials, Radii[_round], lifted);
                _butts[lane].transform.SetPositionAndRotation(foot, Quaternion.LookRotation(-Ahead));
            }
        }

        private void OnShot(MeleeCombatant shooter, Arrow arrow)
        {
            int lane = System.Array.IndexOf(_men, shooter);
            if (lane < 0)
            {
                return;
            }

            bool steps = lane == His && Vector3.Dot(PlaceOf(Player) - At(His, 0f), Ahead) > Line;
            _shot[lane]++;
            _flying.Add((lane, arrow, _open && !steps));
            if (steps)
            {
                Tell("你踩過線了，這一箭不算", 4f);
            }
        }

        protected override void Begin() => StartCoroutine(Match());

        private IEnumerator Match()
        {
            for (_round = 0; _round < Far.Length; _round++)
            {
                if (_round > 0)
                {
                    bool done = false;
                    while (Blink.IsBusy)
                    {
                        yield return null;
                    }

                    Blink.Over(() =>
                    {
                        SetUpButts();
                        done = true;
                    });
                    while (!done)
                    {
                        yield return null;
                    }
                }

                System.Array.Clear(_shot, 0, _shot.Length);
                int[] his = new int[ArrowRules.Kinds];
                his[(int)ArrowKind.Plain] = Shots;
                Player.Arrows = new Quiver(his);
                _open = true;
                Tell($"靶在 {Far[_round]:0} 公尺，分數乘 {_round + 1}", 6f);
                for (int lane = 0; lane < _men.Length; lane++)
                {
                    if (lane != His)
                    {
                        _men[lane].GetComponent<Marksman>().Shoot(_butts[lane].Middle, Shots, Rivals[lane < His ? lane : lane - 1].Spread, 2f, Rng);
                    }
                }

                float until = Time.time + RoundSeconds;
                while (Time.time < until && (_shot.Any(shots => shots < Shots) || _flying.Count > 0))
                {
                    yield return null;
                }

                _open = false;
                yield return new WaitForSeconds(2.5f); // everybody looks where they went
            }

            _round = Far.Length - 1;
            int place = Place;
            Duty.Score.Share = place <= Prizes.Length ? Prizes[place - 1] : 0f;
            End(true, $"第 {place} 名", string.Join("　", Order().Select(lane => $"{NameOf(lane)} {_points[lane]} 分")) + (place > Prizes.Length ? "。前三名才有獎金" : ""));
        }

        private IEnumerable<int> Order() => Enumerable.Range(0, _men.Length).OrderByDescending(lane => _points[lane]).ThenBy(lane => lane == His ? 0 : 1);

        private void Tell(string what, float seconds) => (_tells, _tellsUntil) = (what, Time.time + seconds);

        protected override void Look()
        {
            for (int i = _flying.Count - 1; i >= 0; i--)
            {
                (int lane, Arrow arrow, bool counts) = _flying[i];
                if (arrow != null && arrow.IsFlying)
                {
                    continue;
                }

                _flying.RemoveAt(i);
                if (!counts)
                {
                    continue;
                }

                int ring = _butts[lane].Holds(arrow) ? _butts[lane].Worth(arrow) : 0, worth = ring * (_round + 1);
                _points[lane] += worth;
                if (lane != His)
                {
                    continue;
                }

                Duty.Score.Practice[(int)Skill.Bow] += PracticePerPoint * worth;
                Tell(ring == 0 ? "沒中" : ring == 5 ? $"正中紅心！{worth} 分" : $"{worth} 分", 3.5f);
                if (ring >= 4)
                {
                    _crowd.Shout(ring == 5 ? 1f : 0.7f);
                }
            }
        }

        protected override void Lose() => End(false, "比賽中斷了", "你倒在場上");

        protected override string Says(List<Vector3> goals)
        {
            if (_open && _shot[His] == 0)
            {
                goals.Add(_butts[His].Middle + Vector3.up * (_butts[His].Radius + 0.3f));
            }

            return $"第 {_round + 1} / {Far.Length} 輪　　{Far[_round]:0} 公尺　　箭剩 {Mathf.Max(0, Shots - _shot[His])} 枝　　第 {Place} 名";
        }

        protected override void Draw(GUIStyle line)
        {
            MenuStyle.Word(new Rect(0f, 78f, MenuStyle.Width, 32f), string.Join("　　", Order().Select(lane => $"{NameOf(lane)} {_points[lane]}")), line, 0.7f);
            if (Time.time < _tellsUntil)
            {
                MenuStyle.Word(new Rect(0f, 114f, MenuStyle.Width, 32f), _tells, line, MenuStyle.Gold);
            }
        }
    }
}
