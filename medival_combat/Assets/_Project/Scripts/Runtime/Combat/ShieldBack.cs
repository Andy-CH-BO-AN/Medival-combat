using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The side of a shield towards whoever carries it: how far back it comes at each place, in the
    /// shield's own space (its face along +Z). Curved boards come back at their edges, round and
    /// kite-shaped ones have no corners.
    /// </summary>
    public sealed class ShieldBack
    {
        private const float Square = 0.03f;

        private static readonly Dictionary<Mesh, ShieldBack> s_measured = new Dictionary<Mesh, ShieldBack>();

        private readonly Vector2 _corner;
        private readonly int _across, _up;
        private readonly float[] _back; // +infinity where there is no shield

        /// <summary>How far it reaches from the hand (m): negative to the left and down.</summary>
        public float Left { get; }
        public float Right { get; }
        public float Bottom { get; }
        public float Top { get; }

        /// <summary>The back of this shield model, or null when its mesh cannot be read.</summary>
        public static ShieldBack Of(Transform shieldRig)
        {
            var filter = shieldRig.GetComponentInChildren<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null || !mesh.isReadable)
            {
                return null;
            }

            if (!s_measured.TryGetValue(mesh, out ShieldBack back))
            {
                back = new ShieldBack(mesh);
                s_measured[mesh] = back;
            }

            return back;
        }

        private ShieldBack(Mesh mesh)
        {
            Bounds bounds = mesh.bounds;
            _corner = bounds.min;
            (Left, Bottom) = (bounds.min.x, bounds.min.y);
            (Right, Top) = (bounds.max.x, bounds.max.y);
            _across = Mathf.CeilToInt(bounds.size.x / Square) + 1;
            _up = Mathf.CeilToInt(bounds.size.y / Square) + 1;
            _back = new float[_across * _up];
            for (int i = 0; i < _back.Length; i++)
            {
                _back[i] = float.PositiveInfinity;
            }

            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector3 a = vertices[triangles[t]], ab = vertices[triangles[t + 1]] - a, ac = vertices[triangles[t + 2]] - a;
                int steps = 1 + Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max(ab.sqrMagnitude, ac.sqrMagnitude, (ab - ac).sqrMagnitude)) / (Square * 0.7f));
                for (int i = 0; i <= steps; i++)
                {
                    for (int j = 0; j <= steps - i; j++)
                    {
                        Vector3 p = a + ab * (i / (float)steps) + ac * (j / (float)steps);
                        int square = (int)((p.x - _corner.x) / Square) + (int)((p.y - _corner.y) / Square) * _across;
                        _back[square] = Mathf.Min(_back[square], p.z);
                    }
                }
            }
        }

        /// <summary>How far back (z) the shield comes here; false beside it.</summary>
        public bool TryDepth(float x, float y, out float z)
        {
            z = 0f;
            int across = Mathf.FloorToInt((x - _corner.x) / Square), up = Mathf.FloorToInt((y - _corner.y) / Square);
            if (across < 0 || up < 0 || across >= _across || up >= _up)
            {
                return false;
            }

            z = _back[across + up * _across];
            return !float.IsPositiveInfinity(z);
        }
    }
}
