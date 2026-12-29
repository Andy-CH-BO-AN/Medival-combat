using System;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Jobs;
using MedievalCombat.Mounts;
using MedievalCombat.UI;
using UnityEngine;

namespace MedievalCombat.Modes
{
    /// <summary>
    /// One 1 vs 1 duel: the player against one DuelistBrain, to the death, no respawns.
    /// Countdown (both held) → fight → the first death decides it → after a short pause for the
    /// fall, 勝利 or 敗北 beside the scene of it: Enter (or A) is the same fight again, Esc (or B) goes
    /// back to where the game starts, to take something else.
    /// While the fight runs, Esc is the pause menu's.
    /// In the colosseum the gates stand open: whoever walks into one gives up, and has lost.
    /// </summary>
    public sealed class DuelMatch : MonoBehaviour
    {
        public enum State
        {
            Countdown,
            Fighting,
            Over,
        }

        [Tooltip("Empty: the object with PlayerCombatInput.")]
        [SerializeField] private Health player;
        [Tooltip("Empty: the first DuelistBrain in the scene.")]
        [SerializeField] private DuelistBrain opponent;
        [SerializeField, Min(0f)] private float countdownSeconds = 3f;
        [Tooltip("Seconds between the deciding blow and the result panel, to watch the fall.")]
        [SerializeField, Min(0f)] private float resultDelay = 1.8f;
        [Tooltip("Use the difficulty picked before the fight.")]
        [SerializeField] private bool useMenuDifficulty = true;
        [Tooltip("Weapons the picks index into; with none set, both keep the weapons they were built with.")]
        [SerializeField] private WeaponCatalog weapons;
        [Tooltip("The bodies picked before the fight.")]
        [SerializeField] private SoldierRoster soldiers;
        [Tooltip("The mounts picked before the fight.")]
        [SerializeField] private MountRoster mounts;

        /// <summary>The result stands this long before it takes a key (s).</summary>
        private const float ReadSeconds = 0.4f;

        private Health _opponentHealth;
        private MeleeCombatant _opponentFighter;
        private MeleeCombatant _playerFighter;
        private PlayerInputReader _reader;
        private PlayerCombatInput _combatInput;
        private PauseMenu _pauseMenu;
        private float _stateSince;
        private readonly MenuInput _input = new MenuInput();
        private readonly FightSignals _signals = new FightSignals();
        private MenuList _result;
        private NavGround _ground;
        private Colosseum _colosseum;
        private GUIStyle _big;
        private GUIStyle _bar;

        public State Current { get; private set; } = State.Countdown;
        public bool PlayerWon { get; private set; }
        /// <summary>He lost because he walked out of the arena.</summary>
        public bool PlayerLeft { get; private set; }
        /// <summary>The player won because his opponent did.</summary>
        public bool OpponentLeft { get; private set; }
        public bool ShowingResult => Current == State.Over && Time.time >= _stateSince + resultDelay;
        public float CountdownRemaining => Current == State.Countdown ? Mathf.Max(0f, countdownSeconds - (Time.time - _stateSince)) : 0f;
        public Health Player => player;
        public DuelistBrain Opponent => opponent;
        /// <summary>What there is to do once it is decided; null before.</summary>
        public MenuList Result => _result;

        /// <summary>On a job: what it paid, shown in place of the plain result. Set when it is decided.</summary>
        public Settlement Settlement { get; set; }

        /// <summary>Raised once, when a death, or one of them walking out, decides the duel (argument: the player won).</summary>
        public event Action<bool> Decided;

        public float CountdownSeconds
        {
            get => countdownSeconds;
            set => countdownSeconds = Mathf.Max(0f, value);
        }

        public float ResultDelay
        {
            get => resultDelay;
            set => resultDelay = Mathf.Max(0f, value);
        }

        private void Awake()
        {
            if (player == null)
            {
                PlayerCombatInput input = FindAnyObjectByType<PlayerCombatInput>();
                player = input != null ? input.GetComponent<Health>() : null;
            }

            if (opponent == null)
            {
                opponent = FindAnyObjectByType<DuelistBrain>();
            }

            if (soldiers != null) // before the bodies pair their bones, in Start
            {
                soldiers.Dress(player, PlayerKit.Pick(soldiers, weapons, mounts).Look);
                soldiers.Dress(opponent, PlayerKit.Theirs(soldiers, weapons, mounts).Look);
            }
        }

