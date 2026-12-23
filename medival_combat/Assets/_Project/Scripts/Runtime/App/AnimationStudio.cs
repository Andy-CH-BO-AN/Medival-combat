using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.App
{
    /// <summary>
    /// The animation studio: the soldier looks (rows, four at a time) holding every weapon of the menu, with and
    /// without the shield (columns), all playing the move picked on the panel together, so the
    /// same move can be compared across weapons and bodies. Moves repeat; time can be slowed or
    /// paused. Walking plays in place (a treadmill). The fighters have no brains and nobody gets
    /// hurt: hit reactions are applied directly.
    /// </summary>
    public sealed class AnimationStudio : MonoBehaviour
    {
        [Tooltip("The NPC fighter to fill the studio with (its brain is switched off).")]
        [SerializeField] private GameObject fighterPrefab;
        [Tooltip("The soldier looks, one row each, a few rows at a time.")]
        [SerializeField] private SoldierRoster soldiers;
        [Tooltip("The weapons (and shield) to show, one column per weapon and per weapon with the shield.")]
        [SerializeField] private WeaponCatalog weapons;
        [SerializeField] private StudioCamera studioCamera;
        [SerializeField, Min(1f)] private float columnSpacing = 3.2f;
        [SerializeField, Min(1f)] private float rowSpacing = 4f;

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
        }

        private const float HoldBow = 0.7f;

        /// <summary>Rows on the floor together: the whole roster would be over two hundred fighters.</summary>
        public const int RowsAtOnce = 4;

        /// <summary>One fighter in the grid.</summary>
        public sealed class Slot
        {
            public MeleeCombatant Fighter;
            public Mannequin Mannequin;
            public HitReactions Reactions;
            public Health Health;
            public Stamina Stamina;
            public int Look;
            public int Column;
            public string Label;
            public Vector3 Home;
            public Quaternion Facing;
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private readonly List<string> _columnLabels = new List<string>();
        private Coroutine _running;
        private MoveKind _move = MoveKind.Idle;
        private SwingDirection _direction = SwingDirection.Down;
        private bool _repeat = true;
        private float _speed = 1f;
        private bool _paused;
        private int _lookFilter = -1;
        private int _firstLook;
        private Slot _focused;
        private Rect _panel;      // screen pixels, y down
        private float _panelHeight = 760f;
        private GUIStyle _label;
        private GUIStyle _small;
        private GUIStyle _heading;
        private GUIStyle _clip;

        public IReadOnlyList<Slot> Slots => _slots;
        public MoveKind CurrentMove => _move;
        public SwingDirection CurrentDirection => _direction;
        public int Columns => _columnLabels.Count;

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
            Spawn();
            if (studioCamera != null)
            {
                studioCamera.IsOverUi = p => _panel.Contains(new Vector2(p.x, Screen.height - p.y));
                studioCamera.Clicked += OnClicked;
                FrameVisible();
                studioCamera.Snap();
            }

            Play(MoveKind.Idle);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ the grid

        private void Spawn()
        {
            if (fighterPrefab == null || weapons == null || Looks == 0)
            {
                return;
            }

            foreach (Slot old in _slots)
            {
                old.Fighter.gameObject.SetActive(false);
                Destroy(old.Fighter.gameObject);
            }

            _slots.Clear();
            _columnLabels.Clear();
            GameObject[] looks = soldiers.Prefabs;

            // Columns: each weapon, and each one-handed weapon again with the shield beside it.
            var columns = new List<(WeaponDefinition weapon, bool shield)>();
            foreach (WeaponDefinition weapon in weapons.Weapons)
            {
                columns.Add((weapon, false));
                if (weapons.Shields.Count > 0 && !weapon.IsTwoHanded && !weapon.IsBareHanded)
                {
                    columns.Add((weapon, true));
                }
            }

            foreach ((WeaponDefinition weapon, bool shield) in columns)
            {
                _columnLabels.Add(shield ? weapon.DisplayName + "＋盾" : weapon.DisplayName);
            }

            var holder = new GameObject("Spawning");
            holder.SetActive(false);
            float width = (columns.Count - 1) * columnSpacing;
            for (int look = _firstLook; look < Mathf.Min(_firstLook + RowsAtOnce, looks.Length); look++)
            {
                for (int column = 0; column < columns.Count; column++)
                {
                    GameObject go = Instantiate(fighterPrefab, holder.transform);
                    go.name = $"{LookName(look)} {_columnLabels[column]}";
                    go.GetComponent<SoldierBody>()?.Configure(looks, look);
                    var home = new Vector3(column * columnSpacing - width * 0.5f, 0f, (look - _firstLook) * rowSpacing);
                    Quaternion facing = Quaternion.Euler(0f, 180f, 0f); // towards the camera (−Z)
                    go.transform.SetParent(transform, false);
                    go.transform.SetPositionAndRotation(home, facing);
                    var brain = go.GetComponent<DuelistBrain>();
                    if (brain != null)
                    {
                        brain.enabled = false;
                    }

                    var fighter = go.GetComponent<MeleeCombatant>();
                    // Each row carries the next shield, so they can all be seen.
                    fighter.SetShield(columns[column].shield ? weapons.Shields[(look + column) % weapons.Shields.Count] : null);
                    fighter.Equip(columns[column].weapon);
                    _slots.Add(new Slot
                    {
                        Fighter = fighter,
                        Mannequin = go.GetComponent<Mannequin>(),
                        Reactions = go.GetComponent<HitReactions>(),
                        Health = go.GetComponent<Health>(),
                        Stamina = go.GetComponent<Stamina>(),
                        Look = look,
                        Column = column,
                        Label = _columnLabels[column],
                        Home = home,
                        Facing = facing,
                    });
                }
            }

            Destroy(holder);
        }

        private int Looks => soldiers != null ? soldiers.Count : 0;

        private string LookName(int look) => soldiers.Name(look);

        private bool Shown(Slot slot) => _lookFilter < 0 || slot.Look == _lookFilter;

        /// <summary>Plays the move once or over and over.</summary>
        public void SetRepeat(bool repeat) => _repeat = repeat;

        /// <summary>Shows one look's row only (bringing in its group of rows), or the whole group for −1.</summary>
        public void ShowLook(int look)
        {
            _lookFilter = look;
            int first = look < 0 ? _firstLook : look / RowsAtOnce * RowsAtOnce;
            bool bringIn = first != _firstLook;
            if (bringIn)
            {
                _firstLook = first;
                Spawn();
            }

            foreach (Slot slot in _slots)
            {
                slot.Fighter.gameObject.SetActive(Shown(slot));
            }

            _focused = null;
            FrameVisible();
            if (bringIn)
            {
                StartCoroutine(PlayOnceTheyStand());
            }
            else
            {
                Play(_move);
            }
        }

        /// <summary>New fighters pair their bones and take their weapons in their first frame.</summary>
        private IEnumerator PlayOnceTheyStand()
        {
            if (_running != null)
            {
                StopCoroutine(_running);
                _running = null;
            }

            yield return null;
            yield return null;
            Play(_move);
        }

        private void FrameVisible()
        {
            if (studioCamera == null)
            {
                return;
            }

            bool any = false;
            var bounds = new Bounds();
            foreach (Slot slot in _slots)
            {
                if (!Shown(slot))
                {
                    continue;
                }

                var box = new Bounds(slot.Home + Vector3.up * 1f, new Vector3(1f, 2f, 1f));
                if (any)
                {
                    bounds.Encapsulate(box);
                }
                else
                {
                    bounds = box;
                    any = true;
                }
            }

            if (any)
            {
                studioCamera.Frame(bounds);
            }
        }

        private void OnClicked(Vector2 pointer)
        {
            Camera view = studioCamera.GetComponent<Camera>();
            if (view == null || !Physics.Raycast(view.ScreenPointToRay(pointer), out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Collide))
            {
                return;
            }

            var fighter = hit.collider.GetComponentInParent<MeleeCombatant>();
            Slot slot = _slots.Find(s => s.Fighter == fighter);
            if (slot != null)
            {
                Focus(slot);
            }
        }

        /// <summary>Brings the camera to this fighter.</summary>
        public void Focus(Slot slot)
        {
            _focused = slot;
            studioCamera?.LookAt(slot.Home + Vector3.up * 1.1f, 3.6f);
        }

        // ------------------------------------------------------------------ playing moves

        /// <summary>Starts a move on every shown fighter (for a swing, in this direction).</summary>
        public void Play(MoveKind move, SwingDirection direction = SwingDirection.Down)
        {
            if (_running != null)
            {
                StopCoroutine(_running);
                _running = null;
            }

            _move = move;
            _direction = direction;
            ResetAll();
            _running = StartCoroutine(Run(move));
        }

        private IEnumerator Run(MoveKind move)
        {
            if (TreadmillFor(move) != Vector3.zero)
            {
                foreach (Slot slot in _slots)
                {
                    slot.Mannequin.TreadmillVelocity = TreadmillFor(move);
                }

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
            foreach (Slot slot in _slots)
            {
                if (!Shown(slot))
                {
                    continue;
                }

                slot.Stamina?.Refill();
                MeleeCombatant fighter = slot.Fighter;
                switch (move)
                {
                    case MoveKind.Swing: fighter.TryStartAttack(_direction); break;
                    case MoveKind.Thrust: fighter.TryStartThrust(); break;
                    case MoveKind.Shot: fighter.TryStartDraw(); break;
                    case MoveKind.Bash: fighter.TryStartBash(); break;
                    case MoveKind.Kick: fighter.TryStartKick(); break;
                    case MoveKind.Block: fighter.TryStartBlock(); break;
                    case MoveKind.Flinch: slot.Reactions?.React(HitReactionTier.Flinch, BlowFromFront(slot, 0f, false)); break;
                    case MoveKind.Stagger: slot.Reactions?.React(HitReactionTier.Stagger, BlowFromFront(slot, 0f, false)); break;
                    case MoveKind.Knockdown: slot.Reactions?.React(HitReactionTier.Knockdown, BlowFromFront(slot, 0f, false)); break;
                    case MoveKind.Death: slot.Health?.ApplyHit(BlowFromFront(slot, float.PositiveInfinity, true)); break;
                }
            }

            // A bow is drawn by any attack: hold it a moment, then loose.
            for (float waited = 0f; waited < 6f && _slots.Exists(s => Shown(s) && s.Fighter.IsDrawing); waited += Time.deltaTime)
            {
                foreach (Slot slot in _slots)
                {
                    if (slot.Fighter.HeldAtFullDraw >= HoldBow)
                    {
                        slot.Fighter.ReleaseShot();
                    }
                }

                yield return null;
            }

            switch (move)
            {
                case MoveKind.Block:
                    yield return new WaitForSeconds(1.4f);
                    foreach (Slot slot in _slots)
                    {
                        slot.Fighter.EndBlock();
                    }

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
                    for (float waited = 0f; waited < 10f && _slots.Exists(s => Shown(s) && (s.Mannequin.IsLimp || s.Mannequin.IsGettingUp)); waited += Time.deltaTime)
                    {
                        yield return null;
                    }

                    yield return new WaitForSeconds(1f);
                    break;

                case MoveKind.Death:
                    yield return new WaitForSeconds(3f);
                    foreach (Slot slot in _slots)
                    {
                        slot.Health?.Revive();
                    }

                    yield return new WaitForSeconds(0.8f);
                    break;

                default:
                    for (float waited = 0f; waited < 6f && _slots.Exists(s => Shown(s) && s.Fighter.IsAttacking); waited += Time.deltaTime)
                    {
                        yield return null;
                    }

                    yield return new WaitForSeconds(0.6f);
                    break;
            }

            GoHome();
        }

        /// <summary>A blow landing on the chest from in front, pushing the fighter back.</summary>
        private static HitInfo BlowFromFront(Slot slot, float damage, bool lethal)
        {
            Transform body = slot.Fighter.transform;
            Vector3 point = body.position + Vector3.up * 1.3f + body.forward * 0.15f;
            return new HitInfo(lethal ? BodyZone.Head : BodyZone.Torso, damage, lethal, point, -body.forward, 5f, null, null);
        }

        /// <summary>Everyone back on their feet, on their spot, doing nothing.</summary>
        private void ResetAll()
        {
            foreach (Slot slot in _slots)
            {
                slot.Mannequin.TreadmillVelocity = null;
                slot.Fighter.EndBlock();
                if (slot.Fighter.IsAttacking)
                {
                    slot.Fighter.Stun(0.01f);
                }

                if (slot.Health != null && (slot.Health.IsDead || slot.Mannequin.IsLimp || slot.Mannequin.IsGettingUp))
                {
                    slot.Health.Revive(); // also stands a knocked-down fighter straight back up
                }

                slot.Stamina?.Refill();
            }

            GoHome();
        }

        private void GoHome()
        {
            foreach (Slot slot in _slots)
            {
                if (slot.Mannequin.IsLimp || slot.Mannequin.IsGettingUp)
                {
                    continue;
                }

                Transform body = slot.Fighter.transform;
                var controller = body.GetComponent<CharacterController>();
                bool was = controller != null && controller.enabled;
                if (was)
                {
                    controller.enabled = false;
                }

                body.SetPositionAndRotation(slot.Home, slot.Facing);
                if (was)
                {
                    controller.enabled = true;
                }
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
                _focused = null;
                FrameVisible();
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
            DrawLabels();

            // The panel shrinks to fit a short window.
            const float width = 330f;
            const float pad = 14f;
            float scale = Mathf.Min(1f, (Screen.height - 20f) / _panelHeight);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var panel = new Rect(10f / scale, 10f / scale, width + pad * 2f, _panelHeight);
            _panel = new Rect(10f, 10f, panel.width * scale, panel.height * scale);
            MenuStyle.Panel(panel);
            float x = panel.x + pad;
            float y = panel.y + 10f;

            GUI.Label(new Rect(x, y, width, 34f), "動畫檢視室", _heading);
            y += 40f;

            GUI.Label(new Rect(x, y, width, 22f), "角色", _small);
            y += 24f;
            int perRow = 3;
            float cell = (width - 8f * (perRow - 1)) / perRow;
            for (int i = -1; i < Looks; i++)
            {
                int k = i + 1;
                var rect = new Rect(x + k % perRow * (cell + 8f), y + k / perRow * 40f, cell, 34f);
                if (MenuStyle.Toggle(rect, i < 0 ? "這四排" : LookName(i), _lookFilter == i) && _lookFilter != i)
                {
                    ShowLook(i);
                }
            }

            y += Mathf.Ceil((Looks + 1) / (float)perRow) * 40f + 6f;

            GUI.Label(new Rect(x, y, width, 22f), "移動（原地）", _small);
            y += 24f;
            y = Buttons(Locomotion, x, y, width);

            GUI.Label(new Rect(x, y, width, 44f), "揮砍：刀的走向\n（角色自己的左右，從正面看是相反的）", _small);
            y += 46f;
            float compassCell = 52f;
            float compassX = x + (width - compassCell * 3f - 16f) * 0.5f;
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++)
                {
                    var rect = new Rect(compassX + c * (compassCell + 8f), y + r * (compassCell * 0.75f + 6f), compassCell, compassCell * 0.75f);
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

            y += 3f * (compassCell * 0.75f + 6f) + 2f;
            GUI.Label(new Rect(x, y, width, 44f), "空手只出拳，單手矛只刺。斧頭不由下往上砍：\n↖ ↗ 改成 ← →，↑ 改成 ↓。", _small);
            y += 48f;

            GUI.Label(new Rect(x, y, width, 22f), "其他", _small);
            y += 24f;
            y = Buttons(Others, x, y, width);

            GUI.Label(new Rect(x, y, width, 22f), "速度", _small);
            y += 24f;
            float[] speeds = { 0.1f, 0.25f, 0.5f, 1f };
            float speedCell = (width - 8f * 3f) / 4f;
            for (int i = 0; i < speeds.Length; i++)
            {
                var rect = new Rect(x + i * (speedCell + 8f), y, speedCell, 34f);
                if (MenuStyle.Toggle(rect, speeds[i] + "×", Mathf.Approximately(_speed, speeds[i])))
                {
                    SetSpeed(speeds[i]);
                }
            }

            y += 42f;
            float half = (width - 8f) * 0.5f;
            if (MenuStyle.Toggle(new Rect(x, y, half, 34f), _paused ? "繼續（空白鍵）" : "暫停（空白鍵）", _paused))
            {
                SetPaused(!_paused);
            }

            if (MenuStyle.Toggle(new Rect(x + half + 8f, y, half, 34f), _repeat ? "重複播放：開" : "重複播放：關", _repeat))
            {
                _repeat = !_repeat;
                if (_repeat && _running == null)
                {
                    Play(_move, _direction);
                }
            }

            y += 42f;
            if (MenuStyle.Toggle(new Rect(x, y, half, 34f), "看全部（F）", false))
            {
                _focused = null;
                FrameVisible();
            }

            if (MenuStyle.Toggle(new Rect(x + half + 8f, y, half, 34f), "主選單（Esc）", false))
            {
                GameScenes.ToMainMenu();
            }

            y += 42f;
            GUI.Label(new Rect(x, y, width, 46f), "拖曳：轉視角　兩指滑動：遠近\nWASD／方向鍵：移動　點角色：拉近", _small);
            _panelHeight = y + 52f - panel.y;
            GUI.matrix = previous;
        }

        private float Buttons((MoveKind move, string label)[] list, float x, float y, float width)
        {
            const int perRow = 4;
            float cell = (width - 8f * (perRow - 1)) / perRow;
            for (int i = 0; i < list.Length; i++)
            {
                var rect = new Rect(x + i % perRow * (cell + 8f), y + i / perRow * 40f, cell, 34f);
                if (MenuStyle.Toggle(rect, list[i].label, _move == list[i].move))
                {
                    Play(list[i].move);
                }
            }

            return y + Mathf.Ceil(list.Length / (float)perRow) * 40f + 6f;
        }

        /// <summary>The weapon over each fighter, and which clip its move uses.</summary>
        private void DrawLabels()
        {
            Camera view = studioCamera != null ? studioCamera.GetComponent<Camera>() : null;
            if (view == null)
            {
                return;
            }

            // Nearest first; a label that would overlap one already drawn is left out.
            _labelOrder.Clear();
            foreach (Slot slot in _slots)
            {
                if (Shown(slot))
                {
                    _labelOrder.Add(slot);
                }
            }

            Vector3 eye = view.transform.position;
            _labelOrder.Sort((a, b) => a == b ? 0
                : a == _focused ? -1
                : b == _focused ? 1
                : (a.Home - eye).sqrMagnitude.CompareTo((b.Home - eye).sqrMagnitude));
            _drawnLabels.Clear();
            foreach (Slot slot in _labelOrder)
            {
                Vector3 top = slot.Home + Vector3.up * 2.15f;
                Vector3 screen = view.WorldToScreenPoint(top);
                float far = Vector3.Distance(eye, top);
                if (screen.z <= 0f || far > 32f)
                {
                    continue;
                }

                bool near = slot == _focused || far < 9f;
                string name = near ? LookName(slot.Look) + "・" + slot.Label : slot.Label;
                string clip = far < 14f || slot == _focused ? ClipLine(slot) : string.Empty;
                float w = Mathf.Max(_label.CalcSize(new GUIContent(name)).x, string.IsNullOrEmpty(clip) ? 0f : _clip.CalcSize(new GUIContent(clip)).x) + 8f;
                float h = string.IsNullOrEmpty(clip) ? 22f : 42f;
                var box = new Rect(screen.x - w * 0.5f, Screen.height - screen.y - 40f, w, h);
                if (_drawnLabels.Exists(r => r.Overlaps(box)))
                {
                    continue;
                }

                _drawnLabels.Add(box);
                Shadowed(new Rect(box.x, box.y, w, 22f), name, _label);
                Shadowed(new Rect(box.x, box.y + 20f, w, 20f), clip, _clip);
            }
        }

        private readonly List<Slot> _labelOrder = new List<Slot>();
        private readonly List<Rect> _drawnLabels = new List<Rect>();

        /// <summary>What this fighter plays for the current move.</summary>
        public string ClipLine(Slot slot)
        {
            WeaponDefinition weapon = slot.Fighter.Weapon;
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
                        return "（空手只出拳）" + SoldierAnimation.Punch.Clip;
                    }

                    if (!weapon.AllowsSwings)
                    {
                        return "（只刺）" + SoldierAnimation.For(AttackKind.Thrust, SwingDirection.Down, weapon).Move.Clip;
                    }

                    kind = AttackKind.Swing;
                    break;
                case MoveKind.Thrust:
                    if (!slot.Fighter.CanThrust) return "（這把不能刺）";
                    kind = AttackKind.Thrust;
                    break;
                case MoveKind.Bash:
                    if (!slot.Fighter.ShieldActive) return "（沒有盾）";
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

            SwingDirection direction = slot.Fighter.SwingFor(_direction);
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

            _label = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _label.normal.textColor = Color.white;
            _small = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            _small.normal.textColor = new Color(0.92f, 0.9f, 0.85f);
            _clip = new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            _heading = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            _heading.normal.textColor = MenuStyle.Gold;
        }
    }
}
