using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A job that sets out from the square of a place and leads all over its <see cref="Jobs.Country"/>, on foot or in the
    /// saddle. This sees to everything but what it is about: the player at the head of his own, the ground, men and
    /// their mounts, the lines on the screen, and what happens when he falls.
    /// </summary>
    public abstract class Venture : MonoBehaviour
    {
        private const float WatchAfter = 2.5f;
        /// <summary>Whoever has no mount of his own is lent this one.</summary>
        private const string LentMount = "Horse";

        private readonly List<MeleeCombatant> _mates = new List<MeleeCombatant>();
        private readonly List<MeleeCombatant> _enemies = new List<MeleeCombatant>();
        private SettlementScreen _screen;
        private Spectator _spectator;
        private Transform _folk;
        private Fallen _fallen;
        private PlayerInputReader _reader;
        private PlayerCombatInput _hands;
        private GUIStyle _line;
        private float _fellAt;

        protected readonly System.Random Rng = new System.Random();
        protected Country Country { get; private set; }
        protected MeleeCombatant Player { get; private set; }
        protected NavGround Ground { get; private set; }
        protected Host Host { get; private set; }
        /// <summary>Those who go with him, and all who are against him; the fallen too.</summary>
        public IReadOnlyList<MeleeCombatant> Mates => _mates;
        public IReadOnlyList<MeleeCombatant> Enemies => _enemies;
        public int MatesStanding => _mates.Count(IsStanding);
        public int EnemiesStanding => _enemies.Count(IsStanding);
        /// <summary>Everybody is in his place, and it goes on until <see cref="IsOver"/>.</summary>
        public bool IsReady { get; private set; }
        public bool IsOver => _screen != null && _screen.Settlement != null;

        /// <summary>He is still there, and on his feet or in the saddle.</summary>
        protected static bool IsStanding(MeleeCombatant man) => man != null && !man.IsDead;

        // ------------------------------------------------------------------ getting there

        /// <summary>Before anything in the scene starts: where a duel would be fought there is none.</summary>
        internal static void TakeTheField(Job job)
        {
            if (Country.Of(job.Field).Field is DuelField.Colosseum or DuelField.Grassland)
            {
                GamePause.Reset();
                BattleMatch.ClearTheField();
            }
        }

        private IEnumerator Start()
        {
            Job job = Duty.Job;
            Country = Country.Of(job.Field);
            _hands = FindAnyObjectByType<PlayerCombatInput>();
            _reader = _hands.GetComponent<PlayerInputReader>();
            Player = _hands.GetComponent<MeleeCombatant>();
            if (Player.TryGetComponent(out PlayerVitals vitals))
            {
                vitals.AutoRespawn = false;
            }

            Player.Side = Sides.Townsfolk;
            Player.Health.Died += (_, _) => _fellAt = Time.time;
            _screen = gameObject.AddComponent<SettlementScreen>();
            _spectator = gameObject.AddComponent<Spectator>();
            gameObject.AddComponent<Tally>().Keep(Duty.Score, Player, man => man.Side == Sides.Raiders).With(() => job.HasMates && IsReady ? _mates : null);
            Hold(true);
            for (int i = 0; i < 3; i++)
            {
                yield return null; // the place is built
            }

            foreach (TownPatrol round in FindObjectsByType<TownPatrol>())
            {
                if (round.TryGetComponent(out MeleeCombatant rider) && rider.Ride != null)
                {
                    FighterPick.Remove(rider); // those who ride round outside would get there before him
                }
            }

            var city = FindAnyObjectByType<Colosseum>();
            if (city != null)
            {
                city.FinishCity();
                yield return null;
            }

            yield return Country.Learn();
            Ground = NavGround.Current;
            _folk = new GameObject(GetType().Name).transform;
            Host = _folk.gameObject.AddComponent<Host>();
            _fallen = _folk.gameObject.AddComponent<Fallen>();
            SetOut(job);
            yield return Prepare();
            IsReady = true;
            Hold(false);
            Begin();
        }

        /// <summary>He in the middle of the first rank, armed with what he owns; what he rides is his own or lent.</summary>
        private void SetOut(Job job)
        {
            Stock stock = Stock.Found;
            FighterPick own = PlayerCareer.Current.Pick(stock.Soldiers, stock.Weapons, stock.Mounts);
            bool rides = !job.OnFoot;
            Taken.Clear();
            Vector3 home = Country.On(Country.Square), place = BattleGround.Ranks(Ground, home, Ahead, home, 3, rides, new List<Vector3>())[2]; // the middle of the rank
            Taken.Add(place);
            Player.GetComponent<FirstPersonMotor>().Teleport(place + Vector3.up * 0.05f, Quaternion.LookRotation(Ahead).eulerAngles.y);
            PlayerKit.Arm(Player, stock.Weapons, own);
            if (rides)
            {
                stock.Mounts.GiveMount(Player, own.Mount > 0 ? own.Mount : stock.Mounts.Find(LentMount));
            }
        }

        /// <summary>The way they look when they set out.</summary>
        protected Vector3 Ahead => new Vector3(Country.Facing.x, 0f, Country.Facing.y);
        /// <summary>Where somebody stands already.</summary>
        protected List<Vector3> Taken { get; } = new List<Vector3>();

        /// <summary>Places in ranks behind the head of the column, so many metres back.</summary>
        protected List<Vector3> Rank(int count, bool riding, float back)
        {
            Vector3 front = Country.On(Country.Square) - Ahead * back;
            return BattleGround.Ranks(Ground, front, Ahead, Country.On(Country.Square), count, riding, Taken);
        }

        /// <summary>Puts everybody where he belongs.</summary>
        protected abstract IEnumerator Prepare();

        /// <summary>They are all there: off they go.</summary>
        protected virtual void Begin()
        {
        }

        /// <summary>What there is to see to while it goes on; <see cref="End"/> ends it.</summary>
        protected abstract void Look();

        /// <summary>He has fallen, and nobody is left to go on without him.</summary>
        protected abstract void Lose();

        /// <summary>The line above, and the places to go to if there are any.</summary>
        protected abstract string Says(List<Vector3> goals);

        // ------------------------------------------------------------------ men

        /// <summary>One man with his arms, and his mount if he has one, in this squad.</summary>
        protected DuelistBrain Raise(Squad squad, Foe who, Vector3 place, Vector3 facing, string name = null)
        {
            Stock stock = Stock.Found;
            FighterPick pick = who.Pick(stock.Soldiers, stock.Weapons, stock.Mounts);
            MeleeCombatant man = pick.Stand(stock.FighterPrefab, stock.Soldiers, stock.Weapons, _folk, place + Vector3.up * 0.05f, Quaternion.LookRotation(facing), stock.Mounts);
            man.name = name ?? man.name;
            man.Side = squad.Side;
            man.Health.Died += (_, _) => _fallen.Add(man);
            var brain = man.GetComponent<DuelistBrain>();
            brain.Host = Host;
            brain.Seed = Rng.Next(1, int.MaxValue);
            brain.Profile = DuelSettings.Profile(squad.Side == Sides.Raiders ? Duty.Difficulty : DuelSettings.Difficulty);
            brain.ThinkEvery = 0.1f;
            squad.Add(brain);
            brain.enabled = true;
            (squad.Side == Sides.Raiders ? _enemies : _mates).Add(man);
            return brain;
        }

        /// <summary>Whether he can move and strike.</summary>
        protected void Hold(bool held)
        {
            _hands.Suppressed = held;
            _reader.Suppressed = held;
        }

        protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        protected static float Apart(Vector3 a, Vector3 b) => Flat(a - b).magnitude;

        /// <summary>Where a man is: in the saddle, where his mount is.</summary>
        protected static Vector3 PlaceOf(MeleeCombatant man) => man.Ride != null ? man.Ride.transform.position : man.transform.position;

        // ------------------------------------------------------------------ every frame

        private void Update()
        {
            if (!IsReady || IsOver)
            {
                return;
            }

            Look();
            if (IsOver || !Player.IsDead)
            {
                return;
            }

            if (!Duty.Job.HasMates || MatesStanding == 0)
            {
                Lose();
            }
            else if (!_spectator.enabled && Time.time >= _fellAt + WatchAfter)
            {
                _spectator.Watch(() => _mates, Player.transform.position, () => _screen.IsShown);
            }
        }

        /// <summary>It is decided, and he is paid.</summary>
        protected void End(bool won, string title, string says) => _screen.Show(Settlement.Of(won, !Player.IsDead, title, says));

        /// <summary>More on the screen than the line above.</summary>
        protected virtual void Draw(GUIStyle line)
        {
        }

        private readonly List<Vector3> _goals = new List<Vector3>();

        private void OnGUI()
        {
            if (IsOver || GamePause.IsPaused || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            _line ??= new GUIStyle(MenuStyle.Row) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
            var above = new Rect(0f, 40f, MenuStyle.Width, 36f);
            if (!IsReady)
            {
                MenuStyle.Word(above, "正在集合……", _line, 0.85f);
                return;
            }

            _goals.Clear();
            MenuStyle.Word(above, Says(_goals), _line, 0.85f);
            if (_spectator.enabled)
            {
                MenuStyle.Word(new Rect(0f, MenuStyle.Height - 80f, MenuStyle.Width, 36f), "你倒下了，正在看同伴作戰　　A、D 換人", _line, 0.7f);
                return;
            }

            foreach (Vector3 goal in _goals)
            {
                Waymark.Draw(goal, Player.transform.position, _line);
            }

            Draw(_line);
        }
    }
}
