using System;
using MedievalCombat.Characters;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Turns the Attack button into a directional swing. The direction is the way the mouse
    /// (or right stick) moved during the last short window before the click, snapped to 8
    /// directions: flick down for an overhead, right-to-left for a forehand, and so on.
    /// With no recent movement the last direction is reused.
    ///
    /// The Thrust button (Q, middle click) drives the point straight at the crosshair instead.
    /// SwitchGrip (F) changes between one and two hands on a weapon that allows both, and with a bow between the kinds of arrow. Scrolling
    /// (mouse wheel, or two fingers up / down on a trackpad) steps through the loadout, at any
    /// time except while stunned; scrolling is ignored while the block is held and just after,
    /// so fingers resting for a two-finger click do not change weapon.
    ///
    /// Riding fast with a spear, holding Thrust levels it like a lance (see <see cref="UpdateThrust"/>).
    ///
    /// With a bow, hold Attack (or Thrust) to draw and let go to shoot; Block lets the string down. Sprint, which a
    /// drawn bow does not allow anyway, makes him look far along the arrow (see <see cref="UpdateFarLook"/>).
    ///
    /// Holding Block raises the weapon. A block only starts on a fresh press (buffered briefly, so
    /// a press during a recovery still counts): holding the button through an enemy swing is a
    /// normal block, pressing just before it lands is a parry. On a ladder and in the middle of a testudo
    /// it holds the shield over the head.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    [RequireComponent(typeof(MeleeCombatant))]
    public sealed class PlayerCombatInput : MonoBehaviour
    {
        [Tooltip("How far back (s) mouse movement counts towards the swing direction.")]
        [SerializeField, Range(0.03f, 0.5f)] private float directionWindow = 0.12f;
        [Tooltip("Mouse movement (pixels) needed inside the window to pick a new direction.")]
        [SerializeField, Min(0f)] private float minMousePixels = 6f;
        [Tooltip("Stick deflection needed to pick a direction with a gamepad.")]
        [SerializeField, Range(0f, 1f)] private float minStickDeflection = 0.5f;
        [SerializeField] private SwingDirection defaultDirection = SwingDirection.Left;
        [Tooltip("Ignore clicks while the cursor is free (the click that re-locks it should not attack).")]
        [SerializeField] private bool requireLockedCursor = true;
        [Tooltip("A block press is remembered this long while the weapon is busy (s).")]
        [SerializeField, Range(0f, 0.5f)] private float blockBuffer = 0.15f;
        [Tooltip("Weapons scrolling steps through. A two-way weapon is listed once, by either grip.")]
        [SerializeField] private WeaponDefinition[] loadout = new WeaponDefinition[0];
        [Tooltip("Scroll (in wheel notches) that changes weapon once; trackpad scrolling adds up to it.")]
        [SerializeField, Min(0.01f)] private float scrollPerWeapon = 1f;
        [Tooltip("After a change, further scrolling is ignored this long (s).")]
        [SerializeField, Range(0f, 1f)] private float scrollCooldown = 0.3f;
        [Tooltip("Partial scrolling is forgotten after this long without scrolling (s).")]
        [SerializeField, Range(0.05f, 1f)] private float scrollForget = 0.25f;
        [Tooltip("Scrolling is ignored while blocking and this long after (s).")]
        [SerializeField, Range(0f, 1f)] private float scrollBlockGuard = 0.3f;

        private const int HistorySize = 64;
        /// <summary>The key that looks far is not the one that sprints again until the bow has been down this long (s).</summary>
        private const float FarKeyStays = 0.6f;
        /// <summary>Whoever ran this short a while ago, also before a jump, still holds the key to run (s).</summary>
        private const float RanLately = 1f;

        private readonly Vector2[] _deltas = new Vector2[HistorySize];
        private readonly float[] _times = new float[HistorySize];
        private int _head;

        private MeleeCombatant _combatant;
        private bool _cursorWasLocked;
        private float _blockPressedAt = float.NegativeInfinity;
        private int _blockPressedIn = -2; // the frame
        private InputAction _attack;
        private InputAction _block;
        private InputAction _thrust;
        private InputAction _bash;
        private InputAction _kick;
        private InputAction _switchGrip;
        private InputAction _cycleWeapon;
        private float _scrollSum;
        private float _lastScrollTime = float.NegativeInfinity;
        private float _nextScrollChange = float.NegativeInfinity;
        private float _blockHeldUntil = float.NegativeInfinity;
        private InputAction _look;
        private bool _wantsDraw;
        private bool _drawing;
        private InputAction _sprint;
        private FirstPersonMotor _motor;
        private bool _farKey;
        private float _shotAt = float.NegativeInfinity, _ranAt = float.NegativeInfinity;
        private bool _wantsLance;
        private bool _wentOverhead;

        /// <summary>When true the player cannot attack or block (e.g. while dead).</summary>
        public bool Suppressed { get; set; }

        /// <summary>When true his hands are busy with something else, whoever else may hold him back (<see cref="Suppressed"/>).</summary>
        public bool HandsBusy { get; set; }

        /// <summary>The player changed his grip, or his weapon with the wheel, by the key for it.</summary>
        public event Action GripChanged;
        /// <summary>He took another kind of arrow.</summary>
        public event Action ArrowChanged;
        public event Action WeaponScrolled;

        /// <summary>When true the grip key is used by something else just now (giving away what is looked at).</summary>
        public bool GripBusy { get; set; }

        /// <summary>When true Block holds the shield over the head, as on a ladder: he stands in the middle of a testudo.</summary>
        public bool ShieldGoesOverhead { get; set; }

        /// <summary>He looks far along his arrow, and the view closes in on what he aims at.</summary>
        public bool LooksFar { get; private set; }

        /// <summary>The sprint key is held to look far, not to sprint.</summary>
        public bool SprintBusy => _farKey;

        public SwingDirection PredictedDirection { get; private set; }

        public WeaponDefinition[] Loadout
        {
            get => loadout;
            set => loadout = value ?? new WeaponDefinition[0];
        }

        public bool RequireLockedCursor
        {
            get => requireLockedCursor;
            set => requireLockedCursor = value;
        }

        private void Awake()
        {
            _combatant = GetComponent<MeleeCombatant>();
            _motor = GetComponent<FirstPersonMotor>();
            PredictedDirection = defaultDirection;
            if (!_combatant.HasOwnArrows)
            {
                _combatant.Arrows = Quiver.WithoutEnd(allKinds: true); // where nobody counts them he may try them all
            }

            if (_attack == null && InputSystem.actions != null)
            {
                Bind(InputSystem.actions);
            }
        }

        public void Bind(InputActionAsset actions)
        {
            InputActionMap player = actions.FindActionMap("Player", throwIfNotFound: true);
            _attack = player.FindAction("Attack", throwIfNotFound: true);
            _block = player.FindAction("Block", throwIfNotFound: true);
            _thrust = player.FindAction("Thrust", throwIfNotFound: false);
            _bash = player.FindAction("Bash", throwIfNotFound: false);
            _kick = player.FindAction("Kick", throwIfNotFound: false);
            _switchGrip = player.FindAction("SwitchGrip", throwIfNotFound: false);
            _cycleWeapon = player.FindAction("CycleWeapon", throwIfNotFound: false);
            _look = player.FindAction("Look", throwIfNotFound: true);
            _sprint = player.FindAction("Sprint", throwIfNotFound: false);
            player.Enable();
        }

        private void OnDisable() => LooksFar = _farKey = false;

        private void Update()
        {
            if (_attack == null)
            {
                return;
            }

            if (MedievalCombat.App.GamePause.IsPaused)
            {
                _cursorWasLocked = false; // the click on 繼續 must not also swing
                _combatant.EndBlock();
                _combatant.LowerLance();
                PutDown();
                return;
            }

            RecordLook();
            UpdatePredictedDirection();

            // Use last frame's lock state: the click that re-locks the cursor must not also swing.
            bool cursorOk = !requireLockedCursor || _cursorWasLocked;
            _cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
            if (Suppressed || HandsBusy || !cursorOk)
            {
                _combatant.EndBlock();
                _combatant.HoldShieldOverhead(false);
                _combatant.LowerLance();
                PutDown();
                return;
            }

            UpdateBlock();
            UpdateScroll();
            bool drew = _drawing;
            if (_combatant.HasBow)
            {
                UpdateBow();
            }
            else if (_attack.WasPressedThisFrame())
            {
                _combatant.TryStartAttack(PredictedDirection);
            }
            else if (_thrust != null)
            {
                UpdateThrust();
            }

            if (_bash != null && _bash.WasPressedThisFrame())
            {
                _combatant.TryStartBash();
            }
            else if (_kick != null && _kick.WasPressedThisFrame())
            {
                _combatant.TryStartKick();
            }
            else if (!GripBusy && _switchGrip != null && _switchGrip.WasPressedThisFrame())
            {
                if (_combatant.HasBow)
                {
                    if (_combatant.TryNock(_combatant.Arrows.Next))
                    {
                        ArrowChanged?.Invoke();
                    }
                }
                else if (_combatant.TrySwitchGrip())
                {
                    GripChanged?.Invoke();
                }
            }

            UpdateFarLook(_drawing && !drew);
        }

        /// <summary>
        /// Sprint, pressed while the bow is drawn, looks far for as long as it is held: also while the arrow flies and
        /// the next one is nocked, and on from there with the next draw. Held since before the draw it counts for
        /// whoever stood or walked, but not for one who came running or gallops: he did not ask to look.
        /// </summary>
        private void UpdateFarLook(bool drawsNow)
        {
            bool shoots = _combatant.HasBow && _combatant.CurrentAttack == AttackKind.Shot
                && _combatant.CurrentPhase is (MeleeCombatant.Phase.Windup or MeleeCombatant.Phase.Release or MeleeCombatant.Phase.Recovery);
            if (shoots)
            {
                _shotAt = Time.time;
            }

            if (_motor != null && _motor.IsSprinting)
            {
                _ranAt = Time.time;
            }

            if (_sprint == null || !_sprint.IsPressed() || !_combatant.HasBow || Time.time > _shotAt + FarKeyStays)
            {
                _farKey = false;
            }
            else if (_combatant.IsDrawing
                && (_sprint.WasPressedThisFrame() || (drawsNow && _combatant.Ride == null && Time.time > _ranAt + RanLately)))
            {
                _farKey = true;
            }

            LooksFar = _farKey && shoots;
        }

        /// <summary>
        /// A press thrusts. Riding fast with a long weapon, holding it levels the weapon like a lance
        /// instead (also when the mount only gathers speed while it is held); letting go raises it.
        /// One hold is one lance: after it has struck, a new press is needed.
        /// </summary>
        private void UpdateThrust()
        {
            if (_thrust.WasPressedThisFrame())
            {
                _wantsLance = true;
                if (!_combatant.CanCouch)
                {
                    _combatant.TryStartThrust();
                }
            }

            if (!_thrust.IsPressed())
            {
                _wantsLance = false;
                _combatant.LowerLance();
            }
            else if (_wantsLance && _combatant.CanCouch && _combatant.TryCouchLance())
            {
                _wantsLance = false;
            }
        }

        /// <summary>
        /// The bow: hold Attack (or Thrust, so a trackpad finger is free to aim) to draw, let go to
        /// shoot, press Block to let the string down. Held while the next arrow is being nocked, it
        /// draws as soon as it can.
        /// </summary>
        private void UpdateBow()
        {
            bool pressed = _attack.WasPressedThisFrame() || (_thrust != null && _thrust.WasPressedThisFrame());
            bool held = _attack.IsPressed() || (_thrust != null && _thrust.IsPressed());
            if (_block.WasPressedThisFrame())
            {
                LetDown();
                return;
            }

            if (_drawing && !_combatant.IsDrawing)
            {
                // Struck, or the arm gave out: a new press is needed.
                _drawing = false;
                _wantsDraw = false;
            }

            _wantsDraw = held && (_wantsDraw || pressed);
            if (_drawing && !held)
            {
                _drawing = false;
                _combatant.ReleaseShot();
            }
            else if (_wantsDraw && !_drawing)
            {
                _drawing = _combatant.TryStartDraw();
            }
        }

        /// <summary>He may do nothing just now: no arrow, and no looking along it.</summary>
        private void PutDown()
        {
            LooksFar = _farKey = false;
            LetDown();
        }

        private void LetDown()
        {
            _drawing = false;
            _wantsDraw = false;
            _combatant.CancelDraw();
        }

        private void UpdateScroll()
        {
            if (_cycleWeapon == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (_block.IsPressed())
            {
                _blockHeldUntil = now;
            }

            float scroll = _cycleWeapon.ReadValue<float>();
            if (now - _lastScrollTime > scrollForget)
            {
                _scrollSum = 0f;
            }

            if (Mathf.Approximately(scroll, 0f))
            {
                return;
            }

            _lastScrollTime = now;
            if (now - _blockHeldUntil < scrollBlockGuard || now < _nextScrollChange)
            {
                _scrollSum = 0f;
                return;
            }

            _scrollSum += scroll;
            if (Mathf.Abs(_scrollSum) >= scrollPerWeapon)
            {
                // Scrolling down (negative) takes the next weapon, like a weapon wheel.
                if (StepLoadout(_scrollSum < 0f ? +1 : -1))
                {
                    WeaponScrolled?.Invoke();
                }

                _scrollSum = 0f;
                _nextScrollChange = now + scrollCooldown;
            }
        }

        /// <summary>Takes the next (or previous) weapon in the loadout, mid-fight (see MeleeCombatant.TryChangeWeapon).</summary>
        public bool StepLoadout(int step)
        {
            if (loadout.Length == 0)
            {
                return false;
            }

            int current = Array.FindIndex(loadout, w => w != null
                && (w == _combatant.Weapon || w.AlternateGrip == _combatant.Weapon));
            int count = loadout.Length;
            for (int i = 1; i <= count; i++)
            {
                WeaponDefinition next = loadout[(((current < 0 ? 0 : current) + step * i) % count + count) % count];
                // Skip the weapon in hand (either grip) and a two-handed one the shield rules out.
                if (next != null && next != _combatant.Weapon && next.AlternateGrip != _combatant.Weapon
                    && _combatant.AllowsWithShield(_combatant.GripForShield(next)))
                {
                    return _combatant.TryChangeWeapon(next);
                }
            }

            return false;
        }

        private void UpdateBlock()
        {
            if (_combatant.OnLadder != null || ShieldGoesOverhead)
            {
                _wentOverhead = true;
                _combatant.EndBlock();
                _combatant.HoldShieldOverhead(_block.IsPressed());
                return;
            }

            if (_wentOverhead)
            {
                _wentOverhead = false;
                _combatant.HoldShieldOverhead(false);
            }

            if (_block.WasPressedThisFrame())
            {
                (_blockPressedAt, _blockPressedIn) = (Time.unscaledTime, Time.frameCount);
            }

            bool held = _block.IsPressed();
            if (!held)
            {
                _combatant.EndBlock();
                return;
            }

            // However long the frames are, the one after the press still counts.
            bool counts = Time.unscaledTime - _blockPressedAt <= blockBuffer || Time.frameCount <= _blockPressedIn + 1;
            if (!_combatant.IsBlocking && counts && _combatant.TryStartBlock())
            {
                (_blockPressedAt, _blockPressedIn) = (float.NegativeInfinity, -2);
            }
        }

        private void RecordLook()
        {
            Vector2 value = _look.ReadValue<Vector2>();
            if (_look.activeControl?.device is Gamepad || _look.activeControl?.device is Joystick)
            {
                // A stick is a held position: its direction is the intent, not its motion.
                if (value.magnitude >= minStickDeflection)
                {
                    SwingDirections.TryFromScreenDelta(value, 0f, out SwingDirection stickDirection);
                    PredictedDirection = stickDirection;
                }

                return;
            }

            _head = (_head + 1) % HistorySize;
            _deltas[_head] = value;
            _times[_head] = Time.unscaledTime;
        }

        private void UpdatePredictedDirection()
        {
            float since = Time.unscaledTime - directionWindow;
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < HistorySize; i++)
            {
                int index = (_head - i + HistorySize) % HistorySize;
                if (_times[index] < since)
                {
                    break;
                }

                sum += _deltas[index];
            }

            if (SwingDirections.TryFromScreenDelta(sum, minMousePixels, out SwingDirection direction))
            {
                PredictedDirection = direction;
            }
        }
    }
}
