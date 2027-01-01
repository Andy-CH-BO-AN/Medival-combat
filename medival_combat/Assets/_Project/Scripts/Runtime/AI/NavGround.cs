using System.Collections;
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
        /// <summary>The longest rise a man or a mount steps up (m), and the steepest slope (degrees): as their controllers have it. (In an invasion men step higher, over the seats of the arena; ways only lead there by the slopes that <see cref="Prepare"/> is given.)</summary>
        private const float Step = 0.35f, Slope = 45f;
        /// <summary>With so much between them two may be on different floors (m).</summary>
        private const float OneFloor = 1.8f;
        /// <summary>Somebody pressed against a wall or a rail stands no further than this from the ground known (m).</summary>
        private const float Beside = 0.35f;

        /// <summary>Somebody no further than this from where a way ends is got at from there (m).</summary>
        private const float NearEnough = 1.5f;

        /// <summary>A rider upright in the saddle (m), and one who ducks (<see cref="Mounts.RiderPose"/>).</summary>
        private const float Upright = 2.7f, Ducking = 2.1f;

        private readonly struct Kind
        {
            public readonly NavMeshBuildSettings Settings;
            public readonly NavMeshQueryFilter Filter;
            public readonly NavMeshData Data;
            public readonly NavMeshDataInstance Instance;

            /// <param name="sources">Null: nothing is there yet, <see cref="WorkOut"/> follows.</param>
            /// <param name="grain">How fine it is looked at (m); 0: as fine as Unity does by itself, a third of the radius.</param>
            public Kind(float radius, float height, List<NavMeshBuildSource> sources, Bounds bounds, float grain = 0f)
            {
                NavMeshBuildSettings s = NavMesh.CreateSettings(); // an agent type of its own
                s.agentRadius = radius;
                s.agentHeight = height;
                s.agentClimb = Step;
                s.agentSlope = Slope;
                s.minRegionArea = 4f; // no islands on table tops
                if (grain > 0f)
                {
                    (s.overrideVoxelSize, s.voxelSize) = (true, grain);
                }

                Settings = s;
                Filter = new NavMeshQueryFilter { agentTypeID = s.agentTypeID, areaMask = NavMesh.AllAreas };
                Data = sources != null ? NavMeshBuilder.BuildNavMeshData(s, sources, bounds, Vector3.zero, Quaternion.identity) : new NavMeshData(s.agentTypeID);
                Instance = NavMesh.AddNavMeshData(Data);
            }

            /// <summary>Works it out (again) without holding up the game.</summary>
            public AsyncOperation WorkOut(List<NavMeshBuildSource> sources, Bounds bounds) =>
                NavMeshBuilder.UpdateNavMeshDataAsync(Data, Settings, sources, bounds);

            public void Remove()
            {
                NavMeshBuilder.Cancel(Data);
                Instance.Remove();
                Object.Destroy(Data);
                NavMesh.RemoveSettings(Settings.agentTypeID);
            }
        }

        private readonly Kind _foot, _riding;
        private readonly Bounds _bounds;
        private int _working;
        private bool _again;
        private readonly NavMeshPath _path = new NavMeshPath();
        private static readonly Vector3[] Corners = new Vector3[256];

        public static NavGround Current { get; private set; }
        private static NavGround _coming;

        private readonly bool _nobodyRides;
        private readonly List<NavMeshBuildSource> _onFoot; // or null

        private NavGround(List<NavMeshBuildSource> sources, Bounds bounds, bool onFootOnly = false, float grain = 0f, bool ducking = false, List<NavMeshBuildSource> onFoot = null)
        {
            (_bounds, _onFoot) = (bounds, onFoot);
            _nobodyRides = onFootOnly;
            _foot = new Kind(0.38f, 1.8f, sources != null ? Without(sources, bounds, false) : null, bounds, grain);
            _riding = onFootOnly ? _foot : new Kind(0.8f, ducking ? Ducking : Upright, sources != null ? Without(sources, bounds, true) : null, bounds);
        }

        /// <summary>What there is for a mount, or for a man on foot: without the places closed to it, and for him with what only he gets up.</summary>
        private List<NavMeshBuildSource> Without(List<NavMeshBuildSource> sources, Bounds bounds, bool riding)
        {
            var open = new List<NavMeshBuildSource>(sources);
            if (!riding && _onFoot != null)
            {
                open.AddRange(_onFoot);
            }

            RidingLimits.Mark(open, bounds, riding);
            return open;
        }

        /// <summary>
        /// Something has changed: a crossing was laid, a gate broken in. Works it out again in the background;
        /// until then everybody goes by what was there.
        /// </summary>
        public void Refresh()
        {
            if (_working > 0)
            {
                _again = true;
                return;
            }

            _again = false;
            List<NavMeshBuildSource> sources = Sources(_bounds);
            _working = _nobodyRides ? 1 : 2;
            foreach (bool riding in _nobodyRides ? new[] { false } : new[] { false, true })
            {
                (riding ? _riding : _foot).WorkOut(Without(sources, _bounds, riding), _bounds).completed += _ =>
                {
                    if (--_working > 0 || Current != this)
                    {
                        return;
                    }

                    LinkAgain();
                    if (_again)
                    {
                        Refresh();
                    }
                };
            }
        }

        private readonly List<(Vector3 from, Vector3 to, float cost)> _climbs = new List<(Vector3, Vector3, float)>();
        private readonly List<NavMeshLinkInstance> _links = new List<NavMeshLinkInstance>();

        /// <summary>From here men on foot can climb up to there, and not back. Ways lead over it; the climbing is their own affair.</summary>
        /// <param name="cost">They would rather walk this much further than climb (m).</param>
        public void AddClimb(Vector3 from, Vector3 to, float cost)
        {
            _climbs.Add((from, to, cost));
            Link(from, to, cost);
        }

        /// <summary>No way leads up there from here any more (<see cref="AddClimb"/>).</summary>
        public void RemoveClimb(Vector3 from, Vector3 to)
        {
            if (_climbs.RemoveAll(c => c.from == from && c.to == to) > 0)
            {
                LinkAgain();
            }
        }

        private void Link(Vector3 from, Vector3 to, float cost)
        {
            if (TryPlace(from, false, out Vector3 start, 1.5f) && TryPlace(to, false, out Vector3 end, 1.5f))
            {
                _links.Add(NavMesh.AddLink(new NavMeshLinkData
                {
                    startPosition = start, endPosition = end, width = 0f, bidirectional = false, area = 0, agentTypeID = _foot.Settings.agentTypeID,
                    costModifier = 1f + cost / Mathf.Max(Vector3.Distance(start, end), 0.1f), // a factor, not metres
                }));
            }
        }

        /// <summary>The ground has changed under them.</summary>
        private void LinkAgain()
        {
            Unlink();
            foreach ((Vector3 from, Vector3 to, float cost) in _climbs)
            {
                Link(from, to, cost);
            }
        }

        private void Unlink()
        {
            foreach (NavMeshLinkInstance link in _links)
            {
                NavMesh.RemoveLink(link);
            }

            _links.Clear();
        }

        /// <summary>It is being worked out again.</summary>
        public bool IsWorking => _working > 0;

        /// <summary>
        /// Works out the ground inside <paramref name="bounds"/>. It takes a moment (about a second for a
        /// town), so before the fight. Fighters and mounts are left out; closed walls count, seen or not.
        /// </summary>
        public static NavGround Build(Bounds bounds)
        {
            Clear();
            Current = new NavGround(Sources(bounds), bounds);
            return Current;
        }

        /// <summary>The same in the background, while the game goes on; <see cref="Current"/> is null until it is done, unless told otherwise.</summary>
        /// <param name="onFootOnly">Nobody will ask for a rider: half the work.</param>
        /// <param name="grain">How fine it is looked at for men on foot (m): coarser for a large place. 0: a third of a man's breadth.</param>
        /// <param name="ducking">Riders also go where they have to duck: through a low tunnel.</param>
        /// <param name="onFoot">More ground that is not there to bump into: slopes over steps that a man gets up, though they are higher than <see cref="Step"/>.</param>
        /// <param name="meanwhile">They go by what is known until it is done, and only then by this.</param>
        public static IEnumerator Prepare(Bounds bounds, bool onFootOnly = false, float grain = 0f, bool ducking = false, List<NavMeshBuildSource> onFoot = null, bool meanwhile = false)
        {
            if (meanwhile)
            {
                _coming?.Remove();
            }
            else
            {
                Clear();
            }

            List<NavMeshBuildSource> sources = Sources(bounds);
            NavGround ground = _coming = new NavGround(null, bounds, onFootOnly, grain, ducking, onFoot);
            AsyncOperation foot = ground._foot.WorkOut(ground.Without(sources, bounds, false), bounds);
            AsyncOperation riding = onFootOnly ? foot : ground._riding.WorkOut(ground.Without(sources, bounds, true), bounds);
            while (!foot.isDone || !riding.isDone)
            {
                yield return null;
            }

            if (_coming == ground) // not cleared away meanwhile
            {
                _coming = null;
                Current?.Unlink();
                Current?.Remove();
                Current = ground;
            }
        }

        /// <summary>What there is to stand on and to bump into, without fighters, mounts and those who only stand about.</summary>
        private static List<NavMeshBuildSource> Sources(Bounds bounds)
        {
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            sources.RemoveAll(s => s.component is Collider c && (c.isTrigger || c is CharacterController
                || c.GetComponentInParent<Health>() != null || c.GetComponentInParent<RomanStreetFolk>() != null || c.GetComponentInParent<Rigidbody>() != null));
            return sources;
        }

        public static void Clear()
        {
            Current?.Unlink();
            Current?.Remove();
            Current = null;
            _coming?.Remove();
            _coming = null;
        }

        private void Remove()
        {
            _foot.Remove();
            if (!_nobodyRides)
            {
                _riding.Remove();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => Current = _coming = null;

        private NavMeshQueryFilter For(bool riding) => riding ? _riding.Filter : _foot.Filter;

        /// <summary>
        /// The nearest place one can stand, first on the floor he is on. Unity looks straight up and down before
        /// it looks beside: from a chair, or pressed against a wall, it would take the roof overhead for the
        /// nearest ground, and the way would lead down from there; at the edge of a stair, the floor under it. So
        /// what is close beside him comes before everything else.
        /// </summary>
        public bool TryPlace(Vector3 at, bool riding, out Vector3 place, float within = 6f)
        {
            bool found = NavMesh.SamplePosition(at, out NavMeshHit hit, Mathf.Min(within, Beside), For(riding))
                || NavMesh.SamplePosition(at, out hit, Mathf.Min(within, OneFloor), For(riding))
                || (within > OneFloor && NavMesh.SamplePosition(at, out hit, within, For(riding)));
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
            if (blocked && TryPlace(to, riding, out Vector3 beside, 0.45f))
            {
                blocked = NavMesh.Raycast(start, beside, out hit, For(riding)); // pressed against a wall he stands just off the ground known
            }

            // Seen from above the line runs on under a wall-walk or an upper floor; the way there does not. It ends on the
            // floor it has kept to, so only when that is not the one he wants to get to is there a whole way to be worked out.
            if (!blocked && Mathf.Abs(to.y - hit.position.y) > OneFloor)
            {
                if (!TryPlace(to, riding, out Vector3 end, 2f) || !NavMesh.CalculatePath(start, end, For(riding), _path))
                {
                    until = start;
                    return false;
                }

                int count = _path.GetCornersNonAlloc(Corners);
                bool whole = _path.status == NavMeshPathStatus.PathComplete && count <= 2;
                until = whole ? to : count > 1 ? Corners[1] : start;
                return whole;
            }

            until = blocked ? hit.position : to;
            return !blocked;
        }

        /// <summary>
        /// How far one gets from here that way, up and down the slopes (m). Not by <see cref="IsStraight"/>: that takes the far end of a
        /// level line, which lies high over the foot of a slope or deep in it, for a place on another floor, and says that there is no way at all.
        /// </summary>
        public float ClearFor(Vector3 start, Vector3 way, float far, bool riding)
        {
            if (!NavMesh.Raycast(start, start + way * far, out NavMeshHit hit, For(riding)))
            {
                return far;
            }

            float x = hit.position.x - start.x, z = hit.position.z - start.z;
            return Mathf.Min(far, Mathf.Sqrt(x * x + z * z));
        }

        /// <summary>
        /// A step from one place on the ground to another beside it, no farther than the next wall or edge. For
        /// those who have no body to bump into things with. Off the known ground it is refused.
        /// </summary>
        public bool TryStep(Vector3 from, Vector3 to, out Vector3 place)
        {
            place = from;
            if (!NavMesh.SamplePosition(from, out NavMeshHit start, 0.6f, _foot.Filter))
            {
                return false;
            }

            to.y = start.position.y;
            NavMesh.Raycast(start.position, to, out NavMeshHit end, _foot.Filter);
            place = NavMesh.SamplePosition(end.position, out NavMeshHit on, 0.6f, _foot.Filter) ? on.position : start.position;
            return true;
        }

        /// <summary>
        /// The way there, corner by corner, without the place where it starts. Where there is no way, the
        /// way to the nearest place that can be reached.
        /// </summary>
        public bool TryFindWay(Vector3 from, Vector3 to, bool riding, List<Vector3> way) => TryFindWay(from, to, riding, way, out _);

        /// <param name="whole">It leads all the way there, and not to the next best place on a roof's foot.</param>
        public bool TryFindWay(Vector3 from, Vector3 to, bool riding, List<Vector3> way, out bool whole)
        {
            whole = false;
            way.Clear();
            if (!TryPlace(from, riding, out Vector3 start) || !TryPlace(to, riding, out Vector3 end, 12f)
                || !NavMesh.CalculatePath(start, end, For(riding), _path))
            {
                return false;
            }

            Vector3 off = end - to;
            whole = _path.status == NavMeshPathStatus.PathComplete && Mathf.Abs(off.y) < OneFloor && off.x * off.x + off.z * off.z < NearEnough * NearEnough;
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
