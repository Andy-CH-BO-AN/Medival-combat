using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// What stands between the archers and those they would shoot at. It is asked for all of them at once, when everybody
    /// has made up his mind for this frame, and the engine shares the questions out among all the cores: on a city wall
    /// hundreds of archers each look at the best few of those below.
    /// </summary>
    [DefaultExecutionOrder(5)] // after everybody has thought, before the crowd takes its steps (10)
    internal sealed class Sights : MonoBehaviour
    {
        /// <summary>So many things are told of for each line. When there are as many and all of them men, there may be a wall behind, and it is asked again by itself.</summary>
        private const int Told = 8;
        /// <summary>A core takes so many questions at a time.</summary>
        private const int AtATime = 16;

        private static Sights s_current;

        /// <summary>Who asks, where his lines begin, and whom he watches; null: he looks for somebody.</summary>
        private List<(DuelistBrain who, int first, MeleeCombatant watched)> _looks = new List<(DuelistBrain who, int first, MeleeCombatant watched)>();
        private List<(DuelistBrain who, int first, MeleeCombatant watched)> _answered = new List<(DuelistBrain who, int first, MeleeCombatant watched)>();
        private readonly List<(Vector3 from, Vector3 way)> _lines = new List<(Vector3 from, Vector3 way)>();
        private readonly List<bool> _free = new List<bool>();
        /// <summary>What everything is that has been met in this frame: most of them meet the same few walls.</summary>
        private readonly Dictionary<EntityId, bool> _bars = new Dictionary<EntityId, bool>();
        private int _since; // the frame it came in
        private bool _isAnswering;

        /// <summary>He looks for somebody to shoot at, and is told before the frame is over: <see cref="DuelistBrain.EndLook"/>.</summary>
        public static void Ask(DuelistBrain who, List<(Vector3 from, Vector3 way)> lines)
        {
            Sights all = Current;
            all._looks.Add((who, all._lines.Count, null));
            all._lines.AddRange(lines);
            all.AnswerAtOnce();
        }

        /// <summary>He watches the one he has, and is told before the frame is over: <see cref="DuelistBrain.EndWatch"/>.</summary>
        public static void Ask(DuelistBrain who, MeleeCombatant watched, Vector3 from, Vector3 way)
        {
            Sights all = Current;
            all._looks.Add((who, all._lines.Count, watched));
            all._lines.Add((from, way));
            all.AnswerAtOnce();
        }

        private static Sights Current
        {
            get
            {
                if (s_current == null)
                {
                    s_current = new GameObject("Sights").AddComponent<Sights>();
                    s_current._since = Time.frameCount;
                }

                return s_current;
            }
        }

        /// <summary>In the frame it came in it has no Update of its own yet.</summary>
        private void AnswerAtOnce()
        {
            if (_since == Time.frameCount && !_isAnswering)
            {
                Update();
            }
        }

        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Thoughts);
            _isAnswering = true;
            while (_looks.Count > 0) // whoever has found somebody watches him from now on, and asks again
            {
                Answer();
            }

            _isAnswering = false;
        }

        private void Answer()
        {
            int many = _lines.Count;
            var asked = new NativeArray<RaycastCommand>(many, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var told = new NativeArray<RaycastHit>(many * Told, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            var solid = new QueryParameters(MountGround.AllButLimbs, false, QueryTriggerInteraction.Ignore, false);
            for (int i = 0; i < many; i++)
            {
                (Vector3 from, Vector3 way) = _lines[i];
                asked[i] = new RaycastCommand(from, way.normalized, solid, way.magnitude);
            }

            RaycastCommand.ScheduleBatch(asked, told, AtATime, Told).Complete();
            _bars.Clear();
            _free.Clear();
            for (int i = 0; i < many; i++)
            {
                _free.Add(IsFree(told, i));
            }

            asked.Dispose();
            told.Dispose();
            _lines.Clear();
            (_looks, _answered) = (_answered, _looks);
            _looks.Clear();
            foreach ((DuelistBrain who, int first, MeleeCombatant watched) in _answered)
            {
                if (who == null || !who.isActiveAndEnabled)
                {
                    continue; // he has fallen since he asked
                }

                if (watched is not null) // he may be gone since
                {
                    who.EndWatch(watched, _free[first]);
                }
                else
                {
                    who.EndLook(_free, first);
                }
            }
        }

        private bool IsFree(NativeArray<RaycastHit> told, int line)
        {
            for (int i = line * Told; i < (line + 1) * Told; i++)
            {
                EntityId id = told[i].colliderEntityId;
                if (id == EntityId.None)
                {
                    return true;
                }

                if (!_bars.TryGetValue(id, out bool bars))
                {
                    _bars[id] = bars = DuelistBrain.BarsTheWay(told[i].collider);
                }

                if (bars)
                {
                    return false;
                }
            }

            return !DuelistBrain.Blocked(_lines[line].from, _lines[line].way);
        }
    }
}
