using System.Collections.Generic;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace MedievalCombat.AI
{
    /// <summary>
    /// Where one can walk and where one can ride in the scene, worked out from what there is to bump into
    /// once it stands. It only finds the way: the going is done by the same motors as in a duel. There is
    /// one at a time; without one, <see cref="Current"/> is null and everybody goes straight.
    /// </summary>
    public sealed class NavGround
    {
        /// <summary>The longest rise a man or a mount steps up (m), and the steepest slope (degrees): as their controllers have it.</summary>
        private const float Step = 0.35f, Slope = 45f;

        private readonly struct Kind
        {
            public readonly NavMeshBuildSettings Settings;
            public readonly NavMeshQueryFilter Filter;
            public readonly NavMeshData Data;
            public readonly NavMeshDataInstance Instance;

            public Kind(float radius, float height, List<NavMeshBuildSource> sources, Bounds bounds)
            {
                NavMeshBuildSettings s = NavMesh.CreateSettings(); // an agent type of its own
                s.agentRadius = radius;
                s.agentHeight = height;
                s.agentClimb = Step;
                s.agentSlope = Slope;
                s.minRegionArea = 4f; // no islands on table tops
                Settings = s;
                Filter = new NavMeshQueryFilter { agentTypeID = s.agentTypeID, areaMask = NavMesh.AllAreas };
                Data = NavMeshBuilder.BuildNavMeshData(s, sources, bounds, Vector3.zero, Quaternion.identity);
                Instance = NavMesh.AddNavMeshData(Data);
            }

            public void Remove()
            {
                Instance.Remove();
                Object.Destroy(Data);
                NavMesh.RemoveSettings(Settings.agentTypeID);
            }
        }

        private readonly Kind _foot, _riding;
        private readonly NavMeshPath _path = new NavMeshPath();
        private static readonly Vector3[] Corners = new Vector3[256];

        public static NavGround Current { get; private set; }

        private NavGround(List<NavMeshBuildSource> sources, Bounds bounds)
        {
            _foot = new Kind(0.38f, 1.8f, sources, bounds);
            var dry = new List<NavMeshBuildSource>(sources);
            RidingLimits.Mark(dry, bounds);
            _riding = new Kind(0.8f, 2.7f, dry, bounds);
        }

        /// <summary>
        /// Works out the ground inside <paramref name="bounds"/>. It takes a moment (about a second for a
        /// town), so before the fight. Fighters and mounts are left out; closed walls count, seen or not.
        /// </summary>
        public static NavGround Build(Bounds bounds)
        {
            Clear();
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(s => s.component is Collider c && (c.isTrigger || c is CharacterController
                || c.GetComponentInParent<Health>() != null || c.GetComponentInParent<Rigidbody>() != null));
            Current = new NavGround(sources, bounds);
            return Current;
        }

        public static void Clear()
        {
            Current?._foot.Remove();
            Current?._riding.Remove();
            Current = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => Current = null;

        private NavMeshQueryFilter For(bool riding) => riding ? _riding.Filter : _foot.Filter;

        /// <summary>The nearest place one can stand.</summary>
        public bool TryPlace(Vector3 at, bool riding, out Vector3 place, float within = 6f)
        {
            bool found = NavMesh.SamplePosition(at, out NavMeshHit hit, within, For(riding));
            place = found ? hit.position : at;
            return found;
        }

        /// <summary>Nothing stands in the way of going straight from here to there. <paramref name="until"/>: how far one gets.</summary>
        public bool IsStraight(Vector3 from, Vector3 to, bool riding, out Vector3 until)
        {
            until = to;
            if (!TryPlace(from, riding, out Vector3 start, 2f))
            {
                return true; // off the known ground: nothing to say
            }

            bool blocked = NavMesh.Raycast(start, to, out NavMeshHit hit, For(riding));
            until = blocked ? hit.position : to;
            return !blocked;
        }

        /// <summary>
        /// The way there, corner by corner, without the place where it starts. Where there is no way, the
        /// way to the nearest place that can be reached.
        /// </summary>
        public bool TryFindWay(Vector3 from, Vector3 to, bool riding, List<Vector3> way)
        {
            way.Clear();
            if (!TryPlace(from, riding, out Vector3 start) || !TryPlace(to, riding, out Vector3 end, 12f)
                || !NavMesh.CalculatePath(start, end, For(riding), _path))
            {
                return false;
            }

            int count = _path.GetCornersNonAlloc(Corners);
            for (int i = 1; i < count; i++)
            {
                way.Add(Corners[i]);
            }

            return way.Count > 0;
        }

        /// <summary>The way there is whole: it does not end at the nearest place this side of a wall.</summary>
        public bool IsReachable(Vector3 from, Vector3 to, bool riding) =>
            TryPlace(from, riding, out Vector3 start) && TryPlace(to, riding, out Vector3 end)
            && NavMesh.CalculatePath(start, end, For(riding), _path) && _path.status == NavMeshPathStatus.PathComplete;
    }
}
