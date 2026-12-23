using System;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Modes
{
    /// <summary>
    /// One 1 vs 1 duel: the player against one DuelistBrain, to the death, no respawns.
    /// Countdown (both held) → fight → the first death decides it → after a short pause for the
    /// fall, a result panel: 勝利 / 敗北, 再戰 or 回主選單; Esc also goes to the main menu.
    /// While the fight runs, Esc is the pause menu's.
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
        [Tooltip("Use the difficulty picked in the main menu.")]
        [SerializeField] private bool useMenuDifficulty = true;
        [Tooltip("Weapons the menu indexes into; with none set, both keep the weapons they were built with.")]
        [SerializeField] private WeaponCatalog weapons;
        [Tooltip("The bodies picked in the main menu.")]
        [SerializeField] private SoldierRoster soldiers;
        [Tooltip("The mounts picked in the main menu. Empty where there is no room to ride.")]
        [SerializeField] private MountRoster mounts;

        private Health _opponentHealth;
        private MeleeCombatant _opponentFighter;
        private PlayerInputReader _reader;
        private PlayerCombatInput _combatInput;
        private PauseMenu _pauseMenu;
        private float _stateSince;
        private GUIStyle _big;
        private GUIStyle _bar;

        public State Current { get; private set; } = State.Countdown;
        public bool PlayerWon { get; private set; }
        public bool ShowingResult => Current == State.Over && Time.time >= _stateSince + resultDelay;
        public float CountdownRemaining => Current == State.Countdown ? Mathf.Max(0f, _stateSince + countdownSeconds - Time.time) : 0f;
        public Health Player => player;
        public DuelistBrain Opponent => opponent;

        /// <summary>Raised once, when a death decides the duel (argument: the player won).</summary>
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
                soldiers.Dress(player, DuelSettings.PlayerLook);
                soldiers.Dress(opponent, DuelSettings.OpponentLook);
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
            if (player.TryGetComponent(out PlayerVitals vitals))
            {
                vitals.AutoRespawn = false;
            }

            if (useMenuDifficulty)
            {
                opponent.Profile = DuelSettings.Profile(DuelSettings.Difficulty);
            }

            if (weapons != null && weapons.Count > 0)
            {
                weapons.Arm(player.GetComponent<MeleeCombatant>(), DuelSettings.PlayerWeapon, DuelSettings.PlayerShield);
                int theirs = DuelSettings.OpponentWeapon;
                int theirShield = DuelSettings.OpponentShield;
                if (DuelSettings.OpponentRandom)
                {
                    weapons.PickRandom(new System.Random(), out theirs, out theirShield);
                }

                weapons.Arm(opponent.GetComponent<MeleeCombatant>(), theirs, theirShield);
            }

            if (mounts != null)
            {
                mounts.GiveMount(player.GetComponent<MeleeCombatant>(), DuelSettings.PlayerMount);
                mounts.GiveMount(opponent.GetComponent<MeleeCombatant>(), DuelSettings.OpponentMount);
            }

            opponent.Opponent = player.GetComponent<MeleeCombatant>();
            player.Died += OnPlayerDied;
            _opponentHealth.Died += OnOpponentDied;
            Enter(countdownSeconds > 0f ? State.Countdown : State.Fighting);
        }

        private void OnDestroy()
        {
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
            switch (Current)
            {
                case State.Countdown when Time.time >= _stateSince + countdownSeconds:
                    Enter(State.Fighting);
                    break;
                case State.Over when ShowingResult:
                    HoldPlayerForResult();
                    Keyboard keyboard = Keyboard.current;
                    if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                    {
                        GameScenes.ToMainMenu();
                    }

                    break;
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

            if (Current == State.Countdown)
            {
                int n = Mathf.CeilToInt(CountdownRemaining);
                _big.normal.textColor = MenuStyle.Gold;
                GUI.Label(new Rect(0f, MenuStyle.Height * 0.28f, w, 80f), n > 0 ? n.ToString() : "", _big);
                _bar.normal.textColor = Color.white;
                GUI.Label(new Rect(0f, MenuStyle.Height * 0.28f + 80f, w, 30f), $"對手：{DuelSettings.Label(DuelSettings.Difficulty)}", _bar);
            }
            else if (Current == State.Fighting && Time.time < _stateSince + 1f)
            {
                _big.normal.textColor = new Color(1f, 0.85f, 0.4f, 1f - (Time.time - _stateSince));
                GUI.Label(new Rect(0f, MenuStyle.Height * 0.28f, w, 80f), "開打！", _big);
            }
            else if (ShowingResult)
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

        private static string Ground(string scene) => scene switch
        {
            GameScenes.FieldDuel => "草地",
            GameScenes.DuelTown => "城鎮的廣場",
            GameScenes.DuelVikingTown => "城鎮的雪地",
            _ => "競技場",
        };

        private void DrawResult()
        {
            MenuStyle.Shade(0.35f);
            const float width = 400f;
            float x = (MenuStyle.Width - width) * 0.5f;
            float y = MenuStyle.Height * 0.26f;
            MenuStyle.Panel(new Rect(x - 30f, y - 20f, width + 60f, 330f));
            _big.normal.textColor = PlayerWon ? MenuStyle.Gold : new Color(0.85f, 0.25f, 0.2f);
            GUI.Label(new Rect(x, y, width, 90f), PlayerWon ? "勝利" : "敗北", _big);
            GUI.Label(new Rect(x, y + 90f, width, 30f),
                PlayerWon ? "你擊敗了對手" : $"你倒在了{Ground(gameObject.scene.name)}上", MenuStyle.Text);

            if (GUI.Button(new Rect(x, y + 140f, width, 56f), "再戰", MenuStyle.Button))
            {
                GameScenes.Load(gameObject.scene.name); // the same field again
            }

            if (GUI.Button(new Rect(x, y + 206f, width, 56f), "回主選單", MenuStyle.Button))
            {
                GameScenes.ToMainMenu();
            }

            GUI.Label(new Rect(x, y + 270f, width, 26f), "按 Esc 回主選單", MenuStyle.Text);
        }
    }
}
