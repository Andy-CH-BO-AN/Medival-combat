using System;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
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
            Stab,
            Draw,
            Ride,
            Block,
            Bash,
            Kick,
            Grip,
            Scroll,
            // From here on only without words (see CueSettings): the words of a fight say these all the time.
            Mount,
            Couch,
            Sides,
            Tired,
            Hurt,
            Counts,
            Lean,
            Ladder,
            Rungs,
            // These in any style: nothing else tells of them.
            Orders,
            LookFar,
            Arrows,
            Backpack,
        }

        private const string SeenKey = "MedievalCombat.HintsSeen";
        /// <summary>A hint nobody follows goes away after this long; the next one waits this long (s).</summary>
        private const float ShowSeconds = 12f, PauseSeconds = 4f, WithdrawnSeconds = 1f;
        /// <summary>One that says what is seen, not what to press: read in this long.</summary>
        private const float ReadSeconds = 5f;
        private const float WalkMetres = 3f, RideMetres = 20f, NearMetres = 7f, GoneMetres = 9f;
        /// <summary>What cannot wait for the keys to be learnt, first of all. The rest come as they are numbered.</summary>
        private static readonly Hint[] Urgent = { Hint.Sides, Hint.Tired, Hint.Hurt, Hint.Couch, Hint.Mount, Hint.Ladder, Hint.Rungs, Hint.Counts, Hint.Lean };
        private static readonly int Count = Enum.GetValues(typeof(Hint)).Length;

        private static int _forgotten; // how often they were asked for again

        /// <summary>How long each has been on show, in all.</summary>
        private readonly float[] _shown = new float[Count];
        private MeleeCombatant _fighter;
        private PlayerCombatInput _combat;
        private PlayerInputReader _reader;
        private GUIStyle _style;
        private Vector3 _was;
        private float _walked;
        private float _ridden;
        private float _since;
        private int _asked;
        private float _quiet = 1.5f; // let him look round first
        private float _lookAgainAt;
        private bool _near;

        /// <summary>The one on show, or null.</summary>
        public Hint? Current { get; private set; }

        public static bool IsSeen(Hint hint) => (PlayerPrefs.GetInt(SeenKey, 0) & (1 << (int)hint)) != 0;

        public static void SetSeen(Hint hint)
        {
            PlayerPrefs.SetInt(SeenKey, PlayerPrefs.GetInt(SeenKey, 0) | (1 << (int)hint));
            PlayerPrefs.Save();
        }

        /// <summary>Shows them all once more, each when its time comes.</summary>
        public static void Forget()
        {
            PlayerPrefs.DeleteKey(SeenKey);
            PlayerPrefs.Save();
            MedievalCombat.Arena.TrainingLessons.Forget();
            Jobs.Wayfinder.Forget();
            _forgotten++;
        }

        private void Awake()
        {
            _fighter = GetComponent<MeleeCombatant>();
            _combat = GetComponent<PlayerCombatInput>();
            _reader = GetComponent<PlayerInputReader>();
            _asked = _forgotten;
        }

        private void OnEnable()
        {
            _was = transform.position;
            _fighter.SwingStarted += OnSwing;
            _fighter.ThrustStarted += OnStab;
            _fighter.ShotFired += OnShot;
            _fighter.BashStarted += OnBash;
            _fighter.KickStarted += OnKick;
            _combat.GripChanged += OnGrip;
            _combat.ArrowChanged += OnArrow;
            _combat.WeaponScrolled += OnScroll;
        }

        private void OnDisable()
        {
            _fighter.SwingStarted -= OnSwing;
            _fighter.ThrustStarted -= OnStab;
            _fighter.ShotFired -= OnShot;
            _fighter.BashStarted -= OnBash;
            _fighter.KickStarted -= OnKick;
            _combat.GripChanged -= OnGrip;
            _combat.ArrowChanged -= OnArrow;
            _combat.WeaponScrolled -= OnScroll;
        }

        private void OnSwing(SwingDirection direction) => Did(Hint.Swing);
        private void OnStab() => Did(Hint.Stab);
        private void OnShot(Arrow arrow) => Did(Hint.Draw);
        private void OnBash() => Did(Hint.Bash);
        private void OnKick() => Did(Hint.Kick);
        private void OnGrip() => Did(Hint.Grip);
        private void OnArrow() => Did(Hint.Arrows);
        private void OnScroll() => Did(Hint.Scroll);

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
                Current = null; // not now
                _was = transform.position;
                return;
            }

            if (_asked != _forgotten) // all of them once more
            {
                _asked = _forgotten;
                _walked = _ridden = _quiet = 0f;
                Array.Clear(_shown, 0, Count);
            }

            Measure();
            if (Current != null)
            {
                float shown = _shown[(int)Current.Value] += Time.deltaTime;
                if (shown > Seconds(Current.Value))
                {
                    Did(Current.Value);
                }
                else if (!IsRead(Current.Value) && !Fits(Current.Value))
                {
                    Current = null; // another weapon, or nobody near any more
                    _quiet = WithdrawnSeconds;
                }
            }
            else if ((_quiet -= Time.deltaTime) <= 0f)
            {
                Current = Next();
                _since = Time.time;
            }
        }

        private Hint? Next()
        {
            foreach (Hint hint in Urgent)
            {
                if (!IsSeen(hint) && Fits(hint))
                {
                    return hint;
                }
            }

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
            Hint.Stab => _fighter.Weapon != null && !_fighter.Weapon.AllowsSwings && !_fighter.HasBow,
            Hint.Draw => _fighter.HasBow,
            Hint.Ride => _fighter.Ride != null,
            Hint.Block => _near && !_fighter.HasBow,
            Hint.Bash => _near && _fighter.ShieldActive && _fighter.Ride == null,
            Hint.Kick => _near && _fighter.Ride == null,
            Hint.Grip => _fighter.CanSwitchGrip && !_combat.GripBusy,
            Hint.Scroll => _combat.Loadout.Length > 1 && !MenuInput.UsingPad, // a gamepad has no key for it
            Hint.LookFar => _fighter.HasBow && IsSeen(Hint.Draw),
            Hint.Arrows => _fighter.HasBow && _fighter.Arrows.HasChoice && !_combat.GripBusy && IsSeen(Hint.Draw),
            Hint.Backpack => _fighter.Ride == null && !_near && _walked > 25f && TryGetComponent(out Jobs.Backpack _),
            Hint.Orders => !MenuInput.UsingPad && Orders != null && Orders.IsHeard, // a gamepad has no keys for it
            _ => !CueSettings.Words && FitsWithoutWords(hint),
        };

        private static PlayerOrders Orders => BattleMatch.Active != null ? BattleMatch.Active.Orders : null;

        private bool FitsWithoutWords(Hint hint) => hint switch
        {
            Hint.Mount => _fighter.Ride == null && _fighter.TryGetComponent(out Rider rider) && rider.FindMount() != null,
            Hint.Ladder => Climber.Find(_fighter) != null,
            Hint.Rungs => _fighter.OnLadder != null,
            Hint.Couch => _fighter.CanCouch,
            Hint.Sides => AllegianceLight.IsSeen,
            Hint.Tired => !_fighter.HasBow && _fighter.Stamina != null && _fighter.Stamina.Current < _fighter.BlockStaminaCost,
            Hint.Hurt => _fighter.Health != null && _fighter.Health.Current < _fighter.Health.Max * 0.67f,
            Hint.Lean => CueSettings.Style == CueStyle.Body && IsSeen(Hint.Swing) && _fighter.Ride == null && _fighter.Weapon != null && _fighter.Weapon.AllowsSwings,
            Hint.Counts => CueSettings.Style == CueStyle.Body && SoundSettings.Enabled && BattleMatch.Active != null && BattleMatch.Active.Current == BattleMatch.State.Fighting,
            _ => false,
        };

        /// <summary>It says what is seen, not what to press: it stays until it has been read, even if the moment has passed.</summary>
        private static bool IsRead(Hint hint) => hint is Hint.Sides or Hint.Tired or Hint.Hurt or Hint.Lean;

        private static float Seconds(Hint hint) => IsRead(hint) ? ReadSeconds : ShowSeconds;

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

            if (_fighter.Ride != null && _walked > 0f && !CueSettings.Words && !IsSeen(Hint.Mount)) // not put in the saddle
            {
                Did(Hint.Mount);
            }

            if (_fighter.OnLadder != null && !CueSettings.Words && !IsSeen(Hint.Ladder))
            {
                Did(Hint.Ladder);
            }

            if (_fighter.IsAttacking && _fighter.CurrentAttack == AttackKind.Lance && !CueSettings.Words && !IsSeen(Hint.Couch))
            {
                Did(Hint.Couch);
            }

            if (BattleHud.AsksForCounts && Fits(Hint.Counts) && !IsSeen(Hint.Counts))
            {
                Did(Hint.Counts);
            }

            if (_combat.LooksFar && !IsSeen(Hint.LookFar))
            {
                Did(Hint.LookFar);
            }

            if (Orders != null && Orders.IsShown && Orders.Said.Length > 0 && !IsSeen(Hint.Orders))
            {
                Did(Hint.Orders);
            }

            if (Time.time < _lookAgainAt)
            {
                return;
            }

            _lookAgainAt = Time.time + 0.5f;
            float reach = _near ? GoneMetres : NearMetres;
            _near = false;
            foreach (DuelistBrain other in FindObjectsByType<DuelistBrain>())
            {
                _near |= other.enabled && other.TryGetComponent(out Health health) && !health.IsDead
                    && (other.transform.position - transform.position).sqrMagnitude < reach * reach;
            }
        }

        private string Words(Hint hint, bool pad) => hint switch
        {
            Hint.Walk => pad ? "左搖桿走路，右搖桿轉頭" : "WASD 走路，滑鼠轉頭",
            Hint.Swing => pad ? "右搖桿往一邊甩，按 X 就往那邊砍" : "滑鼠往一邊甩，按左鍵就往那邊砍",
            Hint.Stab => pad ? "X 往前刺，空手就是出拳" : "左鍵往前刺，空手就是出拳",
            Hint.Draw => pad ? "按住 X 拉弓，放開射箭" : "按住左鍵拉弓，放開射箭",
            Hint.Ride => pad ? "左搖桿騎，按下搖桿全速，長按 Y 下來" : "W 加速，S 減速，A D 轉彎，長按 E 下來",
            Hint.Block => pad ? "LT 格擋" : "右鍵格擋",
            Hint.Bash => pad ? "按下右搖桿，用盾撞開他" : "R 用盾撞開他",
            Hint.Kick => pad ? "十字鍵上，踢開他的格擋" : "V 踢開他的格擋",
            Hint.Grip => pad ? "LB 換成單手或雙手握" : "F 換成單手或雙手握",
            Hint.Scroll => "滾輪換武器",
            Hint.Mount => pad ? "長按 Y 上馬" : "長按 E 上馬",
            Hint.Ladder => pad ? "按 Y 爬梯子" : "按 E 爬梯子",
            Hint.Rungs => (pad ? "左搖桿上下爬，按 A 放手" : "W、S 上下爬，空白鍵放手")
                + (!_fighter.ShieldActive ? "" : pad ? "，按住 LT 舉盾護頭" : "，按住右鍵舉盾護頭"),
            Hint.Couch => pad ? "按住 RB 把騎槍放平" : "按住 Q 把騎槍放平",
            Hint.Sides => "邊緣發藍光的是自己人，發橘光的是敵人",
            Hint.Tired when CueSettings.Style == CueStyle.Signs || _fighter.Ride != null => "準心下的線斷開：快擋不住了",
            Hint.Tired => "刀往下垂、手在抖：快擋不住了",
            Hint.Lean => "刀往哪邊歪，下一刀就砍哪邊",
            Hint.Hurt when CueSettings.Style == CueStyle.Signs => "左下的線越短，傷得越重",
            Hint.Hurt => EffectSettings.Blood ? "看你的手臂：血越多，傷得越重" : "看你的手臂：傷痕越多，傷得越重",
            Hint.Orders => "按 Tab 選一群人，再按 1 叫他們跟你走、2 守住、3 進攻、4 結陣",
            Hint.LookFar => pad ? "拉弓時按下左搖桿，拉近看遠方" : "拉弓時按住 Shift，拉近看遠方",
            Hint.Arrows => pad ? "LB 換一般箭或錐頭箭，錐頭箭破甲" : "F 換一般箭或錐頭箭，錐頭箭破甲",
            Hint.Backpack => pad ? "十字鍵下，放下背包拿東西吃喝" : "B 放下背包拿東西吃喝",
            Hint.Counts => pad ? "按住 View 看兩邊還剩多少人" : "按住 Tab 看兩邊還剩多少人",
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

            float alpha = Mathf.Clamp01(Mathf.Min((Time.time - _since) / 0.4f, (Seconds(Current.Value) - _shown[(int)Current.Value]) / 0.6f));
            MenuStyle.Word(new Rect(0f, MenuStyle.Height - 170f, MenuStyle.Width, 50f), Words(Current.Value, MenuInput.UsingPad), _style, alpha);
        }
    }
}
