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
using MedievalCombat.Raids;
using UnityEngine;
using UnityEngine.SceneManagement;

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
        private Fallen _fallen;
        private PlayerInputReader _reader;
        private PlayerCombatInput _hands;
        private GUIStyle _line;
        private float _fellAt, _tellsUntil;
        private string _tells;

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
        /// <summary>All who take part have come; some may do so after it has begun.</summary>
        public virtual bool IsRaised => true;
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
            gameObject.AddComponent<Tally>().Keep(Duty.Score, Player, man => man.Side == Sides.Raiders).With(() => job.HasMates && IsReady && IsRaised ? _mates : null);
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
            GameObject folk = new GameObject(GetType().Name);
            SceneManager.MoveGameObjectToScene(folk, gameObject.scene); // they go when the place goes
            Host = folk.AddComponent<Host>();
            _fallen = folk.AddComponent<Fallen>();
            SetOut(job);
            yield return Prepare();
            IsReady = true;
            if (TellsSides)
            {
                AllegianceLight.OnAll(gameObject, Player, Stock.Found.Soldiers.AllegianceLight).EnemiesOnly = HasRivals;
            }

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
                stock.Mounts.GiveMount(Player, own.Mount > 0 && OnHisOwnMount ? own.Mount : stock.Mounts.Find(LentMount));
            }
        }

        /// <summary>He rides what he owns, if he owns something. No: everybody rides the same.</summary>
        protected virtual bool OnHisOwnMount => true;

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

        /// <summary>It is a fight of many: his own and the others glow, each in the colour of their side (<see cref="AllegianceLight"/>).</summary>
        protected virtual bool TellsSides => false;

        /// <summary>Those on his side run against him, so they do not glow as his own.</summary>
        protected virtual bool HasRivals => false;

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

        /// <summary>Those he has hired, close behind him in a squad of their own; null: nobody.</summary>
        /// <param name="facing">The way they look; null: as all do who set out.</param>
        /// <param name="hides">They are his to order about, and this tells when there is nothing to be seen of that; null: they have no orders yet.</param>
        protected Company JoinsHim(Vector3? facing = null, System.Func<bool> hides = null)
        {
            Company hired = Company.Muster(Host, Ground, Player, !Duty.Job.OnFoot, facing ?? Ahead, Taken, _fallen, Rng, hides);
            if (hired != null)
            {
                _mates.AddRange(hired.Men);
            }

            return hired;
        }

        /// <summary>One man with his arms, and his mount if he has one, in this squad.</summary>
        protected DuelistBrain Raise(Squad squad, Foe who, Vector3 place, Vector3 facing, string name = null)
        {
            DuelistBrain brain = Recruit.Stand(who, name, Host, squad, place, facing, _fallen, Rng);
            (squad.Side == Sides.Raiders ? _enemies : _mates).Add(brain.Self);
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

        /// <summary>A line under the first one, for so long (s).</summary>
        protected void Tell(string what, float seconds) => (_tells, _tellsUntil) = (what, Time.time + seconds);

        /// <summary>More on the screen than the line above.</summary>
        protected virtual void Draw(GUIStyle line)
        {
            if (Time.time < _tellsUntil)
            {
                MenuStyle.Word(new Rect(0f, 78f, MenuStyle.Width, 32f), _tells, line, 0.75f);
            }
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
