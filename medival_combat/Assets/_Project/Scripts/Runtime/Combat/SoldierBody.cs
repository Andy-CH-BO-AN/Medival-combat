using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Dresses a <see cref="Mannequin"/> in a skinned soldier (one of <see cref="looks"/>, a
    /// Humanoid model prefab). The mannequin keeps its job — its bones are the hit zones, the
    /// ragdoll and the get-up — but its primitive looks are hidden.
    /// <list type="bullet">
    /// <item>Standing, a soldier with an animator controller is animated (see
    /// <see cref="SoldierAnimation"/>): walking from the body's speed, attacks timed by the
    /// fighter's own phases, the mannequin's flinch added on top. The mannequin's bones then take
    /// the soldier's pose, so the hit zones are where the body is seen.</item>
    /// <item>Limp or getting up, the soldier copies the mannequin (the ragdoll), and blends back
    /// to the animation once it stands.</item>
    /// </list>
    /// Last, each hand is put on what it holds (two-bone IK onto the weapon grip, a two-handed
    /// weapon's support grip or the shield's handle) and the fingers close round it.
    /// </summary>
    [DefaultExecutionOrder(120)] // after the Mannequin (110) has posed its bones this frame
    public sealed partial class SoldierBody : MonoBehaviour
    {
        [Tooltip("Humanoid soldier prefabs; one is picked when the body spawns.")]
        [SerializeField] private GameObject[] looks;
        [Tooltip("Which look to wear; -1 picks one at random.")]
        [SerializeField] private int look = -1;

        [Tooltip("The body as its own wearer sees it: the weapon keeps the first-person poses, the shoulders ride with the view, and the head is only seen by others (its shadow).")]
        [SerializeField] private bool firstPerson;
        [Tooltip("First person: how far a shoulder may come out of its place to keep a hand on its grip (m).")]
        [SerializeField, Min(0f)] private float maxShoulderSlide = 0.45f;
        [Tooltip("First person: how much further out to the side the shoulders are than the body's, and where a right elbow points")]
        [SerializeField, Min(0f)] private float viewShoulderWiden = 0.1f;
        [SerializeField] private Vector3 viewElbowHint = new Vector3(0.5f, -0.9f, -0.2f);
        [Tooltip("First person: how strongly an elbow keeps to that in a swing, over what suits the wrist.")]
        [SerializeField, Min(0f)] private float viewElbowPull = 0.3f;
        [Tooltip("First person: where a weapon's guard is carried from its usual place (view space), so the hands are in sight.")]
        [SerializeField] private Vector3 viewGuardOffset = new Vector3(0f, 0.05f, 0.1f);
        [Tooltip("First person: how far the body stands back from under the eyes as they look down, so they see its front and feet, not into its collar (m).")]
        [SerializeField, Min(0f)] private float lookDownStepBack = 0.22f;
        [Tooltip("First person: the free left fist's guard (view space).")]
        [SerializeField] private Vector3 leftFistGuard = new Vector3(-0.17f, -0.2f, 0.36f);

        [Header("Hands")]
        [Tooltip("The weapon's path through the whole-body two-handed swing (a BodySwingTrack), baked with its clip.")]
        [SerializeField] private TextAsset swingTrack;
        [Tooltip("The most the finger joints (base, middle, tip) close round a grip, degrees; each stops where it meets the handle.")]
        [SerializeField] private Vector3 gripCurl = new Vector3(90f, 100f, 80f);
        [Tooltip("How far each finger joint (base, middle, tip) closes in a bare fist, degrees (measured from a flat open hand).")]
        [SerializeField] private Vector3 fistCurl = new Vector3(88f, 96f, 72f);
        [Tooltip("Handle radius for one-handed grips and shield handles, and for two-handed hafts, metres.")]
        [SerializeField, Min(0.005f)] private float handleRadius = 0.016f;
        [SerializeField, Min(0.005f)] private float haftRadius = 0.02f;
        [Tooltip("How far an empty hand's finger joints bend.")]
        [SerializeField] private Vector3 relaxedCurl = new Vector3(12f, 18f, 10f);
        [Tooltip("The same round the handle of a tool.")]
        [SerializeField] private Vector3 toolCurl = new Vector3(66f, 78f, 40f);
        [Tooltip("The thumb's share of the finger curl.")]
        [SerializeField, Range(0f, 1f)] private float thumbCurl = 0.5f;
        [Tooltip("Where an elbow points while reaching (body space, right arm; the left is mirrored).")]
        [SerializeField] private Vector3 elbowHint = new Vector3(0.35f, -0.9f, -0.25f);
        [Tooltip("The same for the right elbow while a two-handed spear is cut upwards: drawn back.")]
        [SerializeField] private Vector3 drawnElbowHint = new Vector3(0.3f, -0.5f, -1f);
        [Tooltip("Most the upper body turns (yaw) and bends forward (pitch) to bring the hands to far grips.")]
        [SerializeField, Range(0f, 60f)] private float maxTorsoYaw = 40f;
        [SerializeField, Range(0f, 40f)] private float maxTorsoPitch = 30f;
        [Tooltip("How far forward of the feet the kick clip's foot gets (m), for brains judging when a kick will land.")]
        [SerializeField, Min(0f)] private float kickFootReach = 0.82f;
        [Tooltip("How far a hand on a two-handed grip that is not round (a longsword's) may still turn round it to reach it (degrees).")]
        [SerializeField, Range(0f, 120f)] private float supportGripRoll = 30f;
        [Tooltip("How much further than the arm itself a grip may be from its shoulder: what the upper body's lean and turn add (m).")]
        [SerializeField, Min(0f)] private float reachAllowance = 0.05f;
        [Tooltip("Fastest the upper body turns or bends to reach (degrees per second).")]
        [SerializeField, Min(1f)] private float maxTorsoTurnSpeed = 300f;
        [Tooltip("Most a shoulder comes forward (clavicle) to reach a grip.")]
        [SerializeField, Range(0f, 45f)] private float maxShoulderReach = 25f;
        [Tooltip("The same with a bow: one arm holds it out while the other reaches across the chest for its string.")]
        [SerializeField, Range(0f, 60f)] private float maxDrawShoulderReach = 45f;
        [Tooltip("Most the upper body bends forward outside a thrust (holding a guard), degrees.")]
        [SerializeField, Range(0f, 40f)] private float maxGuardPitch = 4f;
        [Tooltip("Where this body chambers a thrust (view space): the right hip, so the arm pushes straight out.")]
        [SerializeField] private Vector3 thrustChamber = new Vector3(0.2f, -0.55f, -0.05f);
        [Tooltip("What this body's swings turn about (view space): its right shoulder.")]
        [SerializeField] private Vector3 swingShoulder = new Vector3(0.18f, -0.22f, 0f);
        [Tooltip("How much further than a first-person swing the grip goes out, so the arm and blade make one line.")]
        [SerializeField, Min(0f)] private float swingArmReach = 0.12f;
        [Tooltip("Where the left hand carries the shield (view space): low in front of the torso, covering it, face turned a little towards the middle.")]
        [SerializeField] private Vector3 shieldRestPosition = new Vector3(-0.06f, -0.58f, 0.24f);
        [SerializeField] private Vector3 shieldRestFacing = new Vector3(0.25f, 0.05f, 1f);
        [Tooltip("Where it is raised to block: in front of the chest, its rim under the eyes.")]
        [SerializeField] private Vector3 shieldRaisedPosition = new Vector3(-0.04f, -0.4f, 0.3f);
        [SerializeField] private Vector3 shieldRaisedFacing = new Vector3(0.15f, 0.08f, 1f);
        [SerializeField] private Vector3 shieldBashWindupPosition = new Vector3(-0.08f, -0.48f, 0.16f);
        [Tooltip("How far a bash drives the shield out from the raised pose (m).")]
        [SerializeField, Min(0f)] private float shieldBashTravel = 0.22f;

        [Header("Bow")]
        [Tooltip("Where the right elbow points while drawing: out to the right and slightly back, clear of the torso (body space).")]
        [SerializeField] private Vector3 drawElbowHint = new Vector3(1f, 0f, -0.5f);
        [Tooltip("Where the left elbow points while holding the bow: out and down, clear of the string.")]
        [SerializeField] private Vector3 bowElbowHint = new Vector3(-1f, -0.35f, 0f);
        [Tooltip("The fingers' joints hooked on the string (degrees), and how far past a fist's hold it lies (m).")]
        [SerializeField] private Vector3 stringCurl = new Vector3(25f, 85f, 45f);
        [SerializeField, Min(0f)] private float stringInFingers = 0.03f;
        [SerializeField, Min(0.005f)] private float bowGripRadius = 0.026f;
        [Tooltip("How far side on the shoulders turn to draw a bow (degrees, left shoulder towards the target).")]
        [SerializeField, Range(0f, 85f)] private float sideOnTurn = 72f;

        [Header("Spear")]
        [Tooltip("How far the chest turns to its right behind a two-handed spear, left shoulder leading, so the butt passes beside the waist (degrees).")]
        [SerializeField, Range(0f, 60f)] private float spearTurn = 42f;
        [Tooltip("How far down the haft the front hand slides in a cut, where the spear must pass further out from the body than that arm reaches (m).")]
        [SerializeField, Range(0f, 0.3f)] private float frontHandSlide = 0.27f;
        [Tooltip("The most the upper body turns that way in all, reaching included (degrees).")]
        [SerializeField, Range(0f, 80f)] private float maxSpearYaw = 60f;

        [Header("On a ladder")]
        [Tooltip("How far behind the shoulder joints a weapon hangs on his back (m): clear of the armour.")]
        [SerializeField, Range(0f, 0.4f)] private float slingDepth = 0.17f;

        [Header("Animation")]
        [Tooltip("Seconds to blend from the ragdoll's pose back to the animation once standing.")]
        [SerializeField, Min(0.01f)] private float standBlendSeconds = 0.35f;
        [Tooltip("Seconds to blend an attack, block or kick clip in and out over the walking.")]
        [SerializeField, Min(0.01f)] private float actionBlendSeconds = 0.12f;

        private Mannequin _mannequin;
        private MeleeCombatant _combatant;
        private Animator _animator;
        private bool _bound;
        private HeadlessView _ownView; // first person only

        private readonly List<Follow> _follows = new List<Follow>();
        private Transform _hips;
        private Vector3 _hipsFromPelvis;
        private Vector3 _rightShoulderInView; // first person: from the eyes, upright
        private Vector3 _leftShoulderInView;
        private Arm _right;
        private Arm _left;
        private ForearmTwist _rightTwist;
        private ForearmTwist _leftTwist;
        private float _torsoYaw;
        private float _torsoPitch;
        private float _sideOn;       // 0 facing front .. 1 side on to draw a bow
        private float _bowRightHand; // 0 free idle/run arm .. 1 right hand on bowstring/arrow
        private float _chestRestZ;   // standing chest Z in body space, to measure running forward lean
        private float _behindSpear;  // the same behind a two-handed spear

        private float _waistRadius;
        private bool _animated;
        private float _animWeight;  // 0: copies the mannequin; 1: animated
        private float _upperWeight;
        private float _kickWeight;
        private float _standing = 1f; // 0 walking .. 1 standing: how much of a whole-body swing the legs play
        private (Transform bone, Quaternion turn)[] _stance;
        private Quaternion[] _striding;
        private static readonly HumanBodyBones[] LegBones =
        {
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
        };
        private float _chopTime;
        private bool _chopMirrored;
        private Quaternion _chopTurn = Quaternion.identity;
        private int _wholeState = SoldierAnimation.EmptyStateId;
        private BodySwingTrack _swingTrack;
        private Quaternion _clipRight, _clipLeft; // how the take's hands grip (world)
        private Vector3 _clipRightBend, _clipLeftBend;
        private Vector3 _stanceShoulders;        // midway between the shoulders before a whole-body swing (local)
        private int _upperState = SoldierAnimation.EmptyStateId;
        private int _kickState = SoldierAnimation.EmptyStateId;
        private Follow[] _drives;   // soldier → mannequin, in the mannequin's bone order
        private Quaternion[] _posed;

        /// <summary>True while the animation (not the ragdoll) poses the soldier.</summary>
        public bool IsAnimated => _animated && _animWeight > 0f;

        /// <summary>The worn model (child of this body), or null before Awake.</summary>
        public GameObject Model { get; private set; }
        public Animator Animator => _animator;
        public int LookIndex { get; private set; } = -1;

        /// <summary>True for the player's own body (see <see cref="firstPerson"/>).</summary>
        public bool IsFirstPerson => firstPerson;

        /// <summary>Whether a camera, where it is now, is shown his head: every one but the player's own eyes (see <see cref="HeadlessView"/>).</summary>
        public bool ShowsHeadTo(Camera camera) => _ownView == null || !_ownView.IsHisOwn(camera);

        /// <summary>One bone of the worn soldier (null if the rig lacks it).</summary>
                public Transform Bone(HumanBodyBones bone) => _animator != null ? _animator.GetBoneTransform(bone) : null;

        /// <summary>
        /// 0: the right hand nearer a great axe's head, the left at its butt; 1: changed over, for a
        /// swing from the left; in between while they pass.
        /// </summary>
        public float HandSwap { get; private set; }

        /// <summary>Where the right fist closes (world), for checks.</summary>
        public Vector3 RightGripPoint => _right != null ? _right.GripWorld : transform.position;
        public Vector3 LeftGripPoint => _left != null ? _left.GripWorld : transform.position;

        /// <summary>The name of the look he wears, as the roster knows it; empty before he has one.</summary>
        public string LookName => looks != null && LookIndex >= 0 && LookIndex < looks.Length && looks[LookIndex] != null ? looks[LookIndex].name : string.Empty;

        /// <summary>Chooses the look before Awake (code-built bodies, tests).</summary>
        public void Configure(GameObject[] lookPrefabs, int index)
        {
            looks = lookPrefabs;
            look = index;
            if (Model == null && isActiveAndEnabled)
            {
                Spawn();
            }
        }

        /// <summary>His hands are closed round something that is no weapon.</summary>
        public bool HoldsTool { get; set; }

        /// <summary>How strong he is when what he wears does not say so; to be set before his first frame. Null: a common soldier.</summary>
        public BodyStats? Otherwise { get; set; }

        /// <summary>
        /// Changes the soldier worn, until the bones are paired in Start (so: from another
        /// object's Awake). Returns whether it did.
        /// </summary>
        public bool Wear(GameObject[] lookPrefabs, int index)
        {
            if (_bound)
            {
                return false;
            }

            if (Model != null)
            {
                Model.SetActive(false); // Destroy waits for the end of the frame
                Destroy(Model);
                Model = null;
            }

            Configure(lookPrefabs, index);
            return true;
        }

        private void Awake() => Spawn();

        private void Spawn()
        {
            if (Model != null || looks == null || looks.Length == 0)
            {
                return;
            }

            LookIndex = look >= 0 && look < looks.Length ? look : Random.Range(0, looks.Length);
            GameObject prefab = looks[LookIndex];
            if (prefab == null)
            {
                return;
            }

            Model = Instantiate(prefab, transform, false);
            Model.name = "Soldier";
            _animator = Model.GetComponentInChildren<Animator>();
            ForearmTwist.TryApply(_animator, out _rightTwist, out _leftTwist);
            foreach (SkinnedMeshRenderer skin in Model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.shadowCastingMode = ShadowCastingMode.TwoSided; // drawn from the front only, but fronts alone leak light
            }

            if (firstPerson)
            {
                _ownView = HeadlessView.Apply(_animator, TryGetComponent(out MeleeCombatant wearer) ? wearer.ViewAnchor : null);
            }
        }

        private void Start()
        {
            Bind();
            if (_combatant != null && firstPerson)
            {
                StrikeWithOwnFoot();
                _combatant.GuardOffset = viewGuardOffset;
                _combatant.HoldShield = HoldShieldAsTold;
                _combatant.WeaponChanged += OnWeaponChanged;
                OnWeaponChanged(_combatant.Weapon);
            }
            else if (_combatant != null)
            {
                _combatant.ThrustOrigin = thrustChamber;
                _combatant.ShoulderPivot = swingShoulder;
                _combatant.ArmReach = swingArmReach;
                _combatant.BodyClearance = BodyClearance.Soldier();
                MeasureReach();
                _combatant.UsesBodyGuard = true;
                _combatant.ShieldStanceOverride = new ShieldStance(
                    new Pose(shieldRestPosition, Quaternion.LookRotation(shieldRestFacing, Vector3.up)),
                    new Pose(shieldRaisedPosition, Quaternion.LookRotation(shieldRaisedFacing, Vector3.up)),
                    new Pose(shieldBashWindupPosition, Quaternion.LookRotation(shieldRaisedFacing, Vector3.up)),
                    shieldBashTravel);
                if (_animated)
                {
                    _combatant.HoldShield = HoldShieldAsTold;
                }

                StrikeWithOwnFoot();

                if (_animated && swingTrack != null)
                {
                    _swingTrack = BodySwingTrack.FromJson(swingTrack.text);
                    _combatant.BodySwing = ClipHoldsWeapon;
                }

                _combatant.WeaponChanged += OnWeaponChanged;
                OnWeaponChanged(_combatant.Weapon);
            }
        }

        /// <summary>The kick strikes with the soldier's own (animated) right foot: the ball of it.</summary>
        private void StrikeWithOwnFoot()
        {
            Transform foot = Bone(HumanBodyBones.RightFoot);
            Transform toes = Bone(HumanBodyBones.RightToes);
            if (foot != null)
            {
                _combatant.KickFoot = toes != null
                    ? () => Vector3.Lerp(foot.position, toes.position, 0.7f)
                    : () => foot.position;
                _combatant.KickFootReach = kickFootReach;
            }
        }

        private void OnDestroy()
        {
            if (_combatant != null)
            {
                _combatant.WeaponChanged -= OnWeaponChanged;
            }
        }

        /// <summary>Bare fists are the soldier's own hands: the placeholder fist model is not shown.</summary>
        private void OnWeaponChanged(WeaponDefinition weapon)
        {
            WearScabbard();
            GameObject model = _combatant != null ? _combatant.WeaponModel : null;
            if (model == null)
            {
                return;
            }

            _right?.ResetGrip();
            _left?.ResetGrip();
            bool show = weapon == null || !weapon.IsBareHanded;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = show;
            }
        }

        /// <summary>Pairs the soldier's bones with the mannequin's while both stand in their rest poses.</summary>
        private void Bind()
        {
            _mannequin = GetComponent<Mannequin>();
            _combatant = GetComponent<MeleeCombatant>();
            if (_bound || _animator == null || _mannequin == null || _mannequin.Bones == null)
            {
                return;
            }

            HideMannequinLooks();
            RestPose(looks[LookIndex].transform, Model.transform);
            Rigidbody[] m = _mannequin.Bones; // pelvis, chest, head, upper arm L, forearm L, upper arm R, forearm R, thigh L, shin L, thigh R, shin R
            Vector3 fwd = transform.forward;

            _hips = Bone(HumanBodyBones.Hips);
            _hipsAtRest = Quaternion.Inverse(transform.rotation) * _hips.rotation;
            Transform pelvis = m[0].transform;
            _hipsFromPelvis = Quaternion.Inverse(pelvis.rotation) * (_hips.position - pelvis.position);

            AddFollow(HumanBodyBones.Hips, HumanBodyBones.Spine, m[0], pelvis.up, fwd);
            AddFollow(HumanBodyBones.Spine, HumanBodyBones.Chest, m[1], m[1].transform.up, fwd);
            AddFollow(HumanBodyBones.Chest, HumanBodyBones.UpperChest, m[1], m[1].transform.up, fwd);
            AddFollow(HumanBodyBones.UpperChest, HumanBodyBones.Neck, m[1], m[1].transform.up, fwd);
            AddFollow(HumanBodyBones.Neck, HumanBodyBones.Head, m[1], m[1].transform.up, fwd);
            AddFollow(HumanBodyBones.Head, HumanBodyBones.LastBone, m[2], m[2].transform.up, fwd);
            AddFollow(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, m[3], -m[3].transform.up, fwd);
            AddFollow(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, m[4], -m[4].transform.up, fwd);
            AddFollow(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, m[5], -m[5].transform.up, fwd);
            AddFollow(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, m[6], -m[6].transform.up, fwd);
            AddFollow(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, m[7], -m[7].transform.up, fwd);
            AddFollow(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, m[8], -m[8].transform.up, fwd);
            AddFollow(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, m[9], -m[9].transform.up, fwd);
            AddFollow(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, m[10], -m[10].transform.up, fwd);

            _right = Arm.Create(_animator, true);
            _left = Arm.Create(_animator, false);
            _waistRadius = BodyGirth.Waist(_animator, transform);
            _right.Twist = _rightTwist;
            _left.Twist = _leftTwist;
            MeasureStance();
            MeasureFeet();
            MeasureSpine();
            MeasureUpperBody();
            Transform restChest = Bone(HumanBodyBones.Chest);
            _chestRestZ = restChest != null ? transform.InverseTransformPoint(restChest.position).z : 0f;
            MeasureReach();
            _surface = firstPerson ? null : BodySurface.Of(_animator, transform);
            Transform view = _combatant != null ? _combatant.ViewAnchor : null;
            if (view != null)
            {
                _rightShoulderInView = transform.InverseTransformVector(_right.Shoulder - view.position) + Vector3.right * viewShoulderWiden;
                _leftShoulderInView = transform.InverseTransformVector(_left.Shoulder - view.position) + Vector3.left * viewShoulderWiden;
            }

            // The soldier bone that stands for each mannequin bone, when the soldier leads.
            HumanBodyBones[] leads =
            {
                HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Head,
                HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm,
                HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
            };
            _drives = leads.Select(b => _follows.FirstOrDefault(f => f.Bone == Bone(b))).ToArray();
            _posed = new Quaternion[_follows.Count];
            _animated = _animator.runtimeAnimatorController != null && _drives.All(d => d.Bone != null);
            _animWeight = _animated ? 1f : 0f;
            _bound = true;
            if (Model.TryGetComponent(out SoldierArmour armour))
            {
                PutOn(armour.Worn);
            }

            if (Model.TryGetComponent(out SoldierStats stats))
            {
                Become(stats.Body);
            }
            else if (Otherwise != null)
            {
                Become(Otherwise.Value);
            }
        }

        /// <summary>The soldier's armour covers the hit zones under it, and weighs on whoever wears it.</summary>
        private void PutOn(ArmourSet armour)
        {
            Rigidbody[] m = _mannequin.Bones; // in the order given in Bind
            void Cover(ArmourMaterial material, params int[] bones)
            {
                foreach (int i in bones)
                {
                    if (m[i].TryGetComponent(out HitZone zone))
                    {
                        zone.Wear(material, armour.openFace);
                    }
                }
            }

            Cover(armour.torso, 0, 1);
            Cover(armour.head, 2);
            Cover(armour.upperArm, 3, 5);
            Cover(armour.forearm, 4, 6);
            Cover(armour.thigh, 7, 9);
            Cover(armour.shin, 8, 10);
            if (_combatant != null)
            {
                _combatant.Armour = armour;
            }

            if (TryGetComponent(out Characters.FirstPersonMotor motor))
            {
                motor.LoadScale = armour.MoveScale;
            }

            if (TryGetComponent(out Stamina stamina))
            {
                stamina.RegenScale = armour.StaminaRegenScale;
            }
        }

        /// <summary>Whoever wears a soldier is as strong as he is.</summary>
        private void Become(BodyStats body)
        {
            if (TryGetComponent(out Health health))
            {
                health.SetMax(body.health);
            }

            if (TryGetComponent(out Stamina stamina))
            {
                stamina.SetMax(body.stamina);
            }

            if (TryGetComponent(out Characters.FirstPersonMotor motor))
            {
                motor.BodyScale = body.speed;
            }

            if (_combatant != null)
            {
                _combatant.Strength = body.strength;
                _combatant.Tier = body.tier;
            }
        }

        /// <summary>
        /// Puts the model back in its prefab's pose, arms and fingers out. A body spawned in the
        /// middle of a frame is animated once before it binds: measured from that pose, its
        /// fingers would close the wrong way.
        /// </summary>
        private static void RestPose(Transform prefab, Transform instance)
        {
            foreach (Transform child in prefab)
            {
                Transform same = instance.Find(child.name);
                if (same != null)
                {
                    same.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
                    RestPose(child, same);
                }
            }
        }

        private void HideMannequinLooks()
        {
            foreach (Rigidbody bone in _mannequin.Bones)
            {
                foreach (MeshRenderer r in bone.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.gameObject.name == "Look")
                    {
                        r.enabled = false;
                    }
                }
            }
        }

        /// <summary>
        /// The soldier bone keeps the same relation to its mannequin bone as in the rest poses once
        /// both are lined up along their length (child direction) with their fronts to the body's front.
        /// </summary>
        private void AddFollow(HumanBodyBones bone, HumanBodyBones child, Rigidbody driver, Vector3 driverAlong, Vector3 fwd)
        {
            Transform t = Bone(bone);
            if (t == null)
            {
                return;
            }

            Transform c = child != HumanBodyBones.LastBone ? Bone(child) : null;
            Vector3 along = c != null ? c.position - t.position : t.position - t.parent.position;
            Quaternion frameDriver = Frame(driverAlong, fwd);
            Quaternion frameSoldier = Frame(along, fwd);
            Quaternion offset = Quaternion.Inverse(driver.transform.rotation) * frameDriver *
                                Quaternion.Inverse(frameSoldier) * t.rotation;
            _follows.Add(new Follow { Bone = t, Driver = driver.transform, Offset = offset });
        }

        private static Quaternion Frame(Vector3 along, Vector3 fwd)
        {
            Vector3 up = Vector3.ProjectOnPlane(fwd, along);
            if (up.sqrMagnitude < 1e-6f)
            {
                up = Vector3.ProjectOnPlane(Vector3.up, along);
            }

            return Quaternion.LookRotation(along.normalized, up.normalized);
        }

        // ------------------------------------------------------------------ posing

        /// <summary>
        /// He is posed this often (s) while he only stands or walks about; 0: every frame. For those who are seen
        /// from far away or not at all. In between he keeps the pose he has, and whoever fights, falls or climbs
        /// is posed every frame whatever this says; but see <see cref="IsUnminded"/>.
        /// </summary>
        public float PoseEvery { get; set; }

        /// <summary>He is posed only now and then just now.</summary>
        public bool IsSpared { get; private set; }

        private float _elapsed;  // since he was last posed (s)
        private float _unposed;
        private bool _keepsPose; // this frame
        private bool _catchesUp;
        private int _posedIn, _posedBefore; // the frame in which he was last posed, and the one before that

        /// <summary>Nothing about him has to be right to the frame.</summary>
        private bool IsCalm => !firstPerson && !_climbs && _animWeight >= 1f && _kickWeight <= 0f
            && !_mannequin.IsLimp && !_mannequin.IsGettingUp && _mannequin.CurrentLeanDegrees <= 0.01f && _combatant != null && !_combatant.IsDead
            && (IsIdle || (IsUnminded && (IsHardAtWork || IsShooting)))
            && _combatant.BodySwingWeight <= 0f && SitsOrStands && _combatant.OnLadder == null && !_combatant.HandlesScabbard;

        private bool IsIdle => !_works && _slung <= 0f && _upperWeight <= 0f && _combatant.CurrentPhase == MeleeCombatant.Phase.Idle && _combatant.AtWork == null;

        /// <summary>
        /// Nobody sees him, and nothing is near enough to meet his limbs (<see cref="Mannequin.PutLimbsAway"/>). The engine he
        /// pushes and the arrows he looses go their way without his body, so it need not keep up with them.
        /// </summary>
        private bool IsUnminded => _mannequin.AreLimbsAway && _combatant.Beat.Every > 1;

        /// <summary>His hands have been on it for a while.</summary>
        private bool IsHardAtWork => _works && _slung >= 1f && _stoop >= 1f && _combatant.AtWork != null;

        private bool IsShooting => !_works && _slung <= 0f && _combatant.HasBow && _combatant.AtWork == null
            && (_combatant.CurrentPhase == MeleeCombatant.Phase.Idle || (_combatant.IsAttacking && _combatant.CurrentAttack == AttackKind.Shot));

        /// <summary>Not getting on or off, and what he rides is alive.</summary>
        private bool SitsOrStands => _combatant.Ride == null || (!_combatant.Ride.IsDead && _combatant.Ride.Rider != null && _combatant.Ride.Rider.Seated >= 1f);

        /// <summary>He is not posed this frame.</summary>
        public bool KeepsPose => _keepsPose;

        /// <returns>False: he keeps the pose he has this frame.</returns>
        private bool IsPosedNow()
        {
            _unposed += Time.deltaTime;
            IsSpared = PoseEvery > 0f && _bound && _animated && IsCalm;
            bool on = _combatant == null || _combatant.Beat.IsOn;
            _keepsPose = on ? IsSpared && _unposed < PoseEvery : _bound && _animated;
            if (_animated && _animator.enabled == _keepsPose)
            {
                _animator.enabled = !_keepsPose; // off it leaves his bones as they are
            }

            if (_combatant != null)
            {
                _combatant.Rests = _keepsPose;
            }

            if (_mannequin != null)
            {
                _mannequin.Rests = _keepsPose;
                _mannequin.IsLed = _bound && _animated && !firstPerson && _animWeight >= 1f; // and it is put where he is, in LateUpdate
            }

            if (_keepsPose)
            {
                return false;
            }

            _elapsed = _unposed;
            _unposed = 0f;
            _posedBefore = _posedIn;
            _posedIn = Time.frameCount;
            bool behind = _animated && Time.deltaTime > 0f && _elapsed > Time.deltaTime;
            if (behind || _catchesUp)
            {
                // In this one frame it makes up for those it was off, along with everybody else's.
                _animator.speed = behind ? _elapsed / Time.deltaTime : 1f;
                _catchesUp = behind;
            }

            if (_right != null && _left != null)
            {
                _right.Elapsed = _left.Elapsed = _elapsed;
            }

            return true;
        }

        /// <summary>Feeds the animator before it runs this frame.</summary>
        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Poses);
            if (!IsPosedNow() || !_bound || !_animated)
            {
                return;
            }

            float dt = _elapsed;
            Vector3 v = _mannequin.GaitVelocity;
            _animator.SetFloat(SoldierAnimation.MoveXId, v.x, 0.1f, dt);
            _animator.SetFloat(SoldierAnimation.MoveZId, v.z, 0.1f, dt);
            _animator.SetFloat(SoldierAnimation.StrideId, SoldierAnimation.StrideFor(v.z), 0.1f, dt);

            float upper = 0f, kick = 0f;
            float whole = _combatant != null && !_combatant.IsDead ? _combatant.BodySwingWeight : 0f;
            bool chopping = false;
            if (_combatant != null && !_combatant.IsDead && !_mannequin.IsLimp && !_mannequin.IsGettingUp)
            {
                // In first person the arms follow the weapon, and the chest under the eyes keeps
                // still: only a kick plays its clip.
                if (_combatant.IsAttacking && (!firstPerson || _combatant.CurrentAttack == AttackKind.Kick))
                {
                    SoldierAnimation.Pick pick = SoldierAnimation.For(_combatant.CurrentAttack, _combatant.CurrentDirection, _combatant.Weapon, _combatant.PunchingLeft);
                    float time = pick.Time(_combatant.AttackProgress, _combatant.RecoverySeconds);
                    if (pick.Move.StateId == SoldierAnimation.AxeChop2H.StateId)
                    {
                        if (_combatant.CurrentPhase == MeleeCombatant.Phase.Recovery && !float.IsNaN(_combatant.StoppedAt))
                        {
                            // Stopped short: it springs back a little from where it struck.
                            float recoil = SwingMath.SmoothStep01((_combatant.AttackProgress - 2f) / 0.4f) * ChopRecoil;
                            time = Mathf.Max(pick.Move.Start, pick.Time(_combatant.StoppedAt) - recoil);
                        }

                        _chopTime = time;
                        _chopMirrored = pick.Mirrored;
                        _chopTurn = SoldierAnimation.ChopPlaneTurn(_combatant.CurrentDirection);
                        whole = Mathf.Max(whole, 1e-3f);
                        chopping = true;
                    }
                    else if (_combatant.CurrentAttack == AttackKind.Kick)
                    {
                        Enter(SoldierAnimation.KickLayer, SoldierAnimation.KickStateId, ref _kickState);
                        _animator.SetFloat(SoldierAnimation.KickTimeId, time);
                        kick = 1f;
                    }
                    else
                    {
                        Enter(SoldierAnimation.UpperLayer, pick.Move.StateId, ref _upperState);
                        _animator.SetFloat(SoldierAnimation.AttackTimeId, time);
                        _animator.SetBool(SoldierAnimation.MirrorId, pick.Mirrored);
                        // The arrow gone, an archer turns back to the front to take the next. A lance is only held.
                        upper = _combatant.CurrentAttack == AttackKind.Lance
                                || (_combatant.CurrentAttack == AttackKind.Shot && _combatant.AttackProgress > 2f) ? 0f : 1f;
                    }
                }
                else if (_combatant.IsBlocking && !firstPerson)
                {
                    Enter(SoldierAnimation.UpperLayer, SoldierAnimation.BlockStateId, ref _upperState);
                    _animator.SetBool(SoldierAnimation.MirrorId, false);
                    upper = 1f;
                }
            }

            float step = Mathf.Min(dt, _combatant != null ? _combatant.Beat.DeltaTime : Time.deltaTime) / actionBlendSeconds; // a blow begins now, not when he was last posed
            _upperWeight = Mathf.MoveTowards(_upperWeight, upper, step);
            float upperWeight = _upperWeight;
            float wholeWeight = 0f;
            Vector3 speed = new Vector3(v.x, 0f, v.z);
            bool seated = _combatant != null && _combatant.Ride != null; // the legs are the saddle's
            _standing = Mathf.MoveTowards(_standing, seated ? 0f : 1f - Mathf.Clamp01(speed.magnitude / 1.2f), dt / 0.2f);
            if (whole > 0f)
            {
                // The body goes in and out of the clip with the weapon. Standing, the legs lunge
                // with it; walking, they walk on and only the upper body swings.
                Enter(SoldierAnimation.WholeBodyLayer, SoldierAnimation.AxeChop2H.StateId, ref _wholeState);
                _animator.SetFloat(SoldierAnimation.AttackTimeId, _chopTime);
                _animator.SetBool(SoldierAnimation.MirrorId, _chopMirrored);
                wholeWeight = whole;
                if (chopping)
                {
                    // Both layers together make up the clip's share of the upper body.
                    Enter(SoldierAnimation.UpperLayer, SoldierAnimation.AxeChop2H.StateId, ref _upperState);
                    wholeWeight = whole * _standing;
                    upperWeight = wholeWeight < 1f ? 1f - (1f - whole) / (1f - wholeWeight) : 0f;
                    _upperWeight = 0f;
                }
            }

            _animator.SetLayerWeight(SoldierAnimation.WholeBodyLayer, wholeWeight);
            _kickWeight = Mathf.MoveTowards(_kickWeight, kick, step);
            _animator.SetLayerWeight(SoldierAnimation.UpperLayer, upperWeight);
            _animator.SetLayerWeight(SoldierAnimation.KickLayer, _kickWeight);
        }

        private void Enter(int layer, int state, ref int current)
        {
            if (current == state)
            {
                return;
            }

            // From nothing (weight 0) straight in; from another clip, a short cross-fade.
            float fade = current == SoldierAnimation.EmptyStateId ? 0f : 0.08f;
            current = state;
            _animator.CrossFadeInFixedTime(state, fade, layer);
        }

        private void LateUpdate()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Poses);
            if (_keepsPose)
            {
                bool leftShield = _shieldLeft && _combatant.ShieldActive;
                if ((_handsLeft || leftShield) && !_mannequin.IsLimp && !_mannequin.IsGettingUp && Glance.FallsOn(transform.position))
                {
                    if (leftShield)
                    {
                        _combatant.PlaceShield(); // before the hand that holds it
                    }

                    LookForWork(standing: true); // he may have let go of it since he was last posed
                    TakeUpHands();
                    ReachOut();
                    LeadMannequin();
                }

                return;
            }

            if (!_bound)
            {
                Bind();
                if (!_bound)
                {
                    return;
                }
            }

            if (!_animated)
            {
                FollowMannequin();
                PlaceHands();
                return;
            }

            bool standing = !_mannequin.IsLimp && !_mannequin.IsGettingUp;
            LookForLadder(standing);
            LookForWork(standing);
            StandAtEase();
            SteadyUpperBody(standing);
            _animWeight = standing ? Mathf.MoveTowards(_animWeight, 1f, _elapsed / standBlendSeconds) : 0f;
            if (_animWeight < 1f)
            {
                BlendTowardsMannequin(1f - _animWeight);
            }

            if (_combatant != null && _combatant.BodySwingWeight <= 0f && _right != null && _left != null)
            {
                // As the animation has them, which is how a whole-body swing finds them next frame.
                _stanceShoulders = transform.InverseTransformPoint((_right.Shoulder + _left.Shoulder) * 0.5f);
            }

            if (standing)
            {
                AddLean();
                StoopToWork();
            }

            if (_climbs)
            {
                HangOnLadder();
            }

            if (firstPerson && standing)
            {
                // The hit zones stay where the player stands; only what the eyes see steps back.
                LeadMannequin();
                if (_combatant == null || _combatant.Ride == null)
                {
                    StepBackFromTheEyes();
                }
                else
                {
                    DrawBackFromTheEyes();
                }

                if (_climbs)
                {
                    FeetOnRungs(); // he drew back, they stay
                }

                ReachOut();
                LeadMannequinArms();
                return;
            }

            // Turn side on for a drawn bow before measuring the shoulders, so next frame's
            // InBowReach knows where the side-on bow shoulder is (no feedback with ReachWithBody).
            bool bowAiming = _combatant != null && !_combatant.HandsOpen && _combatant.HasBow
                && _combatant.IsAttacking && _combatant.CurrentAttack == AttackKind.Shot && _combatant.AttackProgress < 2f;
            TurnSideOn(bowAiming);
            LookAlongArrow(bowAiming);
            TurnBehindSpear(standing && !_climbs && !_works);
            MeasureShoulders();
            if (LeavesHands(standing))
            {
                _handsLeft = true;
            }
            else
            {
                TakeUpHands();
                ReachOut();
            }

            if (standing)
            {
                LeadMannequin();
                if (_combatant != null)
                {
                    _combatant.HangQuiverOn(_hips, stepsBack: false); // now that the two are in the same place
                }
            }
        }

        /// <summary>
        /// How each leg bone is turned in the model, seen from how the avatar has it with its legs
        /// straight (see SoldiersBuilder.StraightenLegs). Call it while the model is in its rest pose.
        /// </summary>
        private void MeasureStance()
        {
            SkeletonBone[] avatar = _animator.avatar.humanDescription.skeleton;
            _stance = LegBones.Select(b => Bone(b)).Where(b => b != null).Select(bone =>
            {
                Quaternion own = Quaternion.identity, straight = Quaternion.identity; // both seen from the hips
                for (Transform t = bone; t != null && t != _hips; t = t.parent)
                {
                    int i = System.Array.FindIndex(avatar, b => b.name == t.name);
                    own = t.localRotation * own;
                    straight = (i >= 0 ? avatar[i].rotation : t.localRotation) * straight;
                }

                return (bone, Quaternion.Inverse(straight) * own);
            }).ToArray();
            _striding = new Quaternion[_stance.Length];
        }

        /// <summary>
        /// The clips move the legs straight ahead, which is how a man runs. Standing, each has his feet
        /// as far apart and his toes as far out as he was modelled; walking off, he brings them in.
        /// </summary>
        private void StandAtEase()
        {
            // Read them all first: turning a thigh turns the rest of the leg.
            for (int i = 0; i < _stance.Length; i++)
            {
                _striding[i] = _stance[i].bone.rotation;
            }

            for (int i = 0; i < _stance.Length; i++)
            {
                _stance[i].bone.rotation = _striding[i] * Quaternion.Slerp(Quaternion.identity, _stance[i].turn, _standing);
            }
        }

        /// <summary>How far back along the chop's clip a stopped blow springs (normalised).</summary>
        private const float ChopRecoil = 0.018f;

        /// <summary>
        /// Where the whole-body chop holds the weapon (world): its track, seen from between the
        /// shoulders as the animator has just posed them and turned about the body's front to cut in
        /// this swing's direction. Called by the fighter before the hands are placed.
        /// </summary>
        private Pose ClipHoldsWeapon()
        {
            BodySwingTrack.Sample s = _swingTrack.At(_chopTime, _chopMirrored);
            BowFromTheWaist(s.Pelvis);
            s = s.Turned(transform.rotation * _chopTurn);
            _clipRight = Quaternion.LookRotation(s.Haft, s.KnucklesRight);
            _clipLeft = Quaternion.LookRotation(s.Haft, s.KnucklesLeft);
            _clipRightBend = s.ElbowRight;
            _clipLeftBend = s.ElbowLeft;

            // Mirrored, the left hand is the one nearer the head.
            Arm head = _chopMirrored ? _left : _right;
            Arm butt = _chopMirrored ? _right : _left;
            float apart = _combatant.Weapon != null ? _combatant.Weapon.SupportGrip : 0f;
            Vector3 shoulders = (_right.Shoulder + _left.Shoulder) * 0.5f;
            _combatant.BodySwingShift = shoulders - transform.TransformPoint(_stanceShoulders);
            Vector3 grip = shoulders + s.Grip * head.Length;

            // Turned to another direction, or on other shoulders than the take's, a hand may no
            // longer reach: the whole weapon comes in until both do, rather than out of a hand.
            for (int pass = 0; pass < 6; pass++)
            {
                grip = Within(grip, head);
                grip = Within(grip - s.Haft * apart, butt) + s.Haft * apart;
            }

            return new Pose(grip - s.Haft * apart, Quaternion.LookRotation(s.Haft, s.Edge));
        }

        /// <summary>
        /// Walking, the legs and pelvis walk on and only the clip's upper body plays. Its bow is
        /// mostly in the pelvis, against which the spine arches back: without it the fighter would
        /// lean away from its own blow. The waist then takes the pelvis's turn instead.
        /// </summary>
        private void BowFromTheWaist(Quaternion pelvis)
        {
            Transform spine = Bone(HumanBodyBones.Spine);
            float walking = _combatant.BodySwingWeight * (1f - _standing);
            if (spine == null || walking <= 0f)
            {
                return;
            }

            Quaternion turn = transform.rotation * pelvis * Quaternion.Inverse(transform.rotation);
            spine.rotation = Quaternion.Slerp(Quaternion.identity, turn, walking) * spine.rotation;
        }

        /// <summary>The nearest point to <paramref name="fist"/> that the arm's fist reaches with its elbow still a little bent.</summary>
        private static Vector3 Within(Vector3 fist, Arm arm) =>
            arm.Shoulder + Vector3.ClampMagnitude(fist - arm.Shoulder, arm.Length * 0.985f + arm.GripOffset * 0.5f);

        /// <summary>Moves the animated pose <paramref name="amount"/> (0..1) of the way to the mannequin's.</summary>
        private void BlendTowardsMannequin(float amount)
        {
            if (amount >= 1f)
            {
                FollowMannequin();
                return;
            }

            // Read every animated rotation first: turning a parent turns its children.
            for (int i = 0; i < _follows.Count; i++)
            {
                _posed[i] = _follows[i].Bone.rotation;
            }

            Transform pelvis = _mannequin.Bones[0].transform;
            _hips.position = Vector3.Lerp(_hips.position, pelvis.position + pelvis.rotation * _hipsFromPelvis, amount);
            for (int i = 0; i < _follows.Count; i++)
            {
                Follow f = _follows[i];
                f.Bone.rotation = Quaternion.Slerp(_posed[i], f.Driver.rotation * f.Offset, amount);
            }
        }

        /// <summary>How far he is bent forward by weariness and wounds (degrees).</summary>
        public float Stoop { get; set; }

        /// <summary>How far his work bends his back forwards and turns it to the right (degrees).</summary>
        public Vector2 WorkBow { get; set; }

        private void AddStoop()
        {
            Transform spine = Bone(HumanBodyBones.Spine), head = Bone(HumanBodyBones.Head);
            if (WorkBow != Vector2.zero && !firstPerson && spine != null)
            {
                spine.rotation = Quaternion.AngleAxis(WorkBow.y, transform.up) * Quaternion.AngleAxis(WorkBow.x, transform.right) * spine.rotation;
            }

            if (Stoop <= 0.01f || firstPerson || spine == null)
            {
                return;
            }

            spine.rotation = Quaternion.AngleAxis(Stoop, transform.right) * spine.rotation;
            if (head != null)
            {
                head.rotation = Quaternion.AngleAxis(Stoop * 0.4f, transform.right) * head.rotation; // it hangs
            }
        }

        /// <summary>The mannequin's flinch (see <see cref="Mannequin.Lean"/>), on top of the animation.</summary>
        private void AddLean()
        {
            AddStoop();
            float lean = _mannequin.CurrentLeanDegrees;
            if (lean <= 0.01f)
            {
                return;
            }

            Vector3 axis = _mannequin.LeanAxis;
            Transform spine = Bone(HumanBodyBones.Spine);
            Transform head = Bone(HumanBodyBones.Head);
            // As the mannequin does it: the chest tips, the head a little more, the hips give back.
            _hips.rotation = Quaternion.AngleAxis(-lean * 0.2f, axis) * _hips.rotation;
            if (spine != null)
            {
                spine.rotation = Quaternion.AngleAxis(lean, axis) * spine.rotation;
            }

            if (head != null)
            {
                head.rotation = Quaternion.AngleAxis(lean * 0.4f, axis) * head.rotation;
            }
        }

        /// <summary>Gives the mannequin's bones (the hit zones) the soldier's pose.</summary>
        private void LeadMannequin()
        {
            Rigidbody[] bones = _mannequin.Bones;
            for (int i = 0; i < _drives.Length && i < bones.Length; i++)
            {
                Transform m = bones[i].transform;
                m.rotation = _drives[i].Bone.rotation * Quaternion.Inverse(_drives[i].Offset);
                if (i == 0)
                {
                    m.position = _hips.position - m.rotation * _hipsFromPelvis;
                }
            }
        }

        /// <summary>The same for the arms alone (mannequin bones 3 to 6), once they have reached for the weapon.</summary>
        private void LeadMannequinArms()
        {
            for (int i = 3; i <= 6; i++)
            {
                _mannequin.Bones[i].transform.rotation = _drives[i].Bone.rotation * Quaternion.Inverse(_drives[i].Offset);
            }
        }

        private void StepBackFromTheEyes()
        {
            Transform view = _combatant != null ? _combatant.ViewAnchor : null;
            if (view != null)
            {
                _combatant.HangQuiverOn(_hips);
                _hips.position -= StepBack(view);
            }
        }

        /// <summary>How far what the eyes see is moved back from under them as they look down.</summary>
        private Vector3 StepBack(Transform view)
        {
            float down = Mathf.Clamp01(-view.forward.y / 0.7f);
            return transform.forward * (lookDownStepBack * SwingMath.SmoothStep01(down));
        }

        private void FollowMannequin()
        {
            Transform pelvis = _mannequin.Bones[0].transform;
            _hips.position = pelvis.position + pelvis.rotation * _hipsFromPelvis;
            foreach (Follow f in _follows)
            {
                f.Bone.rotation = f.Driver.rotation * f.Offset;
            }
        }

        /// <summary>Tells the weapon's poses how far this body's arms reach, so each grip stays in a hand.</summary>
        private void MeasureReach()
        {
            if (_right == null || _left == null || _combatant == null || _combatant.BodyClearance == null)
            {
                return;
            }

            _combatant.BodyClearance.RightReach = _right.Length + reachAllowance;
            _combatant.BodyClearance.LeftReach = _left.Length + reachAllowance;
            _combatant.BodyClearance.BowReach = _left.Length * 0.985f + _left.GripOffset;
            _combatant.BodyClearance.WaistRadius = _waistRadius;
        }

        /// <summary>
        /// Tells the weapon's poses where the shoulders are as the clip has them (before the arms
        /// reach): next frame's weapon keeps its grips within reach of them.
        /// </summary>
        private void MeasureShoulders()
        {
            BodyClearance clearance = _combatant != null ? _combatant.BodyClearance : null;
            Transform view = _combatant != null ? _combatant.ViewAnchor : null;
            if (clearance == null || view == null || _right == null || _left == null)
            {
                return;
            }

            clearance.RightShoulder = view.InverseTransformPoint(_right.Shoulder);
            clearance.LeftShoulder = view.InverseTransformPoint(_left.Shoulder);
            Transform chest = Bone(HumanBodyBones.Chest);
            clearance.TorsoForward = chest != null
                ? Mathf.Max(0f, transform.InverseTransformPoint(chest.position).z - _chestRestZ)
                : 0f;
            MeasureCarry(clearance, view);
        }

        private bool _handsLeft;

        /// <summary>
        /// Nobody sees him and he is some way off (he moves on only every few frames): his arms stay as the animation has
        /// them and do not reach for his weapon, which takes longer than all the rest of his pose. The weapon does not hang
        /// on them, it goes its way all the same. Not on a ladder or with his shield overhead, nor on the way from one to the
        /// other or to his work; nor when the camera is just turning to him.
        /// </summary>
        private bool LeavesHands(bool standing) => standing && _combatant != null && _combatant.Beat.Every > 1 && !_climbs
            && (_works ? _slung >= 1f : _slung <= 0f) && _overhead <= 0f && Time.time > _handsChanged + HandsChange && !_combatant.HandlesScabbard
            && !Glance.FallsOn(transform.position);

        /// <summary>Seen again he takes hold afresh, and not from where he had his hands before.</summary>
        private void TakeUpHands()
        {
            if (_handsLeft)
            {
                _handsLeft = false;
                _right?.ResetGrip();
                _left?.ResetGrip();
            }
        }

        private void PlaceHands()
        {
            if (_combatant == null)
            {
                _combatant = GetComponent<MeleeCombatant>();
            }

            Transform rig = _combatant != null && !_combatant.HandsOpen ? _combatant.WeaponRig : null;
            if (rig != null && _combatant.HasBow && rig.gameObject.activeInHierarchy)
            {
                PlaceBowHands(rig);
                return;
            }

            _bowRightHand = 0f;
            float firmly = rig == null || _combatant.InHand >= 1f ? 1f
                : !_combatant.WeaponPoseSuspended ? FromScabbard(rig)
                : _combatant.BladeInScabbard ? 0f : 1f; // knocked down as he drew it: Mannequin has seen to where it is
            if (firmly <= 0f != _handAway)
            {
                _handAway = !_handAway;
                _right?.ResetGrip();
                _right?.ReleaseHold();
            }

            if (_handAway)
            {
                rig = null; // it hangs at his side, and his arms swing as he walks
            }

            bool holding = rig != null && _combatant.Weapon != null && rig.gameObject.activeInHierarchy;
            // A weapon's blade runs along the rig's +Z and its edges (the cross-guard, an axe's
            // bit) along the rig's Y: the knuckles line up with the edge, as in a proper grip.
            Vector3 rightShaft = holding ? rig.forward : Vector3.forward;
            Vector3 edge = holding ? rig.up : Vector3.zero;
            bool bare = holding && _combatant.Weapon.IsBareHanded;
            if (bare)
            {
                PlaceFists(rig);
                return;
            }

            Vector3 rightTarget = holding ? rig.position : default;

            Vector3 leftTarget = default;
            bool leftHolds = holding && _combatant.TryGetLeftHandTarget(out leftTarget);
            bool twoHanded = holding && _combatant.Weapon.IsTwoHanded;
            if (leftHolds && twoHanded && _combatant.Weapon.RightHandOnSupportGrip)
            {
                // Held head up (great axe, longsword): the right hand nearer the head, the left
                // at the end of the haft, as a right-handed fighter holds it.
                (rightTarget, leftTarget) = (leftTarget, rightTarget);
            }

            float clip = holding && twoHanded ? _combatant.BodySwingWeight : 0f;
            HandSwap = 0f;
            if (clip > 0f && _chopMirrored)
            {
                // Swung from the left, the hands change places on the haft as it goes up, as an
                // axeman's do: the left slides to the head, letting go to pass the right, and back.
                HandSwap = SwingMath.SmoothStep01((clip - 0.15f) / 0.7f);
                Vector3 r = rightTarget, l = leftTarget;
                rightTarget = Vector3.Lerp(r, l, HandSwap);
                leftTarget = Vector3.Lerp(l, r, HandSwap)
                    + Vector3.ProjectOnPlane(transform.forward, rightShaft).normalized * (Mathf.Sin(HandSwap * Mathf.PI) * 0.1f);
            }

            if (firstPerson && leftHolds && twoHanded && !_combatant.Weapon.RightHandOnSupportGrip)
            {
                // A thrust spear slides through the front hand, as far as that arm goes.
                leftTarget = SlideToReach(leftTarget, rightTarget);
            }

            else if (leftHolds && !firstPerson && _combatant.BodyClearance != null && _combatant.BodyClearance.PassesBeside)
            {
                BodyClearance clearance = _combatant.BodyClearance;
                float grip = _combatant.Weapon.SupportGrip;
                var held = new Pose(rig.localPosition, rig.localRotation);
                leftTarget += rig.forward * (clearance.FrontHand(held, grip, clearance.FrontHandSlide) - grip);
            }

            _right.Clip = new Arm.ClipHold(clip, _clipRight, _clipRightBend);
            _left.Clip = new Arm.ClipHold(clip, _clipLeft, _clipLeftBend);
            Vector3 leftShaft = rightShaft;
            Vector3 leftEdge = edge;
            if (leftHolds && _combatant.ShieldActive && _combatant.ShieldRig != null)
            {
                // A shield's handle runs across its back (the rig's X); the fist lines up with the forearm.
                leftTarget = ShieldHandle();
                leftShaft = _combatant.ShieldRig.right;
                leftEdge = Vector3.zero;
            }

            bool guarding = _combatant != null
                && (_combatant.CurrentPhase == MeleeCombatant.Phase.Idle || _combatant.CurrentPhase == MeleeCombatant.Phase.ChangingWeapon);
            _right.AllowRegrip = guarding;
            _left.AllowRegrip = guarding && _overhead <= 0f;
            KeepElbowsOut(leftHolds && twoHanded);
            float back = _combatant != null && _combatant.IsAttacking ? Mathf.Clamp01((_combatant.AttackProgress - 2f) / 0.6f) : 1f;
            _right.HomePull = _left.HomePull = Mathf.Lerp(0.5f, 3f, back);
            // A round haft turns in the hands; any two-handed grip a little, for the hand that
            // must reach round it.
            float roll = Mathf.Max(holding ? _combatant.Weapon.HaftRoll : 0f, twoHanded ? supportGripRoll : 0f);
            _left.MaxGripRoll = twoHanded ? roll : 0f;
            _right.MaxGripRoll = roll;
            if (holding && !_mannequin.IsLimp)
            {
                Vector3 wrist = _right.WristFor(rightTarget, rightShaft, edge, transform);
                if (firmly < 1f)
                {
                    wrist = Vector3.Lerp(Bone(HumanBodyBones.RightHand).position, wrist, firmly);
                }

                ReachWithBody(
                    wrist, true,
                    leftHolds ? _left.WristFor(leftTarget, leftShaft, leftEdge, transform) : default, leftHolds,
                        twoHanded && !_combatant.Weapon.RightHandOnSupportGrip ? rightTarget : null);
            }

            Vector3 elbow = firstPerson ? viewElbowHint : elbowHint;
            if (firmly < 1f)
            {
                _right?.CapturePose();
            }

            if (holding)
            {
                // A spear brought up from below: the right elbow draws back with the butt. Left in
                // front of the chest it would have to come over the shoulder as the spear rises.
                bool drawsBack = _combatant.IsAttacking && twoHanded && !_combatant.Weapon.RightHandOnSupportGrip
                    && _combatant.CurrentDirection.ToVector().y > 0.1f;
                _right.ElbowPull = drawsBack ? 6f : firstPerson ? viewElbowPull : 2f;
                _right.Reach(rightTarget, rightShaft, edge, transform, drawsBack ? drawnElbowHint : elbow);
            }

            if (leftHolds)
            {
                _left.ElbowPull = firstPerson ? viewElbowPull : 2f;
                _left.Reach(leftTarget, leftShaft, leftEdge, transform, ShieldElbow(elbow));
            }

            Vector3 empty = HoldsTool ? toolCurl : relaxedCurl;
            float radius = twoHanded ? haftRadius : handleRadius;
            if (holding)
            {
                _right.Wrap(rightShaft, radius, gripCurl);
            }
            else
            {
                _right.Curl(empty, thumbCurl);
            }

            if (holding && firmly < 1f)
            {
                _right.BlendFromCaptured(firmly);
            }

            if (leftHolds)
            {
                _left.Wrap(leftShaft, _combatant.ShieldActive ? handleRadius : radius, gripCurl);
            }
            else
            {
                _left.Curl(empty, thumbCurl);
            }
        }

        /// <summary>
        /// Bare fists in both first and third person: both hands clenched on a boxing guard (unless
        /// the left carries a shield), alternating left and right punches. Each fist sits straight
        /// on its forearm and pronates from thumb-up at guard to palm-down at full extension.
        /// </summary>
        private void PlaceFists(Transform rig)
        {
            Transform view = _combatant.ViewAnchor;
            _right.Clip = _left.Clip = default;
            _right.AllowRegrip = _left.AllowRegrip = false;
            _right.MaxGripRoll = _left.MaxGripRoll = 0f;
            _right.ElbowPull = _left.ElbowPull = firstPerson ? viewElbowPull : 2f;
            _right.HomePull = _left.HomePull = 3f;

            bool shield = _combatant.ShieldActive && _combatant.ShieldRig != null;
            bool punchingLeft = !shield && _combatant.PunchingLeft;
            bool blocking = !shield && _combatant.CurrentPhase == MeleeCombatant.Phase.Block;

            Vector3 guardBase = firstPerson ? leftFistGuard : new Vector3(-0.16f, -0.26f, 0.28f);
            // On the run the guard stays before his face, wherever the stride takes that.
            Vector3 Guard(float x, float drawnBack) => view.TransformPoint(new Vector3(x, guardBase.y, guardBase.z - drawnBack) + _fistCarry);
            Vector3 rightTarget, leftTarget;
            float rightOut01 = 0f, leftOut01 = 0f;
            if (shield)
            {
                rightTarget = rig.position;
                rightOut01 = _combatant.IsAttacking ? Mathf.Clamp01((view.InverseTransformPoint(rightTarget).z - guardBase.z) / 0.30f) : 0f;
                leftTarget = ShieldHandle();
            }
            else if (blocking)
            {
                rightTarget = rig.position;
                Vector3 rLocal = view.InverseTransformPoint(rightTarget);
                leftTarget = view.TransformPoint(new Vector3(-Mathf.Abs(rLocal.x), rLocal.y, rLocal.z));
            }
            else if (punchingLeft)
            {
                leftTarget = rig.position;
                leftOut01 = _combatant.IsAttacking ? Mathf.Clamp01((view.InverseTransformPoint(leftTarget).z - guardBase.z) / 0.30f) : 0f;
                rightTarget = Guard(-guardBase.x, 0.14f * leftOut01);
            }
            else
            {
                rightTarget = firstPerson || _combatant.IsAttacking ? rig.position : Guard(-guardBase.x, 0f);
                rightOut01 = _combatant.IsAttacking ? Mathf.Clamp01((view.InverseTransformPoint(rightTarget).z - guardBase.z) / 0.30f) : 0f;
                leftTarget = Guard(guardBase.x, 0.14f * rightOut01);
            }

            if (firstPerson)
            {
                ReachFromTheView(rightTarget, true, leftTarget, true);
            }
            else if (!_mannequin.IsLimp)
            {
                if (!shield)
                {
                    if (punchingLeft)
                    {
                        rightTarget = Within(rightTarget, _right);
                    }
                    else
                    {
                        leftTarget = Within(leftTarget, _left);
                    }
                }

                ReachWithBody(rightTarget, true, leftTarget, true);
            }

            Transform hintSpace = firstPerson ? view : transform;
            Vector3 rightHint = hintSpace.TransformDirection(elbowHint);
            Vector3 leftHint = hintSpace.TransformDirection(Vector3.Scale(elbowHint, new Vector3(-1f, 1f, 1f)));
            Vector3 rightAcross = Vector3.Slerp(view.up, -view.right, Mathf.Lerp(0.4f, 1f, rightOut01));
            _right.Punch(rightTarget, rightAcross, rightHint, transform);
            _right.Clench(fistCurl);

            if (shield)
            {
                Vector3 leftShaft = _combatant.ShieldRig.right;
                _left.Reach(leftTarget, leftShaft, Vector3.zero, transform, ShieldElbow(firstPerson ? viewElbowHint : elbowHint));
                _left.Wrap(leftShaft, handleRadius, gripCurl);
            }
            else
            {
                Vector3 leftAcross = Vector3.Slerp(view.up, view.right, Mathf.Lerp(0.4f, 1f, leftOut01));
                _left.Punch(leftTarget, leftAcross, leftHint, transform);
                _left.Clench(fistCurl);
            }
        }

        /// <summary>Seconds for a third-person archer's right hand to reach up onto the string (and back to rest).</summary>
        private const float BowRightHandBlend = 0.16f;

        /// <summary>
        /// The left fist round the bow's grip, the right fingers hooked on its string (or bringing
        /// the next arrow to it). Both hands are square to what they hold, knuckles towards the
        /// target, so each forearm runs along the arrow. While idle or running in third person, the
        /// right arm stays free to swing naturally instead of crossing through the chest.
        /// </summary>
        private void PlaceBowHands(Transform rig)
        {
            _combatant.TryGetRightHandTarget(out Vector3 nock);
            HandSwap = 0f;
            _right.Clip = _left.Clip = default;
            _right.AllowRegrip = _left.AllowRegrip = false;
            _right.MaxGripRoll = _left.MaxGripRoll = 0f;
            KeepElbowsOut(false);
            _right.ElbowPull = _left.ElbowPull = 2f;
            _right.HomePull = _left.HomePull = 3f;
            Vector3 shot = rig.up;
            Vector3 shaft = Arm.SquareTo(rig.forward, shot);
            // The string lies in the bend of the fingers, not in the palm.
            Vector3 drawing = nock - shot * stringInFingers;
            bool aiming = _combatant.IsAttacking && _combatant.CurrentAttack == AttackKind.Shot && _combatant.AttackProgress < 2f;
            bool rightWanted = firstPerson || (_combatant.IsAttacking && _combatant.CurrentAttack == AttackKind.Shot);
            _bowRightHand = firstPerson ? 1f : Mathf.MoveTowards(_bowRightHand, rightWanted ? 1f : 0f, _elapsed / BowRightHandBlend);
            float rightWeight = SwingMath.SmoothStep01(_bowRightHand);
            bool blendingRight = rightWeight > 0f && rightWeight < 1f;
            if (blendingRight)
            {
                _right.CapturePose();
            }

            if (!_mannequin.IsLimp)
            {
                ReachWithBody(_right.WristFor(drawing, shaft, shot, transform), rightWeight > 0.5f,
                    _left.WristFor(rig.position, shaft, shot, transform), true,
                    bowOut: aiming ? SwingMath.SmoothStep01(_sideOn) : 0f);
            }

            if (rightWeight > 0f)
            {
                _right.Reach(drawing, shaft, shot, transform, aiming ? drawElbowHint : elbowHint);
                _right.Curl(stringCurl, 0.3f);
                if (blendingRight)
                {
                    _right.BlendFromCaptured(rightWeight);
                }
            }
            else
            {
                _right.ReleaseHold();
                _right.Curl(relaxedCurl, thumbCurl);
            }

            _left.Reach(rig.position, shaft, shot, transform, bowElbowHint);
            _left.Wrap(rig.forward, bowGripRadius, gripCurl);
        }

        /// <summary>Most the hips turn side on with the stance while drawing on foot (degrees).</summary>
        private const float MaxArcherHipTurn = 32f;
        /// <summary>How far round his hips and feet are when he stands to draw (degrees): side on too, not only from the waist up.</summary>
        private const float ArcherStance = 55f;

        /// <summary>
        /// An archer draws side on, the left shoulder towards the target: on foot the hips take
        /// part of the turn and the spine shares the rest, while the neck and head keep looking at
        /// the target. In the saddle <see cref="Sit"/> already shares the main turn up the spine,
        /// and this closes the remainder left by the clip.
        /// </summary>
        private void TurnSideOn(bool aiming)
        {
            // Turns as the string comes back: before that the drawing hand could not reach it.
            float wanted = !aiming ? 0f : _combatant.IsDrawing ? Mathf.InverseLerp(0.25f, 0.9f, _combatant.Draw) : 1f;
            _sideOn = firstPerson ? 0f : Mathf.MoveTowards(_sideOn, wanted, _elapsed / 0.3f);
            if (_sideOn <= 0f || _mannequin.IsLimp || _right == null || _left == null)
            {
                return;
            }

            Vector3 across = transform.InverseTransformDirection(_right.Shoulder - _left.Shoulder);
            float currentYaw = Mathf.Atan2(-across.z, across.x) * Mathf.Rad2Deg;
            bool seated = _combatant != null && _combatant.Ride != null;
            float delta = (sideOnTurn - currentYaw) * SwingMath.SmoothStep01(_sideOn);
            if (delta <= 0.01f)
            {
                return;
            }

            Transform head = Bone(HumanBodyBones.Head);
            Transform neck = Bone(HumanBodyBones.Neck);
            Quaternion looking = head != null ? head.rotation : Quaternion.identity;

            // Walking, his legs go on where he walks.
            float hipTurn = seated ? 0f : Mathf.Lerp(Mathf.Min(delta * 0.45f, MaxArcherHipTurn), ArcherStance * SwingMath.SmoothStep01(_sideOn), _standing);
            if (hipTurn > 0.01f && _hips != null)
            {
                _hips.rotation = Quaternion.AngleAxis(hipTurn, transform.up) * _hips.rotation;
            }

            float spineTurn = delta - hipTurn;
            int joints = 0;
            for (int i = 0; i < SpineBones.Length; i++)
            {
                if (Bone(SpineBones[i]) != null)
                {
                    joints++;
                }
            }

            if (joints > 0 && Mathf.Abs(spineTurn) > 0.01f)
            {
                Quaternion step = Quaternion.AngleAxis(spineTurn / joints, transform.up);
                for (int i = 0; i < SpineBones.Length; i++)
                {
                    Transform b = Bone(SpineBones[i]);
                    if (b != null)
                    {
                        b.rotation = step * b.rotation;
                    }
                }
            }

            if (neck != null)
            {
                neck.rotation = Quaternion.AngleAxis(-delta * 0.5f, transform.up) * neck.rotation;
            }

            if (head != null)
            {
                head.rotation = looking;
            }
        }

        /// <summary>
        /// Behind a two-handed spear a man stands with his left shoulder forward: his left hand then
        /// reaches out along the haft, and its butt passes beside his waist. Square to the enemy he
        /// would have to hold it in front of his belly, and the butt would be inside it. In the
        /// saddle the body stays square: there the butt passes over the horse's back.
        /// </summary>
        private void TurnBehindSpear(bool standing)
        {
            WeaponDefinition weapon = _combatant != null && !_combatant.IsDead ? _combatant.Weapon : null;
            bool spear = weapon != null && weapon.IsTwoHanded && !weapon.IsBow && !weapon.RightHandOnSupportGrip && _combatant.Ride == null;
            _behindSpear = Mathf.MoveTowards(_behindSpear, spear ? 1f : 0f, _elapsed / 0.3f);
            if (_combatant != null && _combatant.BodyClearance != null)
            {
                // Only a cut takes the haft across the body. A thrust keeps the reach it has.
                bool cutting = spear && _combatant.IsAttacking && _combatant.CurrentAttack == AttackKind.Swing;
                _combatant.BodyClearance.PassesBeside = spear;
                _combatant.BodyClearance.FrontHandSlide = Mathf.MoveTowards(
                    _combatant.BodyClearance.FrontHandSlide, cutting ? frontHandSlide : 0f, _elapsed * FrontHandSpeed);
            }

            if (_behindSpear > 0f && standing)
            {
                // A cut's clip turns the chest too, some of them back to the front: the left
                // shoulder stays at least this far forward through them all.
                Vector3 line = transform.InverseTransformVector(_right.Shoulder - _left.Shoulder);
                float turned = Mathf.Atan2(-line.z, line.x) * Mathf.Rad2Deg;
                TurnFromTheWaist(Mathf.Max(0f, spearTurn - turned) * SwingMath.SmoothStep01(_behindSpear));
            }
        }

        /// <summary>How fast the front hand slides on a haft (m/s).</summary>
        private const float FrontHandSpeed = 1.5f;

        /// <summary>Turns the chest to its right (degrees) while the head keeps looking where it did.</summary>
        private void TurnFromTheWaist(float degrees)
        {
            Transform spine = Bone(HumanBodyBones.Spine);
            Transform head = Bone(HumanBodyBones.Head);
            if (spine == null)
            {
                return;
            }

            Quaternion looking = head != null ? head.rotation : Quaternion.identity;
            spine.rotation = Quaternion.AngleAxis(degrees, transform.up) * spine.rotation;
            if (head != null)
            {
                head.rotation = looking;
            }
        }

        /// <summary>Nearest a wrist should come to its own shoulder joint (m).</summary>
        private const float HandRoom = 0.15f;

        /// <summary>
        /// Nearest the hand at a spear's butt should come to its shoulder joint (m). Drawn back past
        /// it, the shoulder turns away behind the hand; left in its way, the arm cannot fold and
        /// the elbow goes up beside the head.
        /// </summary>
        private const float GripRoom = 0.25f;

        /// <summary>How much of its length the arm that holds a drawn bow spans: all but straight.</summary>
        private const float BowArmOut = 0.975f;

        /// <summary>
        /// When a grip is out of an arm's reach, turns and bends the upper body (from the spine)
        /// and brings the shoulders forward, the way a person reaches with a long weapon. The head
        /// keeps looking where it did. Holding a drawn bow (<paramref name="bowOut"/>, 0..1) the
        /// body also turns until the left arm is out: turned after the string hand alone, the left
        /// shoulder would come up to the bow and the arm fold like a wing.
        /// </summary>
        private void ReachWithBody(Vector3 rightWrist, bool right, Vector3 leftWrist, bool left, Vector3? rightGrip = null,
            float bowOut = 0f)
        {
            if (firstPerson)
            {
                ReachFromTheView(rightWrist, right, leftWrist, left);
                return;
            }

            Transform spine = Bone(HumanBodyBones.Spine);
            Transform head = Bone(HumanBodyBones.Head);
            if (spine == null)
            {
                return;
            }

            Vector3 pivot = spine.position;
            Vector3 up = transform.up;
            Vector3 side = transform.right;
            Vector3 rs = _right.Shoulder - pivot;
            Vector3 ls = _left.Shoulder - pivot;
            // How far a hand is out of its arm's reach, or so near its own shoulder that the arm
            // has no way left to fold: turned towards one hand, the other shoulder comes at its own.
            float Off(Vector3 shoulder, Vector3 wrist, float length)
            {
                float distance = Vector3.Distance(shoulder, wrist);
                return Mathf.Max(0f, distance - length) + Mathf.Max(0f, HandRoom - distance);
            }

            float Shortfall(Quaternion turn) =>
                (right ? Off(pivot + turn * rs, rightWrist, _right.Length) : 0f) +
                (rightGrip.HasValue ? Mathf.Max(0f, GripRoom - Vector3.Distance(pivot + turn * rs, rightGrip.Value)) : 0f) +
                (left ? Off(pivot + turn * ls, leftWrist, _left.Length) : 0f) +
                (bowOut > 0f ? Mathf.Max(0f, _left.Length * BowArmOut - Vector3.Distance(pivot + turn * ls, leftWrist)) * bowOut : 0f);

            // A thrust may lunge; a guard stands up straight.
            bool thrusting = _combatant != null && _combatant.IsAttacking && _combatant.CurrentAttack is AttackKind.Thrust or AttackKind.Lance;
            float maxPitch = thrusting ? maxTorsoPitch : maxGuardPitch;
            float bestYaw = 0f;
            float bestPitch = 0f;
            if (Shortfall(Quaternion.identity) > 1e-4f)
            {
                float bestCost = float.PositiveInfinity;
                float most = _behindSpear > 0f ? Mathf.Min(maxTorsoYaw, maxSpearYaw - spearTurn * _behindSpear) : maxTorsoYaw;
                for (float yaw = -maxTorsoYaw; yaw <= most + 0.01f; yaw += 5f)
                {
                    for (float pitch = 0f; pitch <= maxPitch + 0.01f; pitch += 4f)
                    {
                        Quaternion turn = Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(pitch, side);
                        // A little cost per degree, so the body turns no more than it must, and
                        // per degree away from where it is turned now, so it does not swing from
                        // one side to the other when both reach about as well.
                        float cost = Shortfall(turn) + (Mathf.Abs(yaw) + pitch) * 2e-4f
                            + (Mathf.Abs(yaw - _torsoYaw) + Mathf.Abs(pitch - _torsoPitch)) * 4e-4f;
                        if (cost < bestCost)
                        {
                            bestCost = cost;
                            bestYaw = yaw;
                            bestPitch = pitch;
                        }
                    }
                }
            }

            // The upper body turns at a body's speed, never in a jump.
            float step = maxTorsoTurnSpeed * _elapsed;
            _torsoYaw = Mathf.MoveTowards(_torsoYaw, bestYaw, step);
            _torsoPitch = Mathf.MoveTowards(_torsoPitch, bestPitch, step);
            float shoulderReach = _combatant != null && _combatant.HasBow ? maxDrawShoulderReach : maxShoulderReach;
            if (Mathf.Abs(_torsoYaw) < 1e-3f && Mathf.Abs(_torsoPitch) < 1e-3f)
            {
                return;
            }

            Quaternion best = Quaternion.AngleAxis(_torsoYaw, up) * Quaternion.AngleAxis(_torsoPitch, side);
            Quaternion headWas = head != null ? head.rotation : Quaternion.identity;
            spine.rotation = best * spine.rotation;
            if (right)
            {
                _right.Protract(rightWrist, shoulderReach);
            }

            if (left)
            {
                _left.Protract(leftWrist, shoulderReach);
            }

            if (head != null)
            {
                head.rotation = headWas;
            }
        }

        /// <summary>
        /// In first person the shoulders keep their place under the eyes however the view tips, so
        /// the arms look the same looking up, ahead or down. Where a grip is still out of reach the
        /// shoulder, which the view does not show, comes after it: a hand never leaves its grip.
        /// </summary>
        private void ReachFromTheView(Vector3 rightWrist, bool right, Vector3 leftWrist, bool left)
        {
            Transform view = _combatant.ViewAnchor;
            if (view == null)
            {
                return;
            }

            if (right)
            {
                _right.SlideShoulder(view.TransformPoint(_rightShoulderInView), rightWrist, maxShoulderSlide, transform);
            }

            if (left)
            {
                _left.SlideShoulder(view.TransformPoint(_leftShoulderInView), leftWrist, maxShoulderSlide, transform);
            }
        }

        /// <summary>The nearest point to <paramref name="grip"/>, back along the haft towards <paramref name="other"/>, that the left arm reaches in first person.</summary>
        private Vector3 SlideToReach(Vector3 grip, Vector3 other)
        {
            Transform view = _combatant.ViewAnchor;
            if (view == null)
            {
                return grip;
            }

            Vector3 shoulder = view.TransformPoint(_leftShoulderInView);
            float reach = _left.Length + SlidingShoulder;
            for (int i = 0; i <= 12; i++)
            {
                Vector3 at = Vector3.Lerp(grip, other, i / 12f * 0.75f); // the hands do not meet
                if (Vector3.Distance(at, shoulder) <= reach || i == 12)
                {
                    return at;
                }
            }

            return grip;
        }

        /// <summary>How far the shoulder itself goes after a sliding front hand (m).</summary>
        private const float SlidingShoulder = 0.35f;

        private struct Follow
        {
            public Transform Bone;
            public Transform Driver;
            public Quaternion Offset;
        }

        /// <summary>The most a fist turns round the haft to ease its wrist in a whole-body swing (degrees).</summary>
        private const float MaxWristRelief = 50f;

        /// <summary>
        /// One arm of the soldier: shoulder, elbow, wrist, and the hand's grip frame measured in its
        /// rest pose: the handle runs from the little finger's knuckle to the index finger's, under
        /// the palm, with the knuckles towards the frame's up.
        /// </summary>
        private sealed class Arm
        {
            /// <summary>How much better (palm towards the middle, -1..1 each) the other grip must be to change to it.</summary>
            private const float RegripMargin = 0.6f;
            /// <summary>Fastest the elbow swings round the line from shoulder to wrist (degrees per second).</summary>
            private const float MaxElbowSwivel = 720f;
            /// <summary>How fast a hand turns round the haft to reach it (degrees per second).</summary>
            private const float MaxGripRollSpeed = 540f;
            /// <summary>The same while it swings: the wrist is what turns it, and no slower than the weapon goes round.</summary>
            private const float MaxSwingRollSpeed = 2100f;
            /// <summary>A hand turned less than this about its forearm (degrees) is easy too.</summary>
            public float EasyTurn { get; set; } = 150f;
            private float _gripRoll;
            private float _heldRoll;             // the turn it held the weapon with when the attack began
            private float _frameStartGripRoll;
            private bool _holdKnown;             // the arm has a hold on this weapon to move on from

            private Transform _clavicle, _upper, _lower, _hand;
            private Vector3 _shoulderAtRest;     // local position of the bone that SlideShoulder moves
            private float _upperLength, _lowerLength;
            private Vector3 _gripLocal;          // grip point in hand space
            private Quaternion _gripFrameLocal;  // grip frame in hand space
            private Vector3 _palmLocal;          // the palm's facing, in hand space
            private Vector3 _fingersLocal;       // wrist towards knuckles, in hand space
            private Vector3 _towardLittleLocal;  // index towards little knuckle, in hand space
            private Vector3 _fingersInFrame;     // where the back of the hand points, in the grip frame
            private Vector3 _palmInFrame;        // the palm's facing, in the grip frame
            private bool _isRight;
            private Quaternion _handRest;        // hand's rest rotation in forearm space
            private Finger[] _fingers;
            private Quaternion _savedUpper, _savedLower, _savedHand;
            private Quaternion[] _savedFingers;
            private Quaternion[] _wrapped;       // the fingers round the handle they held last (see Wrap)
            private Vector3 _wrappedAxis, _wrappedRoot, _wrappedDegrees;
            private float _wrappedRadius;
            /// <summary>Handles that lie closer than this in the hand (their directions' difference, squared) are held alike.</summary>
            private const float SameAxis = 1e-6f;
            // The elbow's hinge, measured in the straight-armed rest pose: each arm bone's frame is
            // built from where it points and this axis, so its roll follows the elbow and never flips.
            private Quaternion _upperFrameInverse;
            private Quaternion _lowerFrameInverse;
            private Vector3 _lastBend;           // the elbow's last direction (world)
            private Vector3 _frameStartBend;     // the elbow's direction at the start of this frame
            private int _bendFrame = -1;
            private int _gripSign;               // +1 / -1: which way of the edge the knuckles go; 0 undecided
            private float _lastTurn = float.NaN; // last frame's hand turn about the forearm (degrees, unwrapped)
            private float _forearmRoll;          // the forearm's share of that turn (degrees)
            private float _frameStartRoll;
            /// <summary>Since the arm was last posed (s).</summary>
            public float Elapsed = 1f / 60f;

            /// <summary>Fastest the forearm turns (degrees per second).</summary>
            private const float MaxForearmRollSpeed = 1440f;
            /// <summary>Grip turns tried each way of the edge-on grip, across <see cref="MaxGripRoll"/>.</summary>
            private const int RollSteps = 4;

            /// <summary>
            /// The hand may change its grip (knuckles to the other side of the edge) only while this
            /// is true: holding a guard, not in the middle of an attack. A real hand does not
            /// regrip mid-swing.
            /// </summary>
            public bool AllowRegrip { get; set; } = true;

            /// <summary>
            /// How strongly a fist that has turned round the handle in a swing goes back to the hold
            /// it began with: more on the way back to the guard, where that hold is the easy one.
            /// </summary>
            public float HomePull { get; set; } = 0.5f;

            /// <summary>How strongly the elbow keeps to its usual place in an attack, over what suits the wrist.</summary>
            public float ElbowPull { get; set; } = 2f;

            /// <summary>
            /// How much a fist turning round the handle in a swing minds wringing the wrist, besides
            /// bending it.
            /// </summary>
            public float TurnCare { get; set; } = 0.2f;

            /// <summary>How far (degrees) the hand may turn round its handle to reach it; 0 keeps it on the edge.</summary>
            public float MaxGripRoll { get; set; }

            /// <summary>The trunk the arm bends round while it holds a guard (world: a line and how thick it is round it); no thickness, no trunk.</summary>
            public (Vector3 From, Vector3 To, float Radius) Trunk { get; set; }

            /// <summary>Forgets the grip, for a new weapon.</summary>
            public void ResetGrip()
            {
                _gripSign = 0;
                _lastTurn = float.NaN;
                _gripRoll = 0f;
                _heldRoll = 0f;
                _holdKnown = false;
                _frameStartGripRoll = 0f;
                _forearmRoll = 0f;
                _frameStartRoll = 0f;
            }

            /// <summary>Releases IK control so the animator drives the arm freely without stale elbow or twist memory.</summary>
            public void ReleaseHold()
            {
                _holdKnown = false;
                _lastTurn = float.NaN;
                _forearmRoll = 0f;
                _frameStartRoll = 0f;
                Twist?.Turn(0f);
            }

            /// <summary>Saves the arm's animated local rotations before IK so a partial blend can smoothly slerp from them.</summary>
            public void CapturePose()
            {
                _savedUpper = _upper.localRotation;
                _savedLower = _lower.localRotation;
                _savedHand = _hand.localRotation;
                if (_savedFingers == null || _savedFingers.Length != _fingers.Length)
                {
                    _savedFingers = new Quaternion[_fingers.Length];
                }

                for (int i = 0; i < _fingers.Length; i++)
                {
                    _savedFingers[i] = _fingers[i].Bone.localRotation;
                }
            }

            /// <summary>Blends the arm from the pose saved by <see cref="CapturePose"/> toward the current IK pose.</summary>
            public void BlendFromCaptured(float weight)
            {
                _upper.localRotation = Quaternion.Slerp(_savedUpper, _upper.localRotation, weight);
                _lower.localRotation = Quaternion.Slerp(_savedLower, _lower.localRotation, weight);
                _hand.localRotation = Quaternion.Slerp(_savedHand, _hand.localRotation, weight);
                for (int i = 0; i < _fingers.Length; i++)
                {
                    _fingers[i].Bone.localRotation = Quaternion.Slerp(_savedFingers[i], _fingers[i].Bone.localRotation, weight);
                }

                Twist?.Turn(_forearmRoll * weight);
            }

            /// <summary>
            /// The clip's own hold, for a swing it plays with the whole body: how much of the arm is
            /// the clip's (0..1), how its hand grips (world: handle along +Z, knuckles up) and
            /// which way its elbow points. The arm then only closes the last centimetres to the weapon.
            /// </summary>
            public readonly struct ClipHold
            {
                public readonly float Weight;
                public readonly Quaternion Grip;
                public readonly Vector3 Bend;

                public ClipHold(float weight, Quaternion grip, Vector3 bend)
                {
                    Weight = weight;
                    Grip = grip;
                    Bend = bend;
                }
            }

            public ClipHold Clip { get; set; }

            /// <summary>The forearm's twist bones; null if the model could not be given any.</summary>
            public ForearmTwist Twist { get; set; }

            public Vector3 GripWorld => _hand.TransformPoint(_gripLocal);
            public Vector3 Shoulder => _upper.position;
            public float Length => _upperLength + _lowerLength;
            /// <summary>From the wrist to where the hand holds a handle (m).</summary>
            public float GripOffset => Vector3.Distance(_hand.position, GripWorld);

            /// <summary>Where the wrist must be for the grip frame to sit on <paramref name="grip"/> at <paramref name="target"/>.</summary>
            private Vector3 WristFor(Vector3 target, Quaternion grip) =>
                target - grip * Quaternion.Inverse(_gripFrameLocal) * Vector3.Scale(_gripLocal, _hand.lossyScale);

            /// <summary>The wrist for a handle along <paramref name="shaft"/> (see <see cref="GripFrame"/>).</summary>
            public Vector3 WristFor(Vector3 target, Vector3 shaft, Vector3 edge, Transform body) =>
                WristFor(target, GripFrame(target, shaft, edge, target - _upper.position, body));

            /// <summary>
            /// Handle along +Z. The knuckles point along the weapon's edge (whichever way of it is
            /// nearer the forearm), or, with no edge (a shield handle), as close to the forearm as
            /// the handle allows.
            /// </summary>
            private Quaternion GripFrame(Vector3 target, Vector3 shaft, Vector3 edge, Vector3 forearm, Transform body)
            {
                Vector3 e = Vector3.ProjectOnPlane(edge, shaft);
                if (e.sqrMagnitude > 1e-6f)
                {
                    // The knuckles line up with the edge, one way or the other: the way that turns
                    // the palm towards the body's middle, as a sword is held — knuckles forward in
                    // a guard, thumb on top in a thrust. The other way is a reverse grip.
                    Quaternion a = Quaternion.LookRotation(shaft.normalized, e.normalized);
                    Quaternion b = Quaternion.LookRotation(shaft.normalized, -e.normalized);
                    Vector3 middle = body.right * (_isRight ? -1f : 1f);
                    float scoreA = Vector3.Dot(a * _palmInFrame, middle);
                    float scoreB = Vector3.Dot(b * _palmInFrame, middle);
                    // Decided once, then kept: when the blade lies across the body both ways score
                    // alike, and choosing afresh each frame would spin the hand half a turn.
                    if (_gripSign == 0)
                    {
                        _gripSign = scoreA >= scoreB ? 1 : -1;
                    }
                    else if (AllowRegrip && (_gripSign > 0 ? scoreB - scoreA : scoreA - scoreB) > RegripMargin)
                    {
                        _gripSign = -_gripSign;
                    }

                    Quaternion edgeOn = _gripSign > 0 ? a : b;
                    return Mathf.Abs(_gripRoll) < 1e-3f ? edgeOn : Quaternion.AngleAxis(_gripRoll, shaft.normalized) * edgeOn;
                }

                Vector3 up = Vector3.ProjectOnPlane(forearm, shaft);
                if (up.sqrMagnitude < 1e-6f)
                {
                    up = Vector3.ProjectOnPlane(body.forward, shaft);
                }

                return Quaternion.LookRotation(shaft.normalized, up.normalized);
            }

            /// <summary>Swings the clavicle (at most <paramref name="maxDegrees"/>) to bring the shoulder towards a wrist out of reach.</summary>
            public void Protract(Vector3 wrist, float maxDegrees)
            {
                if (_clavicle == null)
                {
                    return;
                }

                float shortfall = Vector3.Distance(_upper.position, wrist) - Length;
                Vector3 from = _upper.position - _clavicle.position;
                Vector3 to = wrist - _clavicle.position;
                // Shoulders come forward to reach, but hardly up: a raised shoulder reads as a shrug.
                float rise = Vector3.Dot(to, Vector3.up) - Vector3.Dot(from, Vector3.up);
                if (rise > 0f)
                {
                    to -= Vector3.up * (rise * 0.8f);
                }

                if (shortfall <= 0f || from.sqrMagnitude < 1e-6f || to.sqrMagnitude < 1e-6f)
                {
                    return;
                }

                float degrees = Mathf.Min(maxDegrees, shortfall / from.magnitude * Mathf.Rad2Deg, Vector3.Angle(from, to));
                Vector3 axis = Vector3.Cross(from, to);
                if (axis.sqrMagnitude > 1e-8f)
                {
                    _clavicle.rotation = Quaternion.AngleAxis(degrees, axis.normalized) * _clavicle.rotation;
                }
            }

            /// <summary>
            /// How far (m) the place under the eyes may lift a shoulder above, and push it out
            /// from, where the body has it. That place was measured standing at ease: in the
            /// saddle the chest sits lower under the eyes, and a shoulder taken all the way there
            /// is a shrug to anyone who sees the body from outside.
            /// </summary>
            private const float MaxShoulderRise = 0.01f, MaxShoulderSpread = 0.03f;
            /// <summary>
            /// A hand this near its shoulder (share of the arm's length) folds the arm, and the
            /// shoulder may stay as wide as under the eyes: brought in, the elbow would have to
            /// come up beside the chest. From <see cref="ReachingArm"/> on it is brought in fully.
            /// </summary>
            private const float FoldedArm = 0.75f, ReachingArm = 0.87f;

            /// <summary>
            /// Puts the shoulder joint at <paramref name="place"/>, though hardly higher than the
            /// posed <paramref name="body"/> has it, and for an arm that reaches out hardly wider;
            /// with <paramref name="wrist"/> out of the arm's reach from there, up to
            /// <paramref name="slide"/> nearer to it.
            /// </summary>
            public void SlideShoulder(Vector3 place, Vector3 wrist, float slide, Transform body)
            {
                // The collar bone brings its armour along.
                Transform moved = _clavicle != null ? _clavicle : _upper;
                moved.localPosition = _shoulderAtRest; // where the body has it this frame
                Vector3 shift = place - _upper.position;
                Vector3 outward = _isRight ? body.right : -body.right;
                float wide = Vector3.Dot(shift, outward);
                float reaching = Mathf.InverseLerp(FoldedArm, ReachingArm, Vector3.Distance(place, wrist) / Length);
                place -= body.up * Mathf.Max(0f, Vector3.Dot(shift, body.up) - MaxShoulderRise);
                place -= outward * (Mathf.Max(0f, wide - MaxShoulderSpread) * reaching);

                Vector3 to = wrist - place;
                float shortfall = to.magnitude - Length * StraightestArm;
                if (shortfall > 0f)
                {
                    place += to.normalized * Mathf.Min(shortfall, slide);
                }

                moved.position += place - _upper.position;
            }

            /// <summary>The shoulder where the body has it, up to <paramref name="slide"/> nearer to a wrist out of reach.</summary>
            public void KeepShoulder(Vector3 wrist, float slide)
            {
                Transform moved = _clavicle != null ? _clavicle : _upper;
                moved.localPosition = _shoulderAtRest;
                Vector3 to = wrist - _upper.position;
                float shortfall = to.magnitude - Length * StraightestArm;
                if (shortfall > 0f)
                {
                    moved.position += to.normalized * Mathf.Min(shortfall, slide);
                }
            }

            /// <summary>An arm seen from the eyes keeps a little bend in its elbow (share of its length).</summary>
            private const float StraightestArm = 0.97f;

            public static Arm Create(Animator animator, bool right)
            {
                HumanBodyBones upper = right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm;
                HumanBodyBones lower = right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm;
                HumanBodyBones hand = right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand;
                var arm = new Arm
                {
                    _clavicle = animator.GetBoneTransform(right ? HumanBodyBones.RightShoulder : HumanBodyBones.LeftShoulder),
                    _upper = animator.GetBoneTransform(upper),
                    _lower = animator.GetBoneTransform(lower),
                    _hand = animator.GetBoneTransform(hand),
                };
                arm._shoulderAtRest = (arm._clavicle != null ? arm._clavicle : arm._upper).localPosition;
                arm._upperLength = Vector3.Distance(arm._upper.position, arm._lower.position);
                arm._lowerLength = Vector3.Distance(arm._lower.position, arm._hand.position);

                // In the rest pose the arm is straight and out to the side; the elbow bends the
                // forearm forwards, about upper arm × forward.
                Vector3 upperDir = (arm._lower.position - arm._upper.position).normalized;
                Vector3 lowerDir = (arm._hand.position - arm._lower.position).normalized;
                Vector3 hinge = Vector3.Cross(upperDir, animator.transform.forward).normalized;
                Vector3 lowerHinge = Vector3.ProjectOnPlane(hinge, lowerDir).normalized;
                arm._upperFrameInverse = Quaternion.Inverse(Quaternion.Inverse(arm._upper.rotation) * Quaternion.LookRotation(upperDir, hinge));
                arm._lowerFrameInverse = Quaternion.Inverse(Quaternion.Inverse(arm._lower.rotation) * Quaternion.LookRotation(lowerDir, lowerHinge));
                arm._lastBend = Vector3.Cross(lowerDir, hinge).normalized;

                Transform index = animator.GetBoneTransform(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
                Transform middle = animator.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
                Transform little = animator.GetBoneTransform(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
                Vector3 handPos = arm._hand.position;
                Vector3 fingers = (middle != null ? middle.position : handPos + (handPos - arm._lower.position)) - handPos;
                // Models rest with their wrists bent one way or another: straight is what counts as unbent.
                arm._handRest = Quaternion.Inverse(arm._lower.rotation) * Quaternion.FromToRotation(fingers, lowerDir) * arm._hand.rotation;
                Vector3 shaft = index != null && little != null ? index.position - little.position : animator.transform.forward;
                shaft = Vector3.ProjectOnPlane(shaft, fingers); // square to the fingers, however the knuckles slant
                // A handle lies diagonally across the palm, from the heel of the hand (little-finger
                // side) to the base of the index finger, so the blade leans the way the forearm
                // points: with the wrist bent a little towards the little finger it is in line with
                // the forearm, as in a thrust.
                shaft = Vector3.Slerp(shaft.normalized, fingers.normalized, GripDiagonal / 90f);
                // The palm from the hand's own bones: only in a T pose does it face down, and many
                // models rest with their arms hanging.
                Vector3 palm = Vector3.down;
                if (middle != null && index != null && little != null)
                {
                    Vector3 across = little.position - index.position;
                    palm = (right ? Vector3.Cross(across, fingers) : Vector3.Cross(fingers, across)).normalized;
                }

                Vector3 knuckles = index != null && little != null ? (index.position + little.position) * 0.5f : handPos + fingers;
                // The handle's centre: under the base finger bones, a fist's depth below the knuckles.
                Vector3 grip = knuckles - fingers.normalized * 0.005f + palm * 0.03f;
                arm._gripLocal = arm._hand.InverseTransformPoint(grip);
                Quaternion frame = Quaternion.LookRotation(shaft.normalized, Vector3.ProjectOnPlane(fingers, shaft).normalized);
                arm._gripFrameLocal = Quaternion.Inverse(arm._hand.rotation) * frame;
                arm._palmLocal = Quaternion.Inverse(arm._hand.rotation) * palm;
                arm._fingersLocal = Quaternion.Inverse(arm._hand.rotation) * fingers.normalized;
                Vector3 acrossProj = index != null && little != null
                    ? Vector3.ProjectOnPlane(little.position - index.position, fingers).normalized
                    : Vector3.Cross(fingers.normalized, palm).normalized * (right ? 1f : -1f);
                arm._towardLittleLocal = Quaternion.Inverse(arm._hand.rotation) * acrossProj;
                arm._palmInFrame = Quaternion.Inverse(frame) * palm;
                arm._fingersInFrame = Quaternion.Inverse(frame) * fingers.normalized;
                arm._isRight = right;

                Vector3 handAxis = Vector3.Cross(fingers.normalized, palm).normalized;
                var list = new List<Finger>();
                HumanBodyBones first = right ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal;
                Vector3 lastAlong = Vector3.zero;
                Vector3 straight = fingers;
                for (int i = 0; i < 15; i++)
                {
                    Transform t = animator.GetBoneTransform(first + i);
                    int joint = i % 3; // proximal, intermediate, distal
                    if (t == null)
                    {
                        continue;
                    }

                    // The next joint; a fingertip (no child) carries on the way the finger goes,
                    // about as long as the middle bone.
                    Transform next = joint < 2 ? animator.GetBoneTransform(first + i + 1) : null;
                    Vector3 along = next != null ? next.position - t.position
                        : t.childCount > 0 && joint == 2 ? t.GetChild(0).position - t.position
                        : lastAlong * 0.85f;
                    if (along.sqrMagnitude < 1e-8f)
                    {
                        continue;
                    }

                    lastAlong = along;
                    bool thumb = i < 3;
                    // Rotating about handAxis turns every finger joint cleanly towards the palm,
                    // even when a model's rest pose already has curved fingertips (where along × palm
                    // degenerates and tilts sideways).
                    Vector3 axis = thumb ? Vector3.Cross(along.normalized, palm) : handAxis;
                    straight = joint == 0 ? fingers : straight;
                    float bent = Vector3.SignedAngle(Vector3.ProjectOnPlane(straight, axis), along, axis);
                    straight = along;
                    list.Add(new Finger
                    {
                        Bone = t,
                        Rest = t.localRotation,
                        Axis = Quaternion.Inverse(t.rotation) * axis.normalized,
                        TipLocal = t.InverseTransformPoint(t.position + along),
                        Joint = joint,
                        Thumb = thumb,
                        Bent = thumb ? 0f : Mathf.Max(0f, bent - OpenHandBend),
                        RestBent = thumb ? 0f : Mathf.Max(0f, bent),
                    });
                }

                arm._fingers = list.ToArray();
                return arm;
            }

            /// <summary>
            /// Closes the hand on a handle along <paramref name="shaft"/> at <paramref name="target"/>.
            /// On a weapon, how far the hand turns round its handle and where the elbow goes are
            /// chosen together, as a real arm does it: the hand's turn is set by the weapon, and
            /// it is the elbow and the grip that keep the wrist within its range.
            /// </summary>
            public void Reach(Vector3 target, Vector3 shaft, Vector3 edge, Transform body, Vector3 localElbowHint)
            {
                StartFrame();
                float dt = Mathf.Max(Elapsed, 1e-3f);
                Vector3 hint = body.TransformDirection(localElbowHint);
                if (Vector3.ProjectOnPlane(edge, shaft).sqrMagnitude > 1e-6f)
                {
                    // The edge-on grip (roll 0) for this frame, then the hold that suits the arm.
                    _gripRoll = 0f;
                    Vector3 axis = shaft.normalized;
                    Quaternion edgeOn = GripFrame(target, shaft, edge, target - _upper.position, body);
                    bool swinging = _holdKnown && !AllowRegrip;
                    ChooseHold(target, axis, edgeOn, hint, body, out float roll, out Vector3 bend);
                    if (swinging)
                    {
                        Solve(WristFor(target, Quaternion.AngleAxis(roll, axis) * edgeOn), body, bend);
                        roll = TurnInHand(edgeOn, axis, MaxSwingRollSpeed * dt);
                    }

                    _gripRoll = Mathf.DeltaAngle(0f, Mathf.MoveTowardsAngle(_frameStartGripRoll, roll, (swinging ? MaxSwingRollSpeed : MaxGripRollSpeed) * dt));
                    if (!swinging)
                    {
                        _heldRoll = _gripRoll;
                    }

                    Quaternion grip = Mathf.Abs(_gripRoll) < 1e-3f ? edgeOn : Quaternion.AngleAxis(_gripRoll, axis) * edgeOn;
                    if (Clip.Weight > 0f)
                    {
                        // The clip's grip, turned the shortest way to lie along the haft.
                        Quaternion held = Quaternion.FromToRotation(Clip.Grip * Vector3.forward, shaft) * Clip.Grip;
                        grip = Quaternion.Slerp(grip, held, Clip.Weight);
                        bend = Vector3.Slerp(bend, Clip.Bend, Clip.Weight);
                    }

                    Solve(WristFor(target, grip), body, bend);
                    if (Clip.Weight > 0f)
                    {
                        grip = Quaternion.AngleAxis(WristRelief(grip, axis) * Clip.Weight, axis) * grip;
                        Solve(WristFor(target, grip), body, bend);
                    }

                    _hand.rotation = grip * Quaternion.Inverse(_gripFrameLocal);
                }
                else
                {
                    // A shield's handle: the fist lines up with the forearm, so the forearm is
                    // found first and the hand turned to it.
                    Vector3 fingers = target - _upper.position;
                    for (int pass = 0; pass < 2; pass++)
                    {
                        Quaternion grip = GripFrame(target, shaft, edge, fingers, body);
                        Solve(WristFor(target, grip), body, hint);
                        _hand.rotation = grip * Quaternion.Inverse(_gripFrameLocal);
                        fingers = _hand.position - _lower.position;
                    }
                }

                TurnForearm();
            }

            /// <summary>
            /// Puts a bare fist at <paramref name="target"/>, straight on its forearm, its row of
            /// knuckles (little finger to index) along <paramref name="across"/>.
            /// </summary>
            public void Punch(Vector3 target, Vector3 across, Vector3 elbow, Transform body)
            {
                StartFrame();
                Vector3 forearm = (target - _upper.position).normalized;
                for (int pass = 0; pass < 3; pass++)
                {
                    Vector3 row = Vector3.ProjectOnPlane(across, forearm);
                    if (row.sqrMagnitude < 1e-6f)
                    {
                        row = Vector3.ProjectOnPlane(body.up, forearm);
                    }

                    row.Normalize();
                    Vector3 shaft = SquareTo(row, forearm);
                    Quaternion grip = Quaternion.LookRotation(shaft, Vector3.ProjectOnPlane(forearm, shaft));
                    Solve(WristFor(target, grip), body, elbow);
                    _hand.rotation = grip * Quaternion.Inverse(_gripFrameLocal);
                    forearm = (_hand.position - _lower.position).normalized;
                }

                TurnForearm();
            }

            /// <summary>
            /// How far (degrees about the haft) the fist lets a round handle turn in it so the
            /// wrist need not break: nothing while the wrist is easy, more as it nears its limit.
            /// The clip's own grip suits its own cut; turned to cut another way, the forearm comes
            /// at the haft from another side.
            /// </summary>
            private float WristRelief(Quaternion grip, Vector3 shaft)
            {
                Vector3 forearm = (_hand.position - _lower.position).normalized;
                Vector3 knuckles = grip * Vector3.up;
                Vector3 across = Vector3.ProjectOnPlane(forearm, shaft);
                float need = SwingMath.SmoothStep01((Vector3.Angle(knuckles, forearm) - 35f) / 40f) * across.magnitude;
                return need < 1e-3f ? 0f : Mathf.Clamp(Vector3.SignedAngle(knuckles, across, shaft) * need, -MaxWristRelief, MaxWristRelief);
            }

            /// <summary>See <see cref="PoseMath.TurnInHand"/>.</summary>
            private float TurnInHand(Quaternion edgeOn, Vector3 axis, float step)
            {
                var fist = new PoseMath.Fist
                {
                    Axis = axis, Forearm = (_hand.position - _lower.position).normalized, Fingers = edgeOn * _fingersInFrame,
                    EdgeOn = edgeOn, GripFrameInverse = Quaternion.Inverse(_gripFrameLocal), Resting = _lower.rotation * _handRest,
                    Roll = _frameStartGripRoll, Step = step, HeldRoll = _heldRoll,
                    HomePull = HomePull, TurnCare = TurnCare, EasyTurn = EasyTurn, LastTurn = _lastTurn,
                };
                return PoseMath.TurnInHand(fist);
            }

            /// <summary>Remembers where the elbow, grip and forearm were as this frame began: each turns from there at its own pace.</summary>
            private void StartFrame()
            {
                if (_bendFrame == Time.frameCount)
                {
                    return;
                }

                _bendFrame = Time.frameCount;
                _frameStartBend = _lastBend;
                _frameStartGripRoll = _gripRoll;
                _frameStartRoll = _forearmRoll;
            }

            /// <summary>
            /// The hand's turn round the handle (degrees, within <see cref="MaxGripRoll"/>) and the
            /// elbow's direction that hold the grip with the least strain (see <see cref="PoseMath.ChooseHold"/>).
            /// </summary>
            private void ChooseHold(Vector3 target, Vector3 axis, Quaternion edgeOn, Vector3 hint, Transform body, out float bestRoll, out Vector3 bestBend)
            {
                // In a guard the arm settles into the best hold there is (moving there at its own
                // pace). In an attack the fist turns on its own (see TurnInHand) and only the elbow
                // is chosen here, for the wrist as it is and partly for what the fist will ease it
                // to: judged by the wrist of this frame alone the elbow runs up beside the head.
                bool attacking = _holdKnown && !AllowRegrip;
                var hold = new PoseMath.Hold
                {
                    Shoulder = _upper.position, Target = target, Axis = axis, Hint = hint, LastBend = _frameStartBend, Up = body.up,
                    Grip = Vector3.Scale(_gripLocal, _hand.lossyScale), Fingers = _fingersInFrame,
                    EdgeOn = edgeOn, GripFrameInverse = Quaternion.Inverse(_gripFrameLocal), LowerFrameInverse = _lowerFrameInverse, HandRest = _handRest,
                    UpperLength = _upperLength, LowerLength = _lowerLength, Roll = _frameStartGripRoll, MaxRoll = MaxGripRoll, ElbowPull = ElbowPull,
                    Rolls = MaxGripRoll <= 0f || attacking ? 0 : RollSteps, Attacking = attacking ? 1 : 0, Known = _holdKnown ? 1 : 0,
                    TrunkFrom = Trunk.From, TrunkTo = Trunk.To, TrunkRadius = attacking ? 0f : Trunk.Radius,
                };
                PoseMath.ChooseHold(hold, out bestRoll, out Unity.Mathematics.float3 bend);
                bestBend = bend;
                _holdKnown = true;
            }

            /// <param name="bendTowards">Which way the elbow should point (world); it swings there at an arm's pace.</param>
            private void Solve(Vector3 wrist, Transform body, Vector3 bendTowards)
            {
                StartFrame();
                Vector3 shoulder = _upper.position;
                float a = _upperLength;
                float b = _lowerLength;
                Vector3 toWrist = wrist - shoulder;
                if (toWrist.sqrMagnitude < 1e-6f)
                {
                    return;
                }

                float d = Mathf.Clamp(toWrist.magnitude, Mathf.Abs(a - b) + 1e-3f, a + b - 1e-3f);
                Vector3 dir = toWrist.normalized;
                Vector3 bend = Vector3.ProjectOnPlane(bendTowards, dir);
                if (bend.sqrMagnitude < 1e-6f)
                {
                    bend = Vector3.ProjectOnPlane(-body.up, dir);
                }

                float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
                float sin = Mathf.Sqrt(1f - cos * cos);

                // The elbow swings round the shoulder–wrist line no faster than an arm can: where
                // the hint runs nearly along the arm its sideways part turns over in a frame, and
                // following it would throw the elbow (and, with it, the arm's roll) to the other
                // side at once.
                Vector3 last = Vector3.ProjectOnPlane(_frameStartBend, dir);
                if (last.sqrMagnitude > 1e-6f)
                {
                    // A clip's elbow is an arm's own movement: nothing to hold back.
                    float step = MaxElbowSwivel * (1f + 3f * Clip.Weight) * Mathf.Deg2Rad * Mathf.Max(Elapsed, 1e-3f);
                    bend = Vector3.RotateTowards(last.normalized, bend.normalized, step, 0f);
                    bend = Vector3.ProjectOnPlane(bend, dir);
                    if (bend.sqrMagnitude < 1e-6f)
                    {
                        bend = last;
                    }
                }

                bend.Normalize();
                _lastBend = bend;
                Vector3 elbow = shoulder + (dir * cos + bend * sin) * a;
                Vector3 wristAt = shoulder + dir * d;

                // Both bones are built from where they point and the elbow's hinge (the normal of
                // the plane shoulder–elbow–wrist), not turned the shortest way from the clip's pose:
                // the upper arm's roll then always matches the bend and cannot flip half a turn.
                Vector3 hinge = Vector3.Cross(bend, dir).normalized;
                Quaternion hand = _hand.rotation;
                _upper.rotation = Quaternion.LookRotation((elbow - shoulder).normalized, hinge) * _upperFrameInverse;
                _lower.rotation = Quaternion.LookRotation((wristAt - _lower.position).normalized, hinge) * _lowerFrameInverse;
                _hand.rotation = hand;
            }

            /// <summary>
            /// Turns the forearm's skin with the hand (its twist about the forearm), so the wrist
            /// does not wring; the bones themselves stay where the elbow has them.
            /// </summary>
            private void TurnForearm()
            {
                // The hand's turn about the forearm, against how it sits on the forearm at rest
                // (swing–twist: well defined however the wrist is bent, unlike any one finger's
                // direction, which runs along the forearm when the wrist bends that way). Solve
                // left the forearm at the elbow's neutral, thumb up for a bent arm, so this is the
                // whole pronation or supination.
                Vector3 axis = (_hand.position - _lower.position).normalized;
                Quaternion q = _hand.rotation * Quaternion.Inverse(_lower.rotation * _handRest);
                float along = q.x * axis.x + q.y * axis.y + q.z * axis.z;
                float turn = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(along, q.w) * Mathf.Rad2Deg);
                // Carried on from last frame past the half turn instead of wrapping round: the
                // forearm keeps turning the way it was going rather than snapping back.
                if (!float.IsNaN(_lastTurn))
                {
                    turn = _lastTurn + Mathf.DeltaAngle(_lastTurn, turn);
                    // But no further than a little past it. The forearm then counts from the other
                    // side at once: unwinding a whole turn at its own pace would wring the wrist
                    // all the way, and at the wrist itself nothing moves.
                    if (Mathf.Abs(turn) > 200f)
                    {
                        float back = Mathf.DeltaAngle(0f, turn) - turn;
                        turn += back;
                        _frameStartRoll += back;
                    }
                }

                // The forearm turns no faster than one can.
                _lastTurn = turn;
                _forearmRoll = Mathf.MoveTowards(_frameStartRoll, turn, MaxForearmRollSpeed * Mathf.Max(Elapsed, 1e-3f));
                Twist?.Turn(_forearmRoll);
            }

            /// <summary>Bends each finger joint (x base, y middle, z tip, degrees); the thumb a share of that.</summary>
            public void Curl(Vector3 degrees, float thumbShare)
            {
                foreach (Finger f in _fingers)
                {
                    float angle = degrees[f.Joint] * (f.Thumb ? thumbShare : 1f);
                    f.Bone.localRotation = f.Rest * Quaternion.AngleAxis(angle - f.Bent, f.Axis);
                }
            }

            /// <summary>
            /// Wraps the fingers round a handle (a cylinder of <paramref name="radius"/> along
            /// <paramref name="shaft"/> through the grip point): from the base joint out, each joint
            /// bends until the next one reaches the handle's surface, at most
            /// <paramref name="maxDegrees"/> (x base, y middle, z tip). The thumb closes over the
            /// other side.
            /// </summary>
            public void Wrap(Vector3 shaft, float radius, Vector3 maxDegrees)
            {
                Vector3 axis = shaft.normalized;
                // A handle lies the same way in the hand however the arm moves, and so do the fingers
                // round it: worked out once for each handle, and then only put back. The first frame's
                // animation can still move where the fingers grow from.
                Vector3 inHand = Quaternion.Inverse(_hand.rotation) * axis;
                Vector3 root = _fingers.Length > 0 ? _fingers[0].Bone.localPosition : Vector3.zero;
                if (_wrapped != null && root == _wrappedRoot && radius == _wrappedRadius && maxDegrees == _wrappedDegrees && (inHand - _wrappedAxis).sqrMagnitude < SameAxis)
                {
                    for (int i = 0; i < _fingers.Length; i++)
                    {
                        _fingers[i].Bone.localRotation = _wrapped[i];
                    }

                    return;
                }

                Vector3 centre = GripWorld;
                float touch = radius + FingerHalfThickness;
                foreach (Finger f in _fingers)
                {
                    if (f.Thumb)
                    {
                        continue;
                    }

                    float max = maxDegrees[f.Joint];
                    float angle = 0f;
                    for (; angle <= max; angle += 3f)
                    {
                        f.Bone.localRotation = f.Rest * Quaternion.AngleAxis(angle - f.Bent, f.Axis);
                        Vector3 off = f.Bone.TransformPoint(f.TipLocal) - centre;
                        if (Vector3.ProjectOnPlane(off, axis).magnitude <= touch)
                        {
                            break;
                        }
                    }
                }

                // The thumb closes the ring from the other side, over the handle next to the index finger.
                Vector3 palm = _hand.rotation * _palmLocal;
                Vector3 towardsIndex = _hand.rotation * _gripFrameLocal * Vector3.forward;
                WrapThumb(centre, towardsIndex, palm, touch + FingerHalfThickness, ThumbUpTheHandle);
                _wrapped ??= new Quaternion[_fingers.Length];
                for (int i = 0; i < _fingers.Length; i++)
                {
                    _wrapped[i] = _fingers[i].Bone.localRotation;
                }

                (_wrappedAxis, _wrappedRoot, _wrappedRadius, _wrappedDegrees) = (inHand, root, radius, maxDegrees);
            }

            /// <summary>
            /// Lays the thumb round a handle, joint by joint from the base: each bone ends on the
            /// handle's surface (<paramref name="radius"/> from its middle), a little further round
            /// and nearer <paramref name="endHeight"/> (up the handle from the grip's middle). A thumb does not curl like a finger: it swings across
            /// the palm and lies over what the others hold. Reaching for it with the tip alone left the thumb
            /// standing off the handle and folded back at the last joint, as if broken.
            /// </summary>
            private void WrapThumb(Vector3 centre, Vector3 axis, Vector3 palm, float radius, float endHeight)
            {
                Vector3 front = Vector3.ProjectOnPlane(palm, axis).normalized;
                Vector3 round = Vector3.ProjectOnPlane(_hand.rotation * _gripFrameLocal * Vector3.up, axis).normalized;
                int joints = 0;
                float left = 0f; // the length still to lay
                while (joints < _fingers.Length && _fingers[joints].Thumb)
                {
                    Finger f = _fingers[joints++];
                    f.Bone.localRotation = f.Rest;
                    left += Vector3.Distance(f.Bone.position, f.Bone.TransformPoint(f.TipLocal));
                }

                for (int i = 0; i < joints; i++)
                {
                    Finger f = _fingers[i];
                    Vector3 from = f.Bone.position;
                    float length = Vector3.Distance(from, f.Bone.TransformPoint(f.TipLocal));
                    Vector3 off = from - centre;
                    float height = Vector3.Dot(off, axis);
                    height += (endHeight - height) * length / Mathf.Max(left, 1e-4f);
                    left -= length;
                    float start = Mathf.Atan2(Vector3.Dot(off, round), Vector3.Dot(off, front));
                    Vector3 to = from;
                    // From off the handle it goes past the side of it, not straight at it, or the
                    // next joint would have to fold sharply.
                    float passing = Mathf.Acos(Mathf.Clamp01(radius / Mathf.Max(Vector3.ProjectOnPlane(off, axis).magnitude, radius)));
                    for (float turn = passing; turn < Mathf.PI; turn += 0.03f)
                    {
                        to = centre + axis * height + (front * Mathf.Cos(start + turn) + round * Mathf.Sin(start + turn)) * radius;
                        if (Vector3.Distance(from, to) >= length)
                        {
                            break;
                        }
                    }

                    f.Bone.rotation = Quaternion.FromToRotation(f.Bone.TransformPoint(f.TipLocal) - from, to - from) * f.Bone.rotation;
                    f.Bone.localRotation = Quaternion.RotateTowards(f.Rest, f.Bone.localRotation, ThumbRange[f.Joint]);
                }
            }

            /// <summary>
            /// A bare fist: each finger closes to <paramref name="degrees"/> from a flat open hand
            /// (subtracting its full rest bend so already-curved hands do not fold through the palm),
            /// and the thumb lays smoothly across the front of the curled fingers.
            /// </summary>
            public void Clench(Vector3 degrees)
            {
                foreach (Finger f in _fingers)
                {
                    if (f.Thumb)
                    {
                        f.Bone.localRotation = f.Rest;
                        continue;
                    }

                    float angle = Mathf.Max(0f, degrees[f.Joint] - f.RestBent);
                    f.Bone.localRotation = f.Rest * Quaternion.AngleAxis(angle, f.Axis);
                }

                Vector3 palm = _hand.rotation * _palmLocal;
                Vector3 fDir = _hand.rotation * _fingersLocal;
                Vector3 little = _hand.rotation * _towardLittleLocal;
                // Aim each thumb joint in the hand's own frame so it wraps around the curled index
                // and middle fingers and tucks inward (-fDir, -palm) instead of poking past the fist.
                Vector3[] goals =
                {
                    (fDir * 0.72f + palm * 0.62f + little * 0.31f).normalized,
                    (-fDir * 0.10f + little * 0.94f - palm * 0.32f).normalized,
                    (-fDir * 0.45f + little * 0.65f - palm * 0.61f).normalized,
                };
                float[] limits = { 50f, 55f, 45f };
                foreach (Finger f in _fingers)
                {
                    if (!f.Thumb)
                    {
                        break;
                    }

                    Vector3 cur = (f.Bone.TransformPoint(f.TipLocal) - f.Bone.position).normalized;
                    Quaternion target = Quaternion.FromToRotation(cur, goals[f.Joint]) * f.Bone.rotation;
                    Quaternion local = Quaternion.Inverse(f.Bone.parent.rotation) * target;
                    f.Bone.localRotation = Quaternion.RotateTowards(f.Rest, local, limits[f.Joint]);
                }
            }

            /// <summary>How far a thumb's joints (base, middle, tip) bend from the open hand, degrees.</summary>
            private static readonly Vector3 ThumbRange = new Vector3(60f, 45f, 55f);
            /// <summary>How far from the grip's middle towards the index finger the thumb's tip lies (m).</summary>
            private const float ThumbUpTheHandle = 0.02f;

            private const float FingerHalfThickness = 0.009f;

            /// <summary>A joint of an open hand bends up to this much, degrees; more is a hand modelled half closed.</summary>
            private const float OpenHandBend = 12f;

            /// <summary>How far the handle turns from straight across the palm towards the fingers, degrees.</summary>
            private const float GripDiagonal = 35f;

            /// <summary>
            /// The handle direction to ask for when a hand should hold <paramref name="handle"/>
            /// straight across the palm, its fingers pointing along <paramref name="fingers"/>.
            /// </summary>
            public static Vector3 SquareTo(Vector3 handle, Vector3 fingers) =>
                Vector3.Slerp(handle.normalized, fingers.normalized, GripDiagonal / 90f);

            private struct Finger
            {
                public Transform Bone;
                public Quaternion Rest;
                public Vector3 Axis; // in the bone's own space
                public Vector3 TipLocal; // where the next joint (or the fingertip) is, in the bone's own space
                public int Joint;
                public bool Thumb;
                public float Bent; // how far the rest pose has it closed past OpenHandBend, degrees
                public float RestBent; // full rest bend from straight, degrees
            }
        }
    }
}
