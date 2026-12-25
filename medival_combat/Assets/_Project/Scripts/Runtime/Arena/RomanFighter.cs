using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// A citizen of the Roman city who can fight and be hurt: a soldier like any other (<see cref="TownFighter"/>),
    /// dressed in the very model that stood in the street (<see cref="RomanFigures.BodyOf"/>). He takes over from one
    /// of the <see cref="RomanStreetFolk"/> in the pose that one had, goes on from it, and gives it back the same way.
    /// </summary>
    [DefaultExecutionOrder(130)] // after SoldierBody (120) has posed him
    public sealed class RomanFighter : MonoBehaviour
    {
        /// <summary>From the pose he took over to his own (s).</summary>
        private const float SettleSeconds = 0.3f;
        /// <summary>Townspeople are no soldiers: a good blow or two and they are down.</summary>
        private const float ManHealth = 60f, WeakHealth = 40f, GladiatorHealth = 110f;

        private Look _look;
        private SoldierBody _body;
        private Mannequin _mannequin;
        private FirstPersonMotor _motor;
        private CharacterController _controller;
        private Transform[] _bones;
        private Quaternion[] _rest;
        private Renderer _skin, _cloth;
        private float _step;
        private readonly Vector3[] _at = new Vector3[RomanFigures.Bones + 2];
        private readonly Quaternion[] _turned = new Quaternion[RomanFigures.Bones + 2];
        private readonly Quaternion[] _own = new Quaternion[RomanFigures.Bones];
        private float _left;
        private bool _armed;

        public Look Kind => _look;
        public MeleeCombatant Self { get; private set; }
        public TownVillagerBrain Brain { get; private set; }
        /// <summary>How tall he is beside the figure as it was recorded.</summary>
        public float Tall { get; private set; }
        /// <summary>He has met the ground and his bones are paired: he can be used.</summary>
        public bool IsReady { get; private set; }
        internal RomanStreetFolk.Person Who { get; private set; }
        public bool IsHurt => Self.Health.Current < Self.Health.Max;

        /// <summary>A soldier of the right build with the citizen's model on his bones, to be copied. Null if something is missing.</summary>
        internal static GameObject Pattern(Look look, RomanCitizens citizens, Transform under)
        {
            RomanFigures.Body body = RomanFigures.BodyOf(look);
            GameObject skeleton = citizens.SkeletonOf(look);
            if (body == null || skeleton == null)
            {
                return null;
            }

            GameObject go = Instantiate(skeleton, under);
            go.name = "Citizen " + look;
            var known = new Dictionary<string, Transform>();
            foreach (Transform bone in go.GetComponentsInChildren<Transform>(true))
            {
                known.TryAdd(bone.name, bone);
            }

            var bones = new Transform[body.Names.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                if (!known.TryGetValue(body.Names[i], out bones[i]))
                {
                    Debug.LogError($"{skeleton.name} has no bone called {body.Names[i]}: StreetFolk.bytes was made from another model.");
                    DestroyImmediate(go);
                    return null;
                }
            }

            foreach (LODGroup group in go.GetComponentsInChildren<LODGroup>(true))
            {
                DestroyImmediate(group);
            }

            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                DestroyImmediate(renderer);
            }

            (Mesh skin, Mesh cloth) = RomanFigures.HangOn(body, go.transform, bones, out float scale);
            Transform hips = known["hips"];
            Put("Skin", skin);
            Put("Clothes", cloth);
            go.transform.localScale = Vector3.one * scale;
            if (look != Look.Guard)
            {
                // The soldier's helmet and mail stayed at home.
                if (go.TryGetComponent(out SoldierArmour armour))
                {
                    DestroyImmediate(armour);
                }

                SoldierStats stats = go.TryGetComponent(out SoldierStats has) ? has : go.AddComponent<SoldierStats>();
                BodyStats common = BodyStats.Common;
                common.tier = look == Look.Fighter ? SoldierTier.Veteran : SoldierTier.Civilian;
                common.health = look == Look.Fighter ? GladiatorHealth : look == Look.Man ? ManHealth : WeakHealth;
                stats.Body = common;
            }

            return go;

            void Put(string name, Mesh mesh)
            {
                var part = new GameObject(name) { layer = go.layer };
                part.transform.SetParent(go.transform, false);
                var renderer = part.AddComponent<SkinnedMeshRenderer>();
                (renderer.sharedMesh, renderer.bones, renderer.rootBone) = (mesh, bones, hips);
                renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * (2.8f / Mathf.Max(1e-4f, hips.lossyScale.x)));
                renderer.updateWhenOffscreen = false;
            }
        }

        /// <summary>One more of them, out of sight until he is needed.</summary>
        internal static RomanFighter Build(GameObject pattern, Look look, float tall, RomanCitizens citizens, Transform under, Vector3 aside, int number)
        {
            var go = new GameObject($"Citizen {number} {look}");
            go.transform.SetParent(under, false);
            go.transform.position = aside;
            TownVillagerBrain brain = TownFighter.Build(go, pattern, citizens.WeaponOf(look));
            var fighter = go.AddComponent<RomanFighter>();
            (fighter.Brain, fighter.Self, fighter._look, fighter.Tall) = (brain, go.GetComponent<MeleeCombatant>(), look, tall);
            brain.Configure(under, number, 12, 7919 * (number + 1));
            if (look is Look.Guard or Look.Fighter)
            {
                brain.StandGuard(); // they have learnt it
            }

            fighter.Self.Sheathe(atOnce: true);
            fighter.Learn(pattern.transform);
            return fighter;
        }

        private void Learn(Transform pattern)
        {
            _body = GetComponent<SoldierBody>();
            _mannequin = GetComponent<Mannequin>();
            _motor = GetComponent<FirstPersonMotor>();
            _controller = GetComponent<CharacterController>();
            _step = _controller.stepOffset;
            Transform model = _body.Model.transform;
            model.localScale *= Tall;
            _bones = new Transform[RomanFigures.Bones];
            _rest = new Quaternion[RomanFigures.Bones];
            Transform[] all = pattern.GetComponentsInChildren<Transform>(true), own = model.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < _bones.Length; i++)
            {
                string name = RomanCloseUp.NameOf(i);
                _bones[i] = System.Array.Find(own, bone => bone.name == name);
                // The pattern has never been animated: it stands as it was modelled, as the figures do.
                _rest[i] = Quaternion.Inverse(pattern.rotation) * System.Array.Find(all, bone => bone.name == name).rotation;
            }

            foreach (SkinnedMeshRenderer part in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (part.name == "Skin")
                {
                    _skin = part;
                }
                else
                {
                    _cloth = part;
                }
            }

            Animator animator = model.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.keepAnimatorStateOnDisable = true; // he comes and goes
            }
        }

        private void Start() => StartCoroutine(Settle());

        private System.Collections.IEnumerator Settle()
        {
            yield return null; // his body binds its bones as it starts
            yield return null;
            IsReady = true;
            if (Who == null)
            {
                gameObject.SetActive(false);
            }
        }

        /// <summary>He goes on where this one stands and in his pose.</summary>
        /// <param name="inHand">How far his weapon is out (0 to 1).</param>
        /// <param name="climbs">He has the rows of the stands to climb.</param>
        /// <param name="looks">Which way he turns if nothing more happens (degrees).</param>
        internal void StandInFor(RomanStreetFolk.Person person, RomanStreetFolk.Pose pose, Vector3 at, float yaw, float inHand, bool climbs, float looks)
        {
            Who = person;
            gameObject.SetActive(true);
            Brain.Forgive();
            if (Self.CurrentPhase != MeleeCombatant.Phase.Idle)
            {
                Self.Stun(0.01f); // whatever he was about when he was last here
            }

            _controller.stepOffset = climbs ? 0.5f : _step;
            _motor.Teleport(at, yaw);
            Physics.SyncTransforms();
            Brain.SetHome(at, Quaternion.Euler(0f, looks, 0f));
            (_skin.sharedMaterial, _cloth.sharedMaterial) = (person.Clothes[0], person.Clothes[1]);
            if (Self.HasScabbard)
            {
                Self.Sheathe(atOnce: true);
                if (inHand > 0f)
                {
                    Self.TakeInHand(inHand);
                }
            }

            _armed = _look == Look.Guard || (Self.HasScabbard && inHand >= 1f);
            System.Array.Copy(pose.At, _at, _at.Length);
            System.Array.Copy(pose.Turned, _turned, _turned.Length);
            _left = 1f;
        }

        /// <summary>He steps back, and leaves his pose to the one he stood in for.</summary>
        internal RomanStreetFolk.Person StandDown(RomanStreetFolk.Pose pose)
        {
            RomanStreetFolk.Person person = Who;
            Who = null;
            if (pose != null)
            {
                Quaternion facing = Quaternion.Inverse(transform.rotation);
                for (int i = 0; i < _bones.Length; i++)
                {
                    pose.At[i] = Seen(_bones[i].position);
                    pose.Turned[i] = facing * _bones[i].rotation * Quaternion.Inverse(_rest[i]);
                }

                Transform first = _look == Look.Guard ? Self.WeaponRig : Self.Scabbard;
                Hold(RomanFigures.Bones, first);
                Hold(RomanFigures.Bones + 1, _look is Look.Man or Look.Fighter ? Self.WeaponRig : null);
                void Hold(int i, Transform thing)
                {
                    if (thing != null)
                    {
                        (pose.At[i], pose.Turned[i]) = (Seen(thing.position), facing * thing.rotation);
                    }
                }
            }

            gameObject.SetActive(false);
            return person;

            Vector3 Seen(Vector3 world) => transform.InverseTransformPoint(world) / Tall;
        }

        private void LateUpdate()
        {
            if (_left <= 0f)
            {
                return;
            }

            _left = Mathf.Max(0f, _left - Time.deltaTime / SettleSeconds);
            if (_mannequin.IsLimp || _mannequin.IsGettingUp)
            {
                _left = 0f; // struck down before he was himself
                return;
            }

            float still = Mathf.SmoothStep(0f, 1f, _left);
            Quaternion facing = transform.rotation;
            for (int i = 0; i < _bones.Length; i++)
            {
                _own[i] = _bones[i].rotation; // all of them first: turning one turns those that hang on it
            }

            _bones[0].position = Vector3.Lerp(_bones[0].position, transform.TransformPoint(_at[0] * Tall), still);
            for (int i = 0; i < _bones.Length; i++)
            {
                _bones[i].rotation = Quaternion.Slerp(_own[i], facing * _turned[i] * _rest[i], still);
            }

            if (_armed && Self.InHand >= 1f && !Self.WeaponPoseSuspended)
            {
                int held = RomanFigures.Bones + (_look == Look.Guard ? 0 : 1);
                Transform rig = Self.WeaponRig;
                rig.SetPositionAndRotation(Vector3.Lerp(rig.position, transform.TransformPoint(_at[held] * Tall), still), Quaternion.Slerp(rig.rotation, facing * _turned[held], still));
            }
        }
    }
}
