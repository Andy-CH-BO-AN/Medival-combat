using System;
using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// Where the game starts, instead of a menu: you stand in the arena in first person with the last
    /// weapon in your hand. Look at a thing and E takes it, F gives it to your opponent; strike with
    /// a man of the line in the crosshair and he is your opponent; strike the gong to fight; walk
    /// into a gate to choose what to do on the field behind it, to train or to leave the game.
    /// Whoever would rather not walk has Enter (the same fight again), Tab (the <see cref="QuickList"/>)
    /// and Esc (settings) from the first moment.
    ///
    /// The player here is spawned by code, so that he can be put into another body behind a blink of
    /// the eyes; what he holds follows <see cref="Picks"/>, and picking with the mouse wheel or
    /// changing the grip counts as a pick too.
    /// </summary>
    [RequireComponent(typeof(QuickList), typeof(PauseMenu))]
    [DefaultExecutionOrder(-95)] // after PlayerInputReader (−100), before PlayerCombatInput (−90)
    public sealed class ArenaLobby : MonoBehaviour
    {
        [SerializeField] private WeaponCatalog weapons;
        [SerializeField] private SoldierRoster soldiers;
        [SerializeField] private MountRoster mounts;
        [SerializeField] private GameObject playerPrefab;
        [Tooltip("The first-person camera; it is given the player's eyes to follow.")]
        [SerializeField] private CinemachineCamera view;
        [Tooltip("Something to try a weapon on.")]
        [SerializeField] private GameObject dummyPrefab;
        [Tooltip("The opponent as he stands ready, before he has his wits.")]
        [SerializeField] private GameObject opponentPrefab;
        [SerializeField] private PropMaterials materials;

        /// <summary>Where the duel puts the player too, so the arena stays put as the fight begins.</summary>
        public static readonly Vector3 StartPlace = new Vector3(0f, 0f, -9f);
        private static readonly Vector3 GongPlace = new Vector3(1.47f, 0f, -6.5f);
        private static readonly Vector3 DummyPlace = new Vector3(-4f, 0f, -9.2f);
        private static readonly Vector3 SundialPlace = new Vector3(3.2f, 0f, -8.8f);
        /// <summary>From the blow on the gong until the eyes shut (s): time to hear it.</summary>
        private const float GongSeconds = 0.55f;
        /// <summary>He is aiming at a man once he has looked at him this long (s), and still is this long after.</summary>
        private const float AimSeconds = 0.15f, AimKept = 0.2f;
        /// <summary>A blow this soon after the last one was over belongs to the same go (s).</summary>
        private const float GoSeconds = 0.4f;
        /// <summary>E let go within this time is a tap (s); held 0.4 s it gets a rider off.</summary>
        private const float TapSeconds = 0.38f;

        private const string MainGate = "大門";

        private readonly List<Gate> _gates = new List<Gate>();
        private readonly List<Spot> _spots = new List<Spot>();
        private readonly List<Gaze.Target> _targets = new List<Gaze.Target>();
        private readonly MenuInput _askInput = new MenuInput();
        private string _question;
        private string[] _says;
        private string _small;
        private QuickList _quick;
        private PauseMenu _pause;
        private CombatAudio _audio;
        private MeleeCombatant _player;
        private PlayerInputReader _reader;
        private PlayerCombatInput _combat;
        private FirstPersonMotor _motor;
        private Mount _mount;
        private InputAction _interact;
        private InputAction _grip;
        private int _wornLook;
        private int _riddenMount;
        private bool _changingHands;
        private Func<string> _goTo; // set once he is on his way out
        private float _goAt;
        private float _pressedAt;
        private Spot _aimed;
        private float _aimedSince;
        private float _aimedLast;
        private bool _hasCalled; // a man, in this go of blows
        private float _struckLast;
        private readonly Collider[] _inTheWay = new Collider[16];
        private RomanWork _work;
        private Colosseum _colosseum;
        private bool? _outOfSight = false; // he is out in the city, and nobody sees what stands on the sand; null: look again

        public Picks Picks { get; private set; }
        public MeleeCombatant Player => _player;
        /// <summary>Whom the city sends after a player who strikes one of its people.</summary>
        public RomanMob Mob { get; private set; }
        public Gong Gong { get; private set; }
        /// <summary>The opponent as picked, where he will stand.</summary>
        public Challenger Challenger { get; private set; }
        public IReadOnlyList<Gate> Gates => _gates;
        public QuickList QuickList => _quick;
        /// <summary>What is being looked at, or null.</summary>
        public Spot Focus { get; private set; }
        /// <summary>The answers to the question that is up (what to do behind a gate, or whether to leave the game), or null.</summary>
        public MenuList Answers { get; private set; }
        public bool IsAsking => Answers != null;

        /// <summary>How another scene is gone to; replaced by tests.</summary>
        public Action<string> Travel { get; set; } = Blink.Into;

        // ------------------------------------------------------------------ setting up

        private void Awake()
        {
            GamePause.Reset();
            Duty.End(); // here everything is free, and so in every fight one goes to from here
            Picks = new Picks(soldiers, weapons, mounts);
            Picks.TheirsChanged += MakeRoomForHim;
            Spawn(StartPlace, 0f, 0f);
            BuildGong();
            BuildGates();
            Armoury.Build(transform, Picks, materials);
            Challenger = Opponents.Build(transform, Picks, opponentPrefab, materials);
            BuildSundial();
            gameObject.AddComponent<Messenger>().Await(_gates.Find(gate => gate.Title == DuelSettings.Label(DuelField.MedievalTown)), opponentPrefab, soldiers, weapons, () => _player, Work, () => _work.Lead(TownBook.Senator.Name));
            if (dummyPrefab != null)
            {
                Instantiate(dummyPrefab, DummyPlace, Quaternion.LookRotation(StartPlace - DummyPlace), transform);
            }

            Bind(InputSystem.actions);
            _audio = GetComponent<CombatAudio>();
            gameObject.AddComponent<BodyLanguage>(); // he tries a blade here as he will hold it in the fight
            _quick = GetComponent<QuickList>();
            _quick.Configure(Picks, FightAgain, Battle, Train, Visit, Work, () => _work.Ask(), () => _outOfSight == true);
            _quick.Shown += OnQuickList;
            _pause = GetComponent<PauseMenu>();
            _pause.LeaveBy("離開遊戲", GameScenes.Quit, studio: true);
            _colosseum = FindAnyObjectByType<Colosseum>();
            Mob = gameObject.AddComponent<RomanMob>();
            Mob.Begin(_colosseum, () => _player);
            _work = gameObject.AddComponent<RomanWork>();
            _work.Begin(() => _outOfSight == true, () => Mob.IsRoused || (_colosseum != null && _colosseum.City != null && _colosseum.City.Outside),
                () => _colosseum != null && _colosseum.CityStands, () => _player, (title, says, answers, small) => Ask(title, answers, says, small), StayHere);
            foreach (Gate gate in _gates)
            {
                if (gate.Title == MainGate)
                {
                    continue; // nobody needs the way out of the game shown on the sand
                }

                Transform way = gate.transform; // +Z into the arena
                _work.Guide.Add(new Wayfinder.Goal { What = "閘門", Name = gate.Title, At = () => way.position + way.forward * 2f, Last = true });
            }

            gameObject.AddComponent<CityReadout>().Watch(_colosseum, Mob);
        }

        /// <summary>Reads Interact and SwitchGrip from the Player map of the given asset; tests use their own.</summary>
        public void Bind(InputActionAsset actions)
        {
            InputActionMap map = actions != null ? actions.FindActionMap("Player") : null;
            _interact = map?.FindAction("Interact");
            _grip = map?.FindAction("SwitchGrip");
        }

        private void BuildGong()
        {
            var go = new GameObject("Gong");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(GongPlace, Quaternion.LookRotation(StartPlace - GongPlace));
            Gong = go.AddComponent<Gong>();
            Gong.Build(materials);
            Gong.Says = () => $"對 {Picks.TheirName}，{DuelSettings.Label(DuelSettings.Difficulty)}";
            Gong.Struck += OnGong;
            Gong.Battle = () => _quick.OpenBattle(DuelField.Colosseum, StayHere);
        }

        private void BuildSundial()
        {
            var go = new GameObject("Sundial");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(SundialPlace, Quaternion.identity); // its shadow points north, to +Z
            go.AddComponent<Sundial>().Build(materials);
        }

        /// <summary>
        /// The gates of the colosseum, by the angle they stand at. Another place to go to is another
        /// line here; the gate under the Imperial box (90°) is still shut. The arena itself has to have a
        /// gate at that angle (Colosseum.BuildPodium).
        /// </summary>
        private void BuildGates()
        {
            AddField(0f, DuelField.Grassland);
            AddGate(180f, "訓練場", () => "練武場", Train);
            AddGate(270f, MainGate, () => "離開遊戲", AskToQuit);
            AddField(240f, DuelField.MedievalTown, GameScenes.TownExplore);
            AddField(300f, DuelField.VikingTown, GameScenes.ExploreVikingTown);
            AddField(Colosseum.FortressGate, DuelField.Fortress, GameScenes.ExploreFortress);
        }

        /// <summary>A field to fight on, and to look round in where there is a scene for that.</summary>
        private void AddField(float degrees, DuelField field, string walk = null)
        {
            AddGate(degrees, DuelSettings.Label(field), () => walk != null ? "會戰、單挑、接活、逛街" : "會戰、單挑", () => AskWhatToDo(field, walk), "選擇");
        }

        private void AddGate(float degrees, string title, Func<string> says, Action enter, string verb = "過去")
        {
            float theta = degrees * Mathf.Deg2Rad;
            var go = new GameObject("Gate " + title);
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(ColosseumLayout.Point(theta, 0f), Quaternion.LookRotation(-ColosseumLayout.Normal(theta)));
            var gate = go.AddComponent<Gate>();
            gate.Configure(title, says, enter, verb);
            _gates.Add(gate);
        }

        // ------------------------------------------------------------------ the player

        /// <summary>Puts a player as picked on his feet (or in the saddle) here.</summary>
        private void Spawn(Vector3 position, float yaw, float pitch)
        {
            // Dressed before he wakes: under an object that is switched off (as FighterPick.Stand).
            var holder = new GameObject("Dressing");
            holder.SetActive(false);
            GameObject go = Instantiate(playerPrefab, holder.transform);
            go.name = "Player";
            _wornLook = Picks.Mine.Look;
            go.GetComponent<SoldierBody>().Configure(soldiers.Prefabs, _wornLook);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.SetParent(transform, true);
            Destroy(holder);

            _player = go.GetComponent<MeleeCombatant>();
            if (go.TryGetComponent(out PlayerVitals vitals))
            {
                vitals.WakeAt(StartPlace, 0f); // on the sand, wherever he changed his clothes
            }

            _reader = go.GetComponent<PlayerInputReader>();
            _combat = go.GetComponent<PlayerCombatInput>();
            _motor = go.GetComponent<FirstPersonMotor>();
            _motor.AddLook(new Vector2(0f, -pitch));
            _motor.StepAt = place => _colosseum != null ? _colosseum.StepAt(place) : null; // from seat to seat
            _player.WeaponChanged += OnWeaponChanged;
            _player.SwingStarted += _ => OnStrike();
            _player.ThrustStarted += OnStrike;
            _player.ShotFired += _ => OnShot();
            Changing(() => weapons.Arm(_player, Picks.Mine.Weapon, Picks.Mine.Shield));

            _riddenMount = Picks.Mine.Mount;
            _mount = mounts.GiveMount(_player, _riddenMount);

            view.Target.TrackingTarget = _motor.CameraAnchor;
            view.transform.SetPositionAndRotation(_motor.CameraAnchor.position, _motor.CameraAnchor.rotation);
        }

        /// <summary>
        /// While he walks in the city, the racks and the men waiting on the sand are not drawn, and as nobody
        /// sees them they do not breathe either (they are culled completely).
        /// </summary>
        private void LeaveTheSand()
        {
            RomanCityView city = _colosseum != null ? _colosseum.City : null;
            bool unseen = city != null && !city.ArenaMoves;
            if (unseen == _outOfSight)
            {
                return;
            }

            _outOfSight = unseen;
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                Transform part = renderer.transform;
                bool his = part.IsChildOf(_player.transform) || (_mount != null && part.IsChildOf(_mount.transform));
                renderer.forceRenderingOff = unseen && !his;
            }
        }

        /// <summary>
        /// Another body, or another mount: behind a blink a new player stands where the old one did.
        /// Not while the quick list is open: stepping through it would blink again and again.
        /// </summary>
        private void DressAsPicked()
        {
            if (_player.Ride == null && _mount != null)
            {
                GotOff();
            }

            if (NeedsDressing && !_player.IsDead && !_quick.IsOpen && !Blink.IsBusy)
            {
                Blink.Over(Redress);
            }
        }

        private bool NeedsDressing => _wornLook != Picks.Mine.Look || _riddenMount != Picks.Mine.Mount;

        private void Redress()
        {
            if (!NeedsDressing || _goTo != null || _player.IsDead)
            {
                return; // picked back again meanwhile, or he is off to the fight, or struck down: then once he is up again
            }

            Vector3 at = _mount != null ? _mount.transform.position : _player.transform.position;
            float yaw = _motor.Yaw, pitch = _motor.Pitch;
            _player.WeaponChanged -= OnWeaponChanged;
            FighterPick.Remove(_player);
            if (_riddenMount != Picks.Mine.Mount)
            {
                at = RoomFor(at, mounts.Prefab(Picks.Mine.Mount));
            }

            Spawn(at, yaw, pitch);
            Hold(_quick.IsOpen || IsAsking);
            _interact?.Reset(); // the E that put him in the saddle, still held, must not take him out again
            SettleGates(at);
        }

        /// <summary>Where he stands, or as near to it as he (or his mount) has room beside the racks, the stable and the wall.</summary>
        private Vector3 RoomFor(Vector3 at, Mount mount)
        {
            float radius = mount != null ? mount.GetComponent<MountMotor>().Definition.Length * 0.5f : 0.35f;
            Vector3 way = Vector3.ProjectOnPlane(-at, Vector3.up).normalized; // to the middle of the arena
            for (float step = 0f; step <= 8f; step += 0.5f)
            {
                Vector3 place = at + way * step;
                if (IsFree(place, radius))
                {
                    return place;
                }
            }

            return StartPlace;
        }

        /// <summary>Nothing solid stands here, above the sand, but he himself.</summary>
        private bool IsFree(Vector3 place, float radius)
        {
            Vector3 low = Vector3.up * (radius + 0.2f), high = Vector3.up * Mathf.Max(radius + 0.2f, 1.6f);
            int count = Physics.OverlapCapsuleNonAlloc(place + low, place + high, radius, _inTheWay, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!IsHis(_inTheWay[i].transform))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// He got off by himself: he goes on foot now, and his mount goes home. (Looked for each
        /// frame, not told by the rider: he also gets off as the scene is unloaded on the way to the
        /// fight, and that is no pick.)
        /// </summary>
        private void GotOff()
        {
            Destroy(_mount.gameObject);
            _mount = null;
            _riddenMount = 0;
            FighterPick pick = Picks.Mine;
            pick.Mount = 0;
            Picks.SetMine(pick);
            SettleGates(_player.transform.position);
        }

        /// <summary>Standing here is no walking into a gate.</summary>
        private void SettleGates(Vector3 feet)
        {
            foreach (Gate gate in _gates)
            {
                gate.Settle(feet, _mount != null);
            }
        }

        /// <summary>Scrolled to another weapon, or changed the grip: what is in the hand is the pick.</summary>
        private void OnWeaponChanged(WeaponDefinition weapon)
        {
            int index = weapons.IndexOf(weapon);
            if (_changingHands || index < 0 || index == Picks.Mine.Weapon)
            {
                return;
            }

            FighterPick pick = Picks.Mine;
            pick.TakeWeapon(weapons, index);
            Picks.SetMine(pick);
        }

        /// <summary>
        /// The weapon pointed at a man in the line calls him out: the one he was aiming at, since the
        /// flick of the mouse that gives a cut its direction turns the view off him. One go of blows
        /// calls one man, wherever its cuts turn the view.
        /// </summary>
        private void OnStrike()
        {
            if (_goTo != null || _hasCalled)
            {
                return;
            }

            bool aiming = _aimed != null && _aimed.isActiveAndEnabled && Time.time < _aimedLast + AimKept && _aimedLast >= _aimedSince + AimSeconds;
            Spot at = aiming ? _aimed : Focus;
            if (at != null && at.StrikePicks && at.TheirVerb != null)
            {
                _hasCalled = true;
                _struckLast = Time.time;
                at.UseTheirs();
            }
        }

        /// <summary>An arrow is aimed for itself, however soon after the last one.</summary>
        private void OnShot()
        {
            _hasCalled = false;
            OnStrike();
        }

        /// <summary>Remembers what he has looked at long enough to mean it.</summary>
        private void Aim()
        {
            if (Focus == null)
            {
                return;
            }

            bool forgotten = _aimed == null || Time.time >= _aimedLast + AimKept;
            if (forgotten || (Focus != _aimed && _aimedLast < _aimedSince + AimSeconds))
            {
                _aimed = Focus;
                _aimedSince = _aimedLast = Time.time;
            }
            else if (Focus == _aimed)
            {
                _aimedLast = Time.time;
            }
        }

        /// <summary>Brings the hands to what is picked: the shield while they are free, then the weapon.</summary>
        private void HoldWhatIsPicked()
        {
            ShieldDefinition shield = weapons.Shield(Picks.Mine.Shield);
            WeaponDefinition weapon = weapons.Get(Picks.Mine.Weapon);
            if (_player.Shield != shield)
            {
                Changing(() => _player.SetShield(shield));
            }
            else if (_player.Weapon != weapon)
            {
                Changing(() => _player.TryChangeWeapon(weapon));
            }
        }

        private void Changing(Action change)
        {
            _changingHands = true;
            change();
            _changingHands = false;
        }

        /// <summary>Whoever stands where the opponent is about to appear steps back.</summary>
        private void MakeRoomForHim()
        {
            _outOfSight = null; // somebody else stands there now
            const float room = 2.4f; // for a mount too
            Vector3 off = Vector3.ProjectOnPlane(_player.transform.position - Opponents.ChallengerPlace, Vector3.up);
            if (_player.Ride == null && off.magnitude < room)
            {
                Vector3 place = Opponents.ChallengerPlace + off.normalized * room;
                bool free = off.sqrMagnitude > 0.01f && IsFree(place, 0.35f);
                _motor.Teleport(free ? place : Opponents.ChallengerPlace + Vector3.back * room, _motor.Yaw);
            }
        }

        // ------------------------------------------------------------------ every frame

        private void Update()
        {
            if (_goTo != null)
            {
                if (Time.time >= _goAt && !Blink.IsBusy)
                {
                    _goAt = float.PositiveInfinity;
                    Travel(_goTo());
                }

                return;
            }

            DressAsPicked();
            HoldWhatIsPicked();
            LeaveTheSand();
            Mob.WaysAreAskedFor |= _work.Guide.Leading != null;

            if (IsAsking)
            {
                _reader.Suppressed = _combat.Suppressed = true; // getting up from a fall would give them back
                Answer();
                return;
            }

            bool free = !GamePause.IsPaused && !_quick.IsOpen && MenuInput.Free && !Blink.IsBusy;
            _pause.Allowed = GamePause.IsPaused || free;
            Look(free);
            bool use = UsePressed();
            _combat.GripBusy = Focus != null && (Focus.TheirVerb != null || Focus.StrikePicks); // F gives it away instead
            if (_player.IsAttacking)
            {
                _struckLast = Time.time;
            }
            else if (Time.time > _struckLast + GoSeconds)
            {
                _hasCalled = false;
            }

            if (!free)
            {
                return;
            }

            if (MenuInput.EnterPressed)
            {
                FightAgain();
            }
            else if (MenuInput.ListPressed)
            {
                _quick.Open();
            }
            else if (Focus != null && Focus.MineVerb != null && use)
            {
                Focus.UseMine();
            }
            else if (Focus != null && Focus.TheirVerb != null && _grip != null && _grip.WasPressedThisFrame())
            {
                Focus.UseTheirs();
            }
            else if (_player.Ride == null || _player.Ride.Rider == null || _player.Ride.Rider.IsRiding) // not while getting on or off
            {
                foreach (Gate gate in _gates)
                {
                    if (gate.Watch(_player.transform.position, _player.Ride != null))
                    {
                        break;
                    }
                }
            }
        }

        /// <summary>E: at once on foot; in the saddle as it is let go, since holding it gets him off.</summary>
        private bool UsePressed()
        {
            if (_interact == null)
            {
                return false;
            }

            bool pressed = _interact.WasPressedThisFrame();
            if (pressed)
            {
                _pressedAt = Time.time;
            }

            return _player.Ride == null ? pressed : _interact.WasReleasedThisFrame() && Time.time - _pressedAt < TapSeconds;
        }

        private void Look(bool free)
        {
            if (!free)
            {
                Focus = _aimed = null;
                return;
            }

            // What the crosshair is on, else what it is near.
            Transform eye = _motor.CameraAnchor;
            Focus = Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<Spot>() is Spot on && hit.distance <= on.Reach
                    ? on
                    : Nearest(eye, hit.collider == null || hit.normal.y > 0.7f || IsHis(hit.transform) ? float.PositiveInfinity : hit.distance);
            Aim();
        }

        /// <param name="solid">How far off something stands that the crosshair is on (not the ground): nothing far is meant past it.</param>
        private Spot Nearest(Transform eye, float solid)
        {
            _spots.Clear();
            _targets.Clear();
            foreach (Spot spot in Spot.All)
            {
                _spots.Add(spot);
                _targets.Add(new Gaze.Target(spot.Point, spot.Size, spot.Reach));
            }

            while (true)
            {
                int looked = Gaze.Pick(eye.position, eye.forward, _targets, Focus != null ? _spots.IndexOf(Focus) : -1);
                if (looked < 0)
                {
                    return null;
                }

                if (!_spots[looked].NeedsSight || (Sees(eye.position, _spots[looked]) && Vector3.Distance(eye.position, _spots[looked].Point) < solid + 1f))
                {
                    return _spots[looked];
                }

                _spots.RemoveAt(looked);
                _targets.RemoveAt(looked);
            }
        }

        private bool Sees(Vector3 eye, Spot spot) =>
            !Physics.Linecast(eye, spot.Point, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.transform.IsChildOf(spot.transform) || IsHis(hit.transform)
            || Vector3.Distance(hit.point, spot.Point) < 0.7f; // the rack it hangs on

        /// <summary>A part of the player or his mount.</summary>
        private bool IsHis(Transform part) =>
            part.IsChildOf(_player.transform) || (_mount != null && part.IsChildOf(_mount.transform));

        // ------------------------------------------------------------------ ways out

        private void OnGong(MeleeCombatant by)
        {
            if (_audio != null)
            {
                _audio.PlayThrough(SoundId.Gong, Gong.Point); // it rings on into the arena
            }

            if ((by != null && by != _player) || _goTo != null || _quick.IsOpen || IsAsking)
            {
                return; // a blow that lands as he opens the list starts nothing under it
            }

            if (_audio != null)
            {
                _audio.Play(SoundId.CrowdCheer, transform.position);
            }

            DuelSettings.Field = DuelField.Colosseum; // the gong is for a fight right here
            Leave(() => DuelSettings.Scene, GongSeconds);
        }

        /// <summary>The duel on the field picked last (or on the quick list).</summary>
        public void FightAgain() => Leave(() => DuelSettings.Scene);

        public void Fight(DuelField field)
        {
            DuelSettings.Field = field;
            FightAgain();
        }

        /// <summary>The battle of squads as picked on the quick list.</summary>
        public void Battle()
        {
            BattlePlan plan = BattlePlan.FromSettings(Picks, opponentPrefab);
            BattleMatch.Prepare(plan);
            Leave(() => plan.Scene);
        }

        public void Train() => Leave(() => DuelSettings.TrainingScene);

        /// <summary>One of the towns, with nobody to fight.</summary>
        public void Visit(string scene) => Leave(() => scene);

        /// <summary>To the town where the captain has work, with nothing but what he owns.</summary>
        public void Work() => Work(GameScenes.TownExplore);

        private void Work(string town) => Leave(() => Duty.Begin(town));

        private void Leave(Func<string> where, float after = 0f)
        {
            _goTo = where;
            _goAt = Time.time + after;
            Focus = _aimed = null;
            _pause.Allowed = false;
        }

        private void AskToQuit() =>
            Ask("離開遊戲？", new MenuList().Add(MenuRow.Do("留下", StayHere)).Add(MenuRow.Do("離開", GameScenes.Quit)));

        /// <summary>At the gate of a field: everything there is to do on it.</summary>
        private void AskWhatToDo(DuelField field, string walk)
        {
            MenuList answers = new MenuList()
                .Add(MenuRow.Do("會戰", () => Go(() => _quick.OpenBattle(field, () => AskWhatToDo(field, walk)))))
                .Add(MenuRow.Do("單挑　" + Picks.TheirName, () => Go(() => Fight(field))));
            if (walk != null)
            {
                answers.Add(MenuRow.Do("接活　用自己的裝備賺錢", () => Go(() => Work(walk))));
                answers.Add(MenuRow.Do("逛街", () => Go(() => Visit(walk))));
            }

            Ask(DuelSettings.Label(field), answers.Add(MenuRow.Do("留在場上", StayHere, apart: true)));
        }

        private void Go(Action where)
        {
            StayHere(); // the question is answered
            where();
        }

        /// <param name="says">What is said about it, a paragraph each; null: nothing.</param>
        /// <param name="small">One more thing, smaller and set apart; null: nothing.</param>
        private void Ask(string question, MenuList answers, string[] says = null, string small = null)
        {
            MenuInput.Take();
            _askInput.Reset();
            _question = question;
            (_says, _small) = (says, small);
            Answers = answers;
            _pause.Allowed = false;
            Focus = _aimed = null;
            Hold(true);
        }

        private void StayHere()
        {
            MenuInput.Take();
            Answers = null;
            Hold(false);
        }

        private void Answer()
        {
            if (!MenuInput.Free)
            {
                return;
            }

            _askInput.Read();
            if (_askInput.Back)
            {
                StayHere();
            }
            else
            {
                Answers.Handle(_askInput);
            }
        }

        private void OnQuickList(bool open)
        {
            _pause.Allowed = false; // allowed again from the next frame on
            Hold(open);
        }

        /// <summary>While a list is open he stands still, and the mouse is free for it.</summary>
        private void Hold(bool held)
        {
            _reader.Suppressed = held;
            _combat.Suppressed = held;
            _reader.ManageCursor = !held;
            Cursor.lockState = held ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = held;
        }

        // ------------------------------------------------------------------ what is written

        private void OnGUI()
        {
            if (GamePause.IsPaused || _quick.IsOpen)
            {
                return;
            }

            MenuStyle.Fit();
            if (IsAsking)
            {
                if (_says != null)
                {
                    MenuPage.Draw(_question, _says, _small, Answers);
                    return;
                }

                MenuStyle.ShadeLeft(1000f);
                float y = MenuStyle.Height * 0.4f;
                MenuStyle.Word(new Rect(112f, y - 104f, 900f, 80f), _question, MenuStyle.Name);
                Answers.Draw(90f, y, 500f);
                return;
            }

            if (Event.current.type != EventType.Repaint || _goTo != null)
            {
                return;
            }

            LobbyWords.Crosshair();
            LobbyWords.Keys();
            _work.Guide.Say(_outOfSight == true); // on the sand the key is in the corner

            if (Focus != null)
            {
                LobbyWords.Name(Focus);
            }
        }
    }
}