        private void Start()
        {
            GamePause.Reset();
            if (player == null || opponent == null)
            {
                Debug.LogError("[DuelMatch] needs a player and a DuelistBrain in the scene");
                enabled = false;
                return;
            }

            _reader = player.GetComponent<PlayerInputReader>();
            _combatInput = player.GetComponent<PlayerCombatInput>();
            _pauseMenu = FindAnyObjectByType<PauseMenu>();
            _opponentHealth = opponent.GetComponent<Health>();
            _opponentFighter = opponent.GetComponent<MeleeCombatant>();
            _playerFighter = player.GetComponent<MeleeCombatant>();
            if (player.TryGetComponent(out PlayerVitals vitals))
            {
                vitals.AutoRespawn = false;
            }

            if (useMenuDifficulty)
            {
                opponent.Profile = DuelSettings.Profile(Duty.Difficulty);
            }

            FighterPick mine = PlayerKit.Pick(soldiers, weapons, mounts), his = PlayerKit.Theirs(soldiers, weapons, mounts);
            if (weapons != null && weapons.Count > 0)
            {
                PlayerKit.Arm(_playerFighter, weapons, mine);
                int theirs = his.Weapon;
                int theirShield = his.Shield;
                if (his.RandomGear)
                {
                    weapons.PickRandom(new System.Random(), out theirs, out theirShield);
                }

                weapons.Arm(opponent.GetComponent<MeleeCombatant>(), theirs, theirShield);
            }

            if (mounts != null)
            {
                if (DuelSettings.AnyMounted)
                {
                    StartApart();
                }

                mounts.GiveMount(_playerFighter, mine.Mount);
                mounts.GiveMount(opponent.GetComponent<MeleeCombatant>(), his.Mount);
            }

            if (Duty.Job != null)
            {
                StartCoroutine(SendVillagersIn());
            }

            _colosseum = FindAnyObjectByType<Colosseum>();
            if (_colosseum != null)
            {
                _colosseum.BarTheTunnels();
                player.GetComponent<FirstPersonMotor>().StepAt = _colosseum.StepAt; // from seat to seat
                opponent.GetComponent<FirstPersonMotor>().StepAt = _colosseum.StepAt;
            }

            opponent.Opponent = player.GetComponent<MeleeCombatant>();
            player.Died += OnPlayerDied;
            _opponentHealth.Died += OnOpponentDied;
            Enter(countdownSeconds > 0f ? State.Countdown : State.Fighting);
        }

        /// <summary>With a rider they start as far apart as a charge needs, on a clear line, and know the way round the houses.</summary>
        private void StartApart()
        {
            DuelField field;
            Vector2 mine, theirs;
            switch (gameObject.scene.name)
            {
                case GameScenes.Duel: // along the arena, not across it
                    (field, mine, theirs) = (DuelField.Colosseum, new Vector2(-20f, 0f), new Vector2(20f, 0f));
                    break;
                case GameScenes.DuelTown: // between the south-western gate and the market
                    (field, mine, theirs) = (DuelField.MedievalTown, new Vector2(-18f, -28f), new Vector2(6.7f, 6f));
                    break;
                case GameScenes.DuelVikingTown: // the road through the square
                    (field, mine, theirs) = (DuelField.VikingTown, new Vector2(-26f, -7.6f), new Vector2(27f, 3.7f));
                    break;
                case GameScenes.DuelFortress: // up the yard from the main gate
                    (field, mine, theirs) = (DuelField.Fortress, new Vector2(-9f, -27f), new Vector2(-7f, 20f));
                    break;
                default:
                    return; // the open field is made for it
            }

            Place(player, mine, theirs);
            Place(opponent, theirs, mine);
            StartCoroutine(LearnTheGround(field));
        }

        private static void Place(Component fighter, Vector2 at, Vector2 towards)
        {
            Vector3 place = BattleGround.Above(new Vector3(at.x, 0f, at.y));
            Vector2 way = towards - at;
            fighter.GetComponent<FirstPersonMotor>().Teleport(place + Vector3.up * 0.05f, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg);
        }

        /// <summary>Nobody stands about who could be struck and turn on them.</summary>
        private static System.Collections.IEnumerator SendVillagersIn()
        {
            yield return null; // the place has been built
            foreach (TownVillagerBrain villager in FindObjectsByType<TownVillagerBrain>())
            {
                villager.gameObject.SetActive(false);
            }
        }

        private System.Collections.IEnumerator LearnTheGround(DuelField field)
        {
            yield return SendVillagersIn(); // ridden down, they would all join in
            _ground = NavGround.Build(BattleGround.Of(field));
        }

