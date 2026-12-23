using System;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The weapon's path through a whole-body swing clip, baked from the same take: where the haft,
    /// both fists and both elbows are at each moment, seen from between the shoulders. The body
    /// plays the clip; the weapon and arms follow this. Reading the weapon off the clip's hands
    /// after Unity has retargeted them does not work: with both arms overhead their twist flips from
    /// one frame to the next, and the haft jumps with it.
    /// </summary>
    /// <remarks>
    /// Vectors are in the fighter's own frame (x right, y up, z forward); the grip is in arm lengths
    /// from the point midway between the shoulders. Written by the clip's exporter, evenly spaced.
    /// </remarks>
    [Serializable]
    public sealed class BodySwingTrack
    {
        /// <summary>The fist nearer the weapon's head, from midway between the shoulders (arm lengths).</summary>
        [SerializeField] private Vector3[] grip;
        /// <summary>Along the haft, towards the head.</summary>
        [SerializeField] private Vector3[] haft;
        /// <summary>The way the leading edge faces.</summary>
        [SerializeField] private Vector3[] edge;
        /// <summary>From each wrist to its knuckles, across the haft.</summary>
        [SerializeField] private Vector3[] knucklesRight;
        [SerializeField] private Vector3[] knucklesLeft;
        /// <summary>The way each elbow points, across the line from shoulder to wrist.</summary>
        [SerializeField] private Vector3[] elbowRight;
        [SerializeField] private Vector3[] elbowLeft;
        /// <summary>The pelvis's turn from standing straight: its bow and twist into the cut.</summary>
        [SerializeField] private Quaternion[] pelvis;

        /// <summary>One moment of the swing.</summary>
        public struct Sample
        {
            public Vector3 Grip;
            public Vector3 Haft;
            public Vector3 Edge;
            public Vector3 KnucklesRight;
            public Vector3 KnucklesLeft;
            public Vector3 ElbowRight;
            public Vector3 ElbowLeft;
            public Quaternion Pelvis;

            /// <summary>The same moment turned by <paramref name="turn"/>.</summary>
            public Sample Turned(Quaternion turn) => new Sample
            {
                Grip = turn * Grip,
                Haft = turn * Haft,
                Edge = turn * Edge,
                KnucklesRight = turn * KnucklesRight,
                KnucklesLeft = turn * KnucklesLeft,
                ElbowRight = turn * ElbowRight,
                ElbowLeft = turn * ElbowLeft,
                Pelvis = Pelvis,
            };
        }

        public static BodySwingTrack FromJson(string json) => JsonUtility.FromJson<BodySwingTrack>(json);

        /// <param name="time">Normalised clip time (0..1).</param>
        /// <param name="mirrored">Swung from the other side: left and right change places, hands included.</param>
        public Sample At(float time, bool mirrored)
        {
            float at = Mathf.Clamp01(time) * (grip.Length - 1);
            int i = Mathf.Min((int)at, grip.Length - 2);
            float t = at - i;
            Vector3 Pick(Vector3[] track)
            {
                Vector3 v = Vector3.Lerp(track[i], track[i + 1], t);
                return mirrored ? new Vector3(-v.x, v.y, v.z) : v;
            }

            Quaternion hips = Quaternion.Slerp(pelvis[i], pelvis[i + 1], t);
            return new Sample
            {
                Pelvis = mirrored ? new Quaternion(hips.x, -hips.y, -hips.z, hips.w) : hips,
                Grip = Pick(grip),
                Haft = Pick(haft).normalized,
                Edge = Pick(edge).normalized,
                KnucklesRight = Pick(mirrored ? knucklesLeft : knucklesRight).normalized,
                KnucklesLeft = Pick(mirrored ? knucklesRight : knucklesLeft).normalized,
                ElbowRight = Pick(mirrored ? elbowLeft : elbowRight).normalized,
                ElbowLeft = Pick(mirrored ? elbowRight : elbowLeft).normalized,
            };
        }
    }
}
