using System.Collections.Generic;
using MedievalCombat.Climbing;
using MedievalCombat.Mounts;
using UnityEngine;
using UnityEngine.AI;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Where no mount goes although nothing solid bars the way: into water above its knees or a deep ditch,
    /// onto a pier or a wall, indoors. A place with such spots has one of these; men on foot do not care about it,
    /// except for a ditch that bars everybody.
    /// </summary>
    public sealed class RidingLimits : MonoBehaviour
    {
        /// <summary>A mount wades this deep (m).</summary>
        private const float WadeDepth = 0.4f;
        /// <summary>The ground is looked at this often on the way (m).</summary>
        private const float Pace = 0.7f;
        private const int NotWalkable = 1; // the area of that name, which every project has

        private readonly struct Closed
        {
            public readonly Matrix4x4 Place, Into;
            public readonly Vector3 Size;

            public Closed(Vector3 centre, Quaternion turned, Vector3 size)
            {
                Place = Matrix4x4.TRS(centre, turned, Vector3.one);
                Into = Place.inverse;
                Size = size;
            }

            public bool Holds(Vector3 at)
            {
                Vector3 p = Into.MultiplyPoint3x4(at);
                return Mathf.Abs(p.x) < Size.x * 0.5f && Mathf.Abs(p.y) < Size.y * 0.5f && Mathf.Abs(p.z) < Size.z * 0.5f;
            }
        }

        private static readonly List<RidingLimits> All = new List<RidingLimits>();

        /// <summary>The boxes are looked up by the square of the ground plan they reach into (m): a city closes every room of it.</summary>
        private const float Square = 8f;

        private readonly List<Closed> _closed = new List<Closed>();
        private readonly Dictionary<Vector2Int, List<Closed>> _squares = new Dictionary<Vector2Int, List<Closed>>();
        private float _lowest = float.NegativeInfinity;

        /// <summary>There is water, its surface at this height.</summary>
        public void Water(float surface) => _lowest = surface - WadeDepth;

        /// <summary>No mount goes down to ground lower than this.</summary>
        public void Ditch(float lowest) => _lowest = lowest;

        /// <summary>Nor does anybody look for a way through there on foot: it is dug too steep to climb out of under arrows.</summary>
        public bool DitchBarsAll { get; set; }

        /// <summary>Nobody rides in this box, wherever its floor is.</summary>
        public void Close(Vector3 centre, Quaternion turned, Vector3 size)
        {
            var box = new Closed(centre, turned, size);
            _closed.Add(box);
            Vector3 x = turned * new Vector3(size.x * 0.5f, 0f, 0f), y = turned * new Vector3(0f, size.y * 0.5f, 0f), z = turned * new Vector3(0f, 0f, size.z * 0.5f);
            var reach = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), 0f, Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            Vector2Int from = SquareOf(centre - reach), to = SquareOf(centre + reach);
            for (int i = from.x; i <= to.x; i++)
            {
                for (int k = from.y; k <= to.y; k++)
                {
                    var key = new Vector2Int(i, k);
                    if (!_squares.TryGetValue(key, out List<Closed> here))
                    {
                        _squares[key] = here = new List<Closed>();
                    }

                    here.Add(box);
                }
            }
        }

        private static Vector2Int SquareOf(Vector3 at) => new Vector2Int(Mathf.FloorToInt(at.x / Square), Mathf.FloorToInt(at.z / Square));

        /// <summary>There may be something closed above or below this spot; if not, nobody need look for its ground.</summary>
        private static bool MayBar(Vector3 at)
        {
            foreach (RidingLimits place in All)
            {
                if (place._lowest > float.NegativeInfinity || place._squares.ContainsKey(SquareOf(at)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Nor in between the legs of the towers here.</summary>
        public void CloseTowers()
        {
            foreach (Ladder ladder in transform.GetComponentsInChildren<Ladder>())
            {
                Bounds ground = ladder.Footprint;
                Close(ladder.transform.TransformPoint(ground.center), ladder.transform.rotation, ground.size);
            }
        }

        private void OnEnable() => All.Add(this);

        private void OnDisable() => All.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => All.Clear();

        /// <summary>A mount may stand on this spot of the ground.</summary>
        public static bool Allows(Vector3 ground)
        {
            foreach (RidingLimits place in All)
            {
                if (ground.y < place._lowest)
                {
                    return false;
                }

                if (!place._squares.TryGetValue(SquareOf(ground), out List<Closed> here))
                {
                    continue;
                }

                foreach (Closed box in here)
                {
                    if (box.Holds(ground))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>How far one can ride this way from here before such a spot. One who stands in it already may go anywhere.</summary>
        public static float Clear(Vector3 from, Vector3 way, float far)
        {
            if (All.Count == 0 || !Allows(from))
            {
                return far;
            }

            for (float d = Pace; d < far + Pace; d += Pace)
            {
                Vector3 at = from + way * Mathf.Min(d, far);
                if (MayBar(at) && MountGround.Below(at, out Vector3 ground, 1.5f, 8f) && !Allows(ground))
                {
                    return d - Pace;
                }
            }

            return far;
        }

        /// <summary>Adds what is closed here to the sources of the ground one can ride on, or walk on.</summary>
        public static void Mark(List<NavMeshBuildSource> sources, Bounds bounds, bool riding = true)
        {
            void Box(Matrix4x4 place, Vector3 size) => sources.Add(new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.ModifierBox, transform = place, size = size, area = NotWalkable,
            });
            foreach (RidingLimits place in All)
            {
                if (place._lowest > float.NegativeInfinity && (riding || place.DitchBarsAll))
                {
                    const float deep = 40f;
                    Box(Matrix4x4.Translate(new Vector3(bounds.center.x, place._lowest - deep * 0.5f, bounds.center.z)), new Vector3(bounds.size.x, deep, bounds.size.z));
                }

                if (!riding)
                {
                    continue;
                }

                foreach (Closed box in place._closed)
                {
                    Box(box.Place, box.Size);
                }
            }
        }
    }
}
