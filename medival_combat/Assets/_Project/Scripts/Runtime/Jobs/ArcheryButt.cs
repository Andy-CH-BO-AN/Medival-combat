using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>A round target of straw on a stand, with rings on it. It looks along +Z; its origin is the ground under it.</summary>
    public sealed class ArcheryButt : MonoBehaviour
    {
        /// <summary>The rings from the middle outwards, as parts of its radius; what the first is worth, and one less for each after it.</summary>
        private static readonly float[] Rings = { 0.15f, 0.31f, 0.48f, 0.67f, 1f };
        private const float Thick = 0.12f;
        private static readonly Color Straw = new Color(0.60f, 0.45f, 0.20f), Cream = new Color(0.74f, 0.66f, 0.50f), Red = new Color(0.45f, 0.06f, 0.05f), Oak = new Color(1.10f, 0.98f, 0.86f);

        private Transform _face;
        private Collider _solid;

        public float Radius { get; private set; }
        /// <summary>The middle of its face.</summary>
        public Vector3 Middle => _face.position;

        /// <param name="lifted">So much higher it stands (m), on longer legs.</param>
        public static ArcheryButt Make(Transform parent, PropMaterials materials, float radius, float lifted)
        {
            var butt = new GameObject("Butt").AddComponent<ArcheryButt>();
            butt.transform.SetParent(parent, false);
            butt.Radius = radius;
            butt.Build(materials, lifted);
            return butt;
        }

        private void Build(PropMaterials materials, float lifted)
        {
            float high = lifted + Radius + 0.55f;
            var wood = new MeshBuilder { Vary = new System.Random(7), Spread = 0.08f, Tint = Oak };
            // All of it behind the straw: nothing crosses the face.
            foreach (Vector3 foot in new[] { new Vector3(-Radius * 0.75f, -0.3f, -Thick - 0.08f), new Vector3(Radius * 0.75f, -0.3f, -Thick - 0.08f), new Vector3(0f, -0.3f, -0.9f) })
            {
                Vector3 top = new Vector3(foot.x * 0.3f, high + Radius * 0.9f, -Thick - 0.08f);
                wood.Box((foot + top) * 0.5f, new Vector3(0.09f, 0.09f, (top - foot).magnitude), Quaternion.LookRotation(top - foot));
            }

            Props.Piece(transform, "Stand", wood, materials.Planks);
            _face = new GameObject("Face").transform;
            _face.SetParent(transform, false);
            _face.localPosition = new Vector3(0f, high, 0f);
            var straw = new MeshBuilder { Vary = new System.Random(8), Spread = 0.12f, Tint = Straw };
            straw.Cylinder(Vector3.back * Thick, Vector3.forward, Radius, Radius, Thick, 32);
            GameObject body = Props.Piece(_face, "Straw", straw, materials.Painted);
            var solid = body.AddComponent<MeshCollider>();
            solid.convex = true;
            solid.sharedMesh = body.GetComponent<MeshFilter>().sharedMesh;
            body.AddComponent<Surface>().Kind = SurfaceKind.Straw;
            _solid = solid;
            var paint = new MeshBuilder { Vary = new System.Random(9), Spread = 0.03f };
            for (int ring = Rings.Length - 2; ring >= 0; ring--)
            {
                paint.Tint = ring % 2 == 0 ? Red : Cream;
                paint.Cylinder(Vector3.forward * (0.004f * (Rings.Length - 2 - ring)), Vector3.forward, Radius * Rings[ring], Radius * Rings[ring], 0.004f, 32);
            }

            Props.Piece(_face, "Rings", paint, materials.Painted);
        }

        /// <summary>This arrow sticks in it.</summary>
        public bool Holds(Arrow arrow) => arrow != null && arrow.StuckIn == _solid;

        /// <summary>What an arrow there is worth: five in the middle, one on the bare straw.</summary>
        public int Worth(Arrow arrow)
        {
            // Where it went in: its tip lies deeper, and it came down at a slant.
            Vector3 tip = _face.InverseTransformPoint(arrow.transform.position), way = _face.InverseTransformDirection(arrow.transform.forward);
            Vector3 at = way.z < -0.1f ? tip - way * (tip.z / way.z) : tip;
            return WorthAt(new Vector2(at.x, at.y).magnitude / Radius);
        }

        /// <param name="off">How far from the middle it is, as a part of the radius.</param>
        public static int WorthAt(float off)
        {
            for (int ring = 0; ring < Rings.Length; ring++)
            {
                if (off <= Rings[ring])
                {
                    return Rings.Length - ring;
                }
            }

            return 1; // in the very edge
        }
    }
}
