using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// Looks at the clock where the engine goes from one stage of a frame to the next: physics, scripts, animation,
    /// drawing. Only while somebody measures; the loop is left as it was found.
    /// </summary>
    internal static class FrameLoop
    {
        /// <summary>By this type our own are known again.</summary>
        private struct Mark
        {
        }

        public static void Watch(bool on)
        {
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            Clear(ref loop);
            if (on)
            {
                Round(ref loop, typeof(FixedUpdate.PhysicsFixedUpdate), typeof(FixedUpdate.PhysicsFixedUpdate), FrameCosts.Part.Physics);
                Round(ref loop, typeof(Update.ScriptRunBehaviourUpdate), typeof(Update.ScriptRunBehaviourUpdate), FrameCosts.Part.Updates);
                Round(ref loop, typeof(PreLateUpdate.DirectorUpdateAnimationBegin), typeof(PreLateUpdate.DirectorUpdateAnimationEnd), FrameCosts.Part.Animation);
                Round(ref loop, typeof(PreLateUpdate.ScriptRunBehaviourLateUpdate), typeof(PreLateUpdate.ScriptRunBehaviourLateUpdate), FrameCosts.Part.LateUpdates);
                Round(ref loop, typeof(PostLateUpdate), typeof(PostLateUpdate), FrameCosts.Part.Drawing);
            }

            PlayerLoop.SetPlayerLoop(loop);
        }

        /// <summary>Puts a look at the clock before the one and after the other, wherever in the loop the two are.</summary>
        private static bool Round(ref PlayerLoopSystem within, Type first, Type last, FrameCosts.Part part)
        {
            PlayerLoopSystem[] stages = within.subSystemList;
            if (stages == null)
            {
                return false;
            }

            int from = Array.FindIndex(stages, s => s.type == first), to = Array.FindIndex(stages, s => s.type == last);
            if (from >= 0 && to >= from)
            {
                var more = new List<PlayerLoopSystem>(stages);
                more.Insert(to + 1, new PlayerLoopSystem { type = typeof(Mark), updateDelegate = () => FrameCosts.End(part) });
                more.Insert(from, new PlayerLoopSystem { type = typeof(Mark), updateDelegate = () => FrameCosts.Begin(part) });
                within.subSystemList = more.ToArray();
                return true;
            }

            for (int i = 0; i < stages.Length; i++)
            {
                if (Round(ref stages[i], first, last, part))
                {
                    return true;
                }
            }

            return false;
        }

        private static void Clear(ref PlayerLoopSystem within)
        {
            if (within.subSystemList == null)
            {
                return;
            }

            within.subSystemList = Array.FindAll(within.subSystemList, s => s.type != typeof(Mark));
            for (int i = 0; i < within.subSystemList.Length; i++)
            {
                Clear(ref within.subSystemList[i]);
            }
        }
    }
}
