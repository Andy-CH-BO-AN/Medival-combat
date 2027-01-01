using System;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The bow: draw (Windup, for as long as the string is held), loose (Release), take and nock the
    /// next arrow (Recovery). The left hand holds the bow at the weapon rig's origin; the right hand
    /// draws the string. An arrow is drawn, let down or loosed through three calls
    /// (<see cref="TryStartDraw"/>, <see cref="CancelDraw"/>, <see cref="ReleaseShot"/>); players and
    /// NPCs use the same ones.
    /// </summary>
    public sealed partial class MeleeCombatant
    {
        [Header("Bow (view space)")]
        [Tooltip("Where the right hand takes the next arrow from: the mouth of a quiver at the right hip.")]
        [SerializeField] private Vector3 quiverPosition = new Vector3(0.21f, -0.52f, -0.04f);
        [Tooltip("The arrow is loosed towards what the crosshair is on, no nearer than this (m).")]
        [SerializeField, Min(0.5f)] private float nearestAim = 2.5f;

        // Shares of the time: the bow comes up before the string goes back, and a loosed hand goes
        // to the quiver, takes an arrow and brings it to the string.
        private const float RaiseShare = 0.3f;
        private const float QuiverShare = 0.4f;
        private const float NockedShare = 0.8f;
        private const float FarAim = 40f;

        private static readonly RaycastHit[] AimHits = new RaycastHit[32];

        private Bow _bow;
        private GameObject _quiver;
        private bool _quiverOnBody;
        private Vector3 _stringHand;   // bow space
        private Vector3 _stringHandFrom;
        private float _loosedAt = float.NegativeInfinity;
        private float _swaySeed = -1f;
        private WeaponDefinition _slungBow;
        private Quiver _arrows;

        /// <summary>The weapon in hand is a bow.</summary>
        public bool HasBow => weapon != null && weapon.IsBow;
        /// <summary>He fights with a bow: it is in his hand, or only put away for as long as somebody is upon him.</summary>
        public bool IsArcher => HasBow || (_slungBow != null && !Arrows.IsEmpty);
        /// <summary>He has put his bow away for his side arm (<see cref="TryDrawSideArm"/>).</summary>
        public bool HasSlungBow => _slungBow != null;

        /// <summary>His arrows; until he is given some, plain ones without end. Never null.</summary>
        public Quiver Arrows
        {
            get => _arrows ??= Quiver.WithoutEnd();
            set
            {
                _arrows = value;
                HasOwnArrows = value != null;
            }
        }

        /// <summary>Somebody has given him the arrows he has.</summary>
        public bool HasOwnArrows { get; private set; }

        /// <summary>
        /// How easily he masters the bow in his hand: his strength against what it takes. Below 1 he draws more
        /// slowly, shakes more and tires sooner, above it the other way round; how hard the arrow strikes is up to the bow.
        /// </summary>
        public float DrawEase => weapon == null ? 1f : Mathf.Clamp(Strength / weapon.DrawStrength, 0.6f, 1.25f);

        /// <summary>The string is being drawn or held.</summary>
        public bool IsDrawing => HasBow && CurrentPhase == Phase.Windup && CurrentAttack == AttackKind.Shot;
        /// <summary>How far the bow is drawn (0..1), which is the arrow's power.</summary>
        public float Draw => IsDrawing ? Mathf.Clamp01(_phaseTime / _windupTime) : 0f;
        /// <summary>Seconds the bow has been held at full draw.</summary>
        public float HeldAtFullDraw => IsDrawing ? Mathf.Max(0f, _phaseTime - _windupTime) : 0f;
        /// <summary>Drawn far enough that letting go sends the arrow.</summary>
        public bool CanLoose => IsDrawing && Draw >= weapon.MinimumDraw;
        /// <summary>How fast the fighter may walk (1: as usual): slower with a drawn bow, and no sprint.</summary>
        public float MoveScale => IsDrawing ? Mathf.Min(1f, weapon.DrawMoveScale * Practice.DrawnWalk) : 1f;
        /// <summary>Multiplies the shake of the bow arm (0: none, for tests).</summary>
        public float SwayScale { get; set; } = 1f;

        /// <summary>
        /// How far the shaking arm has carried the aim from the crosshair (degrees: right, up). It
        /// settles as the bow reaches full draw and grows once it is held too long.
        /// </summary>
        public Vector2 AimSway { get; private set; }

        /// <summary>The string started back.</summary>
        public event Action DrawStarted;
        /// <summary>The bow was let down without shooting.</summary>
        public event Action DrawCancelled;
        public event Action<Arrow> ShotFired;
        /// <summary>Every arrow loosed by any fighter.</summary>
        public static event Action<MeleeCombatant, Arrow> AnyShot;

        /// <summary>Starts drawing the nocked arrow. Hold as long as wanted, then <see cref="ReleaseShot"/>.</summary>
        public bool TryStartDraw()
        {
            if (!HasBow || !CanAttack || Arrows.IsEmpty)
            {
                return false;
            }

            CurrentAttack = AttackKind.Shot;
            _windupTime = weapon.DrawTime / DrawEase;
            _riposteUntil = float.NegativeInfinity;
            EnterPhase(Phase.Windup);
            DrawStarted?.Invoke();
            return true;
        }

        /// <summary>
        /// Puts the arrow on the string back and takes one of this kind: as long as nocking the next one
        /// after a shot. Not with the string drawn.
        /// </summary>
        public bool TryNock(ArrowKind kind)
        {
            if (!HasBow || !CanAttack || kind == Arrows.Nocked || !Arrows.Has(kind))
            {
                return false;
            }

            Arrows.Choose(kind);
            CurrentAttack = AttackKind.Shot;
            _stringHandFrom = _stringHand;
            EnterPhase(Phase.Recovery);
            _phaseDuration = weapon.RecoveryTime * NockedShare;
            return true;
        }

        /// <summary>Puts the bow away and takes the side arm that goes with it, in the middle of a fight.</summary>
        public bool TryDrawSideArm()
        {
            WeaponDefinition next = HasBow ? weapon.SideArm : null;
            if (next == null || !CanChangeWeapon)
            {
                return false;
            }

            BeginChange(GripForShield(next), weaponChangeTime, weapon);
            return true;
        }

        /// <summary>Takes up the bow again that he put away for his side arm.</summary>
        public bool TryTakeUpBow() => _slungBow != null && TryChangeWeapon(_slungBow);

        /// <summary>Lets the string down gently: no shot, and the arrow stays nocked.</summary>
        public void CancelDraw()
        {
            if (!IsDrawing)
            {
                return;
            }

            EnterPhase(Phase.Idle);
            DrawCancelled?.Invoke();
        }

        /// <summary>
        /// Lets go of the string. The further it was drawn the faster the arrow; below the bow's
        /// minimum draw it is only let down.
        /// </summary>
        /// <returns>True when an arrow was loosed.</returns>
        public bool ReleaseShot()
        {
            if (!IsDrawing)
            {
                return false;
            }

            if (!CanLoose)
            {
                CancelDraw();
                return false;
            }

            float draw = Draw;
            Pose aim = Shown(AimPose);
            Vector3 nock = viewAnchor.TransformPoint(aim.position + aim.rotation * Bow.NockAt(weapon.DrawLength * draw));
            Vector3 direction = (AimPoint() - nock).normalized;
            float speed = Mathf.Lerp(weapon.ArrowSpeedRange.x, weapon.ArrowSpeedRange.y,
                Mathf.InverseLerp(weapon.MinimumDraw, 1f, draw));
            EnterPhase(Phase.Release);
            _loosedAt = Time.time;
            _stringHandFrom = _stringHand;
            if (weapon.ArrowPrefab == null)
            {
                return false;
            }

            Arrow arrow = Instantiate(weapon.ArrowPrefab);
            arrow.Launch(this, weapon, nock, direction * speed, Arrows.Spend());
            ShotFired?.Invoke(arrow);
            AnyShot?.Invoke(this, arrow);
            return true;
        }

        /// <summary>The bow raised to shoot (view space).</summary>
        private Pose AimPose
        {
            get
            {
                Quaternion sway = Sway;
                Vector3 grip = UsesBodyGuard ? weapon.BodyAimGripPosition : weapon.AimGripPosition;
                Vector3 limb = UsesBodyGuard ? weapon.BodyAimBowDirection : weapon.AimBowDirection;
                return new Pose(sway * grip, sway * Quaternion.LookRotation(limb.normalized, Vector3.forward));
            }
        }

        private Quaternion Sway => Quaternion.Euler(-AimSway.y, AimSway.x, 0f);

        /// <summary>Where the (swaying) line of sight meets something; past his friends, as the arrow goes past them.</summary>
        private Vector3 AimPoint()
        {
            float distance = Sight(true, out _);
            return viewAnchor.position + viewAnchor.rotation * Sway * Vector3.forward * Mathf.Max(nearestAim, distance);
        }

        /// <summary>Whoever the crosshair is on, or his mount, dead or alive; null for nobody, or somebody out of reach.</summary>
        public Health AimedAt()
        {
            Sight(false, out Health met);
            return met;
        }

        /// <summary>How far along the line of sight the first thing is, and whose body it is.</summary>
        private float Sight(bool pastFriends, out Health met)
        {
            met = null;
            Vector3 eye = viewAnchor.position;
            Vector3 line = viewAnchor.rotation * Sway * Vector3.forward;
            Mannequin.RouseAlong(eye, eye + line * FarAim, 0f, pastFriends ? this : null);
            int count = Physics.RaycastNonAlloc(eye, line, AimHits, FarAim, hitMask, QueryTriggerInteraction.Collide);
            float distance = FarAim;
            for (int i = 0; i < count; i++)
            {
                if (AimHits[i].distance >= distance || IsOwn(AimHits[i].transform))
                {
                    continue;
                }

                var body = AimHits[i].collider.GetComponentInParent<Health>();
                if (!pastFriends || !Sides.AreFriends(this, body))
                {
                    distance = AimHits[i].distance;
                    met = body;
                }
            }

            return distance;
        }

        /// <summary>Drawing, holding and loosing, as one step of <see cref="Tick"/>.</summary>
        private void TickShot(float dt, float settle)
        {
            if (CurrentPhase == Phase.Windup)
            {
                _currentPose = SwingMath.Blend(_blendFrom, AimPose, SwingMath.SmoothStep01(_phaseTime / (_windupTime * RaiseShare * 1.5f)));
                if (_phaseTime >= _windupTime && _stamina != null && !_stamina.TrySpend(weapon.HoldStamina * Practice.HoldCost / DrawEase * dt))
                {
                    CancelDraw(); // the arm gives out
                }

                return;
            }

            _currentPose = SwingMath.Blend(_currentPose, AimPose, settle);
            if (_phaseTime >= weapon.ReleaseTime)
            {
                EnterPhase(Phase.Recovery);
                _phaseDuration = weapon.RecoveryTime;
            }
        }

        private void TickSway()
        {
            if (!IsDrawing)
            {
                AimSway = Vector2.zero;
                return;
            }

            if (_swaySeed < 0f)
            {
                _swaySeed = UnityEngine.Random.value * 100f;
            }

            float tired = Mathf.Max(0f, HeldAtFullDraw - weapon.SteadyTime);
            float degrees = Mathf.Lerp(weapon.SwayRange.x * 2f, weapon.SwayRange.x, Draw)
                + Mathf.Min(weapon.SwayRange.y, tired * weapon.SwayRange.y * 0.5f);
            float t = Time.time * (tired > 0f ? 2.2f : 1.1f);
            AimSway = new Vector2(Mathf.PerlinNoise(_swaySeed, t) * 2f - 1f, Mathf.PerlinNoise(t, _swaySeed + 31f) * 2f - 1f)
                * (degrees * SwayScale * Practice.Sway * Fare.Shake / DrawEase);
        }

        /// <summary>The string, the nocked arrow and the hand that draws them, after the bow itself was posed.</summary>
        private void TickBowModel()
        {
            if (_bow == null || !HasBow)
            {
                return;
            }

            float drawn = 0f;
            float twang = 0f;
            bool arrow = true;
            Vector3 rest = Bow.NockAt(Bow.BraceHeight);
            Vector3 hand = rest;
            Vector3 quiver = weaponRig.InverseTransformPoint(viewAnchor.TransformPoint(quiverPosition));
            if (viewAnchor != transform)
            {
                // The quiver is on the hip: it turns with the body, not with the look up or down.
                quiver = weaponRig.InverseTransformPoint(viewAnchor.position + transform.rotation * quiverPosition);
            }

            if (_quiverOnBody && _quiver != null)
            {
                quiver = weaponRig.InverseTransformPoint(_quiver.transform.position);
            }

            bool shot = CurrentAttack == AttackKind.Shot;
            Vector3 along = Vector3.zero;
            if (IsDrawing)
            {
                drawn = Mathf.Max(0f, Mathf.Lerp(Bow.BraceHeight, weapon.DrawLength,
                    SwingMath.SmoothStep01((Draw - RaiseShare) / (1f - RaiseShare))) - Bow.BraceHeight);
                hand = Bow.NockAt(Bow.BraceHeight + drawn);
            }
            else if (shot && CurrentPhase == Phase.Release)
            {
                // The hand springs back a little past the jaw as the string leaves it.
                hand = _stringHandFrom + new Vector3(-0.02f, -0.07f, 0f) * SwingMath.SmoothStep01(_phaseTime / weapon.ReleaseTime);
                arrow = false;
            }
            else if (shot && CurrentPhase == Phase.Recovery)
            {
                float t = _phaseTime / _phaseDuration;
                arrow = t > QuiverShare;
                hand = t < QuiverShare
                    ? Vector3.Lerp(_stringHandFrom, quiver, SwingMath.SmoothStep01(t / QuiverShare))
                    : Vector3.Lerp(quiver, rest, SwingMath.SmoothStep01((t - QuiverShare) / (NockedShare - QuiverShare)));
                // Drawn out of the quiver point down, and turned to the bow on the way.
                float turned = SwingMath.SmoothStep01((t - QuiverShare - 0.08f) / (NockedShare - QuiverShare - 0.1f));
                along = Vector3.Slerp(weaponRig.InverseTransformDirection(QuiverDown), Bow.RestFrom(_stringHand), turned);
            }

            float sinceLoose = Time.time - _loosedAt;
            if (sinceLoose < 0.35f)
            {
                twang = Mathf.Sin(sinceLoose * 160f) * 0.018f * Mathf.Exp(-sinceLoose * 12f);
            }

            // Drawn, let down or interrupted, the hand moves; it never jumps.
            _stringHand = IsDrawing || (shot && CurrentPhase == Phase.Release)
                ? hand
                : Vector3.Lerp(_stringHand, hand, 1f - Mathf.Exp(-30f * Beat.DeltaTime));
            _bow.Nock(Arrows.Nocked);
            _bow.Show(drawn, twang, arrow && !Arrows.IsEmpty && CurrentPhase != Phase.Stunned && OnLadder == null && AtWork == null, _stringHand, along);
        }

        /// <summary>The way arrows hang in the quiver (world).</summary>
        private Vector3 QuiverDown => transform.rotation * new Vector3(0f, -1f, 0.25f).normalized;

        /// <summary>
        /// Moves the quiver from the mannequin's hips to the drawn body's, so it stays with a body
        /// that steps back from its own eyes; the hand then goes where the quiver is.
        /// </summary>
        /// <param name="stepsBack">False: the drawn body stands where the mannequin does. The quiver only must not go with his limbs when they are put away.</param>
        public void HangQuiverOn(Transform hips, bool stepsBack = true)
        {
            if (_quiver != null && _quiver.transform.parent != hips)
            {
                _quiver.transform.SetParent(hips, true);
                _quiverOnBody = stepsBack;
            }
        }

        /// <summary>Hangs the weapon's quiver on the body's hips, or takes the last one off.</summary>
        private void WearQuiver()
        {
            if (_quiver != null)
            {
                Destroy(_quiver);
                _quiver = null;
                _quiverOnBody = false;
            }

            GameObject prefab = _slungBow != null ? _slungBow.QuiverPrefab : weapon != null ? weapon.QuiverPrefab : null; // it stays on with a side arm in hand
            if (prefab == null || viewAnchor == null
                || !TryGetComponent(out Mannequin body) || body.Bones == null || body.Bones.Length == 0)
            {
                return;
            }

            // Its mouth where the hand goes for an arrow, standing as it does now.
            Vector3 mouth = transform.TransformPoint(transform.InverseTransformPoint(viewAnchor.position) + quiverPosition);
            _quiver = Instantiate(prefab, mouth, Quaternion.LookRotation(QuiverDown, transform.forward));
            _quiver.transform.SetParent(body.Bones[0].transform, true);
        }

        /// <summary>What the right hand holds (world): the weapon's grip, or a bow's string.</summary>
        public bool TryGetRightHandTarget(out Vector3 world)
        {
            world = default;
            if (weaponRig == null)
            {
                return false;
            }

            world = HasBow ? weaponRig.TransformPoint(_stringHand) : weaponRig.position;
            return true;
        }

        /// <summary>
        /// An arrow reached this fighter. Only a shield stops one: where it hit the shield itself, or
        /// anywhere in front of a raised one.
        /// </summary>
        /// <param name="from">Where it was loosed from.</param>
        public DefenseResult ResolveArrow(WeaponDefinition shotFrom, Vector3 from, bool onShield)
        {
            if (!ShieldActive || IsDead || (!onShield && (CurrentPhase != Phase.Block || !IsInBlockCone(from))))
            {
                return DefenseResult.None;
            }

            return ShieldAbsorb(shotFrom);
        }

        /// <summary>For an arrow in flight: tells everyone what it did, as a blow by its archer.</summary>
        internal void ReportHit(in HitInfo hit, HitZone zone)
        {
            HitLanded?.Invoke(hit, zone);
            AnyHitLanded?.Invoke(this, hit, zone);
        }

        internal static void ReportContact(in CombatContact contact) => Raise(contact);
    }
}
