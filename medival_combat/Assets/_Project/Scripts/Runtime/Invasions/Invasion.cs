using System;
using System.Collections;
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
using MedievalCombat.Sieges;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The Germans ride into the Roman city by all five gates, and nothing stops them for good: whoever falls is
    /// made up for from outside. What counts is how long the player holds, and how many senators live meanwhile. It takes the place of the duel in the
    /// arena's scene: <see cref="Prepare"/> before that is loaded.
    /// Drawing up → the horn → fighting → over, when the player falls or the last senator.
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
        private float _since, _held;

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
        /// <summary>How long he has held out since they came (s); it stops when he falls.</summary>
        public float Held => Current == State.Fighting ? SinceState : _held;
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
            GamePause.Reset();
            BattleMatch.ClearTheField();
            _host = gameObject.AddComponent<Host>();
            _horde = gameObject.AddComponent<Horde>();
            _garrison = gameObject.AddComponent<Garrison>();
            _senators = gameObject.AddComponent<Senators>();
            gameObject.AddComponent<InvasionHud>();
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
                vitals.AutoRespawn = false;
            }

            yield return null; // the arena has been built
            var city = FindAnyObjectByType<Colosseum>();
            city.FinishCity();
            PlacePlayer();
            PropMaterials props = city.Stuff;
            BandagePlace.BuildAll(transform, _player, props);
            GateRope.HangAll(transform, _horde, _player, props);
            var smoke = gameObject.AddComponent<LostPlaces>().Take(city);
            _garrison.LostOne += held => smoke.Burn(held.Place);
            _garrison.TookBack += held => smoke.PutOut(held.Place);
            yield return null;
            yield return NavGround.Prepare(InvasionRoads.Ground, grain: 0.19f, ducking: true);
            var thrift = gameObject.AddComponent<Thrift>();
            var levy = new Levy(_plan, NavGround.Current, _host, _player, thrift, gameObject.AddComponent<AllegianceLight>().Take(_plan.Soldiers.AllegianceLight), gameObject.AddComponent<Fallen>());
            if (_plan.Defended)
            {
                Citizens citizens = gameObject.AddComponent<Citizens>().Take(levy, city);
                yield return _garrison.DrawUp(levy, _horde, citizens);
                yield return _senators.Hide(levy, citizens, this);
                _senators.AllDied += Finish;
            }

            yield return _horde.DrawUp(levy, _senators.Refuges, gameObject.AddComponent<GermanDress>().Take(props));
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
                _plan.Mounts.GiveMount(_player, _plan.Player.Mount); // anywhere else it would only stand in the way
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
            if (Current == State.Horn && (SinceState >= _plan.Warning || _horde.IsRousedBy(_player)))
            {
                Enter(State.Fighting);
                _horde.Charge();
            }
        }

        private void OnPlayerDied(Health health, HitInfo hit) => Finish();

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

            _held = Held;
            _senators.Credit(_held);
            Enter(State.Over);
            if (_pauseMenu != null)
            {
                _pauseMenu.Allowed = false;
            }

            _garrison.Leave();
            if (!_player.IsDead)
            {
                _horde.Leave();
            }

            Decided?.Invoke();
        }

        private FrameReadout.Heads Count() => new FrameReadout.Heads
        {
            Place = "Invasion", Mine = _garrison.Raised + 1, Theirs = _plan.Riders, MineLeft = _garrison.Standing + (_player.IsDead ? 0 : 1), TheirsLeft = _horde.Standing, Civilians = _senators.Refuges.Sum(r => r.Quota), CiviliansLeft = _senators.Left, Over = Current == State.Over,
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
                NavGround.Clear();
            }
        }
    }
}
