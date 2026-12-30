using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// A shield carried in the left hand next to a one-handed weapon. Raised (the Block button) it
    /// covers a wider arc than a weapon for less stamina, but cannot parry. Its face stops blows
    /// that reach it even while lowered, for the same stamina. R drives it forward in a bash that
    /// breaks a guard and staggers. Every blow it stops wears it, and worn out it breaks. Poses are in the fighter's view space; the shield's +Z is its
    /// face and its origin is the hand grip.
    /// </summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Shield Definition", fileName = "S_NewShield")]
    public sealed class ShieldDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "盾";
        [Tooltip("Model under the shield rig; its collider with a ShieldFace is what blades strike.")]
        [SerializeField] private GameObject modelPrefab;

        [Header("Block")]
        [Tooltip("Attacks from within this angle of where you look are caught by the raised shield.")]
        [SerializeField, Range(10f, 180f)] private float blockHalfAngle = 80f;
        [SerializeField, Min(0f)] private float blockStaminaCost = 12f;
        [Tooltip("How much shield damage it takes before it breaks. It is whole again in the next fight.")]
        [SerializeField, Min(1f)] private float durability = 120f;
        [Tooltip("Iron all over: it rings and sparks, arrows glance off, and blades leave no cut in it.")]
        [SerializeField] private bool metal;

        [Header("Bash")]
        [SerializeField, Min(0.01f)] private float bashWindupTime = 0.18f;
        [SerializeField, Min(0.01f)] private float bashReleaseTime = 0.14f;
        [SerializeField, Min(0.01f)] private float bashRecoveryTime = 0.5f;
        [SerializeField, Min(0f)] private float bashStaminaCost = 20f;
        [SerializeField, Min(0f)] private float bashDamage = 8f;
        [Tooltip("How far forward (m) the shield travels during the bash.")]
        [SerializeField, Min(0f)] private float bashTravel = 0.45f;
        [Tooltip("Radius (m) of the sphere that finds what the bash strikes, around the shield face.")]
        [SerializeField, Min(0.05f)] private float bashRadius = 0.35f;

        [Header("Poses (view space)")]
        [Tooltip("Lowered at the side, still covering the left flank.")]
        [SerializeField] private Vector3 restPosition = new Vector3(-0.34f, -0.55f, 0.3f);
        [SerializeField] private Vector3 restFacing = new Vector3(0.5f, 0f, 1f);
        [Tooltip("Raised in front with its rim just below the eyes, so you can look over it.")]
        [SerializeField] private Vector3 raisedPosition = new Vector3(-0.12f, -0.5f, 0.42f);
        [SerializeField] private Vector3 raisedFacing = new Vector3(0.12f, 0f, 1f);
        [SerializeField] private Vector3 bashWindupPosition = new Vector3(-0.18f, -0.52f, 0.24f);

        public string DisplayName => displayName;
        public GameObject ModelPrefab => modelPrefab;
        public float BlockHalfAngle => blockHalfAngle;
        public float BlockStaminaCost => blockStaminaCost;
        public float Durability => durability;
        public SurfaceKind MadeOf => metal ? SurfaceKind.Metal : SurfaceKind.Wood;
        public float BashWindupTime => bashWindupTime;
        public float BashReleaseTime => bashReleaseTime;
        public float BashRecoveryTime => bashRecoveryTime;
        public float BashStaminaCost => bashStaminaCost;
        public float BashDamage => bashDamage;
        public float BashTravel => bashTravel;
        public float BashRadius => bashRadius;

        public Pose RestPose => new Pose(restPosition, Quaternion.LookRotation(restFacing, Vector3.up));
        public Pose RaisedPose => new Pose(raisedPosition, Quaternion.LookRotation(raisedFacing, Vector3.up));
        public Pose BashWindupPose => new Pose(bashWindupPosition, Quaternion.LookRotation(raisedFacing, Vector3.up));
        /// <summary>Fully extended bash: the raised pose pushed forward along the face.</summary>
        public Pose BashExtendedPose
        {
            get
            {
                Pose raised = RaisedPose;
                return new Pose(raised.position + raised.rotation * Vector3.forward * bashTravel, raised.rotation);
            }
        }
    }
}
