using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using MedievalCombat.Sieges;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The Germans come into the Roman city by all its gates and over the wall beside them. Whoever falls stays where he is, on both sides
    /// and the player too: he watches the others until it is over. What counts is whether the city is held, how long, and how many senators live.
    /// (With <see cref="InvasionPlan.MadeUp"/> others come for the fallen, and he comes out of the arena again.) It takes the place of the duel in the
    /// arena's scene: <see cref="Prepare"/> before that is loaded.
    /// Drawing up → the horn → fighting → over: when the last German falls the city is held, when the last senator does it is lost; or the player gives up.
    /// </summary>
    [DefaultExecutionOrder(-30)] // before the squads
    public sealed class Invasion : MonoBehaviour
    {
        public enum State
        {
            DrawingUp,
            Horn,
            Fighting,
            Over,
        }

        private static InvasionPlan _next;

        private InvasionPlan _plan;
        private Host _host;
        private Horde _horde;
        private Garrison _garrison;
        private Senators _senators;
        private MeleeCombatant _player;
        private PlayerCombatInput _combatInput;
        private PlayerInputReader _reader;
        private PauseMenu _pauseMenu;
        private TrainingLook _look;
        private Spectator _spectator;
        private Mount _mount;
        private float _since, _held;
        /// <summary>When the player is on his feet again, and when he begins to watch the others.</summary>
        private float _returnsAt = float.PositiveInfinity, _watchesFrom = float.PositiveInfinity;
        private const float WatchesAfter = 3f;
        private float _fellAt = float.NegativeInfinity;
        /// <summary>How long the player has been lying there (s), if he does.</summary>
        public float SinceHeFell => Time.time - _fellAt;

        /// <summary>The invasion that goes on in this scene; null where there is none.</summary>
        public static Invasion Active { get; private set; }

        public State Current { get; private set; } = State.DrawingUp;
        public InvasionPlan Plan => _plan;
        public MeleeCombatant Player => _player;
        public Horde Horde => _horde;
        public Garrison Garrison => _garrison;
        public Senators Senators => _senators;
        public Host Host => _host;
        public float SinceState => Time.time - _since;
        /// <summary>How long the city has held out since they came (s); it stops when it is over.</summary>
        public float Held => Current == State.Fighting ? SinceState : _held;
        /// <summary>None of the Germans is left to fight on, and senators are.</summary>
        public bool IsWon { get; private set; }
        /// <summary>The player lies there and will come out of the arena again; how much longer that takes (s).</summary>
        public bool IsAwaited => !float.IsPositiveInfinity(_returnsAt);
        /// <summary>Meanwhile he watches the others.</summary>
        public bool IsWatching => _spectator.enabled;
        public float ReturnsIn => Mathf.Max(0f, _returnsAt - Time.time);
        /// <summary>Raised once, when it is over.</summary>
        public event Action Decided;

        // ------------------------------------------------------------------ getting there

        /// <summary>The arena's scene, when it is loaded next, is the city on the day the Germans come. Null: not after all.</summary>
        public static void Prepare(InvasionPlan plan)
        {
            _next = plan;
            Colosseum.OpensRoadsIn = plan != null ? InvasionPlan.Scene : null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad()
        {
            _next = null;
            Active = null;
            Colosseum.OpensRoadsIn = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        /// <summary>After the Awake of what is in the scene and before its Start.</summary>
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            InvasionPlan plan = _next;
            _next = null;
            Colosseum.OpensRoadsIn = null;
            if (plan == null || scene.name != InvasionPlan.Scene)
            {
                return; // he went somewhere else after all
            }

            var go = new GameObject("Invasion");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<Invasion>().Take(plan);
        }

        private void Take(InvasionPlan plan)
        {
            Active = this;
            _plan = plan;
            Mount.MeetsOnlyFighters = true;
            GamePause.Reset();
            Morale.Reset();
            BattleMatch.ClearTheField();
            _host = gameObject.AddComponent<Host>();
            _horde = gameObject.AddComponent<Horde>();
            _garrison = gameObject.AddComponent<Garrison>();
            _senators = gameObject.AddComponent<Senators>();
            gameObject.AddComponent<InvasionHud>();
            _spectator = gameObject.AddComponent<Spectator>();
            _combatInput = FindAnyObjectByType<PlayerCombatInput>();
            _player = _combatInput.GetComponent<MeleeCombatant>();
            _reader = _combatInput.GetComponent<PlayerInputReader>();
            _pauseMenu = FindAnyObjectByType<PauseMenu>();
            plan.Soldiers.Dress(_player, plan.Player.Look);
            HoldPlayer(true);
        }

        private IEnumerator Start()
        {
            if (_player.TryGetComponent(out PlayerVitals vitals))
            {
                vitals.AutoRespawn = false; // where he comes back is only known then
            }

            yield return null; // the arena has been built
            var city = FindAnyObjectByType<Colosseum>();
            city.FinishCity();
            _player.GetComponent<FirstPersonMotor>().StepAt = city.StepAt;
            PlacePlayer();
            PropMaterials props = city.Stuff;
            BandagePlace.BuildAll(transform, _player, props);
            var doors = new List<CityDoors>();
            for (int gate = 0; gate < InvasionRoads.Gates; gate++)
            {
                doors.Add(CityDoors.Hang(gate, transform, props));
            }

            List<FallingGate> gratings = GateRope.HangAll(transform, _horde, _player, props, doors);
            var smoke = gameObject.AddComponent<LostPlaces>().Take(city);
            _garrison.LostOne += held => smoke.Burn(held.Place);
            _garrison.TookBack += held => smoke.PutOut(held.Place);
            yield return null;
            yield return NavGround.Prepare(InvasionRoads.Ground, grain: 0.19f, ducking: true, onFoot: city.SeatSlopes);
            var thrift = gameObject.AddComponent<Thrift>();
            var levy = new Levy(_plan, NavGround.Current, _host, _player, thrift, gameObject.AddComponent<AllegianceLight>().Take(_plan.Soldiers.AllegianceLight, _player), gameObject.AddComponent<Fallen>(), city);
            if (_plan.Defended)
            {
                Citizens citizens = gameObject.AddComponent<Citizens>().Take(levy, city);
                yield return _garrison.DrawUp(levy, _horde, citizens);
                yield return _senators.Hide(levy, citizens, this);
                _senators.AllDied += Finish;
            }

            yield return _horde.DrawUp(levy, _senators.Refuges, gratings, doors, gameObject.AddComponent<GermanDress>().Take(props), props);
            _horde.ChiefFell += TakeHeart;
            _player.Health.Died += OnPlayerDied;
            gameObject.AddComponent<FrameReadout>().Watch(Count, thrift);
            HoldPlayer(false);
            _look = gameObject.AddComponent<TrainingLook>();
            Enter(State.Horn);
            _garrison.Rouse();
            _senators.Rouse();
            foreach (Vector3 far in _horde.Roads)
            {
                SiegeSounds.Play(SoundId.Horn, far, 1f, CueTuning.HornOfTheirs, matters: true);
            }
        }

        private void PlacePlayer()
        {
            Post post = _plan.Post;
            _player.GetComponent<FirstPersonMotor>().Teleport(post.Place + Vector3.up * 0.05f, Quaternion.LookRotation(post.Facing).eulerAngles.y);
            _player.Side = Sides.First;
            PlayerKit.Arm(_player, _plan.Weapons, _plan.Player);
            if (post.IsGate && _plan.Player.Mount > 0)
            {
                _mount = _plan.Mounts.GiveMount(_player, _plan.Player.Mount); // anywhere else it would only stand in the way
            }
        }

        // ------------------------------------------------------------------ the fight

        private void Enter(State state)
        {
            Current = state;
            _since = Time.time;
        }

        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Squads);
            if (Current == State.Horn && (SinceState >= _plan.Warning || _horde.IsRousedBy(_player)))
            {
                Enter(State.Fighting);
                _horde.Charge();
                _garrison.LetFly();
            }

            if (Time.time >= _watchesFrom)
            {
                _watchesFrom = float.PositiveInfinity;
                if (Comrades().Count > 0)
                {
                    _spectator.Watch(Comrades, _player.transform.position, () => Current == State.Over);
                }
            }

            if (Time.time >= _returnsAt)
            {
                ComeBack();
            }

            if (Current == State.Fighting && _horde.IsBeaten)
            {
                IsWon = true;
                Finish();
            }
        }

        // ------------------------------------------------------------------ a chief of theirs falls

        /// <summary>The Germans fight on, but for a while the defenders have the upper hand: all of them are faster and strike harder, and the picked men go out too.</summary>
        private void TakeHeart()
        {
            if (Current == State.Over)
            {
                return;
            }

            Morale.Raise(Sides.First, _plan.Heartened);
            _garrison.Sally(_plan.Heartened);
            StartCoroutine(Cheer());
        }

        /// <summary>A horn from the arena, a roar from there, and then those who stand near him.</summary>
        private IEnumerator Cheer()
        {
            const float near = 45f, apart = 0.3f, afterTheHorn = 0.8f;
            const int voices = 4;
            Vector3 him = _spectator.enabled && _spectator.Watched != null ? _spectator.Watched.transform.position : _player.transform.position, there = new Vector3(-him.x, 0f, -him.z).normalized; // the arena is in the middle
            SiegeSounds.Play(SoundId.Horn, Vector3.up * 25f, 1f, CueTuning.HornOfOurs, matters: true);
            yield return new WaitForSeconds(afterTheHorn);
            SiegeSounds.Play(SoundId.MobRoar, him + Vector3.up * 2f + there * 8f, 0.9f, CueTuning.Cheer, matters: true);
            foreach (MeleeCombatant one in _garrison.Men.Where(m => m != null && !m.IsDead && (m.transform.position - him).sqrMagnitude < near * near)
                .OrderBy(m => (m.transform.position - him).sqrMagnitude).Take(voices).ToList())
            {
                yield return new WaitForSeconds(apart);
                if (one != null && !one.IsDead)
                {
                    SiegeSounds.Play(SoundId.Shout, one.transform.position + Vector3.up * 1.7f, 1f, CueTuning.Cheer);
                }
            }
        }

        // ------------------------------------------------------------------ he falls, and comes back

        private void OnPlayerDied(Health health, HitInfo hit)
        {
            if (Current == State.Over)
            {
                return;
            }

            (_returnsAt, _watchesFrom) = (_plan.MadeUp ? Time.time + Reinforcements.ReadyAfter : float.PositiveInfinity, Time.time + WatchesAfter);
            _fellAt = Time.time;
            _look.Held = true;
            _senators.LoseLeader();
            if (!_plan.MadeUp && _plan.Defended)
            {
                _garrison.LoseLeader();
            }
        }

        /// <summary>Whom he may watch: his own squad, when nobody is left of it all others who hold the city, and in the end the senators.</summary>
        private IReadOnlyList<MeleeCombatant> Comrades()
        {
            List<MeleeCombatant> his = Alive(_garrison.His);
            if (his.Count == 0)
            {
                his = _garrison.Fighters.ToList();
            }

            return his.Count > 0 ? his : _senators.Refuges.SelectMany(r => Alive(r.Senators)).ToList();
        }

        private static List<MeleeCombatant> Alive(Squad squad) =>
            squad == null ? new List<MeleeCombatant>() : squad.Members.Where(m => m != null && !m.Self.IsDead).Select(m => m.Self).ToList();

        /// <summary>He stands in one of the gates round the sand, whole again and with what he had in his hands; who holds a gate of the city gets another horse.</summary>
        private void ComeBack()
        {
            (_returnsAt, _watchesFrom) = (float.PositiveInfinity, float.PositiveInfinity);
            bool rides = _plan.Post.IsGate && _plan.Player.Mount > 0;
            (Vector3 at, Vector3 inward) = Colosseum.Passages().Select(p => (at: p.at + p.inward * (rides ? OutOfTheGate : 0f), p.inward))
                .OrderBy(p => Crowded(p.at, rides ? 4f : 2.5f)).First();
            Vector3 place = NavGround.Current.TryPlace(at, rides, out Vector3 found, 2f) ? found : at;
            if (_spectator.enabled)
            {
                _spectator.Stop();
            }

            var vitals = _player.GetComponent<PlayerVitals>();
            vitals.WakeAt(place + Vector3.up * 0.05f, Quaternion.LookRotation(inward).eulerAngles.y);
            vitals.Respawn();
            _look.Held = false;
            if (rides)
            {
                if (_mount != null && !_mount.IsDead && _mount.Rider == null)
                {
                    Destroy(_mount.gameObject);
                }

                _mount = _plan.Mounts.GiveMount(_player, _plan.Player.Mount);
            }
        }

        /// <summary>On horseback he starts this far before the gate, on the sand (m).</summary>
        private const float OutOfTheGate = 4f;

        /// <summary>Enemies who would be upon him at once count most, and then who stands in the way, so near (m).</summary>
        private int Crowded(Vector3 at, float inTheWay)
        {
            const float upon = 12f;
            int crowded = _horde.Near(at, upon) * 100;
            foreach (MeleeCombatant one in _garrison.Men)
            {
                crowded += one != null && !one.IsDead && (one.transform.position - at).sqrMagnitude < inTheWay * inTheWay ? 1 : 0;
            }

            return crowded;
        }

        // ------------------------------------------------------------------ over

        /// <summary>He has had enough, and is paid for as long as he has held out.</summary>
        public void GiveUp()
        {
            if (Current == State.Horn || Current == State.Fighting)
            {
                Finish();
            }
        }

        private void Finish()
        {
            if (Current == State.Over)
            {
                return;
            }

            if (_look != null)
            {
                _look.Held = true;
            }

            (_returnsAt, _watchesFrom) = (float.PositiveInfinity, float.PositiveInfinity);
            _held = Held;
            _senators.Credit(_held);
            Enter(State.Over);
            if (_pauseMenu != null)
            {
                _pauseMenu.Allowed = false;
            }

            _garrison.Leave();
            if (_senators.Left == 0)
            {
                _horde.Leave();
            }
            else
            {
                _player.Side = Sides.Townsfolk; // he goes: nobody looks for him any more while he reads what he is paid
            }

            Decided?.Invoke();
        }

        private FrameReadout.Heads Count() => new FrameReadout.Heads
        {
            Place = "Invasion", Mine = _garrison.Raised + 1, Theirs = _plan.All, MineLeft = _garrison.Standing + (_player.IsDead ? 0 : 1), TheirsLeft = _horde.Standing, Civilians = _senators.Refuges.Sum(r => r.Quota), CiviliansLeft = _senators.Left, Over = Current == State.Over, Stuck = _horde.Stuck,
        };

        private void HoldPlayer(bool held)
        {
            _combatInput.Suppressed = held;
            _reader.Suppressed = held;
        }

        private void OnDestroy()
        {
            if (Active == this)
            {
                Active = null;
                Mount.MeetsOnlyFighters = false;
                NavGround.Clear();
                Morale.Reset();
            }
        }
    }
}