        private void OnDestroy()
        {
            if (_ground != null && NavGround.Current == _ground)
            {
                NavGround.Clear();
            }

            if (player != null)
            {
                player.Died -= OnPlayerDied;
            }

            if (_opponentHealth != null)
            {
                _opponentHealth.Died -= OnOpponentDied;
            }
        }

        private void OnPlayerDied(Health health, HitInfo hit) => Decide(false);

        private void OnOpponentDied(Health health, HitInfo hit) => Decide(true);

        /// <summary>One of them walked out: both stand where they are, and nobody is struck any more.</summary>
        private void GiveUp(bool isPlayer)
        {
            (PlayerLeft, OpponentLeft) = (isPlayer, !isPlayer);
            Decide(!isPlayer);
            opponent.enabled = false;
            SetPlayerCombat(false);
        }

        private void Decide(bool playerWon)
        {
            if (Current == State.Over)
            {
                return;
            }

            PlayerWon = playerWon;
            Enter(State.Over);
            Decided?.Invoke(playerWon);
        }

        private void Enter(State state)
        {
            Current = state;
            _stateSince = Time.time;
            switch (state)
            {
                case State.Countdown:
                    opponent.enabled = false;
                    SetPlayerCombat(false);
                    break;
                case State.Fighting:
                    opponent.enabled = true;
                    SetPlayerCombat(true);
                    break;
                case State.Over:
                    if (_pauseMenu != null)
                    {
                        _pauseMenu.Allowed = false;
                    }

                    break;
            }
        }

        /// <summary>During the countdown the player is held in place, like the opponent.</summary>
        private void SetPlayerCombat(bool on)
        {
            if (_combatInput != null)
            {
                _combatInput.Suppressed = !on;
            }

            if (_reader != null)
            {
                _reader.Suppressed = !on;
            }
        }

        private void Update()
        {
            if (Current == State.Countdown)
            {
                _signals.CountDown(CountdownRemaining, (player.transform.position + opponent.transform.position) * 0.5f);
            }

            switch (Current)
            {
                case State.Countdown when CountdownRemaining <= 0f:
                    Enter(State.Fighting);
                    break;
                case State.Fighting when _colosseum != null && _colosseum.HasLeftTheSand(player.transform.position):
                    GiveUp(isPlayer: true);
                    break;
                case State.Fighting when _colosseum != null && _colosseum.HasLeftTheSand(opponent.transform.position):
                    GiveUp(isPlayer: false);
                    break;
                case State.Over when ShowingResult:
                    HoldPlayerForResult();
                    ReadResult();
                    break;
            }
        }

        private void ReadResult()
        {
            if (_result == null)
            {
                _result = Settlement != null ? Settlement.Answers : new MenuList()
                    .Add(MenuRow.Do("再戰", () => Blink.Into(gameObject.scene.name))) // the same field again
                    .Add(MenuRow.Do("回到場上", GameScenes.ToMainMenu));
                _input.Reset();
                return;
            }

            if (Time.time < _stateSince + resultDelay + ReadSeconds)
            {
                return; // he may still be hitting keys for the fight
            }

            if (Blink.IsBusy)
            {
                return; // he has answered
            }

            _input.Read();
            if (_input.Back || MenuInput.StartPressed)
            {
                Leave();
            }
            else
            {
                _result.Handle(_input);
            }
        }

        private void Leave()
        {
            if (Settlement != null)
            {
                Settlement.Go();
            }
            else
            {
                GameScenes.ToMainMenu();
            }
        }

