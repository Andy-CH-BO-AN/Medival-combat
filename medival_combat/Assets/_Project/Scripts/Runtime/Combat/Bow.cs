using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// A bow's model: bends its limbs, draws its string from tip to nock to tip and shows the nocked
    /// arrow. Bow space: the grip at the origin, limbs along ±Z, the shot along +Y; held upright the
    /// archer's left is +X, the side the arrow lies on.
    /// </summary>
    public sealed class Bow : MonoBehaviour
    {
        /// <summary>Grip to string with the bow at rest (m).</summary>
        public const float BraceHeight = 0.155f;
        /// <summary>The arrow passes just above the hand.</summary>
        private const float RestHeight = 0.055f;
        private const float RestSide = 0.03f;

        [SerializeField] private MeshFilter limbs;
        [SerializeField] private LineRenderer bowString;
        [Tooltip("The nocked arrow (its tip at its origin, pointing along its +Z).")]
        [SerializeField] private Transform arrow;
        [SerializeField, Min(0.1f)] private float arrowLength = 0.76f;
        [SerializeField] private Vector3 topTip = new Vector3(0f, -0.151f, 0.874f);
        [SerializeField] private Vector3 bottomTip = new Vector3(0f, -0.151f, -0.864f);
        [Tooltip("How far a tip comes back (m) per metre of draw, and how far towards the grip.")]
        [SerializeField] private Vector2 tipBend = new Vector2(0.3f, 0.14f);

        private const float StiffHalf = 0.16f; // the grip and riser do not bend

        private Mesh _mesh;
        private Vector3[] _rest;
        private Vector3[] _bent;
        private float _shownBend = float.NaN;
        private MeshFilter _arrowModel;
        private Mesh _plainArrow;
        private ArrowKind _nocked;

        /// <summary>Where the string holds the arrow, with the string this far behind the grip (bow space).</summary>
        public static Vector3 NockAt(float behind) => new Vector3(0f, -behind, RestHeight);

        /// <summary>The way an arrow points with its nock at <paramref name="hand"/> and its shaft on the bow (bow space).</summary>
        public static Vector3 RestFrom(Vector3 hand) => (new Vector3(RestSide, 0f, RestHeight) - hand).normalized;

        /// <summary>The nocked arrow, for the body and for tests.</summary>
        public Transform NockedArrow => arrow;
        /// <summary>Where the string is held (world).</summary>
        public Vector3 StringMiddle => bowString.transform.TransformPoint(bowString.GetPosition(1));

        /// <summary>Which kind of arrow is shown on the string.</summary>
        public void Nock(ArrowKind kind)
        {
            if (kind == _nocked || (_arrowModel == null && !arrow.TryGetComponent(out _arrowModel)))
            {
                return;
            }

            _plainArrow = _plainArrow != null ? _plainArrow : _arrowModel.sharedMesh;
            _arrowModel.sharedMesh = ArrowRules.Model(_plainArrow, kind, arrowLength);
            _nocked = kind;
        }

        /// <param name="drawn">How far the string is pulled back from rest (m).</param>
        /// <param name="twang">A loosed string's quiver (m).</param>
        /// <param name="hand">The drawing hand (bow space): the arrow's nock is in it.</param>
        /// <param name="along">Which way the arrow points (bow space); zero: laid on the bow.</param>
        public void Show(float drawn, float twang, bool showArrow, Vector3 hand, Vector3 along)
        {
            Vector3 top = Bend(topTip, drawn);
            Vector3 bottom = Bend(bottomTip, drawn);
            bowString.SetPosition(0, top);
            bowString.SetPosition(1, NockAt(BraceHeight + drawn + twang));
            bowString.SetPosition(2, bottom);
            BendLimbs(drawn);

            if (arrow.gameObject.activeSelf != showArrow)
            {
                arrow.gameObject.SetActive(showArrow);
            }

            if (showArrow)
            {
                along = along.sqrMagnitude > 1e-6f ? along.normalized : RestFrom(hand);
                arrow.SetLocalPositionAndRotation(hand + along * arrowLength, Quaternion.LookRotation(along, Vector3.forward));
            }
        }

        private Vector3 Bend(Vector3 point, float drawn)
        {
            float out01 = Mathf.Clamp01((Mathf.Abs(point.z) - StiffHalf) / (topTip.z - StiffHalf));
            float share = out01 * out01 * drawn;
            return new Vector3(point.x, point.y - tipBend.x * share, point.z - Mathf.Sign(point.z) * tipBend.y * share);
        }

        private void BendLimbs(float drawn)
        {
            if (Mathf.Abs(drawn - _shownBend) < 0.002f)
            {
                return;
            }

            if (_mesh == null)
            {
                _mesh = Instantiate(limbs.sharedMesh);
                _mesh.MarkDynamic();
                _rest = _mesh.vertices;
                _bent = new Vector3[_rest.Length];
                limbs.sharedMesh = _mesh;
            }

            for (int i = 0; i < _rest.Length; i++)
            {
                _bent[i] = Bend(_rest[i], drawn);
            }

            _mesh.SetVertices(_bent);
            _shownBend = drawn;
        }

        private void OnDestroy()
        {
            if (_mesh != null)
            {
                Destroy(_mesh);
            }
        }
    }
}
