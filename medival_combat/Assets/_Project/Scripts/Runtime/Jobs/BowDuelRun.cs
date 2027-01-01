using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
using MedievalCombat.Modes;
using UnityEngine;
using UnityEngine.AI;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Two with bows and nothing else, a rope between them that neither may cross, and a few screens of boards on either
    /// side to stand behind. Who falls first has lost. Several opponents, one after the other, each a better shot.
    /// </summary>
    public sealed class BowDuelRun : Venture
    {
        /// <summary>Each starts so far from the rope, and may go so far back from it and to either side (m).</summary>
        private const float From = 20f, Back = 42f, Aside = 20f;
        /// <summary>A screen: how wide and how tall. One has to step out from behind it to shoot.</summary>
        private const float ScreenWide = 1.7f, ScreenTall = 1.85f;
        /// <summary>He may be out of bounds so long (s).</summary>
        private const float OutFor = 3f, CountsFrom = 3f;
        private const string Bow = "W_Bow";

        /// <summary>Where the screens stand on one side: to the right, and back from the rope; the other side has them the other way round.</summary>
        private static readonly Vector2[] Screens = { new Vector2(-7f, 13f), new Vector2(5.5f, 17f), new Vector2(-1.5f, 23f), new Vector2(9f, 27f), new Vector2(-10f, 29f) };

        public sealed class Archer
        {
            public string Name, Look, Bow;
            public DuelDifficulty Skill;
            /// <summary>He stays behind a screen so long, and beside it (s).</summary>
            public Vector2 Hides, Shows;
        }

        public static readonly Archer[] Archers =
        {
            new Archer { Name = "森林裡的獵人", Look = "Soldier_Bandit", Bow = "W_HuntingBow", Skill = DuelDifficulty.Easy, Hides = new Vector2(1.5f, 3f), Shows = new Vector2(6f, 9f) },
            new Archer { Name = "維京船上的弓手", Look = "Soldier_VikingInfantry", Bow = "W_HuntingBow", Skill = DuelDifficulty.Normal, Hides = new Vector2(1.5f, 3.5f), Shows = new Vector2(5f, 8f) },
            new Archer { Name = "羅馬神射手", Look = "Soldier_RomanSoldierA", Bow = "W_Bow", Skill = DuelDifficulty.Normal, Hides = new Vector2(1f, 3f), Shows = new Vector2(4f, 6.5f) },
            new Archer { Name = "沒有影子的人", Look = "Soldier_ShadowWarden", Bow = "W_Bow", Skill = DuelDifficulty.Hard, Hides = new Vector2(1f, 2.5f), Shows = new Vector2(3.5f, 5.5f) },
        };

        private Onlookers _crowd;
        private DuelistBrain _him;
        private Squad _his;
        private int _round, _screen;
        private bool _shoots, _hides;
        private float _startsAt = float.PositiveInfinity, _movesAt, _outSince = float.PositiveInfinity, _tellsUntil;
        private string _tells = string.Empty;

        /// <summary>Which opponent this is, from 0.</summary>
        public int Round => _round;
        public MeleeCombatant Opponent => _him != null ? _him.Self : null;
        /// <summary>The gong has gone, and both are on their feet.</summary>
        public bool IsShooting => _shoots;

        public static IEnumerable<Foe> Each() => Archers.Select(one => new Foe(one.Look, one.Bow));

        // ------------------------------------------------------------------ the place

        /// <summary>A place on the field: so far to the right of its middle as the player looks, and beyond the rope (m).</summary>
        private Vector3 At(float right, float beyond)
        {
            Vector2 side = new Vector2(Country.Facing.y, -Country.Facing.x);
            return Country.On(Country.Square + Country.Facing * beyond + side * right);
        }

        /// <summary>Behind this screen of his, or beside it.</summary>
        private Vector3 Of(int screen, float right, float back) => At(-Screens[screen].x + right, Screens[screen].y + back);

        protected override IEnumerator Prepare()
        {
            Stock stock = Stock.Found;
            BuildRope(stock.Materials);
            foreach (Vector2 screen in Screens)
            {
                BuildScreen(At(screen.x, -screen.y), Ahead, stock.Materials.Wood);
                BuildScreen(At(-screen.x, screen.y), -Ahead, stock.Materials.Wood);
            }

            _crowd = gameObject.AddComponent<Onlookers>();
            string[] looks = Bouts.MenOf(Country.Town);
            _crowd.Line(Ground, At(0f, -24f), At(0f, 24f), Aside + 5f, 4.5f, stock.Soldiers, looks.Select(stock.Soldiers.Find).ToArray(), stock.Materials.Shadow);
            Lend(Player, stock, endless: true);
            yield return null;
        }

        /// <summary>A bow and nothing else.</summary>
        internal static void Lend(MeleeCombatant player, Stock stock, bool endless)
        {
            WeaponDefinition bow = stock.Weapons.Get(stock.Weapons.Find(Bow));
            player.SetShield(null);
            player.Equip(bow);
            player.GetComponent<PlayerCombatInput>().Loadout = new[] { bow };
            player.Arrows = endless ? Quiver.WithoutEnd() : new Quiver(new int[ArrowRules.Kinds]);
        }

        private void BuildRope(PropMaterials materials)
        {
            const float piece = 4f, high = 0.5f;
            var wood = new MeshBuilder { Vary = new System.Random(2), Spread = 0.1f };
            var rope = new MeshBuilder { Vary = new System.Random(3), Spread = 0.05f, Tint = new Color(0.9f, 0.82f, 0.62f) };
            for (float x = -Aside; x <= Aside; x += piece)
            {
                Vector3 foot = At(x, 0f);
                wood.Cylinder(foot + Vector3.down * 0.3f, Vector3.up, 0.05f, 0.04f, high + 0.36f, 7);
                if (x < Aside)
                {
                    Vector3 from = foot + Vector3.up * high, to = At(x + piece, 0f) + Vector3.up * high, middle = (from + to) * 0.5f + Vector3.down * 0.08f;
                    rope.Cylinder(from, middle - from, 0.018f, 0.018f, (middle - from).magnitude, 6);
                    rope.Cylinder(middle, to - middle, 0.018f, 0.018f, (to - middle).magnitude, 6);
                }
            }

            Props.Piece(transform, "Stakes", wood, materials.Wood);
            Props.Piece(transform, "Rope", rope, materials.Cloth);
        }

        private void BuildScreen(Vector3 foot, Vector3 facing, Material material)
        {
            var wood = new MeshBuilder { Vary = new System.Random((int)(foot.x * 10f)), Spread = 0.14f };
            const int boards = 7;
            for (int i = 0; i < boards; i++)
            {
                wood.Box(new Vector3(0f, (i + 0.5f) * ScreenTall / boards, 0f), new Vector3(ScreenWide, ScreenTall / boards - 0.015f, 0.05f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                wood.Box(new Vector3(s * (ScreenWide * 0.5f - 0.12f), ScreenTall * 0.5f - 0.15f, -0.07f), new Vector3(0.1f, ScreenTall + 0.4f, 0.1f));
                Vector3 low = new Vector3(s * (ScreenWide * 0.5f - 0.12f), -0.1f, -0.75f), high = new Vector3(low.x, ScreenTall * 0.75f, -0.1f);
                wood.Box((low + high) * 0.5f, new Vector3(0.08f, 0.08f, (high - low).magnitude), Quaternion.LookRotation(high - low));
            }

            GameObject screen = Props.Piece(transform, "Screen", wood, material);
            screen.transform.SetPositionAndRotation(foot, Quaternion.LookRotation(facing));
            Props.Solid(screen, new Vector3(0f, ScreenTall * 0.5f - 0.1f, 0f), new Vector3(ScreenWide, ScreenTall + 0.2f, 0.12f), SurfaceKind.Wood);
            var obstacle = screen.AddComponent<NavMeshObstacle>();
            obstacle.center = new Vector3(0f, 0.9f, -0.1f);
            obstacle.size = new Vector3(ScreenWide, 1.9f, 0.3f);
            obstacle.carving = true;
        }

        // ------------------------------------------------------------------ one after the other

        protected override void Begin() => StartCoroutine(Duel());

        private IEnumerator Duel()
        {
            for (_round = 0; _round < Archers.Length; _round++)
            {
                yield return Meet(Archers[_round]);
                while (IsStanding(Opponent))
                {
                    if (IsOver)
                    {
                        yield break;
                    }

                    yield return null;
                }

                _shoots = false;
                _crowd.Shout(1f);
                Tell($"{Archers[_round].Name}倒下了！", 4f);
                yield return new WaitForSeconds(1.5f); // his last arrow may still be in the air
                if (Player.IsDead || IsOver)
                {
                    yield break;
                }

                yield return new WaitForSeconds(2f);
            }

            Duty.Score.Share = 1f;
            PlayerCareer.Current.Beat(Archers.Select(one => one.Look));
            End(true, "弓箭對決冠軍", "場邊的人去撿你的箭，說要留作紀念");
        }

        /// <summary>The next one comes. The player is bound up, and both are at their places.</summary>
        private IEnumerator Meet(Archer archer)
        {
            bool done = false;
            while (Blink.IsBusy)
            {
                yield return null;
            }

            Blink.Over(() =>
            {
                if (_him != null)
                {
                    FighterPick.Remove(_him.Self);
                }

                Player.Health.Mend(Player.Health.Max);
                Vector3 mine = At(0f, -From);
                Player.GetComponent<Characters.FirstPersonMotor>().Teleport(mine + Vector3.up * 0.05f, Quaternion.LookRotation(Ahead).eulerAngles.y);
                _his = Host.Raise(Sides.Raiders);
                _his.HoldsFire = true;
                _screen = Rng.Next(Screens.Length);
                _him = Raise(_his, new Foe(archer.Look, archer.Bow), Near(Of(_screen, 0f, 1f)), -Ahead, archer.Name);
                _him.Profile = DuelSettings.Profile(archer.Skill);
                _him.Hold(new Station { Place = _him.transform.position, Facing = -Ahead, Rooted = true, Only = _ => true });
                _hides = true;
                done = true;
            });
            while (!done)
            {
                yield return null;
            }

            Hold(true);
            Tell($"第 {_round + 1} 場：{archer.Name}", 6f);
            _startsAt = Time.time + CountsFrom;
            var gong = new FightSignals();
            while (Time.time < _startsAt)
            {
                gong.CountDown(_startsAt - Time.time, PlaceOf(Player));
                yield return null;
            }

            gong.CountDown(0f, PlaceOf(Player));
            Hold(false);
            _his.HoldsFire = false;
            _movesAt = Time.time + 1f;
            (_shoots, _outSince) = (true, float.PositiveInfinity);
        }

        private Vector3 Near(Vector3 place) => Ground.TryPlace(place, false, out Vector3 on, 2f) ? on : place;

        private float Range(Vector2 between) => Mathf.Lerp(between.x, between.y, (float)Rng.NextDouble());

        private void Tell(string what, float seconds) => (_tells, _tellsUntil) = (what, Time.time + seconds);

        protected override void Look()
        {
            if (!_shoots || !IsStanding(Opponent))
            {
                return;
            }

            KeepOut();
            if (Time.time < _movesAt)
            {
                return;
            }

            // From behind one screen to beside it, and then to the next.
            Archer archer = Archers[_round];
            _hides = !_hides;
            if (_hides)
            {
                _screen = (_screen + Rng.Next(1, Screens.Length)) % Screens.Length;
            }

            _movesAt = Time.time + Range(_hides ? archer.Hides : archer.Shows) + (_hides ? 2f : 0f); // he has to get there first
            float side = Rng.Next(2) == 0 ? -1f : 1f;
            _him.Station.Place = Near(_hides ? Of(_screen, 0f, 1f) : Of(_screen, side * (ScreenWide * 0.5f + 0.75f), 0.6f));
        }

        /// <summary>He may not cross the rope, nor leave the field.</summary>
        private void KeepOut()
        {
            Vector3 off = PlaceOf(Player) - At(0f, 0f);
            float beyond = Vector3.Dot(off, Ahead), right = Vector3.Dot(off, CartWay.Right(Ahead));
            if (Player.IsDead || (beyond < 0f && beyond > -Back && Mathf.Abs(right) < Aside + 3f))
            {
                _outSince = float.PositiveInfinity;
                return;
            }

            _outSince = Mathf.Min(_outSince, Time.time);
            float left = _outSince + OutFor - Time.time;
            Tell($"{(beyond >= 0f ? "不能越過繩子" : "你離開場地了")}，退回去！　{Mathf.CeilToInt(Mathf.Max(0f, left))}", 0.3f);
            if (left <= 0f)
            {
                Finish(beyond >= 0f ? "你越過了繩子，被判輸" : "你離開了場地，被判輸");
            }
        }

        protected override void Lose() => Finish("你倒下了");

        private void Finish(string how)
        {
            _shoots = false;
            Duty.Score.Share = (float)_round / Archers.Length;
            End(false, $"輸給{Archers[Mathf.Min(_round, Archers.Length - 1)].Name}", how + (_round > 0 ? $"。你贏了 {_round} 個人，照人數給錢" : "。至少贏一個人才有獎金"));
        }

        protected override string Says(List<Vector3> goals) =>
            _him == null ? "弓箭對決" : $"第 {Mathf.Min(_round + 1, Archers.Length)} / {Archers.Length} 場　　{Archers[Mathf.Min(_round, Archers.Length - 1)].Name}";

        protected override void Draw(GUIStyle line)
        {
            if (Time.time < _tellsUntil)
            {
                MenuStyle.Word(new Rect(0f, 78f, MenuStyle.Width, 32f), _tells, line, MenuStyle.Gold);
            }

            if (!_shoots && Time.time < _startsAt && !Blink.IsBusy && !float.IsPositiveInfinity(_startsAt))
            {
                MenuStyle.Word(new Rect(0f, MenuStyle.Height * 0.3f, MenuStyle.Width, 60f), Mathf.CeilToInt(_startsAt - Time.time).ToString(), line, MenuStyle.Gold);
                MenuStyle.Word(new Rect(0f, MenuStyle.Height - 80f, MenuStyle.Width, 36f), "先倒下的人輸。可以躲在木板後面，不能越過繩子", line, 0.7f);
            }
        }
    }
}
