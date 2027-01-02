using System;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
using MedievalCombat.Mounts;
using MedievalCombat.Sieges;
using MedievalCombat.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// What he carries to eat and to drink, and no page for it: he crouches, puts his pack on the ground and lays
    /// everything out on a hide, where he looks at it, takes it in his hand and holds on until it is down. The world
    /// does not wait meanwhile: a blow, or a step, and he has closed it again, and what was not finished is still there.
    /// </summary>
    public sealed class Backpack : MonoBehaviour
    {
        private const float OpensIn = 1f, ClosesIn = 0.4f;
        /// <summary>The middle of the hide before his feet (m), and his eyes once he crouches: forward and down.</summary>
        private const float Before = 0.63f, EyesForward = 0.14f, EyesDown = 0.81f;
        private const float LooksDown = 52f, TurnsAway = 75f;
        /// <summary>From the hide to his mouth (s), and back.</summary>
        private const float Lifts = 0.38f;
        private const float HandAbove = 0.10f, Raised = 0.035f;

        private static readonly Vector3 AtTheMouth = new Vector3(0.07f, -0.10f, 0.20f); // before his eyes

        private MeleeCombatant _self;
        private FirstPersonMotor _motor;
        private PlayerInputReader _reader;
        private PlayerCombatInput _combat;
        private HitReactions _reactions;
        private PlayerVitals _vitals;
        private TrainingLook _look;
        private InputAction _key, _interact, _attack, _block;
        private PackModel _model;
        private readonly Handhold _hands = new Handhold { Stoop = 74f, Crouch = 47f, Radius = 0.02f, RightRadius = 0.045f };
        private readonly List<Gaze.Target> _targets = new List<Gaze.Target>();
        private readonly List<(Food? food, int which)> _things = new List<(Food?, int)>();
        private Vector3 _eyes, _hand;
        private float _open, _eaten, _lift, _lookDown;
        private int _looked = -1, _bitten;
        private bool _lowered, _hadToMove;
        private Food? _takes;
        private Victuals _inHand;
        private GUIStyle _title, _small;

        /// <summary>He has it open before him, or is about to.</summary>
        public bool IsOpen { get; private set; }
        /// <summary>It lies there, and he can take something.</summary>
        public bool IsReady => IsOpen && _open >= 1f;
        /// <summary>What he is eating or drinking just now.</summary>
        public Food? Takes => _takes;
        /// <summary>Where he has to look for this one, while it is open (world).</summary>
        public Vector3 PointOf(Food food) =>
            _model.transform.TransformPoint((PackModel.PlaceOf(food, 0) + PackModel.PlaceOf(food, 1)) * 0.5f + Vector3.up * 0.06f);

        /// <summary>He keeps the key down.</summary>
        public Func<bool> IsHeld { get; set; }

        /// <summary>Everybody who goes out as a sellsword has one. What he has eaten before goes on.</summary>
        public static void GiveTo(MeleeCombatant player)
        {
            if (player.TryGetComponent(out PlayerCombatInput _) && !player.TryGetComponent(out Backpack _))
            {
                player.gameObject.AddComponent<Fed>();
                player.gameObject.AddComponent<Backpack>();
            }
        }

        private void Awake()
        {
            _self = GetComponent<MeleeCombatant>();
            _motor = GetComponent<FirstPersonMotor>();
            _reader = GetComponent<PlayerInputReader>();
            _combat = GetComponent<PlayerCombatInput>();
            _reactions = GetComponent<HitReactions>();
            _vitals = GetComponent<PlayerVitals>();
            InputActionMap keys = InputSystem.actions != null ? InputSystem.actions.FindActionMap("Player", throwIfNotFound: false) : null;
            (_key, _interact, _attack, _block) = (keys?.FindAction("Backpack"), keys?.FindAction("Interact"), keys?.FindAction("Attack"), keys?.FindAction("Block"));
            IsHeld = () => (_interact != null && _interact.IsPressed()) || (_attack != null && _attack.IsPressed());
        }

        private void OnEnable() => _self.Health.Damaged += OnStruck;

        private void OnDisable()
        {
            _self.Health.Damaged -= OnStruck;
            Close();
            Stand(0f);
            if (_model != null)
            {
                Destroy(_model.gameObject);
            }
        }

        private void OnStruck(Health health, HitInfo hit) => Close();

        private bool IsDown => _self.IsDead || (_reactions != null && _reactions.IsDown) || (_vitals != null && _vitals.ViewDown > 0f);

        /// <summary>He has his hands free, and his feet on the ground.</summary>
        private bool MayOpen => !IsDown && !_reader.Suppressed && !_combat.Suppressed && _self.Ride == null && _self.OnLadder == null && _self.AtWork == null
            && !_self.IsAttacking && _motor.IsGrounded;

        /// <summary>Puts it down before him. False, and nothing happens, where there is no room or he is busy.</summary>
        public bool TryOpen()
        {
            if (IsOpen || !MayOpen || !FindPlace(out Vector3 at, out Quaternion turn))
            {
                return false;
            }

            if (_model == null)
            {
                _model = PackModel.Make(Stock.Found.Materials);
            }

            _model.gameObject.SetActive(true);
            _model.transform.SetPositionAndRotation(at, turn);
            _model.LayOut(PlayerCareer.Current);
            (_hands.On, _hands.Left, _hands.Bar) = (_model.transform, PackModel.Rim, Vector3.right);
            _hand = new Vector3(0.24f, 0.16f, -0.12f);
            (_hands.Right, _hands.RightBar) = (_hand, Vector3.right);
            _self.TakeHold(_hands);
            if (_self.AtWork != _hands)
            {
                _model.gameObject.SetActive(false);
                return false;
            }

            if (!_lowered)
            {
                _eyes = _motor.CameraAnchor.localPosition;
            }

            (IsOpen, _hadToMove, _looked, _lookDown) = (true, _reader.WantsAway, -1, 0f);
            _reader.StaysPut = true;
            _combat.HandsBusy = true;
            _look = FindAnyObjectByType<TrainingLook>();
            if (_look != null)
            {
                _look.Held = true;
            }

            FirstTimeHints.SetSeen(FirstTimeHints.Hint.Backpack);
            Sound(SoundId.HitStraw, 0.3f, 0.75f);
            return true;
        }

        /// <summary>He grabs it all up, and has his hands free. What he had begun is not gone.</summary>
        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            PutDown();
            if (_self.AtWork == _hands)
            {
                _self.LetGoOfWork();
            }

            _reader.StaysPut = false;
            _combat.HandsBusy = false;
            if (_look != null)
            {
                _look.Held = false;
            }

            Sound(SoundId.HitStraw, 0.25f, 0.95f);
        }

        /// <summary>Level ground before him, and nothing in the way.</summary>
        private bool FindPlace(out Vector3 at, out Quaternion turn)
        {
            Vector3 way = transform.forward, chest = transform.position + Vector3.up * 0.6f;
            at = transform.position + way * Before;
            turn = Quaternion.LookRotation(way);
            if (Physics.SphereCastAll(chest, 0.25f, way, Before + 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Any(hit => MeleeCombatant.IsEnvironment(hit.collider))
                || !MountGround.Below(at, out Vector3 middle, 0.5f, 0.45f)
                || !MountGround.Below(at + way * 0.45f, out Vector3 far, 0.5f, 0.45f)
                || !MountGround.Below(at - way * 0.3f, out Vector3 near, 0.5f, 0.45f)
                || !MountGround.Below(at + transform.right * 0.5f, out Vector3 right, 0.5f, 0.45f)
                || !MountGround.Below(at - transform.right * 0.5f, out Vector3 left, 0.5f, 0.45f))
            {
                return false;
            }

            Vector3 up = Vector3.Cross(far - near, right - left).normalized;
            at = new Vector3(at.x, Mathf.Max(middle.y, (far.y + near.y) * 0.5f, (left.y + right.y) * 0.5f) + 0.004f, at.z);
            turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(way, up), up);
            return up.y > 0.85f;
        }

        // ------------------------------------------------------------------ every frame

        private void Update()
        {
            if (GamePause.IsPaused)
            {
                return;
            }

            bool pressed = _key != null && _key.WasPressedThisFrame();
            if (!IsOpen)
            {
                if (pressed && !TryOpen() && MayOpen)
                {
                    _noRoomAt = Time.time;
                }
            }
            else
            {
                _hadToMove &= _reader.WantsAway; // he still held the key as he stopped: that one does not count
                bool turnedAway = Vector3.Angle(Vector3.ProjectOnPlane(transform.forward, Vector3.up), Vector3.ProjectOnPlane(_model.transform.forward, Vector3.up)) > TurnsAway;
                if (pressed || (_block != null && _block.WasPressedThisFrame()) || (_reader.WantsAway && !_hadToMove) || turnedAway || IsDown || _self.AtWork != _hands || _reader.Suppressed)
                {
                    Close();
                }
            }

            _open = Mathf.MoveTowards(_open, IsOpen ? 1f : 0f, Time.deltaTime / (IsOpen ? OpensIn : ClosesIn));
            Stand(SwingMath.SmoothStep01(Mathf.Clamp01(_open * 1.6f)));
            if (_model == null || !_model.gameObject.activeSelf)
            {
                return;
            }

            _model.Show(_open, transform.TransformPoint(new Vector3(-0.3f, 1.25f, 0.25f)));
            if (_open <= 0f)
            {
                _model.gameObject.SetActive(false);
            }
            else if (IsOpen)
            {
                LookAtIt();
                Pick();
                Eat();
                MoveHand();
            }
        }

        /// <summary>His eyes as he crouches; when he has been knocked over they are somebody else's business.</summary>
        private void Stand(float crouches)
        {
            if (IsDown || _motor == null || _motor.CameraAnchor == null)
            {
                _lowered = false;
                return;
            }

            if (crouches > 0f || _lowered)
            {
                _lowered = crouches > 0f;
                _motor.CameraAnchor.localPosition = _eyes + new Vector3(0f, -EyesDown, EyesForward) * crouches;
            }
        }

        /// <summary>His look goes down to it as he opens it; after that it is his own.</summary>
        private void LookAtIt()
        {
            if (_lookDown >= 1f)
            {
                return;
            }

            _lookDown = Mathf.Min(1f, _lookDown + Time.deltaTime / OpensIn);
            float wanted = Mathf.Lerp(_motor.Pitch, LooksDown, 1f - Mathf.Exp(-7f * Time.deltaTime));
            _motor.AddLook(new Vector2(0f, _motor.Pitch - wanted));
        }

        private void Pick()
        {
            if (_takes != null)
            {
                return;
            }

            _targets.Clear();
            _things.Clear();
            void Add(Food? food, int which, Vector3 at, float size)
            {
                _targets.Add(new Gaze.Target(at, size, 3f));
                _things.Add((food, which));
            }

            for (int i = 0; i < FoodRules.Kinds; i++)
            {
                Add((Food)i, 0, PointOf((Food)i), 0.11f); // both of them count
            }

            Add(null, 0, _model.Pack, 0.14f);
            Add(null, 1, _model.Purse, 0.07f);
            Add(null, 2, _model.Arrows, 0.09f);
            _looked = IsReady ? Gaze.Pick(_motor.CameraAnchor.position, _motor.CameraAnchor.forward, _targets, _looked) : -1;
        }

        /// <summary>What he would take: the nearest to him of the kind he looks at.</summary>
        private Victuals WouldTake(out Food food)
        {
            food = default;
            if (_looked < 0 || _things[_looked].food is not { } kind)
            {
                return null;
            }

            food = kind;
            IReadOnlyList<Victuals> there = _model.Of(kind);
            return there.Count > 0 ? there[there.Count - 1] : null;
        }

        private void Eat()
        {
            if (_takes == null)
            {
                Victuals one = WouldTake(out Food food);
                if (one != null && IsHeld())
                {
                    (_takes, _inHand, _eaten, _lift, _bitten) = (food, one, 0f, 0f, 0);
                }

                return;
            }

            if (!IsHeld())
            {
                PutDown();
                return;
            }

            _lift = Mathf.Min(1f, _lift + Time.deltaTime / Lifts);
            if (_lift < 1f)
            {
                return;
            }

            Food takes = _takes.Value;
            _eaten += Time.deltaTime;
            int bites = Mathf.Min(FoodRules.Bites(takes), Mathf.FloorToInt(_eaten / FoodRules.Seconds(takes) * FoodRules.Bites(takes)) + 1);
            if (bites > _bitten)
            {
                _bitten = bites;
                bool drinks = FoodRules.IsDrink(takes);
                Sound(drinks ? SoundId.PawStep : SoundId.HitStraw, drinks ? 0.35f : 0.22f, drinks ? 0.6f : 1.6f);
            }

            _inHand.Show(FoodRules.IsDrink(takes) ? 0 : Mathf.Max(0, _bitten - 1));
            if (_eaten >= FoodRules.Seconds(takes))
            {
                PlayerCareer.Current.TryEat(takes);
                Nourishment.Current.Take(takes);
                Sound(SoundId.Breath, 0.4f, 1.1f);
                (_takes, _inHand) = (null, null);
                _model.LayOut(PlayerCareer.Current);
            }
        }

        /// <summary>Back to its place, whole.</summary>
        private void PutDown()
        {
            if (_inHand != null)
            {
                PackModel.PutBack(_inHand, _model.Of(_inHand.Kind).Count - 1);
            }

            (_takes, _inHand) = (null, null);
        }

        /// <summary>His right hand is over what he looks at, closes round it and takes it to his mouth.</summary>
        private void MoveHand()
        {
            Transform on = _model.transform, eyes = _motor.CameraAnchor;
            Victuals one = _inHand != null ? _inHand : WouldTake(out Food _);
            foreach (Food kind in Enum.GetValues(typeof(Food)))
            {
                IReadOnlyList<Victuals> there = _model.Of(kind);
                for (int i = 0; i < there.Count; i++)
                {
                    if (there[i] != _inHand)
                    {
                        // What he looks at comes up a little towards his hand.
                        Vector3 wanted = PackModel.PlaceOf(kind, i) + Vector3.up * (there[i] == one ? Raised : 0f);
                        there[i].transform.localPosition = Vector3.Lerp(there[i].transform.localPosition, wanted, 1f - Mathf.Exp(-14f * Time.deltaTime));
                    }
                }
            }

            // His left hand makes way when the right one comes over to its side.
            bool over = one != null && PackModel.PlaceOf(one.Kind, 0).x < 0f;
            float gives = 1f - Mathf.Exp(-9f * Time.deltaTime);
            _hands.Left = Vector3.Lerp(_hands.Left, over ? PackModel.Edge : PackModel.Rim, gives);
            _hands.Bar = Vector3.Slerp(_hands.Bar, over ? Vector3.forward : Vector3.right, gives);

            if (_inHand == null)
            {
                Vector3 hover = one != null ? on.InverseTransformPoint(one.transform.TransformPoint(one.Grip)) + new Vector3(0.02f, HandAbove, -0.03f)
                    : _looked >= 0 ? on.InverseTransformPoint(_targets[_looked].Point) + new Vector3(0.03f, HandAbove, -0.06f) : new Vector3(0.24f, 0.18f, -0.14f);
                hover.z = Mathf.Min(hover.z, 0.16f);
                _hand = Vector3.Lerp(_hand, hover, 1f - Mathf.Exp(-9f * Time.deltaTime));
                _hands.Right = _hand;
                // The further to the left he reaches, the more his hand is turned in.
                Vector3 across = Quaternion.Euler(0f, Mathf.Clamp((_hand.x - 0.25f) * 90f, -50f, 10f), 0f) * Vector3.right;
                _hands.RightBar = Vector3.Slerp(_hands.RightBar, across, 1f - Mathf.Exp(-9f * Time.deltaTime));
                return;
            }

            bool drinks = FoodRules.IsDrink(_inHand.Kind);
            float up = SwingMath.SmoothStep01(_lift), share = _eaten / FoodRules.Seconds(_inHand.Kind);
            // A bottle is tipped further with every gulp; bread and meat come to the mouth end on, and go a little way off between two bites.
            float between = drinks ? 0f : Mathf.Abs(Mathf.Sin(share * FoodRules.Bites(_inHand.Kind) * Mathf.PI));
            Quaternion level = Quaternion.LookRotation(eyes.forward, eyes.up);
            Quaternion held = drinks ? level * Quaternion.Euler(Mathf.Lerp(-35f, -100f, Mathf.Max(share, 0f)), 0f, 0f) : level * Quaternion.Euler(-12f, 160f, 8f);
            int last = _model.Of(_inHand.Kind).Count - 1;
            Quaternion lay = on.rotation * PackModel.TurnOf(_inHand.Kind, last);
            Vector3 mouth = eyes.TransformPoint(AtTheMouth) + eyes.forward * (between * 0.06f) - eyes.up * (between * 0.03f);
            Vector3 bitten = Vector3.Lerp(_inHand.Mouth, _inHand.Grip, drinks ? 0f : share * 0.7f);
            Transform it = _inHand.transform;
            it.rotation = Quaternion.Slerp(lay, held, up);
            it.position = Vector3.Lerp(on.TransformPoint(PackModel.PlaceOf(_inHand.Kind, last) + Vector3.up * Raised), mouth - held * bitten, up);
            Vector3 grip = on.InverseTransformPoint(it.TransformPoint(_inHand.Grip));
            _hand = Vector3.Lerp(_hand, grip, _lift >= 0.35f ? 1f : 1f - Mathf.Exp(-22f * Time.deltaTime));
            _hands.Right = _hand;
            _hands.RightBar = on.InverseTransformDirection(it.TransformDirection(_inHand.Bar));
            _hands.RightRadius = _inHand.Radius;
        }

        private void Sound(SoundId id, float volume, float pitch) =>
            SiegeSounds.Play(id, _model != null && _model.gameObject.activeSelf ? _model.transform.position + Vector3.up * 0.3f : transform.position, volume, pitch);

        // ------------------------------------------------------------------ words

        private float _noRoomAt = float.NegativeInfinity;

        /// <summary>Only the name of what he looks at, beside it.</summary>
        private void OnGUI()
        {
            if (GamePause.IsPaused || Event.current.type != EventType.Repaint)
            {
                return;
            }

            bool noRoom = Time.time < _noRoomAt + 1.6f;
            if (!noRoom && (!IsReady || _takes != null || _looked < 0 || Camera.main == null))
            {
                return;
            }

            MenuStyle.Fit();
            if (_title == null || _title.font != MenuStyle.RowOn.font)
            {
                _title = new GUIStyle(MenuStyle.RowOn) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
                _small = new GUIStyle(MenuStyle.Row) { fontSize = 21, alignment = TextAnchor.MiddleCenter };
            }

            if (noRoom)
            {
                MenuStyle.Word(new Rect(0f, MenuStyle.Height * 0.5f + 60f, MenuStyle.Width, 40f), "這裡放不下背包", _title, 0.85f);
                return;
            }

            (string title, List<string> lines) = Describe();
            Vector3 screen = Camera.main.WorldToScreenPoint(_targets[_looked].Point + _model.transform.forward * 0.16f);
            Vector2 at = MenuStyle.FromScreen(screen);
            const float Wide = 700f;
            float y = Mathf.Clamp(at.y - 60f - lines.Count * 28f, 40f, MenuStyle.Height - 200f), x = Mathf.Clamp(at.x, 300f, MenuStyle.Width - 300f) - Wide * 0.5f;
            MenuStyle.Word(new Rect(x, y, Wide, 38f), title, _title);
            for (int i = 0; i < lines.Count; i++)
            {
                MenuStyle.Word(new Rect(x, y + 38f + i * 28f, Wide, 28f), lines[i], _small, 0.85f);
            }
        }

        private (string title, List<string> lines) Describe()
        {
            (Food? thing, int which) = _things[_looked];
            PlayerCareer career = PlayerCareer.Current;
            if (thing is { } food)
            {
                int left = career.InPack(food);
                return left == 0
                    ? (FoodRules.Name(food), new List<string> { "沒有了，城裡的攤子有賣" })
                    : (FoodRules.Name(food), new List<string> { FoodRules.Use(food), (MenuInput.UsingPad ? "按住 Y " : "按住 E ") + (FoodRules.IsDrink(food) ? "喝" : "吃") });
            }

            switch (which)
            {
                case 1:
                    return ("錢袋", new List<string> { $"{career.Money} 枚" });
                case 2:
                    return ("箭", new List<string> { $"一般箭 {career.Arrows(ArrowKind.Plain)}　錐頭箭 {career.Arrows(ArrowKind.Bodkin)}" });
                default:
                    List<string> feels = Nourishment.Current.Says();
                    feels.Add(MenuInput.UsingPad ? "十字鍵下或走開，收起來" : "B 或走開，收起來");
                    return ("背包", feels);
            }
        }
    }
}
