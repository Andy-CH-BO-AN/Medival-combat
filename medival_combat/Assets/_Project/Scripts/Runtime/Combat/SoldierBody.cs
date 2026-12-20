using System.Collections.Generic;
using System.Linq;
using UnityEngine;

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
    public sealed class SoldierBody : MonoBehaviour
    {
        [Tooltip("Humanoid soldier prefabs; one is picked when the body spawns.")]
        [SerializeField] private GameObject[] looks;
        [Tooltip("Which look to wear; -1 picks one at random.")]
        [SerializeField] private int look = -1;

        [Header("Hands")]
        [Tooltip("The most the finger joints (base, middle, tip) close round a grip, degrees; each stops where it meets the handle. A bare fist closes all the way.")]
        [SerializeField] private Vector3 gripCurl = new Vector3(90f, 100f, 80f);
        [Tooltip("Handle radius for one-handed grips and shield handles, and for two-handed hafts, metres.")]
        [SerializeField, Min(0.005f)] private float handleRadius = 0.016f;
        [SerializeField, Min(0.005f)] private float haftRadius = 0.02f;
        [Tooltip("How far an empty hand's finger joints bend.")]
        [SerializeField] private Vector3 relaxedCurl = new Vector3(12f, 18f, 10f);
        [Tooltip("The thumb's share of the finger curl.")]
        [SerializeField, Range(0f, 1f)] private float thumbCurl = 0.5f;
        [Tooltip("Share of the hand's twist the forearm takes, so the wrist does not wring.")]
        [SerializeField, Range(0f, 1f)] private float forearmTwistShare = 0.6f;
        [Tooltip("Where an elbow points while reaching (body space, right arm; the left is mirrored).")]
        [SerializeField] private Vector3 elbowHint = new Vector3(0.35f, -0.9f, -0.25f);
        [Tooltip("Most the upper body turns (yaw) and bends forward (pitch) to bring the hands to far grips.")]
        [SerializeField, Range(0f, 60f)] private float maxTorsoYaw = 40f;
        [SerializeField, Range(0f, 40f)] private float maxTorsoPitch = 30f;
        [Tooltip("Most a shoulder comes forward (clavicle) to reach a grip.")]
        [SerializeField, Range(0f, 45f)] private float maxShoulderReach = 25f;
        [Tooltip("Most the upper body bends forward outside a thrust (holding a guard), degrees.")]
        [SerializeField, Range(0f, 40f)] private float maxGuardPitch = 4f;
        [Tooltip("Where this body chambers a thrust (view space): the right hip, so the arm pushes straight out.")]
        [SerializeField] private Vector3 thrustChamber = new Vector3(0.2f, -0.55f, -0.05f);
        [Tooltip("What this body's swings turn about (view space): its right shoulder.")]
        [SerializeField] private Vector3 swingShoulder = new Vector3(0.18f, -0.22f, 0f);
        [Tooltip("How much further than a first-person swing the grip goes out, so the arm and blade make one line.")]
        [SerializeField, Min(0f)] private float swingArmReach = 0.12f;

        [Header("Animation")]
        [Tooltip("Seconds to blend from the ragdoll's pose back to the animation once standing.")]
        [SerializeField, Min(0.01f)] private float standBlendSeconds = 0.35f;
        [Tooltip("Seconds to blend an attack, block or kick clip in and out over the walking.")]
        [SerializeField, Min(0.01f)] private float actionBlendSeconds = 0.12f;

        private Mannequin _mannequin;
        private MeleeCombatant _combatant;
        private Animator _animator;
        private bool _bound;

        private readonly List<Follow> _follows = new List<Follow>();
        private Transform _hips;
        private Vector3 _hipsFromPelvis;
        private Arm _right;
        private Arm _left;

        private bool _animated;
        private float _animWeight;  // 0: copies the mannequin; 1: animated
        private float _upperWeight;
        private float _kickWeight;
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

        /// <summary>One bone of the worn soldier (null if the rig lacks it).</summary>
        public Transform Bone(HumanBodyBones bone) => _animator != null ? _animator.GetBoneTransform(bone) : null;

        /// <summary>Where the right fist closes (world), for checks.</summary>
        public Vector3 RightGripPoint => _right != null ? _right.GripWorld : transform.position;
        public Vector3 LeftGripPoint => _left != null ? _left.GripWorld : transform.position;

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
        }

        private void Start()
        {
            Bind();
            if (_combatant != null)
            {
                _combatant.ThrustOrigin = thrustChamber;
                _combatant.ShoulderPivot = swingShoulder;
                _combatant.ArmReach = swingArmReach;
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
            Rigidbody[] m = _mannequin.Bones; // pelvis, chest, head, upper arm L, forearm L, upper arm R, forearm R, thigh L, shin L, thigh R, shin R
            Vector3 fwd = transform.forward;

            _hips = Bone(HumanBodyBones.Hips);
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

        /// <summary>Feeds the animator before it runs this frame.</summary>
        private void Update()
        {
            if (!_bound || !_animated)
            {
                return;
            }

            float dt = Time.deltaTime;
            Vector3 v = _mannequin.GaitVelocity;
            _animator.SetFloat(SoldierAnimation.MoveXId, v.x, 0.1f, dt);
            _animator.SetFloat(SoldierAnimation.MoveZId, v.z, 0.1f, dt);

            float upper = 0f, kick = 0f;
            if (_combatant != null && !_combatant.IsDead && !_mannequin.IsLimp && !_mannequin.IsGettingUp)
            {
                if (_combatant.IsAttacking)
                {
                    SoldierAnimation.Pick pick = SoldierAnimation.For(_combatant.CurrentAttack, _combatant.CurrentDirection, _combatant.Weapon);
                    float time = pick.Time(_combatant.AttackProgress);
                    if (_combatant.CurrentAttack == AttackKind.Kick)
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
                        upper = 1f;
                    }
                }
                else if (_combatant.IsBlocking)
                {
                    Enter(SoldierAnimation.UpperLayer, SoldierAnimation.BlockStateId, ref _upperState);
                    _animator.SetBool(SoldierAnimation.MirrorId, false);
                    upper = 1f;
                }
            }

            float step = dt / actionBlendSeconds;
            _upperWeight = Mathf.MoveTowards(_upperWeight, upper, step);
            _kickWeight = Mathf.MoveTowards(_kickWeight, kick, step);
            _animator.SetLayerWeight(SoldierAnimation.UpperLayer, _upperWeight);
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
            _animWeight = standing ? Mathf.MoveTowards(_animWeight, 1f, Time.deltaTime / standBlendSeconds) : 0f;
            if (_animWeight < 1f)
            {
                BlendTowardsMannequin(1f - _animWeight);
            }

            if (standing)
            {
                AddLean();
            }

            PlaceHands();
            if (standing)
            {
                LeadMannequin();
            }
        }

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

        /// <summary>The mannequin's flinch (see <see cref="Mannequin.Lean"/>), on top of the animation.</summary>
        private void AddLean()
        {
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

        private void FollowMannequin()
        {
            Transform pelvis = _mannequin.Bones[0].transform;
            _hips.position = pelvis.position + pelvis.rotation * _hipsFromPelvis;
            foreach (Follow f in _follows)
            {
                f.Bone.rotation = f.Driver.rotation * f.Offset;
            }
        }

        private void PlaceHands()
        {
            if (_combatant == null)
            {
                _combatant = GetComponent<MeleeCombatant>();
            }

            Transform rig = _combatant != null ? _combatant.WeaponRig : null;
            bool holding = rig != null && _combatant.Weapon != null && rig.gameObject.activeInHierarchy;
            // A weapon's blade runs along the rig's +Z and its edges (the cross-guard, an axe's
            // bit) along the rig's Y: the knuckles line up with the edge, as in a proper grip.
            Vector3 rightShaft = holding ? rig.forward : Vector3.forward;
            Vector3 edge = holding ? rig.up : Vector3.zero;
            bool bare = holding && _combatant.Weapon.IsBareHanded;
            if (bare)
            {
                // A fist's rig points its knuckles along +Z: the "handle" is the row of knuckles
                // across it, palm down (index towards the body's left).
                rightShaft = -rig.right;
                edge = rig.forward;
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

            Vector3 leftShaft = rightShaft;
            Vector3 leftEdge = edge;
            if (leftHolds && _combatant.ShieldActive && _combatant.ShieldRig != null)
            {
                // A shield's handle runs across its back (the rig's X); the fist lines up with the forearm.
                leftShaft = _combatant.ShieldRig.right;
                leftEdge = Vector3.zero;
            }

            if (holding && !_mannequin.IsLimp)
            {
                ReachWithBody(
                    _right.WristFor(rightTarget, rightShaft, edge, transform), true,
                    leftHolds ? _left.WristFor(leftTarget, leftShaft, leftEdge, transform) : default, leftHolds);
            }

            if (holding)
            {
                _right.Reach(rightTarget, rightShaft, edge, transform, elbowHint, forearmTwistShare);
            }

            if (leftHolds)
            {
                _left.Reach(leftTarget, leftShaft, leftEdge, transform, Vector3.Scale(elbowHint, new Vector3(-1f, 1f, 1f)), forearmTwistShare);
            }

            float radius = twoHanded ? haftRadius : handleRadius;
            if (bare)
            {
                _right.Curl(gripCurl, thumbCurl);
            }
            else if (holding)
            {
                _right.Wrap(rightShaft, radius, gripCurl);
            }
            else
            {
                _right.Curl(relaxedCurl, thumbCurl);
            }

            if (leftHolds)
            {
                _left.Wrap(leftShaft, _combatant.ShieldActive ? handleRadius : radius, gripCurl);
            }
            else
            {
                _left.Curl(relaxedCurl, thumbCurl);
            }
        }

        /// <summary>
        /// When a grip is out of an arm's reach, turns and bends the upper body (from the spine)
        /// and brings the shoulders forward, the way a person reaches with a long weapon. The head
        /// keeps looking where it did.
        /// </summary>
        private void ReachWithBody(Vector3 rightWrist, bool right, Vector3 leftWrist, bool left)
        {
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
            float Shortfall(Quaternion turn) =>
                (right ? Mathf.Max(0f, Vector3.Distance(pivot + turn * rs, rightWrist) - _right.Length) : 0f) +
                (left ? Mathf.Max(0f, Vector3.Distance(pivot + turn * ls, leftWrist) - _left.Length) : 0f);

            // A thrust may lunge; a guard stands up straight.
            bool thrusting = _combatant != null && _combatant.IsAttacking && _combatant.CurrentAttack == AttackKind.Thrust;
            float maxPitch = thrusting ? maxTorsoPitch : maxGuardPitch;
            Quaternion best = Quaternion.identity;
            float bestCost = Shortfall(best);
            if (bestCost <= 1e-4f)
            {
                return;
            }

            for (float yaw = -maxTorsoYaw; yaw <= maxTorsoYaw + 0.01f; yaw += 5f)
            {
                for (float pitch = 0f; pitch <= maxPitch + 0.01f; pitch += 4f)
                {
                    Quaternion turn = Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(pitch, side);
                    // A little cost per degree, so the body turns no more than it must.
                    float cost = Shortfall(turn) + (Mathf.Abs(yaw) + pitch) * 2e-4f;
                    if (cost < bestCost)
                    {
                        bestCost = cost;
                        best = turn;
                    }
                }
            }

            Quaternion headWas = head != null ? head.rotation : Quaternion.identity;
            spine.rotation = best * spine.rotation;
            if (right)
            {
                _right.Protract(rightWrist, maxShoulderReach);
            }

            if (left)
            {
                _left.Protract(leftWrist, maxShoulderReach);
            }

            if (head != null)
            {
                head.rotation = headWas;
            }
        }

        private struct Follow
        {
            public Transform Bone;
            public Transform Driver;
            public Quaternion Offset;
        }

        /// <summary>
        /// One arm of the soldier: shoulder, elbow, wrist, and the hand's grip frame measured in its
        /// rest pose: the handle runs from the little finger's knuckle to the index finger's, under
        /// the palm, with the knuckles towards the frame's up.
        /// </summary>
        private sealed class Arm
        {
            private Transform _clavicle, _upper, _lower, _hand;
            private float _upperLength, _lowerLength;
            private Vector3 _gripLocal;          // grip point in hand space
            private Quaternion _gripFrameLocal;  // grip frame in hand space
            private Vector3 _palmInFrame;        // the palm's facing, in the grip frame
            private bool _isRight;
            private Quaternion _handRest;        // hand's rest rotation in forearm space
            private Finger[] _fingers;

            public Vector3 GripWorld => _hand.TransformPoint(_gripLocal);
            public Vector3 Shoulder => _upper.position;
            public float Length => _upperLength + _lowerLength;

            /// <summary>Where the wrist must be for the grip frame to sit on <paramref name="grip"/> at <paramref name="target"/>.</summary>
            private Vector3 WristFor(Vector3 target, Quaternion grip) =>
                target - grip * Quaternion.Inverse(_gripFrameLocal) * Vector3.Scale(_gripLocal, _hand.lossyScale);

            /// <summary>The wrist for a handle along <paramref name="shaft"/> (see <see cref="GripFrame"/>).</summary>
            public Vector3 WristFor(Vector3 target, Vector3 shaft, Vector3 edge, Transform body) =>
                WristFor(target, GripFrame(shaft, edge, target - _upper.position, body));

            /// <summary>
            /// Handle along +Z. The knuckles point along the weapon's edge (whichever way of it is
            /// nearer the forearm), or, with no edge (a shield handle), as close to the forearm as
            /// the handle allows.
            /// </summary>
            private Quaternion GripFrame(Vector3 shaft, Vector3 edge, Vector3 forearm, Transform body)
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
                    return Vector3.Dot(a * _palmInFrame, middle) >= Vector3.Dot(b * _palmInFrame, middle) ? a : b;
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
                arm._handRest = arm._hand.localRotation;
                arm._upperLength = Vector3.Distance(arm._upper.position, arm._lower.position);
                arm._lowerLength = Vector3.Distance(arm._lower.position, arm._hand.position);

                Transform index = animator.GetBoneTransform(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
                Transform middle = animator.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
                Transform little = animator.GetBoneTransform(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
                Vector3 handPos = arm._hand.position;
                Vector3 fingers = (middle != null ? middle.position : handPos + (handPos - arm._lower.position)) - handPos;
                Vector3 shaft = index != null && little != null ? index.position - little.position : animator.transform.forward;
                // A handle lies diagonally across the palm, from the heel of the hand (little-finger
                // side) to the base of the index finger, so the blade leans the way the forearm
                // points: with the wrist bent a little towards the little finger it is in line with
                // the forearm, as in a thrust.
                shaft = Vector3.Slerp(shaft.normalized, fingers.normalized, GripDiagonal / 90f);
                // Palms face down in the rest (T) pose.
                Vector3 palm = Vector3.down;
                Vector3 knuckles = index != null && little != null ? (index.position + little.position) * 0.5f : handPos + fingers;
                // The handle's centre: under the base finger bones, a fist's depth below the knuckles.
                Vector3 grip = knuckles - fingers.normalized * 0.005f + palm * 0.03f;
                arm._gripLocal = arm._hand.InverseTransformPoint(grip);
                Quaternion frame = Quaternion.LookRotation(shaft.normalized, Vector3.ProjectOnPlane(fingers, shaft).normalized);
                arm._gripFrameLocal = Quaternion.Inverse(arm._hand.rotation) * frame;
                arm._palmInFrame = Quaternion.Inverse(frame) * palm;
                arm._isRight = right;

                var list = new List<Finger>();
                HumanBodyBones first = right ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal;
                Vector3 lastAlong = Vector3.zero;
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
                    // Rotating about along × palm turns the finger towards the palm.
                    Vector3 axis = Vector3.Cross(along.normalized, palm);
                    list.Add(new Finger
                    {
                        Bone = t,
                        Rest = t.localRotation,
                        Axis = Quaternion.Inverse(t.rotation) * axis.normalized,
                        TipLocal = t.InverseTransformPoint(t.position + along),
                        Joint = joint,
                        Thumb = thumb,
                    });
                }

                arm._fingers = list.ToArray();
                return arm;
            }

            /// <summary>
            /// Closes the hand on a handle along <paramref name="shaft"/> at <paramref name="target"/>:
            /// the arm is solved, then the hand turned in line with the forearm and the arm solved again.
            /// </summary>
            public void Reach(Vector3 target, Vector3 shaft, Vector3 edge, Transform body, Vector3 localElbowHint, float twistShare)
            {
                Vector3 fingers = target - _upper.position;
                for (int pass = 0; pass < 2; pass++)
                {
                    Quaternion grip = GripFrame(shaft, edge, fingers, body);
                    Solve(WristFor(target, grip), body, localElbowHint);
                    _hand.rotation = grip * Quaternion.Inverse(_gripFrameLocal);
                    fingers = _hand.position - _lower.position;
                }

                ShareTwist(twistShare);
            }

            private void Solve(Vector3 wrist, Transform body, Vector3 localElbowHint)
            {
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
                Vector3 bend = Vector3.ProjectOnPlane(body.TransformDirection(localElbowHint), dir);
                if (bend.sqrMagnitude < 1e-6f)
                {
                    bend = Vector3.ProjectOnPlane(-body.up, dir);
                }

                bend.Normalize();
                float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
                Vector3 elbow = shoulder + (dir * cos + bend * Mathf.Sqrt(1f - cos * cos)) * a;

                Quaternion hand = _hand.rotation;
                AimAt(_upper, _lower.position, elbow);
                AimAt(_lower, _hand.position, shoulder + dir * d);
                _hand.rotation = hand;
            }

            /// <summary>
            /// Moves part of the hand's twist (about the forearm) into the forearm, so the wrist
            /// does not wring; the hand keeps its world rotation.
            /// </summary>
            private void ShareTwist(float share)
            {
                Quaternion rel = Quaternion.Inverse(_lower.rotation) * _hand.rotation * Quaternion.Inverse(_handRest);
                Vector3 axis = _hand.localPosition.normalized; // forearm's length, in its own space
                Vector3 v = Vector3.Project(new Vector3(rel.x, rel.y, rel.z), axis);
                var twist = new Quaternion(v.x, v.y, v.z, rel.w);
                float m = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
                if (m < 1e-6f)
                {
                    return;
                }

                twist = new Quaternion(twist.x / m, twist.y / m, twist.z / m, twist.w / m);
                Quaternion hand = _hand.rotation;
                _lower.rotation = _lower.rotation * Quaternion.Slerp(Quaternion.identity, twist, share);
                _hand.rotation = hand;
            }

            /// <summary>Turns a bone the shortest way so that its child moves from one point's direction to the other's.</summary>
            private static void AimAt(Transform bone, Vector3 childNow, Vector3 childWanted)
            {
                Vector3 from = childNow - bone.position;
                Vector3 to = childWanted - bone.position;
                if (from.sqrMagnitude > 1e-8f && to.sqrMagnitude > 1e-8f)
                {
                    bone.rotation = Quaternion.FromToRotation(from, to) * bone.rotation;
                }
            }

            /// <summary>Bends each finger joint (x base, y middle, z tip, degrees); the thumb a share of that.</summary>
            public void Curl(Vector3 degrees, float thumbShare)
            {
                foreach (Finger f in _fingers)
                {
                    float angle = degrees[f.Joint] * (f.Thumb ? thumbShare : 1f);
                    f.Bone.localRotation = f.Rest * Quaternion.AngleAxis(angle, f.Axis);
                }
            }

            /// <summary>
            /// Wraps the fingers round a handle (a cylinder of <paramref name="radius"/> along
            /// <paramref name="shaft"/> through the grip point): from the base joint out, each joint
            /// bends until the next one reaches the handle's surface, at most
            /// <paramref name="maxDegrees"/> (x base, y middle, z tip). The thumb closes over the
            /// other side the same way.
            /// </summary>
            public void Wrap(Vector3 shaft, float radius, Vector3 maxDegrees)
            {
                Vector3 centre = GripWorld;
                Vector3 axis = shaft.normalized;
                float touch = radius + FingerHalfThickness;
                foreach (Finger f in _fingers)
                {
                    float max = maxDegrees[f.Joint] * (f.Thumb ? 1.2f : 1f);
                    float angle = 0f;
                    for (; angle <= max; angle += 3f)
                    {
                        f.Bone.localRotation = f.Rest * Quaternion.AngleAxis(angle, f.Axis);
                        Vector3 off = f.Bone.TransformPoint(f.TipLocal) - centre;
                        if (Vector3.ProjectOnPlane(off, axis).magnitude <= touch)
                        {
                            break;
                        }
                    }
                }
            }

            private const float FingerHalfThickness = 0.009f;

            /// <summary>How far the handle turns from straight across the palm towards the fingers, degrees.</summary>
            private const float GripDiagonal = 35f;

            private struct Finger
            {
                public Transform Bone;
                public Quaternion Rest;
                public Vector3 Axis; // in the bone's own space
                public Vector3 TipLocal; // where the next joint (or the fingertip) is, in the bone's own space
                public int Joint;
                public bool Thumb;
            }
        }
    }
}
