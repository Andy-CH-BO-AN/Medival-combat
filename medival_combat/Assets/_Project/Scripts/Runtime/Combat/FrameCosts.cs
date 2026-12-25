using System;
using System.Diagnostics;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// How long a frame spends on everybody's thinking, walking, posing and weapons. Counts only while somebody
    /// wants to know (<see cref="On"/>), in any build: Unity's own markers are left out of a release.
    /// </summary>
    public static class FrameCosts
    {
        public enum Part
        {
            Thoughts,
            Steps,
            Poses,
            Weapons,
        }

        public const int Parts = 4;

        private static readonly long[] Ticks = new long[Parts];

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
        }
    }
}
