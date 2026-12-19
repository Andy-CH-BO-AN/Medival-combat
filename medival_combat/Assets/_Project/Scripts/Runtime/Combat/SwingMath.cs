using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Procedural swing geometry in the attacker's view space (x right, y up, z forward).
    /// A swing is a rotation of the blade around an axis that lies in the view plane,
    /// perpendicular to the travel direction. Angle 0 points the blade straight ahead;
    /// negative angles are wound back, positive angles are the follow-through.
    /// </summary>
    public static class SwingMath
    {
        public static Vector3 SwingAxis(Vector2 travel)
        {
            return new Vector3(-travel.y, travel.x, 0f).normalized;
        }

        public static Vector3 BladeDirection(Vector2 travel, float angleDegrees)
        {
            return Quaternion.AngleAxis(angleDegrees, SwingAxis(travel)) * Vector3.forward;
        }

        /// <summary>Direction the edge moves in at this angle (unit, perpendicular to the blade).</summary>
        public static Vector3 EdgeDirection(Vector2 travel, float angleDegrees)
        {
            return Vector3.Cross(SwingAxis(travel), BladeDirection(travel, angleDegrees));
        }

        /// <summary>
        /// Grip pose: the hand sits `reach` metres from the shoulder pivot along the blade,
        /// with the weapon's +Z along the blade and +Y along the leading edge.
        /// </summary>
        public static Pose GripPose(Vector2 travel, float angleDegrees, Vector3 pivot, float reach)
        {
            Vector3 blade = BladeDirection(travel, angleDegrees);
            Vector3 edge = EdgeDirection(travel, angleDegrees);
            return new Pose(pivot + blade * reach, Quaternion.LookRotation(blade, edge));
        }

        public static Pose Blend(Pose from, Pose to, float t)
        {
            return new Pose(Vector3.Lerp(from.position, to.position, t), Quaternion.Slerp(from.rotation, to.rotation, t));
        }

        /// <summary>
        /// Closest points between segments p1-q1 and p2-q2 (Ericson, Real-Time Collision Detection 5.1.9).
        /// Returns the squared distance between them.
        /// </summary>
        public static float SegmentSegmentClosest(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2,
            out Vector3 c1, out Vector3 c2)
        {
            const float epsilon = 1e-8f;
            Vector3 d1 = q1 - p1;
            Vector3 d2 = q2 - p2;
            Vector3 r = p1 - p2;
            float a = Vector3.Dot(d1, d1);
            float e = Vector3.Dot(d2, d2);
            float f = Vector3.Dot(d2, r);
            float s;
            float t;

            if (a <= epsilon && e <= epsilon)
            {
                s = t = 0f;
            }
            else if (a <= epsilon)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= epsilon)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > epsilon ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }

            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
            return (c1 - c2).sqrMagnitude;
        }

        public static float SmoothStep01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
