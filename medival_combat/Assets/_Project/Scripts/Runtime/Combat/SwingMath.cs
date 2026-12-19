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

        public static float SmoothStep01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
