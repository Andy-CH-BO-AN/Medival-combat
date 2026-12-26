using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.AI
{
    /// <summary>
    /// What a townsperson's upper body does in peace. The movement clips hold the arms wide, for a figure in
    /// armour: here they are let down to the sides, keeping their swing, or are busy with a <see cref="Chore"/>.
    /// In a brawl and on the run the animator's pose is left alone and the tool is put away.
    /// </summary>
    [DefaultExecutionOrder(125)] // after SoldierBody (120) has posed the body this frame
    public sealed class RestingArms : MonoBehaviour
    {
        private const float Blend = 4f;
        private const float WorkBlend = 2.5f;
        /// <summary>Slower than this (m/s) one stands.</summary>
        private const float Standing = 0.15f;
        /// <summary>From the wrist to the middle of the closed hand (m).</summary>
        private const float Palm = 0.08f;

        private TownVillagerBrain _brain;
        private Health _health;
        private FirstPersonMotor _motor;
        private SoldierBody _body;
        private Renderer _seen;
        private Transform _spine, _head;
        private readonly Transform[] _left = new Transform[3], _right = new Transform[3];
        private float _weight = 1f;
        private float _busy;
        private float _since;
        private Transform _tool;
        /// <summary>One word about it for each scene is enough.</summary>
        private static Scene _warnedIn;

        /// <summary>What he does where he stands, or carries about.</summary>
        public Chore Doing { get; private set; }

        public bool IsBusy => _busy > 0.5f;

        /// <param name="phase">Seconds he is ahead of the others at it.</param>
        public void Do(Chore chore, float phase)
        {
            _since = phase;
            if (_tool != null)
            {
                Destroy(_tool.gameObject);
                _tool = null;
            }

            Townsperson one = Townsperson.Of(gameObject);
            GameObject tool = one != null && one.Tools != null ? one.Tools.For(chore) : null;
            if (tool == null && Chores.NeedsTool(chore))
            {
                // Better idle than hewing the air with an empty hand.
                chore = Chores.IsCarrying(chore) ? Chore.None : Chore.Wait;
                if (_warnedIn != gameObject.scene)
                {
                    _warnedIn = gameObject.scene;
                    Debug.LogWarning($"[RestingArms] {name} has no tools: the scene is older than its people. Run Medieval Combat > Build All Scenes (scripts/build-macos.sh --scenes).", this);
                }
            }

            Doing = chore;
            if (tool != null)
            {
                _tool = Instantiate(tool, transform).transform;
                _tool.gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            _brain = GetComponent<TownVillagerBrain>();
            _health = GetComponent<Health>();
            _motor = GetComponent<FirstPersonMotor>();
            _body = GetComponent<SoldierBody>();
            _seen = (_body != null && _body.Model != null ? _body.Model.transform : transform).GetComponentInChildren<SkinnedMeshRenderer>();
            Animator animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman)
            {
                enabled = false;
                return;
            }

            _spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            (_left[0], _left[1], _left[2]) = (animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), animator.GetBoneTransform(HumanBodyBones.LeftLowerArm), animator.GetBoneTransform(HumanBodyBones.LeftHand));
            (_right[0], _right[1], _right[2]) = (animator.GetBoneTransform(HumanBodyBones.RightUpperArm), animator.GetBoneTransform(HumanBodyBones.RightLowerArm), animator.GetBoneTransform(HumanBodyBones.RightHand));
            for (int i = 0; i < 3; i++)
            {
                if (_left[i] == null || _right[i] == null)
                {
                    enabled = false;
                    return;
                }
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            bool peaceful = (_brain == null || !_brain.IsProvoked) && (_health == null || !_health.IsDead);
            _weight = Mathf.MoveTowards(_weight, peaceful ? 1f : 0f, Blend * dt);
            _busy = Mathf.MoveTowards(_busy, peaceful && IsAtIt() ? 1f : 0f, (peaceful ? WorkBlend : Blend) * dt);
            _since += dt;
            bool seen = _seen == null || _seen.isVisible; // not so far off that he is no longer drawn
            if (_tool != null && _tool.gameObject.activeSelf != (IsBusy && seen))
            {
                _tool.gameObject.SetActive(IsBusy && seen);
            }

            if (_body != null)
            {
                _body.HoldsTool = _tool != null && IsBusy;
                _body.WorkBow = Vector2.zero;
            }

            if (_body != null && _body.KeepsPose)
            {
                return; // his arms are where they were put last
            }

            if (_weight > 0f && _busy < 1f)
            {
                Lower(_left[0], _left[1], -0.24f);
                Lower(_left[1], _left[2], -0.05f);
                Lower(_right[0], _right[1], 0.24f);
                Lower(_right[1], _right[2], 0.05f);
            }

            if (_busy > 0f)
            {
                Work(Mathf.SmoothStep(0f, 1f, _busy));
            }
        }

        private bool IsAtIt()
        {
            if (Doing == Chore.None || (_brain != null && _brain.TakesShelter))
            {
                return false;
            }

            if (Chores.IsCarrying(Doing) || _motor == null)
            {
                return true;
            }

            Vector3 speed = _motor.Velocity;
            speed.y = 0f;
            return speed.sqrMagnitude < Standing * Standing;
        }

        private void Work(float share)
        {
            Chores.Pose pose = Chores.At(Doing, _since);
            Vector3 right = transform.right, up = transform.up;
            Quaternion back = Quaternion.AngleAxis(pose.Twist * share, up) * Quaternion.AngleAxis(pose.Bend * share, right);
            if (_body != null)
            {
                _body.WorkBow = new Vector2(pose.Bend, pose.Twist) * share; // with the hit zones, or a blow at his bowed head would miss
            }
            else if (_spine != null)
            {
                _spine.rotation = back * _spine.rotation;
            }

            if (_head != null)
            {
                // The head keeps most of its height above a bent back, or everybody would look at his feet.
                _head.rotation = Quaternion.AngleAxis((pose.Turn - pose.Twist * 0.5f) * share, up) * Quaternion.AngleAxis((pose.Nod - pose.Bend * 0.6f) * share, right) * _head.rotation;
            }

            Quaternion body = back * transform.rotation;
            Aim(_left[0], _left[1], body * pose.LeftUpper, share);
            Aim(_left[1], _left[2], body * pose.LeftLower, share);
            Aim(_right[0], _right[1], body * pose.RightUpper, share);
            Aim(_right[1], _right[2], body * pose.RightLower, share);
            if (_tool != null && _tool.gameObject.activeSelf)
            {
                Hold(pose, body, share);
            }
        }

        private void Hold(Chores.Pose pose, Quaternion body, float share)
        {
            Vector3 right = _right[2].position + (_right[2].position - _right[1].position).normalized * Palm;
            if (pose.Tool == Vector3.zero)
            {
                Vector3 left = _left[2].position + (_left[2].position - _left[1].position).normalized * Palm;
                _tool.SetPositionAndRotation((left + right) * 0.5f, transform.rotation);
                return;
            }

            Vector3 way = (body * pose.Tool).normalized;
            Vector3 edge = Vector3.Cross(transform.right, way); // the edge looks the way it is swung
            _tool.SetPositionAndRotation(right, edge.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(edge, way) : body);
            if (pose.LeftGrip != 0f)
            {
                ReachLeft(right + way * pose.LeftGrip, body, share);
            }
        }

        /// <summary>Bends the left elbow, down and outwards, so that the hand closes round this point.</summary>
        private void ReachLeft(Vector3 at, Quaternion body, float share)
        {
            Vector3 shoulder = _left[0].position, to = at - shoulder;
            float upper = Vector3.Distance(shoulder, _left[1].position), lower = Vector3.Distance(_left[1].position, _left[2].position) + Palm;
            float far = Mathf.Clamp(to.magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.005f);
            Vector3 way = to.normalized, aside = Vector3.ProjectOnPlane(body * new Vector3(-0.6f, -0.8f, 0f), way).normalized;
            float along = (upper * upper - lower * lower + far * far) / (2f * far);
            Vector3 elbow = shoulder + way * along + aside * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            Aim(_left[0], _left[1], elbow - shoulder, share);
            Aim(_left[1], _left[2], shoulder + way * far - _left[1].position, share);
        }

        private static void Aim(Transform bone, Transform next, Vector3 way, float share)
        {
            Quaternion turn = Quaternion.FromToRotation(next.position - bone.position, way);
            bone.rotation = Quaternion.Slerp(bone.rotation, turn * bone.rotation, share);
        }

        private void Lower(Transform bone, Transform next, float outwards)
        {
            Vector3 way = (next.position - bone.position).normalized, body = transform.InverseTransformDirection(way);
            float swing = Mathf.Clamp(body.z, -0.45f, 0.6f);
            var hanging = new Vector3(outwards, -Mathf.Sqrt(Mathf.Max(0.05f, 1f - outwards * outwards - swing * swing)), swing);
            Aim(bone, next, transform.TransformDirection(hanging), _weight);
        }
    }
}
