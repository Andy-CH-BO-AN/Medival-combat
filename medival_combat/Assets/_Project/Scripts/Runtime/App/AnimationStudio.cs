using System.Collections;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.App
{
    /// <summary>
    /// The animation studio: one fighter on an empty floor. The left panel picks his body, weapon
    /// and shield, the right one the move he plays. Changing the gear keeps the move and the
    /// camera, so the same move can be compared from the same angle. Moves repeat; time can be
    /// slowed or paused. Walking plays in place (a treadmill). He has no brain and nobody gets
    /// hurt: hit reactions are applied directly.
    /// </summary>
    public sealed class AnimationStudio : MonoBehaviour
    {
        [Tooltip("The NPC fighter to show (its brain is switched off).")]
        [SerializeField] private GameObject fighterPrefab;
        [SerializeField] private SoldierRoster soldiers;
        [SerializeField] private WeaponCatalog weapons;
        [SerializeField] private MountRoster mounts;
        [SerializeField] private StudioCamera studioCamera;

        public enum MoveKind
        {
            Idle,
            Walk,
            Run,
            WalkBack,
            StrafeLeft,
            StrafeRight,
            Swing,
            AllSwings,
            Thrust,
            Bash,
            Kick,
            Block,
            Flinch,
            Stagger,
            Knockdown,
            Death,
            Shot,
            ShieldHigh,
            ShieldOverhead,
        }

        private const float HoldBow = 0.7f;
        private const float MountWalk = 2.2f;
        private const float ViewDistance = 4.4f;
        private const float MountedViewDistance = 7.5f;

        private Mannequin _mannequin;
        private HitReactions _reactions;
        private Health _health;
        private Stamina _stamina;
        private FighterPick _pick;
        private Coroutine _running;
        private MoveKind _move = MoveKind.Idle;
        private SwingDirection _direction = SwingDirection.Down;
        private bool _repeat = true;
        private float _speed = 1f;
        private bool _paused;
        private Rect _gearPanel;  // screen pixels, y down
        private Rect _movePanel;
        private float _movePanelHeight = 760f;
        private GUIStyle _label;
        private GUIStyle _small;
        private GUIStyle _clip;

        /// <summary>The one fighter; a new one stands in his place after every change of body or gear.</summary>
        public MeleeCombatant Fighter { get; private set; }
        public FighterPick Pick => _pick;
        /// <summary>What he rides here, thrown off it or not; null on foot.</summary>
        public Mount Mount { get; private set; }
        public MoveKind CurrentMove => _move;
        public SwingDirection CurrentDirection => _direction;

        /// <summary>The spot he stands on, facing the camera (−Z).</summary>
        public Vector3 Home => Vector3.zero;
        private static readonly Quaternion Facing = Quaternion.Euler(0f, 180f, 0f);

        /// <summary>Walking speeds shown in place (m/s, body space).</summary>
        public static Vector3 TreadmillFor(MoveKind move)
        {
            switch (move)
            {
                case MoveKind.Walk: return new Vector3(0f, 0f, 1.6f);
                case MoveKind.Run: return new Vector3(0f, 0f, 4.5f);
                case MoveKind.WalkBack: return new Vector3(0f, 0f, -1.6f);
                case MoveKind.StrafeLeft: return new Vector3(-2.5f, 0f, 0f);
                case MoveKind.StrafeRight: return new Vector3(2.5f, 0f, 0f);
                default: return Vector3.zero;
            }
        }

        private void Start()
        {
            GamePause.Reset();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (studioCamera != null)
            {
                studioCamera.IsOverUi = p =>
                {
                    var pointer = new Vector2(p.x, Screen.height - p.y);
                    return _gearPanel.Contains(pointer) || _movePanel.Contains(pointer);
                };
                CenterView();
                studioCamera.Snap();
            }

            Show(default);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ the fighter

        /// <summary>Stands a fighter with this body and gear on the spot, going on with the same move.</summary>
        public void Show(FighterPick pick)
        {
            bool moved = pick.Mount > 0 != _pick.Mount > 0;
            _pick = pick.Checked(soldiers, weapons, mounts);
            _pick.Look = Mathf.Max(0, _pick.Look);
            if (_running != null)
            {
                StopCoroutine(_running);
                _running = null;
            }

            GameObject mount = Mount != null ? Mount.gameObject : null; // he may lie beside it
            FighterPick.Remove(Fighter);
            if (mount != null)
            {
                mount.SetActive(false);
                Destroy(mount);
            }

            Fighter = _pick.Stand(fighterPrefab, soldiers, weapons, transform, Home, Facing, mounts);
            Mount = Fighter.Ride;
            if (moved && studioCamera != null)
            {
                CenterView();
            }

            _mannequin = Fighter.GetComponent<Mannequin>();
            _reactions = Fighter.GetComponent<HitReactions>();
            _health = Fighter.GetComponent<Health>();
            _stamina = Fighter.GetComponent<Stamina>();
            _running = StartCoroutine(PlayOnceHeStands());
        }

        /// <summary>A new fighter pairs his bones and takes his weapon in his first frame.</summary>
        private IEnumerator PlayOnceHeStands()
        {
            yield return null;
            yield return null;
            _running = null;
            Play(_move, _direction);
        }

        private void CenterView() => studioCamera?.LookAt(Home + Vector3.up * (_pick.Mount > 0 ? 1.5f : 1.05f), _pick.Mount > 0 ? MountedViewDistance : ViewDistance);

        // ------------------------------------------------------------------ playing moves

        /// <summary>Plays the move once or over and over.</summary>
        public void SetRepeat(bool repeat) => _repeat = repeat;

        /// <summary>Starts a move (for a swing, in this direction).</summary>
        public void Play(MoveKind move, SwingDirection direction = SwingDirection.Down)
        {
            if (_running != null)
            {
                StopCoroutine(_running);
                _running = null;
            }

            _move = move;
            _direction = direction;
            ResetFighter();
            _running = StartCoroutine(Run(move));
        }

        /// <summary>The weapon and shield he holds allow this move.</summary>
        public bool CanPlay(MoveKind move) => move switch
        {
            MoveKind.Thrust => Fighter.CanThrust,
            MoveKind.Bash or MoveKind.ShieldHigh or MoveKind.ShieldOverhead => Fighter.ShieldActive && Mount == null,
            MoveKind.Kick => Mount == null,
            MoveKind.StrafeLeft or MoveKind.StrafeRight => Mount == null,
            MoveKind.Block => !Fighter.Weapon.IsBow,
            MoveKind.Shot => Fighter.Weapon.IsBow,
            _ => true,
        };

        private IEnumerator Run(MoveKind move)
        {
            if (TreadmillFor(move) != Vector3.zero)
            {
                if (Mount != null)
                {
                    Mount.Body.TreadmillSpeed = move == MoveKind.Run ? Mount.Definition.TopSpeed : move == MoveKind.Walk ? MountWalk : -MountWalk * 0.6f;
                    yield break;
                }

                _mannequin.TreadmillVelocity = TreadmillFor(move);
                yield break;
            }

            if (move == MoveKind.Idle)
            {
                yield break;
            }

            yield return new WaitForSeconds(0.3f);
            do
            {
                if (move == MoveKind.AllSwings)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        _direction = (SwingDirection)i;
                        yield return Once(MoveKind.Swing);
                    }
                }
                else
                {
                    yield return Once(move);
                }
            }
            while (_repeat);

            _running = null;
        }

        private IEnumerator Once(MoveKind move)
        {
            _stamina?.Refill();
            switch (move)
            {
                case MoveKind.Swing: Fighter.TryStartAttack(_direction); break;
                case MoveKind.Thrust: Fighter.TryStartThrust(); break;
                case MoveKind.Shot: Fighter.TryStartDraw(); break;
                case MoveKind.Bash: Fighter.TryStartBash(); break;
                case MoveKind.Kick: Fighter.TryStartKick(); break;
                case MoveKind.Block: Fighter.TryStartBlock(); break;
                case MoveKind.ShieldHigh: Fighter.HoldShieldUp(ShieldHold.High); break;
                case MoveKind.ShieldOverhead: Fighter.HoldShieldUp(ShieldHold.Overhead); break;
                case MoveKind.Flinch: _reactions?.React(HitReactionTier.Flinch, BlowFromFront(0f, false)); break;
                case MoveKind.Stagger: _reactions?.React(HitReactionTier.Stagger, BlowFromFront(0f, false)); break;
                case MoveKind.Knockdown: _reactions?.React(HitReactionTier.Knockdown, BlowFromFront(0f, false)); break;
                case MoveKind.Death: _health?.ApplyHit(BlowFromFront(float.PositiveInfinity, true)); break;
            }

            // A bow is drawn by any attack: hold it a moment, then loose.
            for (float waited = 0f; waited < 6f && Fighter.IsDrawing; waited += Time.deltaTime)
            {
                if (Fighter.HeldAtFullDraw >= HoldBow)
                {
                    Fighter.ReleaseShot();
                }

                yield return null;
            }

            switch (move)
            {
                case MoveKind.Block:
                    yield return new WaitForSeconds(1.4f);
                    Fighter.EndBlock();
                    yield return new WaitForSeconds(0.7f);
                    break;

                case MoveKind.ShieldHigh:
                case MoveKind.ShieldOverhead:
                    // Standing, on the march, and a thrust from behind it.
                    yield return new WaitForSeconds(1.6f);
                    _mannequin.TreadmillVelocity = TreadmillFor(MoveKind.Walk);
                    yield return new WaitForSeconds(3f);
                    _mannequin.TreadmillVelocity = null;
                    Fighter.TryStartThrust();
                    yield return new WaitForSeconds(1.8f);
                    Fighter.HoldShieldUp(ShieldHold.AtHisSide);
                    yield return new WaitForSeconds(0.7f);
                    break;

                case MoveKind.Flinch:
                    yield return new WaitForSeconds(1f);
                    break;

                case MoveKind.Stagger:
                    yield return new WaitForSeconds(1.6f);
                    break;

                case MoveKind.Knockdown:
                    yield return new WaitForSeconds(0.5f);
                    for (float waited = 0f; waited < 10f && (_mannequin.IsLimp || _mannequin.IsGettingUp); waited += Time.deltaTime)
                    {
                        yield return null;
                    }

                    yield return new WaitForSeconds(1f);
                    break;

                case MoveKind.Death:
                    yield return new WaitForSeconds(3f);
                    _health?.Revive();
                    yield return new WaitForSeconds(0.8f);
                    break;

                default:
                    for (float waited = 0f; waited < 6f && Fighter.IsAttacking; waited += Time.deltaTime)
                    {
                        yield return null;
                    }

                    yield return new WaitForSeconds(0.6f);
                    break;
            }

            GoHome();
        }

        /// <summary>A blow landing on the chest from in front, pushing the fighter back.</summary>
        private HitInfo BlowFromFront(float damage, bool lethal)
        {
            Transform body = Fighter.transform;
            Vector3 point = body.position + Vector3.up * 1.3f + body.forward * 0.15f;
            return new HitInfo(lethal ? BodyZone.Head : BodyZone.Torso, damage, lethal, point, -body.forward, 5f, null, null);
        }

        /// <summary>Back on his feet, on his spot, doing nothing.</summary>
        private void ResetFighter()
        {
            _mannequin.TreadmillVelocity = null;
            if (Mount != null)
            {
                _mannequin.TreadmillVelocity = Vector3.zero;
                Mount.Body.TreadmillSpeed = null;
            }

            Fighter.EndBlock();
            Fighter.HoldShieldUp(ShieldHold.AtHisSide);
            if (Fighter.IsAttacking)
            {
                Fighter.Stun(0.01f);
            }

            if (_health != null && (_health.IsDead || _mannequin.IsLimp || _mannequin.IsGettingUp))
            {
                _health.Revive(); // also stands a knocked-down fighter straight back up
            }

            _stamina?.Refill();
            GoHome();
        }

        private void GoHome()
        {
            if (_mannequin.IsLimp || _mannequin.IsGettingUp)
            {
                return;
            }

            if (Fighter.Ride != null)
            {
                return; // the mount stands on the spot
            }

            var controller = Fighter.GetComponent<CharacterController>();
            bool was = controller != null && controller.enabled;
            if (was)
            {
                controller.enabled = false;
            }

            Fighter.transform.SetPositionAndRotation(Home, Facing);
            if (was)
            {
                controller.enabled = true;
            }

            if (Mount != null)
            {
                Rider.Of(Fighter).Mount(Mount, atOnce: true); // back in the saddle
            }
        }

        // ------------------------------------------------------------------ controls

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                SetPaused(!_paused);
            }

            if (keyboard.fKey.wasPressedThisFrame)
            {
                CenterView();
            }

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                GameScenes.ToMainMenu();
            }
        }

        private void SetSpeed(float speed)
        {
            _speed = speed;
            Time.timeScale = _paused ? 0f : _speed;
        }

        private void SetPaused(bool paused)
        {
            _paused = paused;
            Time.timeScale = _paused ? 0f : _speed;
        }

        private static readonly (MoveKind move, string label)[] Locomotion =
        {
            (MoveKind.Idle, "待機"), (MoveKind.Walk, "走"), (MoveKind.Run, "跑"),
            (MoveKind.WalkBack, "後退"), (MoveKind.StrafeLeft, "左移"), (MoveKind.StrafeRight, "右移"),
        };

        private static readonly (MoveKind move, string label)[] Others =
        {
            (MoveKind.Thrust, "刺擊"), (MoveKind.Bash, "盾擊"), (MoveKind.Kick, "踢"),
            (MoveKind.Block, "格擋"), (MoveKind.Flinch, "受擊"), (MoveKind.Stagger, "踉蹌"),
            (MoveKind.Knockdown, "擊倒"), (MoveKind.Death, "死亡"), (MoveKind.Shot, "射箭"),
            (MoveKind.ShieldHigh, "高舉盾"), (MoveKind.ShieldOverhead, "舉盾過頭"),
        };

        // The compass: blade travel, in the fighter's own left and right.
        private static readonly (SwingDirection direction, string label)[,] Compass =
        {
            { (SwingDirection.UpLeft, "↖"), (SwingDirection.Up, "↑"), (SwingDirection.UpRight, "↗") },
            { (SwingDirection.Left, "←"), (SwingDirection.Down, ""), (SwingDirection.Right, "→") },
            { (SwingDirection.DownLeft, "↙"), (SwingDirection.Down, "↓"), (SwingDirection.DownRight, "↘") },
        };

        private void OnGUI()
        {
            EnsureStyles();
            MenuStyle.Fit();
            const float margin = 28f;
            float w = MenuStyle.Width, h = MenuStyle.Height;

            Shadowed(new Rect(margin, 18f, 400f, 44f), "動畫檢視室", MenuStyle.Heading);
            FighterPick pick = _pick;
            _gearPanel = InPixels(new Rect(margin, 70f, FighterPicker.Width, FighterPicker.Height(soldiers, weapons, mounts, false)));
            if (FighterPicker.Draw(margin, 70f, "角色和裝備", ref pick, soldiers, weapons, mounts, false))
            {
                Show(pick);
            }

            const float moveWidth = 400f;
            var panel = new Rect(w - margin - moveWidth, 70f, moveWidth, _movePanelHeight);
            _movePanel = InPixels(panel);
            DrawMoves(panel);

            // Who does what, under his feet.
            WeaponDefinition weapon = weapons.Get(_pick.Weapon);
            string gear = _pick.Shield > 0 ? weapon.DisplayName + "＋" + weapons.Shield(_pick.Shield).DisplayName : weapon.DisplayName;
            Shadowed(new Rect(w * 0.5f - 300f, h - 104f, 600f, 34f), soldiers.Name(_pick.Look) + "・" + gear + (_pick.Mount > 0 ? "・" + mounts.Name(_pick.Mount) : ""), _label);
            Shadowed(new Rect(w * 0.5f - 300f, h - 70f, 600f, 28f), ClipLine(), _clip);
        }

        private static Rect InPixels(Rect r) =>
            new Rect(r.x * MenuStyle.Scale, r.y * MenuStyle.Scale, r.width * MenuStyle.Scale, r.height * MenuStyle.Scale);

        private void DrawMoves(Rect panel)
        {
            const float pad = 16f;
            float width = panel.width - 2f * pad;
            MenuStyle.Panel(panel);
            float x = panel.x + pad;
            float y = panel.y + pad;
            GUI.Label(new Rect(x, y, width, 36f), "動作", MenuStyle.Heading);
            y += 44f;

            GUI.Label(new Rect(x, y, width, 28f), "移動（原地）", MenuStyle.Section);
            y += 34f;
            y = Buttons(Locomotion, x, y, width);

            GUI.Label(new Rect(x, y, width, 28f), "揮砍（刀的走向）", MenuStyle.Section);
            y += 30f;
            GUI.Label(new Rect(x, y, width, 22f), "以角色自己的左右為準，從正面看是相反的", _small);
            y += 28f;
            const float compassCell = 72f, compassRow = 44f;
            float compassX = x + (width - compassCell * 3f - 16f) * 0.5f;
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    var rect = new Rect(compassX + c * (compassCell + 8f), y + r * (compassRow + 8f), compassCell, compassRow);
                    if (r == 1 && c == 1)
                    {
                        if (MenuStyle.Toggle(rect, "輪播", _move == MoveKind.AllSwings))
                        {
                            Play(MoveKind.AllSwings);
                        }

                        continue;
                    }

                    (SwingDirection direction, string label) = Compass[r, c];
                    bool on = (_move == MoveKind.Swing || _move == MoveKind.AllSwings) && _direction == direction;
                    if (MenuStyle.Toggle(rect, label, on))
                    {
                        Play(MoveKind.Swing, direction);
                    }
                }
            }

            y += 3f * (compassRow + 8f) + 6f;
            GUI.Label(new Rect(x, y, width, 28f), "其他", MenuStyle.Section);
            y += 34f;
            y = Buttons(Others, x, y, width);

            GUI.Label(new Rect(x, y, width, 28f), "速度", MenuStyle.Section);
            y += 34f;
            float[] speeds = { 0.1f, 0.25f, 0.5f, 1f };
            float speedCell = (width - 8f * 3f) / 4f;
            for (int i = 0; i < speeds.Length; i++)
            {
                if (MenuStyle.Toggle(new Rect(x + i * (speedCell + 8f), y, speedCell, 38f), speeds[i] + "×", Mathf.Approximately(_speed, speeds[i])))
                {
                    SetSpeed(speeds[i]);
                }
            }

            y += 46f;
            float half = (width - 8f) * 0.5f;
            if (MenuStyle.Toggle(new Rect(x, y, half, 38f), _paused ? "繼續（空白鍵）" : "暫停（空白鍵）", _paused))
            {
                SetPaused(!_paused);
            }

            if (MenuStyle.Toggle(new Rect(x + half + 8f, y, half, 38f), _repeat ? "重複播放：開" : "重複播放：關", _repeat))
            {
                _repeat = !_repeat;
                if (_repeat && _running == null)
                {
                    Play(_move, _direction);
                }
            }

            y += 46f;
            if (MenuStyle.Toggle(new Rect(x, y, half, 38f), "回到中間（F）", false))
            {
                CenterView();
            }

            if (MenuStyle.Toggle(new Rect(x + half + 8f, y, half, 38f), "回到場上（Esc）", false))
            {
                GameScenes.ToMainMenu();
            }

            y += 46f;
            GUI.Label(new Rect(x, y, width, 46f), "拖曳：轉視角　兩指滑動：遠近\nWASD／方向鍵：移動鏡頭", _small);
            _movePanelHeight = y + 46f + pad - panel.y;
        }

        /// <summary>A grid of moves; one that his gear does not allow is dimmed.</summary>
        private float Buttons((MoveKind move, string label)[] list, float x, float y, float width)
        {
            const int perRow = 3;
            float cell = (width - 8f * (perRow - 1)) / perRow;
            bool was = GUI.enabled;
            for (int i = 0; i < list.Length; i++)
            {
                GUI.enabled = was && CanPlay(list[i].move);
                var rect = new Rect(x + i % perRow * (cell + 8f), y + i / perRow * 46f, cell, 38f);
                if (MenuStyle.Toggle(rect, list[i].label, _move == list[i].move))
                {
                    Play(list[i].move);
                }
            }

            GUI.enabled = was;
            return y + Mathf.Ceil(list.Length / (float)perRow) * 46f + 6f;
        }

        /// <summary>What the fighter plays for the current move, or why he cannot.</summary>
        public string ClipLine()
        {
            WeaponDefinition weapon = Fighter.Weapon;
            AttackKind kind;
            switch (_move)
            {
                case MoveKind.Swing:
                case MoveKind.AllSwings:
                    if (weapon.IsBow)
                    {
                        return "（弓只射箭）" + SoldierAnimation.BowDraw.Clip;
                    }

                    if (weapon.IsBareHanded)
                    {
                        return "（空手只出拳）" + SoldierAnimation.Punch.Clip + (Fighter.PunchingLeft ? "・左" : "・右");
                    }

                    if (!weapon.AllowsSwings)
                    {
                        return "（只刺）" + SoldierAnimation.For(AttackKind.Thrust, SwingDirection.Down, weapon).Move.Clip;
                    }

                    kind = AttackKind.Swing;
                    break;
                case MoveKind.Thrust:
                    if (!Fighter.CanThrust) return "（這把不能刺）";
                    kind = AttackKind.Thrust;
                    break;
                case MoveKind.Bash:
                    if (!Fighter.ShieldActive) return "（沒有盾）";
                    kind = AttackKind.Bash;
                    break;
                case MoveKind.Shot:
                    if (!weapon.IsBow) return "（只有弓能射）";
                    kind = AttackKind.Shot;
                    break;
                case MoveKind.Kick: kind = AttackKind.Kick; break;
                case MoveKind.Block: return weapon.IsBow ? "（弓不能擋）" : "Melee_Blocking";
                default: return string.Empty;
            }

            SwingDirection direction = Fighter.SwingFor(_direction);
            SoldierAnimation.Pick pick = SoldierAnimation.For(kind, direction, weapon);
            string clip = pick.Move.Clip;
            if (kind == AttackKind.Swing && direction != _direction)
            {
                clip = "（不由下往上：改 " + direction.Arrow() + "）" + clip;
            }

            if (pick.Mirrored) clip += "・鏡像";
            if (pick.Reversed) clip += "・倒放";
            return clip;
        }

        private static void Shadowed(Rect rect, string text, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            Color color = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        private void EnsureStyles()
        {
            if (_label != null)
            {
                return;
            }

            _label = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _label.normal.textColor = Color.white;
            _small = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            _small.normal.textColor = new Color(0.92f, 0.9f, 0.85f);
            _clip = new GUIStyle(_small) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        }
    }
}
