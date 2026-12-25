using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Builds the jointed primitive body used by NPCs until real characters arrive: 11 bones
    /// (pelvis, chest, head, upper arms, forearms, thighs, shins), each a kinematic Rigidbody with
    /// a solid collider, a <see cref="HitZone"/> and a CharacterJoint to its parent, plus looks-only
    /// primitives. 1.8 m tall, standing on the root, facing +Z.
    /// Shared by the editor arena builder and the tests, so both get the same body.
    /// </summary>
    public static class MannequinFactory
    {
        /// <summary>Height of the eyes above the feet, for the fighter's view anchor.</summary>
        public static readonly Vector3 EyePosition = new Vector3(0f, 1.7f, 0.1f);

        private const float PelvisHeight = 0.95f;
        private const float ChestAbovePelvis = 0.1f, NeckAboveChest = 0.5f;

        /// <summary>The same eyes from the head's own joint, for when it no longer stands.</summary>
        public static readonly Vector3 EyesInHead = EyePosition - new Vector3(0f, PelvisHeight + ChestAbovePelvis + NeckAboveChest, 0f);

        /// <summary>Adds the bones under <paramref name="root"/> and a configured <see cref="Mannequin"/> on it.</summary>
        /// <param name="cloth">Torso and upper arms (null: the primitive default).</param>
        /// <param name="skin">Head and forearms.</param>
        /// <param name="legs">Pelvis and legs.</param>
        public static Mannequin Build(GameObject root, Material cloth, Material skin, Material legs)
        {
            Transform r = root.transform;

            Rigidbody pelvis = Bone("Pelvis", r, new Vector3(0f, PelvisHeight, 0f), 10f);
            BoxShape(pelvis, Vector3.zero, new Vector3(0.32f, 0.2f, 0.2f), legs);

            Rigidbody chest = Bone("Chest", pelvis.transform, new Vector3(0f, ChestAbovePelvis, 0f), 12f);
            CapsuleShape(chest, new Vector3(0f, 0.24f, 0f), 0.17f, 0.5f, cloth, new Vector3(0.38f, 0.25f, 0.26f));
            Joint(chest, pelvis, -20f, 40f, 15f, 15f);

            Rigidbody head = Bone("Head", chest.transform, new Vector3(0f, NeckAboveChest, 0f), 5f);
            SphereShape(head, new Vector3(0f, 0.13f, 0f), 0.12f, skin);
            Joint(head, chest, -40f, 40f, 30f, 30f);

            Rigidbody upperArmL = Arm("UpperArm_L", chest, new Vector3(-0.23f, 0.42f, 0f), -6f, cloth, out Rigidbody forearmL, skin, -20f, out _);
            Rigidbody upperArmR = Arm("UpperArm_R", chest, new Vector3(0.23f, 0.42f, 0f), 6f, cloth, out Rigidbody forearmR, skin, -10f, out Transform handR);

            Rigidbody thighL = Leg("Thigh_L", pelvis, new Vector3(-0.1f, -0.06f, 0f), legs, out Rigidbody shinL);
            Rigidbody thighR = Leg("Thigh_R", pelvis, new Vector3(0.1f, -0.06f, 0f), legs, out Rigidbody shinR);

            // After the colliders: HitZone requires one.
            Zone(pelvis, BodyZone.Torso);
            Zone(chest, BodyZone.Torso);
            Zone(head, BodyZone.Head);
            foreach (Rigidbody limb in new[] { upperArmL, forearmL, upperArmR, forearmR })
            {
                Zone(limb, BodyZone.Arm);
            }

            foreach (Rigidbody limb in new[] { thighL, shinL, thighR, shinR })
            {
                Zone(limb, BodyZone.Leg);
            }

            Mannequin mannequin = root.GetComponent<Mannequin>();
            if (mannequin == null)
            {
                mannequin = root.AddComponent<Mannequin>();
            }

            mannequin.Configure(pelvis, chest, head, upperArmL, forearmL, upperArmR, forearmR, thighL, shinL, thighR, shinR, handR);
            return mannequin;
        }

        private static Rigidbody Arm(string name, Rigidbody chest, Vector3 shoulder, float splayDegrees, Material sleeve,
            out Rigidbody forearm, Material skin, float elbowBend, out Transform hand)
        {
            Rigidbody upper = Bone(name, chest.transform, shoulder, 2.5f);
            upper.transform.localRotation = Quaternion.Euler(0f, 0f, splayDegrees);
            CapsuleShape(upper, new Vector3(0f, -0.145f, 0f), 0.055f, 0.31f, sleeve);
            // Twist about the shoulder's right axis: negative raises the arm forwards.
            Joint(upper, chest, -120f, 45f, 80f, 20f);

            forearm = Bone(name.Replace("UpperArm", "Forearm"), upper.transform, new Vector3(0f, -0.29f, 0f), 2f);
            forearm.transform.localRotation = Quaternion.Euler(elbowBend, 0f, 0f);
            CapsuleShape(forearm, new Vector3(0f, -0.14f, 0f), 0.05f, 0.3f, skin);
            // On top of the bend at rest: 120-130 degrees in all. The weight of the body landing on
            // the arm pushes it some way past the limit, and must not fold it right through itself.
            Joint(forearm, upper, -110f, 0f, 10f, 10f);

            hand = new GameObject("Hand").transform;
            hand.SetParent(forearm.transform, false);
            hand.localPosition = new Vector3(0f, -0.27f, 0f);
            return upper;
        }

        private static Rigidbody Leg(string name, Rigidbody pelvis, Vector3 hip, Material legs, out Rigidbody shin)
        {
            Rigidbody thigh = Bone(name, pelvis.transform, hip, 7f);
            CapsuleShape(thigh, new Vector3(0f, -0.21f, 0f), 0.08f, 0.46f, legs);
            // Negative swings the leg forwards.
            Joint(thigh, pelvis, -100f, 30f, 30f, 15f);

            shin = Bone(name.Replace("Thigh", "Shin"), thigh.transform, new Vector3(0f, -0.43f, 0f), 4f);
            CapsuleShape(shin, new Vector3(0f, -0.22f, 0f), 0.065f, 0.46f, legs);
            // The knee only bends backwards.
            Joint(shin, thigh, 0f, 130f, 5f, 5f);
            return thigh;
        }

        private static Rigidbody Bone(string name, Transform parent, Vector3 localPosition, float mass)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;

            var body = go.AddComponent<Rigidbody>();
            body.mass = mass;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.solverIterations = 12;
            body.solverVelocityIterations = 4;
            body.linearDamping = 0.05f;
            body.angularDamping = 0.3f;

            return body;
        }

        private static void Zone(Rigidbody bone, BodyZone zone) =>
            bone.gameObject.AddComponent<HitZone>().Configure(zone, SurfaceKind.Flesh);

        private static void Joint(Rigidbody bone, Rigidbody parent, float lowTwist, float highTwist, float swing1, float swing2)
        {
            var joint = bone.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = parent;
            // A joint counts its twist the opposite way to Quaternion.AngleAxis. About -X, the limits
            // mean the same as the poses in Mannequin: positive bends a knee back, negative an elbow
            // forwards. About +X the ragdoll's knees and elbows fold the wrong way.
            joint.axis = Vector3.left;
            joint.swingAxis = Vector3.forward;
            joint.lowTwistLimit = new SoftJointLimit { limit = lowTwist };
            joint.highTwistLimit = new SoftJointLimit { limit = highTwist };
            joint.swing1Limit = new SoftJointLimit { limit = swing1 };
            joint.swing2Limit = new SoftJointLimit { limit = swing2 };
            joint.enableProjection = true;
            joint.enablePreprocessing = false;
        }

        // Colliders sit on the bone (it carries the HitZone); the looks are collider-less children.

        private static void BoxShape(Rigidbody bone, Vector3 center, Vector3 size, Material material)
        {
            var box = bone.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            Look(PrimitiveType.Cube, bone.transform, center, size, material);
        }

        private static void CapsuleShape(Rigidbody bone, Vector3 center, float radius, float height, Material material,
            Vector3? lookScale = null)
        {
            var capsule = bone.gameObject.AddComponent<CapsuleCollider>();
            capsule.center = center;
            capsule.radius = radius;
            capsule.height = height;
            capsule.direction = 1;
            // The capsule mesh is 2 m tall with a 0.5 m radius at scale 1.
            Look(PrimitiveType.Capsule, bone.transform, center,
                lookScale ?? new Vector3(radius * 2f, height * 0.5f, radius * 2f), material);
        }

        private static void SphereShape(Rigidbody bone, Vector3 center, float radius, Material material)
        {
            var sphere = bone.gameObject.AddComponent<SphereCollider>();
            sphere.center = center;
            sphere.radius = radius;
            Look(PrimitiveType.Sphere, bone.transform, center, Vector3.one * (radius * 2f), material);
        }

        private static void Look(PrimitiveType type, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = "Look";
            Collider collider = go.GetComponent<Collider>();
            if (Application.isPlaying)
            {
                Object.Destroy(collider);
                collider.enabled = false; // Destroy is deferred to the end of the frame
            }
            else
            {
                Object.DestroyImmediate(collider);
            }

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            if (material != null)
            {
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }
    }
}
