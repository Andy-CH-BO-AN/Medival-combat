using System;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.UI
{
    /// <summary>
    /// Says what a key does the first time it would be of use, one at a time, and never again once
    /// it was used: to walk in the first moment, to draw with the first bow, to block when the first
    /// opponent comes near. Whoever leaves one alone is not asked twice either. All of it is written
    /// down in the settings (<see cref="SettingsPage"/>), where the hints can be had again.
    /// </summary>
    [RequireComponent(typeof(MeleeCombatant), typeof(PlayerCombatInput))]
    public sealed class FirstTimeHints : MonoBehaviour
    {
        public enum Hint
        {
            Walk,
            Swing,
            Draw,
            Ride,
            Block,
            Bash,
            Kick,
            Grip,
            Scroll,
        }

        private const string SeenKey = "MedievalCombat.HintsSeen";
        /// <summary>A hint nobody follows goes away after this long; the next one waits this long (s).</summary>
        private const float ShowSeconds = 12f, PauseSeconds = 4f;
        private const float WalkMetres = 3f, RideMetres = 20f, NearMetres = 7f;
        private static readonly int Count = Enum.GetValues(typeof(Hint)).Length;

        private MeleeCombatant _fighter;
        private PlayerCombatInput _combat;
        private PlayerInputReader _reader;
        private GUIStyle _style;
        private Vector3 _was;
        private float _walked;
        private float _ridden;
        private float _shownFor;
        private float _quiet = 1.5f; // let him look round first
        private float _lookAgainAt;
        private bool _near;

        /// <summary>The one on show, or null.</summary>
        public Hint? Current { get; private set; }

        public static bool IsSeen(Hint hint) => (PlayerPrefs.GetInt(SeenKey, 0) & (1 << (int)hint)) != 0;

        public static void SetSeen(Hint hint) => PlayerPrefs.SetInt(SeenKey, PlayerPrefs.GetInt(SeenKey, 0) | (1 << (int)hint));

        /// <summary>Shows them all once more, each when its time comes.</summary>
        public static void Forget() => PlayerPrefs.DeleteKey(SeenKey);

        private void Awake()
        {
            _fighter = GetComponent<MeleeCombatant>();
            _combat = GetComponent<PlayerCombatInput>();
            _reader = GetComponent<PlayerInputReader>();
        }

        private void OnEnable()
        {
            _was = transform.position;
            _fighter.SwingStarted += OnSwing;
            _fighter.ShotFired += OnShot;
            _fighter.BashStarted += OnBash;
            _fighter.KickStarted += OnKick;
            _fighter.WeaponChanged += OnWeaponChanged;
        }

        private void OnDisable()
        {
            _fighter.SwingStarted -= OnSwing;
            _fighter.ShotFired -= OnShot;
            _fighter.BashStarted -= OnBash;
            _fighter.KickStarted -= OnKick;
            _fighter.WeaponChanged -= OnWeaponChanged;
        }

        private void OnSwing(SwingDirection direction) => Did(Hint.Swing);
        private void OnShot(Arrow arrow) => Did(Hint.Draw);
        private void OnBash() => Did(Hint.Bash);
        private void OnKick() => Did(Hint.Kick);

        /// <summary>Counts only while its hint is up: weapons also change hands without a key.</summary>
        private void OnWeaponChanged(WeaponDefinition weapon)
        {
            if (Current == Hint.Grip || Current == Hint.Scroll)
            {
                Did(Current.Value);
            }
        }

        private void Did(Hint hint)
        {
            if (!IsSeen(hint))
            {
                SetSeen(hint);
            }

            if (Current == hint)
            {
                Current = null;
                _quiet = PauseSeconds;
            }
        }

        private void Update()
        {
            if (GamePause.IsPaused || (_reader != null && _reader.Suppressed) || _combat.Suppressed || _fighter.IsDead)
            {
                Current = null; // not now; its time starts again
                _shownFor = 0f;
                _was = transform.position;
                return;
            }

            Measure();
            if (Current != null)
            {
                _shownFor += Time.deltaTime;
                if (_shownFor > ShowSeconds)
                {
                    Did(Current.Value);
                }
                else if (!Fits(Current.Value))
                {
                    Current = null; // another weapon, or nobody near any more
                }
            }
            else if ((_quiet -= Time.deltaTime) <= 0f)
            {
                Current = Next();
                _shownFor = 0f;
            }
        }

        private Hint? Next()
        {
            for (int i = 0; i < Count; i++)
            {
                var hint = (Hint)i;
                if (!IsSeen(hint) && Fits(hint))
                {
                    return hint;
                }
            }

            return null;
        }

        /// <summary>It is of use just now.</summary>
        private bool Fits(Hint hint) => hint switch
        {
            Hint.Walk => _fighter.Ride == null,
            Hint.Swing => _fighter.Weapon != null && _fighter.Weapon.AllowsSwings,
            Hint.Draw => _fighter.HasBow,
            Hint.Ride => _fighter.Ride != null,
            Hint.Block => _near && !_fighter.HasBow,
            Hint.Bash => _near && _fighter.ShieldActive && _fighter.Ride == null,
            Hint.Kick => _near && _fighter.Ride == null,
            Hint.Grip => _fighter.CanSwitchGrip && !_combat.GripBusy,
            Hint.Scroll => _combat.Loadout.Length > 1 && !MenuInput.UsingPad, // a gamepad has no key for it
            _ => false,
        };

        private void Measure()
        {
            float moved = Vector3.ProjectOnPlane(transform.position - _was, Vector3.up).magnitude;
            _was = transform.position;
            if (moved < 1f) // not put somewhere else
            {
                if (_fighter.Ride != null)
                {
                    _ridden += moved;
                }
                else
                {
                    _walked += moved;
                }
            }

            if (_walked > WalkMetres && !IsSeen(Hint.Walk))
            {
                Did(Hint.Walk);
            }

            if (_ridden > RideMetres && !IsSeen(Hint.Ride))
            {
                Did(Hint.Ride);
            }

            if (_fighter.IsBlocking && !IsSeen(Hint.Block))
            {
                Did(Hint.Block);
            }

            if (Time.time < _lookAgainAt)
            {
                return;
            }

            _lookAgainAt = Time.time + 0.5f;
            _near = false;
            foreach (DuelistBrain other in FindObjectsByType<DuelistBrain>())
            {
                _near |= other.enabled && (other.transform.position - transform.position).sqrMagnitude < NearMetres * NearMetres;
            }
        }

        private static string Words(Hint hint, bool pad) => hint switch
        {
            Hint.Walk => pad ? "左搖桿走路，右搖桿轉頭" : "WASD 走路，滑鼠轉頭",
            Hint.Swing => pad ? "右搖桿往一邊甩，按 X 就往那邊砍" : "滑鼠往一邊甩，按左鍵就往那邊砍",
            Hint.Draw => pad ? "按住 X 拉弓，放開射箭" : "按住左鍵拉弓，放開射箭",
            Hint.Ride => pad ? "左搖桿騎，按下搖桿全速，長按 Y 下來" : "W 加速，S 減速，A D 轉彎，長按 E 下來",
            Hint.Block => pad ? "LT 格擋" : "右鍵格擋",
            Hint.Bash => pad ? "按下右搖桿，用盾撞開他" : "R 用盾撞開他",
            Hint.Kick => pad ? "十字鍵上，踢開他的格擋" : "V 踢開他的格擋",
            Hint.Grip => pad ? "LB 換成單手或雙手握" : "F 換成單手或雙手握",
            Hint.Scroll => "滾輪換武器",
            _ => null,
        };

        private void OnGUI()
        {
            if (Current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            if (_style == null || _style.font != MenuStyle.RowOn.font) // the font is made anew on each Play
            {
                _style = new GUIStyle(MenuStyle.RowOn) { fontSize = 32, alignment = TextAnchor.MiddleCenter };
            }

            float alpha = Mathf.Clamp01(Mathf.Min(_shownFor / 0.4f, (ShowSeconds - _shownFor) / 0.6f));
            MenuStyle.Word(new Rect(0f, MenuStyle.Height - 170f, MenuStyle.Width, 50f), Words(Current.Value, MenuInput.UsingPad), _style, alpha);
        }
    }
}
