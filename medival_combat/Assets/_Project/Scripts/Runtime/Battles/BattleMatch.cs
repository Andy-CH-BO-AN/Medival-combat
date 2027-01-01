using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using MedievalCombat.Sieges;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// A battle of two sides, the player among the men of the first, until one side has nobody left
    /// standing; where the fortress is stormed, until none of the civilians in it is left, or none of the attackers. It is fought in the scenes that are there already: <see cref="Prepare"/> before one is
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
        /// <summary>After a <see cref="FriendlyBout"/>: they get up before the result is shown (s), and how far from its middle people stand (m).</summary>
        private const float UpAfter = 1.3f, OnlookersStand = 10.5f;
        /// <summary>Men put on the field in one frame.</summary>
        private const int PerFrame = 6;
        /// <summary>Those he has hired come after the first man of a squad, who leads it.</summary>
        private const int AfterTheLeader = 1;

        private static BattlePlan _next;

        private readonly List<MeleeCombatant>[] _men = { new List<MeleeCombatant>(), new List<MeleeCombatant>() };
        private readonly int[] _standing = new int[2];
        private readonly List<MeleeCombatant> _civilians = new List<MeleeCombatant>();
        private readonly List<DuelistBrain> _keepGuards = new List<DuelistBrain>();
        private readonly MenuInput _input = new MenuInput();
        private readonly FightSignals _signals = new FightSignals();
        private BattlePlan _plan;
        private Host _host;
        private Fallen _fallen;
        private Strays _strays;
        private Siege _siege;
        private Spectator _spectator;
        private Onlookers _onlookers;
        private bool _isUp;
        private PlayerOrders _orders;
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
        /// <summary>What the player tells his side; null until it is drawn up.</summary>
        public PlayerOrders Orders => _orders;
        public BattlePlan Plan => _plan;
        /// <summary>The storming of the fortress; null on any other field.</summary>
        public Siege Siege => _siege;
        public float SinceState => Time.time - _stateSince;
        public float CountdownRemaining => Current == State.Countdown ? Mathf.Max(0f, CountdownSeconds - SinceState) : 0f;
        public bool ShowingResult => Current == State.Over && SinceState >= ResultDelay;
        /// <summary>On a job: what it paid, shown in place of the plain result. Set when it is decided.</summary>
        public Jobs.Settlement Settlement { get; set; }
        /// <summary>Raised once, when it is decided: the player's side has won (true) or lost.</summary>
        public event System.Action<bool> Decided;
        /// <summary>What there is to do once it is decided; null before.</summary>
        public MenuList Result { get; private set; }

        /// <summary>Everyone of a side, the fallen too; some may have been cleared away (null).</summary>
        public IReadOnlyList<MeleeCombatant> Men(bool mine) => _men[mine ? 0 : 1];
        public int Standing(bool mine) => _standing[mine ? 0 : 1];
        /// <summary>Those who live in the fortress, on the side of who holds it; the fallen too. None on another field.</summary>
        public IReadOnlyList<MeleeCombatant> Civilians => _civilians;
        public int CiviliansStanding { get; private set; }
        /// <summary>The civilians are on the player's side.</summary>
        public bool GuardsCivilians => _plan.IsSiege && !_plan.PlayerAttacks;
        /// <summary>Whom he may watch once he has fallen: his comrades, and after the last of them those they fought for.</summary>
        public IReadOnlyList<MeleeCombatant> Comrades => _standing[0] == 0 && GuardsCivilians ? _civilians : _men[0];

        // ------------------------------------------------------------------ getting there

        /// <summary>The scene of this plan, when it is loaded next, is a battle. Null: no battle after all.</summary>
        public static void Prepare(BattlePlan plan)
        {
            _next = plan;
            Colosseum.StaysShutIn = plan?.Scene;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad()
        {
            _next = null;
            Active = null;
            Colosseum.StaysShutIn = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        /// <summary>After the Awake of what is in the scene and before its Start.</summary>
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            BattlePlan plan = _next;
            _next = null;
            Colosseum.StaysShutIn = null;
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
        internal static void ClearTheField()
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

            foreach (Fortress fortress in FindObjectsByType<Fortress>())
            {
                Transform garrison = fortress.Generated != null ? fortress.Generated.Find("Garrison") : null;
                if (garrison != null)
                {
                    garrison.gameObject.SetActive(false);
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
            Fortress fortress = _plan.IsSiege ? FindAnyObjectByType<Fortress>() : null;
            if (fortress != null)
            {
                _siege = gameObject.AddComponent<Siege>();
                _siege.Prepare(fortress, _plan.Attackers);
            }

            NavGround ground = NavGround.Build(BattleGround.Of(_plan.Field));
            yield return null;
            var rng = _plan.Seed != 0 ? new System.Random(_plan.Seed) : new System.Random();
            bool riding = _plan.Player.Mount > 0 && _siege == null;
            var taken = new[] { new List<Vector3>(), new List<Vector3>() };
            for (int side = 0; side < 2; side++)
            {
                yield return DrawUp(ground, side, riding, rng, taken[side]);
            }

            if (_siege != null)
            {
                PostKeepGuards(ground, rng, taken[_plan.PlayerAttacks ? 1 : 0]);
                yield return GatherCivilians(ground, fortress, rng, taken[_plan.PlayerAttacks ? 1 : 0]);
            }

            foreach (List<MeleeCombatant> men in new[] { _men[0], _men[1], _civilians })
            {
                foreach (MeleeCombatant man in men)
                {
                    man.Health.Died += OnDied;
                }
            }

            Count();
            if (_plan.Bout != null && _plan.Field != DuelField.Colosseum) // there the public is in its seats
            {
                _onlookers = gameObject.AddComponent<Onlookers>();
                _onlookers.Gather(ground, _plan.Bout.Centre, OnlookersStand, _plan.Soldiers, Looks(), Stock.Found.Materials.Shadow);
            }

            _orders = gameObject.AddComponent<PlayerOrders>();
            _orders.Take(_host, _player, gameObject.AddComponent<Tactics>().Take(_host, _plan.Field, _siege, _player)); // before the civilians get squads of their own: nobody orders them about
            gameObject.AddComponent<OrdersHud>().Show(_orders, () => ShowingResult);
            if (_siege != null)
            {
                _siege.Take(_host, _plan.PlayerAttacks ? Sides.First : Sides.Second, _player);
                _siege.GuardTheKeep(_host, _plan.PlayerAttacks ? Sides.Second : Sides.First, _keepGuards);
                gameObject.AddComponent<Civilians>().Take(_host, _plan.PlayerAttacks ? Sides.Second : Sides.First,
                    _civilians.ConvertAll(c => c.GetComponent<DuelistBrain>()), Men(_plan.PlayerAttacks));
                _strays.Watch(ground, _host, SiegeLayout.Anchor(false), SiegeLayout.Anchor(true));
            }
            else
            {
                _strays.Watch(ground, _host, Middle(true));
            }

            gameObject.AddComponent<AllegianceLight>().Watch(this, _plan.Soldiers.AllegianceLight);
            var thrift = gameObject.AddComponent<Thrift>();
            foreach (IReadOnlyList<MeleeCombatant> men in new[] { Men(true), Men(false), Civilians })
            {
                thrift.Watch(men.Where(m => m != _player));
            }

            gameObject.AddComponent<FrameReadout>().Watch(this, thrift);
            Enter(State.Countdown);
        }

        /// <summary>Those of the kind who fight: they are of the same place.</summary>
        private int[] Looks() => _plan.Bout.Rivals.Concat(_plan.Bout.Mates).Select(foe => _plan.Soldiers.Find(foe.Look)).Where(look => look >= 0).Append(_plan.Soldiers.Find(Career.CareerData.FirstSoldier)).Distinct().ToArray();

        private IEnumerator DrawUp(NavGround ground, int side, bool playerRides, System.Random rng, List<Vector3> taken)
        {
            bool mine = side == 0;
            int number = _plan.Men(mine) - (mine ? 1 : 0);
            int[] shares = _plan.SharesOf(mine);
            bool garrison = _plan.IsSiege && !_plan.Storms(mine);
            if (garrison)
            {
                // The knights before the keep are there in place of the riders.
                number -= BattleSettings.FromGarrison(_plan.KeepGuards);
                shares = (int[])shares.Clone();
                shares[(int)TroopKind.Rider] = 0;
            }

            int room = BattleSettings.MostRiders(_plan.Field) - (mine && playerRides ? 1 : 0);
            List<List<FighterPick>> squads = Army.Muster(Army.Count(number, shares, room), _plan.Soldiers, _plan.Weapons, _plan.Mounts, rng, garrison);
            if (_plan.Bout != null)
            {
                squads = new List<List<FighterPick>>();
                Foe[] men = mine ? _plan.Bout.Mates : _plan.Bout.Rivals;
                if (_plan.Bout.FreeForAll)
                {
                    squads.AddRange(men.Select(foe => new List<FighterPick> { foe.Pick(_plan.Soldiers, _plan.Weapons, null) })); // each for himself
                }
                else if (men.Length > 0)
                {
                    squads.Add(men.Select(foe => foe.Pick(_plan.Soldiers, _plan.Weapons, null)).ToList());
                }
            }

            if (!mine && _plan.AgainstBandits)
            {
                Army.AsBandits(squads, _plan.Soldiers, _plan.Weapons, _plan.Mounts);
            }

            // In a siege they go with the squad he belongs to: the squads are told off for the gates and walls by their number.
            bool join = mine && _plan.Hired != null && _plan.IsSiege && squads.Count > 0;
            if (join)
            {
                squads[0].InsertRange(AfterTheLeader, _plan.Hired.Select(foe => foe.Pick(_plan.Soldiers, _plan.Weapons, _plan.Mounts)));
            }

            // Elsewhere first of all those he has hired, so that they are the squad behind him; riders and those on foot apart.
            List<List<int>> hired = mine && _plan.Hired != null && !join
                ? Enumerable.Range(0, _plan.Hired.Length).GroupBy(i => _plan.Hired[i].Mount.Length > 0).Select(kind => kind.ToList()).ToList() : new List<List<int>>();
            squads.InsertRange(0, hired.Select(kind => kind.ConvertAll(i => _plan.Hired[i].Pick(_plan.Soldiers, _plan.Weapons, _plan.Mounts))));

            Vector3 towards = Towards(mine);
            if (_siege != null && _plan.Storms(mine))
            {
                SiegeLayout.KeepClear(_plan.Attackers, taken);
            }

            if (mine)
            {
                PlacePlayer(ground, playerRides, taken);
            }

            int made = 0;
            for (int s = 0; s < squads.Count; s++)
            {
                List<FighterPick> picks = squads[s];
                bool alone = _plan.Bout != null && _plan.Bout.FreeForAll;
                (Vector3 front, Vector3 facing) = alone ? _plan.Bout.InTheRing(s + 1) : Front(mine, s, squads.Count);
                List<Vector3> places = alone ? new List<Vector3> { InTheMiddle(ground, front, facing, towards, false, taken) }
                    : BattleGround.Ranks(ground, front, facing, towards, picks.Count, picks[0].Mount > 0, taken);
                Squad squad = _host.Raise(alone ? Sides.AloneAs(s + 1) : mine ? Sides.First : Sides.Second);
                for (int i = 0; i < picks.Count; i++)
                {
                    MeleeCombatant man = picks[i].Stand(_plan.FighterPrefab, _plan.Soldiers, _plan.Weapons, transform,
                        places[i] + Vector3.up * 0.05f, Quaternion.LookRotation(facing), _plan.Mounts);
                    squad.Add(Brief(man, squad.Side, mine ? DuelSettings.Difficulty : _plan.Bout?.Difficulty ?? DuelSettings.Difficulty, rng));
                    _men[side].Add(man);
                    int his = s < hired.Count ? hired[s][i] : join && s == 0 ? i - AfterTheLeader : -1;
                    if (his >= 0 && his < _plan.Hired.Length)
                    {
                        _plan.HiredCame?.Invoke(his, man);
                    }

                    if (++made % PerFrame == 0)
                    {
                        yield return null;
                    }
                }
            }
        }

        private DuelistBrain Brief(MeleeCombatant man, int side, DuelDifficulty difficulty, System.Random rng)
        {
            man.Side = side;
            var brain = man.GetComponent<DuelistBrain>();
            brain.Host = _host;
            brain.Seed = rng.Next(1, int.MaxValue);
            brain.Profile = DuelSettings.Profile(difficulty);
            int most = Mathf.Max(_plan.Men(true), _plan.Men(false));
            brain.ThinkEvery = most > 50 ? 0.1f : most > 10 ? 0.05f : 0f;
            return brain;
        }

        /// <summary>The knights in the court before the door of the keep. They belong to those who hold the fortress.</summary>
        private void PostKeepGuards(NavGround ground, System.Random rng, List<Vector3> taken)
        {
            bool mine = !_plan.PlayerAttacks;
            List<FighterPick> picks = Army.Knights(_plan.KeepGuards, _plan.Soldiers, _plan.Weapons);
            for (int i = 0; i < picks.Count; i++)
            {
                (Vector3 at, Vector3 facing) = SiegeLayout.KeepGuard(i);
                Vector3 place = ground.TryPlace(at, false, out Vector3 near, 1f) ? near : at;
                taken.Add(place);
                MeleeCombatant man = picks[i].Stand(_plan.FighterPrefab, _plan.Soldiers, _plan.Weapons, transform,
                    place + Vector3.up * 0.05f, Quaternion.LookRotation(facing), _plan.Mounts);
                _keepGuards.Add(Brief(man, mine ? Sides.First : Sides.Second, DuelSettings.Difficulty, rng));
                _men[mine ? 0 : 1].Add(man);
            }
        }

        /// <summary>Before the door of the keep, each with a sword put in his hand.</summary>
        private IEnumerator GatherCivilians(NavGround ground, Fortress fortress, System.Random rng, List<Vector3> taken)
        {
            GameObject[] looks = fortress.Servants;
            if (looks == null || looks.Length == 0)
            {
                looks = _plan.Soldiers.Prefabs;
            }

            int sword = Army.OneHandedSword(_plan.Weapons);
            for (int i = 0; i < _plan.Civilians; i++)
            {
                (Vector3 at, Vector3 facing) = SiegeLayout.CivilianSpot(i);
                Vector3 place = ground.TryPlace(at, false, out Vector3 near, 1f) ? near : at;
                taken.Add(place);
                MeleeCombatant one = FighterPick.Dress(_plan.FighterPrefab, looks, i % looks.Length, "平民", transform,
                    place + Vector3.up * 0.05f, Quaternion.LookRotation(facing));
                Townsperson.Dress(one.gameObject, i / looks.Length + i % looks.Length);
                one.GetComponent<SoldierBody>().Otherwise = s_civilian;
                _plan.Weapons.Arm(one, sword, 0);
                Brief(one, _plan.PlayerAttacks ? Sides.Second : Sides.First, DuelDifficulty.Easy, rng);
                _civilians.Add(one);
                if ((i + 1) % PerFrame == 0)
                {
                    yield return null;
                }
            }
        }

        private static readonly BodyStats s_civilian = new BodyStats { tier = SoldierTier.Civilian, health = 80f, stamina = 80f, speed = 0.95f, strength = 0.85f };

        private (Vector3 at, Vector3 facing) Front(bool mine, int squad, int squads) =>
            _plan.Bout != null ? (_plan.Bout.Centre - _plan.Bout.Facing * (mine ? _plan.Bout.Apart : -_plan.Bout.Apart), mine ? _plan.Bout.Facing : -_plan.Bout.Facing)
            : _siege != null ? SiegeLayout.Front(_plan.Storms(mine), squad, _plan.Attackers) : BattleGround.Front(_plan.Field, mine, squad, squads);

        private Vector3 Middle(bool mine) => Front(mine, 0, 1).at;

        /// <summary>A place this side can walk to from wherever it is drawn up.</summary>
        private Vector3 Towards(bool mine) => _siege != null ? SiegeLayout.Anchor(_plan.Storms(mine)) : Middle(!mine);

        /// <summary>The place for one man there, in the middle of where a rank would be.</summary>
        private static Vector3 InTheMiddle(NavGround ground, Vector3 front, Vector3 facing, Vector3 towards, bool rides, List<Vector3> taken) =>
            BattleGround.Ranks(ground, front, facing, towards, 3, rides, new List<Vector3>(taken))[2];

        /// <summary>A few steps before the first squad.</summary>
        private void PlacePlayer(NavGround ground, bool rides, List<Vector3> taken)
        {
            (Vector3 front, Vector3 facing) = Front(true, 0, 1);
            Vector3 place = InTheMiddle(ground, front + facing * (rides ? 5f : _plan.Bout != null ? 0f : 3f), facing, Towards(true), rides, taken);
            taken.Add(place);
            _player.GetComponent<FirstPersonMotor>().Teleport(place + Vector3.up * 0.05f, Quaternion.LookRotation(facing).eulerAngles.y);
            _player.Side = _plan.Bout != null && _plan.Bout.FreeForAll ? Sides.AloneAs(0) : Sides.First;
            PlayerKit.Arm(_player, _plan.Weapons, _plan.Player);
            if (_plan.Bout != null && _plan.Bout.Fists)
            {
                _combatInput.Loadout = new[] { _plan.Weapons.Get(_plan.Player.Weapon) }; // nobody draws a blade here
            }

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
                _orders.enabled = true;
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
            else if (state == State.Over)
            {
                _orders.enabled = false;
                if (_pauseMenu != null)
                {
                    _pauseMenu.Allowed = false;
                }
            }
        }

        private void OnDied(Health health, HitInfo hit)
        {
            Count();
            var man = health.GetComponent<MeleeCombatant>();
            if (man == _player)
            {
                _playerFell = Time.time;
                _orders.Dismiss(); // nobody is left to tell them anything else
            }
            else if (_plan.Bout == null)
            {
                _fallen.Add(man);
            }

            if (Current == State.Fighting && IsDecided(out bool won))
            {
                Won = won;
                Enter(State.Over);
                Decided?.Invoke(won);
            }
            else if (Current == State.Fighting && !_civilians.Contains(man))
            {
                bool mine = _men[0].Contains(man);
                _signals.Standing(mine, Standing(mine), _men[mine ? 0 : 1].Count, Amid(mine));
            }
        }

        /// <summary>The fortress falls with the last of its civilians, however many of its men still stand, and is saved with the last of the attackers.</summary>
        private bool IsDecided(out bool won)
        {
            bool mineGone = _standing[0] == 0, theirsGone = _standing[1] == 0;
            if (_civilians.Count > 0)
            {
                bool saved = _plan.PlayerAttacks ? mineGone : theirsGone;
                won = saved != _plan.PlayerAttacks;
                return saved || CiviliansStanding == 0;
            }

            won = !mineGone;
            return mineGone || theirsGone;
        }

        private void Count()
        {
            CiviliansStanding = 0;
            foreach (MeleeCombatant one in _civilians)
            {
                CiviliansStanding += one != null && !one.IsDead ? 1 : 0;
            }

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

        /// <summary>It was only a trial of strength: all are on their feet again, and nobody is anybody's enemy.</summary>
        private void GetUp()
        {
            _isUp = true;
            if (_spectator.enabled)
            {
                _spectator.Stop();
            }

            foreach (MeleeCombatant man in _men[0].Concat(_men[1]))
            {
                man.Side = Sides.None;
                if (man.TryGetComponent(out DuelistBrain brain))
                {
                    brain.enabled = false;
                }

                if (man.IsDead)
                {
                    man.Health.Revive();
                }
            }

            if (_onlookers != null)
            {
                _onlookers.Shout(1f);
            }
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

            if (!_spectator.enabled && !_isUp && Time.time >= _playerFell + WatchAfter && (_standing[0] > 0 || (GuardsCivilians && CiviliansStanding > 0)))
            {
                _spectator.Watch(this);
            }

            if (Current == State.Over && _plan.Bout != null && !_isUp && SinceState >= UpAfter)
            {
                GetUp();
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
                Result = Settlement != null ? Settlement.Answers : new MenuList()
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
                (Settlement != null ? Settlement.Go : GameScenes.ToMainMenu)();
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
