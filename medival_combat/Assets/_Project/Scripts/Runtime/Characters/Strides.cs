using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace MedievalCombat.Characters
{
    /// <summary>
    /// What those of a crowd who go without their controllers (see <see cref="FirstPersonMotor.MayTakeRoot"/>) have to ask
    /// the physics: is anything in the way, is there ground, has anything come into him. It is asked for all of them at
    /// once, when everybody has made up his mind about his step, and the engine shares the questions out among all the
    /// cores. One by one they take many times as long.
    /// </summary>
    [DefaultExecutionOrder(10)] // after everybody has walked, before the mounts (20) and whoever is carried along
    internal sealed class Strides : MonoBehaviour
    {
        /// <summary>So many things are told of for each question. When there are as many there may be more, and his controller sees to it.</summary>
        private const int Told = 8;
        /// <summary>A core takes so many questions at a time.</summary>
        private const int AtATime = 16;
        /// <summary>Who goes no further than this (m) has nothing in his way.</summary>
        private const float Least = 1e-4f;

        /// <summary>One of them, and what he wants to know.</summary>
        internal struct Stride
        {
            public FirstPersonMotor Who;
            /// <summary>Where he stands, and where he goes from there.</summary>
            public Vector3 From, Way;
            /// <summary>He stays, and only wants to know whether he still can: men and horses do not matter then.</summary>
            public bool Rests;
            /// <summary>In a capsule this wide, its two ends round points this high above his feet (m), nothing solid may be, nor in its way.</summary>
            public float Radius, Low, High;
            /// <summary>He looks so much further than he goes (m).</summary>
            public float Ahead;
        }

        private enum Kind
        {
            Somebody,
            Scenery,
            /// <summary>A horse, somebody who lies there, something loose.</summary>
            Other,
        }

        private static Strides s_current;

        private readonly List<Stride> _strides = new List<Stride>();
        /// <summary>What everything is that has been met in this frame: most of them meet the same few.</summary>
        private readonly Dictionary<EntityId, Kind> _known = new Dictionary<EntityId, Kind>();
        private int _since; // the frame it came in

        /// <summary>He is told before the frame is over: <see cref="FirstPersonMotor.EndStride"/>.</summary>
        public static void Take(in Stride stride)
        {
            if (s_current == null)
            {
                s_current = new GameObject("Strides").AddComponent<Strides>();
                s_current._since = Time.frameCount;
            }

            s_current._strides.Add(stride);
            if (s_current._since == Time.frameCount)
            {
                s_current.Answer(); // at once: it has no Update of its own yet in this frame
            }
        }

        private void Update()
        {
            if (_strides.Count > 0)
            {
                Answer();
            }
        }

        private void Answer()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Steps);
            int many = _strides.Count, go = 0;
            var solid = new QueryParameters(MountGround.Solid, false, QueryTriggerInteraction.Ignore, false);
            NativeArray<OverlapCapsuleCommand> bodies = Some<OverlapCapsuleCommand>(many);
            NativeArray<RaycastCommand> downs = Some<RaycastCommand>(many);
            NativeArray<CapsulecastCommand> ways = Some<CapsulecastCommand>(many);
            NativeArray<ColliderHit> within = Some<ColliderHit>(many * Told);
            NativeArray<RaycastHit> under = Some<RaycastHit>(many * Told), met = Some<RaycastHit>(many * Told);
            for (int i = 0; i < many; i++)
            {
                Stride one = _strides[i];
                Vector3 low = one.From + Vector3.up * one.Low, high = one.From + Vector3.up * one.High;
                bodies[i] = new OverlapCapsuleCommand(low, high, one.Radius, solid); // a sweep does not tell what he stands in already
                downs[i] = new RaycastCommand(one.From + one.Way + Vector3.up * FirstPersonMotor.GroundAbove, Vector3.down, solid,
                    FirstPersonMotor.GroundAbove + FirstPersonMotor.GroundBelow);
                float far = one.Way.magnitude;
                if (far > Least)
                {
                    ways[go++] = new CapsulecastCommand(low, high, one.Radius, one.Way / far, solid, far + one.Ahead);
                }
            }

            JobHandle.CombineDependencies(
                OverlapCapsuleCommand.ScheduleBatch(bodies, within, AtATime, Told),
                RaycastCommand.ScheduleBatch(downs, under, AtATime, Told),
                CapsulecastCommand.ScheduleBatch(ways.GetSubArray(0, go), met.GetSubArray(0, go * Told), AtATime, Told)).Complete();

            _known.Clear();
            go = 0;
            for (int i = 0; i < many; i++)
            {
                Stride one = _strides[i];
                bool free = IsFree(within, i * Told, one.Rests);
                if (one.Way.magnitude > Least)
                {
                    free = free && IsFree(met, go * Told);
                    go++;
                }

                if (one.Who != null)
                {
                    one.Who.EndStride(one, free ? Ground(under, i * Told) : null);
                }
            }

            _strides.Clear();
            bodies.Dispose();
            downs.Dispose();
            ways.Dispose();
            within.Dispose();
            under.Dispose();
            met.Dispose();
        }

        private static NativeArray<T> Some<T>(int many) where T : struct => new NativeArray<T>(many, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);

        private bool IsFree(NativeArray<ColliderHit> within, int from, bool rests)
        {
            for (int i = from; i < from + Told; i++)
            {
                EntityId id = within[i].entityId;
                if (id == EntityId.None)
                {
                    return true;
                }

                Kind kind = _known.TryGetValue(id, out Kind known) ? known : Learn(id, within[i].collider);
                if (rests ? kind == Kind.Scenery : kind != Kind.Somebody)
                {
                    return false;
                }
            }

            return false;
        }

        private bool IsFree(NativeArray<RaycastHit> met, int from)
        {
            for (int i = from; i < from + Told; i++)
            {
                EntityId id = met[i].colliderEntityId;
                if (id == EntityId.None)
                {
                    return true;
                }

                if ((_known.TryGetValue(id, out Kind known) ? known : Learn(id, met[i].collider)) != Kind.Somebody)
                {
                    return false; // others he has gone round already
                }
            }

            return false;
        }

        /// <summary>The height of the nearest scenery (m); null: there is none.</summary>
        private float? Ground(NativeArray<RaycastHit> under, int from)
        {
            float nearest = float.PositiveInfinity, height = 0f;
            for (int i = from; i < from + Told; i++)
            {
                RaycastHit hit = under[i];
                EntityId id = hit.colliderEntityId;
                if (id == EntityId.None)
                {
                    return float.IsPositiveInfinity(nearest) ? null : height;
                }

                if (hit.distance < nearest && (_known.TryGetValue(id, out Kind known) ? known : Learn(id, hit.collider)) == Kind.Scenery)
                {
                    (nearest, height) = (hit.distance, hit.point.y);
                }
            }

            return null;
        }

        private Kind Learn(EntityId id, Collider met) => _known[id] = met.TryGetComponent(out FirstPersonMotor _) ? Kind.Somebody
            : MeleeCombatant.IsEnvironment(met) ? Kind.Scenery : Kind.Other;
    }
}
