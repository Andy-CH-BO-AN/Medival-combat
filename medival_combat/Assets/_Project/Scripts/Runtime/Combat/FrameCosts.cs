using System;
using System.Diagnostics;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// How long a frame spends on everybody's thinking, walking, posing, weapons and mounts, and on what the engine
    /// does besides (see <c>FrameLoop</c>). Counts only while somebody wants to know (<see cref="On"/>), in any
    /// build: Unity's own markers are left out of a release.
    /// </summary>
    public static class FrameCosts
    {
        public enum Part
        {
            Thoughts,
            Steps,
            Poses,
            Weapons,
            Mounts,
            /// <summary>The bodies that blades and arrows meet.</summary>
            Bodies,
            /// <summary>Telling the physics where everybody is, in the middle of a frame.</summary>
            Syncs,
            /// <summary>What a whole squad or battle has to think of.</summary>
            Squads,
            /// <summary>Wounds, banners, sounds and the like.</summary>
            Marks,
            /// <summary>The engine's own from here on, a stage of the frame each. The two of scripts hold what is above.</summary>
            Physics,
            Updates,
            Animation,
            LateUpdates,
            Drawing,
        }

        public const int Parts = 14;

        private static readonly long[] Ticks = new long[Parts], Began = new long[Parts];
        private static int _steps;

        public static bool On { get; set; }

        /// <summary>Counts until it is disposed of.</summary>
        public readonly struct Span : IDisposable
        {
            private readonly long _from;
            private readonly Part _part;

            internal Span(Part part) => (_part, _from) = (part, On ? Stopwatch.GetTimestamp() : 0L);

            public void Dispose()
            {
                if (_from != 0L)
                {
                    Ticks[(int)_part] += Stopwatch.GetTimestamp() - _from;
                }
            }
        }

        public static Span Of(Part part) => new Span(part);

        /// <summary>A stage of the frame that begins in one call and ends in another.</summary>
        public static void Begin(Part part) => Began[(int)part] = Stopwatch.GetTimestamp();

        public static void End(Part part)
        {
            if (Began[(int)part] == 0L)
            {
                return; // it had begun before anybody counted
            }

            Ticks[(int)part] += Stopwatch.GetTimestamp() - Began[(int)part];
            Began[(int)part] = 0L;
            _steps += part == Part.Physics ? 1 : 0;
        }

        /// <summary>How many steps the physics has taken since it was last asked.</summary>
        public static int TakeSteps()
        {
            int steps = _steps;
            _steps = 0;
            return steps;
        }

        /// <summary>Milliseconds spent on this since it was last asked.</summary>
        public static float Take(Part part)
        {
            float ms = (float)(Ticks[(int)part] * 1000.0 / Stopwatch.Frequency);
            Ticks[(int)part] = 0L;
            return ms;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad()
        {
            On = false;
            Array.Clear(Ticks, 0, Parts);
            Array.Clear(Began, 0, Parts);
            _steps = 0;
        }
    }
}