        /// <summary>The result panel needs the cursor; the winner stops moving.</summary>
        private void HoldPlayerForResult()
        {
            if (_reader != null)
            {
                _reader.ManageCursor = false;
                _reader.Suppressed = true;
            }

            if (_combatInput != null)
            {
                _combatInput.Suppressed = true;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnGUI()
        {
            MenuStyle.Fit();
            _big ??= new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _bar ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            float w = MenuStyle.Width;

            if (Current != State.Over || !ShowingResult)
            {
                DrawOpponentBar(w);
            }

            bool words = CueSettings.Words;
            if (Current == State.Countdown && FightSignals.WritesCountdown)
            {
                int n = Mathf.CeilToInt(CountdownRemaining);
                _big.normal.textColor = MenuStyle.Gold;
                GUI.Label(new Rect(0f, MenuStyle.Height * 0.28f, w, 80f), n > 0 ? n.ToString() : "", _big);
                if (words)
                {
                    _bar.normal.textColor = Color.white;
                    GUI.Label(new Rect(0f, MenuStyle.Height * 0.28f + 80f, w, 30f), $"對手：{DuelSettings.Label(Duty.Difficulty)}" + (_colosseum != null ? "　走進閘門就算輸" : ""), _bar);
                }
            }
            else if (words && Current == State.Fighting && Time.time < _stateSince + 1f)
            {
                _big.normal.textColor = new Color(1f, 0.85f, 0.4f, 1f - (Time.time - _stateSince));
                GUI.Label(new Rect(0f, MenuStyle.Height * 0.28f, w, 80f), "開打！", _big);
            }
            else if (ShowingResult && _result != null)
            {
                DrawResult();
            }
        }

        private void DrawOpponentBar(float w)
        {
            if (_opponentHealth == null)
            {
                return;
            }

            if (!CueSettings.Words)
            {
                if (CueSettings.Style == CueStyle.Signs || IsFoughtFromAfar)
                {
                    DrawOpponentSigns(w);
                }

                return; // otherwise he shows it himself
            }

            const float width = 420f;
            var back = new Rect((w - width) * 0.5f, 24f, width, 18f);
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(back, Texture2D.whiteTexture);
            GUI.color = new Color(0.75f, 0.15f, 0.12f);
            float fill = Mathf.Clamp01(_opponentHealth.Current / _opponentHealth.Max);
            GUI.DrawTexture(new Rect(back.x + 2f, back.y + 2f, (width - 4f) * fill, back.height - 4f), Texture2D.whiteTexture);
            float below = back.yMax;
            Mount mount = _opponentFighter != null ? _opponentFighter.Ride : null;
            if (mount != null)
            {
                var under = new Rect(back.x + width * 0.2f, below + 3f, width * 0.6f, 10f);
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
                GUI.DrawTexture(under, Texture2D.whiteTexture);
                GUI.color = new Color(0.62f, 0.42f, 0.22f);
                GUI.DrawTexture(new Rect(under.x + 2f, under.y + 2f, (under.width - 4f) * Mathf.Clamp01(mount.Health.Current / mount.Health.Max), under.height - 4f), Texture2D.whiteTexture);
                below = under.yMax;
            }

            GUI.color = previous;
            _bar.normal.textColor = Color.white;
            GUI.Label(new Rect(back.x, below, width, 22f), mount != null ? "對手和坐騎" : "對手", _bar);
        }

        /// <summary>With a bow or a mount on either side his wounds are mostly too far off to be seen.</summary>
        private bool IsFoughtFromAfar =>
            IsFar(_opponentFighter) || IsFar(_playerFighter);

        private static bool IsFar(MeleeCombatant one) => one != null && (one.HasBow || one.Ride != null);

        /// <summary>How he and his mount are, without words: thin bars, once they are hurt.</summary>
        private void DrawOpponentSigns(float w)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            if (_opponentHealth.Current < _opponentHealth.Max)
            {
                CombatSigns.Thin(new Rect(w * 0.5f - 130f, 24f, 260f, 6f), _opponentHealth.Current / _opponentHealth.Max, CombatSigns.Plain);
            }

            Mount mount = _opponentFighter != null ? _opponentFighter.Ride : null;
            if (mount != null && mount.Health.Current < mount.Health.Max)
            {
                CombatSigns.Thin(new Rect(w * 0.5f - 80f, 38f, 160f, 4f), mount.Health.Current / mount.Health.Max, CombatSigns.Plain);
            }
        }

        private static string Ground(string scene) => scene switch
        {
            GameScenes.FieldDuel => "草地",
            GameScenes.DuelTown => "城鎮的廣場",
            GameScenes.DuelVikingTown => "城鎮的雪地",
            GameScenes.DuelFortress => "堡壘的中庭",
            _ => "競技場",
        };

        private void DrawResult()
        {
            if (Settlement != null)
            {
                Settlement.Draw();
                return;
            }

            const float left = 90f, width = 700f;
            MenuStyle.ShadeLeft(1150f);
            float y = MenuStyle.Height * 0.36f;
            MenuStyle.Word(new Rect(left + 22f, y - 146f, width, 80f), PlayerWon ? "勝利" : "敗北", MenuStyle.Name, PlayerWon ? MenuStyle.Gold : MenuStyle.Blood);
            MenuStyle.Word(new Rect(left + 24f, y - 62f, width, 34f),
                OpponentLeft ? "對手走進閘門，離開了比賽" : PlayerWon ? "你擊敗了對手" : PlayerLeft ? "你走進閘門，離開了比賽" : $"你倒在了{Ground(gameObject.scene.name)}上", MenuStyle.Row, 0.8f);
            _result.Draw(left, y, width);
        }
    }
}
