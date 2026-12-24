using System;
using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using MedievalCombat.Sieges;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// A battle of two sides, the player among the men of the first, until one side has nobody left
    /// standing. It is fought in the scenes that are there already: <see cref="Prepare"/> before one is
    /// loaded, and this takes the place of the duel (or of the walk about town) in it.
    /// Drawing up → countdown → fight → decided. Who falls stays down; when the player does, he watches
    /// his comrades (<see cref="Spectator"/>) until it is decided.
    /// </summary>
    [DefaultExecutionOrder(-30)] // before the squads
    public sealed class BattleMatch : MonoBehaviour
    {
        public enum State
        {
            DrawingUp,
            Countdown,
            Fighting,
            Over,
        }

        private const float CountdownSeconds = 3f, ResultDelay = 2f, ReadSeconds = 0.4f;
        /// <summary>From his death until he sees through others' eyes (s).</summary>
        private const float WatchAfter = 2.5f;
        /// <summary>Men put on the field in one frame.</summary>
        private const int PerFrame = 6;

        private static BattlePlan _next;

        private readonly List<MeleeCombatant>[] _men = { new List<MeleeCombatant>(), new List<MeleeCombatant>() };
        private readonly int[] _standing = new int[2];
        private readonly MenuInput _input = new MenuInput();
        private readonly FightSignals _signals = new FightSignals();
        private BattlePlan _plan;
        private Host _host;
        private Fallen _fallen;
        private Strays _strays;
        private Siege _siege;
        private Spectator _spectator;
        private MeleeCombatant _player;
        private PlayerInputReader _reader;
        private PlayerCombatInput _combatInput;
        private PauseMenu _pauseMenu;
        private float _stateSince;
        private float _playerFell = float.PositiveInfinity;

        /// <summary>The battle that goes on in this scene; null where there is none.</summary>
        public static BattleMatch Active { get; private set; }

        public State Current { get; private set; } = State.DrawingUp;
        public bool Won { get; private set; }
        public MeleeCombatant Player => _player;
        public Host Host => _host;
        public Spectator Spectator => _spectator;
        public BattlePlan Plan => _plan;
        /// <summary>The storming of the fortress; null on any other field.</summary>
        public Siege Siege => _siege;
        public float SinceState => Time.time - _stateSince;
        public float CountdownRemaining => Current == State.Countdown ? Mathf.Max(0f, CountdownSeconds - SinceState) : 0f;
        public bool ShowingResult => Current == State.Over && SinceState >= ResultDelay;
        /// <summary>What there is to do once it is decided; null before.</summary>
        public MenuList Result { get; private set; }

        /// <summary>Everyone of a side, the fallen too; some may have been cleared away (null).</summary>
        public IReadOnlyList<MeleeCombatant> Men(bool mine) => _men[mine ? 0 : 1];
        public int Standing(bool mine) => _standing[mine ? 0 : 1];

        // ------------------------------------------------------------------ getting there

        /// <summary>The scene of this plan, when it is loaded next, is a battle. Null: no battle after all.</summary>
        public static void Prepare(BattlePlan plan)
        {
            _next = plan;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad()
        {
            _next = null;
            Active = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        /// <summary>After the Awake of what is in the scene and before its Start.</summary>
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            BattlePlan plan = _next;
            _next = null;
            if (plan == null || scene.name != plan.Scene)
            {
                return; // he went somewhere else after all
            }

            var go = new GameObject("Battle");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<BattleMatch>().Take(plan);
        }

        private void Take(BattlePlan plan)
        {
            Active = this;
            _plan = plan;
            GamePause.Reset();
            ClearTheField();
            _host = gameObject.AddComponent<Host>();
            _fallen = gameObject.AddComponent<Fallen>();
            _strays = gameObject.AddComponent<Strays>();
            _spectator = gameObject.AddComponent<Spectator>();
            gameObject.AddComponent<BattleHud>();
            _combatInput = FindAnyObjectByType<PlayerCombatInput>();
            _player = _combatInput.GetComponent<MeleeCombatant>();
            _reader = _combatInput.GetComponent<PlayerInputReader>();
            _pauseMenu = FindAnyObjectByType<PauseMenu>();
            plan.Soldiers.Dress(_player, plan.Player.Look);
            HoldPlayer(true);
        }

        /// <summary>No duel, no opponent, and nobody of the town out in the street.</summary>
        private static void ClearTheField()
        {
            foreach (DuelMatch duel in FindObjectsByType<DuelMatch>())
            {
                if (duel.Opponent != null)
                {
                    duel.Opponent.gameObject.SetActive(false);
                }

                duel.enabled = false;
            }

            foreach (MenuLoadout loadout in FindObjectsByType<MenuLoadout>())
            {
                loadout.enabled = false;
            }

            foreach (TownFolk folk in FindObjectsByType<TownFolk>())
            {
                folk.enabled = false;
            }

            foreach (MedievalTown town in FindObjectsByType<MedievalTown>())
            {
                foreach (Transform villager in town.Villagers)
                {
                    if (villager != null)
                    {
                        villager.gameObject.SetActive(false);
                    }
                }
            }

            foreach (TownVillagerBrain villager in FindObjectsByType<TownVillagerBrain>())
            {
                villager.gameObject.SetActive(false);
            }
        }

        private IEnumerator Start()
        {
            if (_player.TryGetComponent(out PlayerVitals vitals))
            {
                vitals.AutoRespawn = false;
            }

            yield return null; // the place has been built
            ClearTheField(); // again: a town builds itself anew at the start
            Fortress fortress = _plan.Field == DuelField.Fortress ? FindAnyObjectByType<Fortress>() : null;
            if (fortress != null)
            {
                _siege = gameObject.AddComponent<Siege>();
                _siege.Prepare(fortress, _plan.Size);
            }

            NavGround ground = NavGround.Build(BattleGround.Of(_plan.Field));
            yield return null;
            var rng = _plan.Seed != 0 ? new System.Random(_plan.Seed) : new System.Random();
            bool riding = _plan.Player.Mount > 0 && _siege == null;
            for (int side = 0; side < 2; side++)
            {
                yield return DrawUp(ground, side, riding, rng);
            }

            foreach (List<MeleeCombatant> men in _men)
            {
                foreach (MeleeCombatant man in men)
                {
                    man.Health.Died += OnDied;
                }
            }

            Count();
            if (_siege != null)
            {
                _siege.Take(_host, Sides.Second);
                _strays.Watch(ground, _host, SiegeLayout.Anchor(false), SiegeLayout.Anchor(true));
            }
            else
            {
                _strays.Watch(ground, _host, Middle(true));
            }

            gameObject.AddComponent<AllegianceLight>().Watch(this, _plan.Soldiers.AllegianceLight);
            Enter(State.Countdown);
        }

        private IEnumerator DrawUp(NavGround ground, int side, bool playerRides, System.Random rng)
        {
            bool mine = side == 0;
            int number = mine ? _plan.Size - 1 : _plan.Size;
            // Nobody rides up a wall or through a gate that is shut.
            int room = _siege != null ? 0 : BattleSettings.MostRiders(_plan.Field) - (mine && playerRides ? 1 : 0);
            List<List<FighterPick>> squads = Army.Muster(Army.Count(number, _plan.Shares, room), _plan.Soldiers, _plan.Weapons, _plan.Mounts, rng);
            var taken = new List<Vector3>();
            Vector3 towards = Towards(mine);
            if (_siege != null && !mine)
            {
                SiegeLayout.KeepClear(_plan.Size, taken);
            }

            if (mine)
            {
                PlacePlayer(ground, playerRides, taken);
            }

            int made = 0;
            for (int s = 0; s < squads.Count; s++)
            {
                List<FighterPick> picks = squads[s];
                (Vector3 front, Vector3 facing) = Front(mine, s, squads.Count);
                List<Vector3> places = BattleGround.Ranks(ground, front, facing, towards, picks.Count, picks[0].Mount > 0, taken);
                Squad squad = _host.Raise(mine ? Sides.First : Sides.Second);
                for (int i = 0; i < picks.Count; i++)
                {
                    MeleeCombatant man = picks[i].Stand(_plan.FighterPrefab, _plan.Soldiers, _plan.Weapons, transform,
                        places[i] + Vector3.up * 0.05f, Quaternion.LookRotation(facing), _plan.Mounts);
                    man.Side = squad.Side;
                    var brain = man.GetComponent<DuelistBrain>();
                    brain.Host = _host;
                    brain.Seed = rng.Next(1, int.MaxValue);
                    brain.Profile = DuelSettings.Profile(DuelSettings.Difficulty);
                    brain.ThinkEvery = _plan.Size > 50 ? 0.1f : _plan.Size > 10 ? 0.05f : 0f;
                    squad.Add(brain);
                    _men[side].Add(man);
                    if (++made % PerFrame == 0)
                    {
                        yield return null;
                    }
                }
            }
        }

        private (Vector3 at, Vector3 facing) Front(bool mine, int squad, int squads) =>
            _siege != null ? SiegeLayout.Front(!mine, squad, _plan.Size) : BattleGround.Front(_plan.Field, mine, squad, squads);

        private Vector3 Middle(bool mine) => Front(mine, 0, 1).at;

        /// <summary>A place this side can walk to from wherever it is drawn up.</summary>
        private Vector3 Towards(bool mine) => _siege != null ? SiegeLayout.Anchor(!mine) : Middle(!mine);

        /// <summary>A few steps before the first squad.</summary>
        private void PlacePlayer(NavGround ground, bool rides, List<Vector3> taken)
        {
            (Vector3 front, Vector3 facing) = Front(true, 0, 1);
            Vector3 place = BattleGround.Ranks(ground, front + facing * (rides ? 5f : 3f), facing, Towards(true), 3, rides, new List<Vector3>())[2];
            taken.Add(place);
            _player.GetComponent<FirstPersonMotor>().Teleport(place + Vector3.up * 0.05f, Quaternion.LookRotation(facing).eulerAngles.y);
            _player.Side = Sides.First;
            _plan.Weapons.Arm(_player, _plan.Player.Weapon, _plan.Player.Shield);
            if (rides)
            {
                _plan.Mounts.GiveMount(_player, _plan.Player.Mount);
            }

            _men[0].Add(_player);
        }

        // ------------------------------------------------------------------ the fight

        private void Enter(State state)
        {
            Current = state;
            _stateSince = Time.time;
            if (state == State.Fighting)
            {
                HoldPlayer(false);
                if (_siege != null)
                {
                    _siege.Begin();
                }

                foreach (Squad squad in _host.Squads)
                {
                    foreach (DuelistBrain man in squad.Members)
                    {
                        man.enabled = true;
                    }
                }
            }
            else if (state == State.Over && _pauseMenu != null)
            {
                _pauseMenu.Allowed = false;
            }
        }

        private void OnDied(Health health, HitInfo hit)
        {
            Count();
            var man = health.GetComponent<MeleeCombatant>();
            if (man == _player)
            {
                _playerFell = Time.time;
            }
            else
            {
                _fallen.Add(man);
            }

            if (Current == State.Fighting && (_standing[0] == 0 || _standing[1] == 0))
            {
                Won = _standing[0] > 0;
                Enter(State.Over);
            }
            else if (Current == State.Fighting)
            {
                bool mine = man.Side == Sides.First;
                _signals.Standing(mine, Standing(mine), _men[mine ? 0 : 1].Count, Amid(mine));
            }
        }

        private void Count()
        {
            for (int side = 0; side < 2; side++)
            {
                _standing[side] = 0;
                foreach (MeleeCombatant man in _men[side])
                {
                    _standing[side] += man != null && !man.IsDead ? 1 : 0;
                }
            }
        }

        /// <summary>In the midst of those of a side who still stand.</summary>
        private Vector3 Amid(bool mine)
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (MeleeCombatant one in Men(mine))
            {
                if (one != null && !one.IsDead)
                {
                    sum += one.transform.position;
                    count++;
                }
            }

            return count > 0 ? sum / count + Vector3.up * 2f : transform.position;
        }

        private void HoldPlayer(bool held)
        {
            _combatInput.Suppressed = held;
            _reader.Suppressed = held;
        }

        private void Update()
        {
            if (Current == State.Countdown)
            {
                _signals.CountDown(CountdownRemaining, (Middle(true) + Middle(false)) * 0.5f);
            }
            else if (Current == State.Fighting)
            {
                _signals.Tick();
            }

            if (Current == State.Countdown && CountdownRemaining <= 0f)
            {
                Enter(State.Fighting);
            }

            if (!_spectator.enabled && Time.time >= _playerFell + WatchAfter && _standing[0] > 0)
            {
                _spectator.Watch(this);
            }

            if (ShowingResult)
            {
                ReadResult();
            }
        }

        private void ReadResult()
        {
            if (Result == null)
            {
                HoldPlayer(true);
                _reader.ManageCursor = false;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Result = new MenuList()
                    .Add(MenuRow.Do("再戰", Again))
                    .Add(MenuRow.Do("回到場上", GameScenes.ToMainMenu));
                _input.Reset();
                return;
            }

            if (SinceState < ResultDelay + ReadSeconds)
            {
                return; // he may still be hitting keys for the fight
            }

            _input.Read();
            if (_input.Back || MenuInput.StartPressed)
            {
                GameScenes.ToMainMenu();
            }
            else
            {
                Result.Handle(_input);
            }
        }

        private void Again()
        {
            Prepare(_plan);
            Blink.Into(_plan.Scene);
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
