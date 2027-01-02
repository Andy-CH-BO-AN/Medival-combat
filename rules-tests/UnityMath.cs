using System;

// The few plain numbers of UnityEngine that the rules use, so that they run without Unity. Written after
// Unity's documentation, only as far as the linked files need it. Not a copy to rely on: Unity runs the same
// tests with its own. Leave out what cannot be known to give the same numbers (Mathf.PerlinNoise).
namespace UnityEngine
{
    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public const float Deg2Rad = PI / 180f;
        public const float Rad2Deg = 180f / PI;

        public static float Abs(float a) => Math.Abs(a);
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Cos(float a) => (float)Math.Cos(a);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Sqrt(float a) => (float)Math.Sqrt(a);
        public static float Floor(float a) => (float)Math.Floor(a);
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static float Clamp(float a, float min, float max) => a < min ? min : a > max ? max : a;
        public static int Clamp(int a, int min, int max) => a < min ? min : a > max ? max : a;
        public static float Clamp01(float a) => Clamp(a, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static int CeilToInt(float f) => (int)Math.Ceiling(f);
        /// <summary>Halves go to the even number, as in Unity.</summary>
        public static int RoundToInt(float a) => (int)Math.Round(a);
        public static float Repeat(float t, float length) => Clamp(t - Floor(t / length) * length, 0f, length);

        public static float DeltaAngle(float from, float to)
        {
            float delta = Repeat(to - from, 360f);
            return delta > 180f ? delta - 360f : delta;
        }

        /// <summary>From one value to the other, not the 0 to 1 of a shader's smoothstep.</summary>
        public static float SmoothStep(float from, float to, float t)
        {
            t = Clamp01(t);
            t = t * t * (3f - 2f * t);
            return to * t + from * (1f - t);
        }
    }

    public struct Vector2
    {
        public float x, y;

        public Vector2(float x, float y) => (this.x, this.y) = (x, y);

        public static Vector2 zero => default;
        public float sqrMagnitude => x * x + y * y;
        public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public Vector2 normalized => magnitude > 1e-5f ? this / magnitude : zero;

        public static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float s) => new Vector2(a.x * s, a.y * s);
        public static Vector2 operator /(Vector2 a, float s) => new Vector2(a.x / s, a.y / s);
        public static bool operator ==(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 1e-10f;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public override bool Equals(object other) => other is Vector2 v && x.Equals(v.x) && y.Equals(v.y);
        public override int GetHashCode() => HashCode.Combine(x, y);
        public override string ToString() => $"({x:F2}, {y:F2})";
    }

    public struct Vector2Int
    {
        public int x, y;

        public Vector2Int(int x, int y) => (this.x, this.y) = (x, y);

        public static Vector2Int zero => default;
        public static bool operator ==(Vector2Int a, Vector2Int b) => a.x == b.x && a.y == b.y;
        public static bool operator !=(Vector2Int a, Vector2Int b) => !(a == b);
        public override bool Equals(object other) => other is Vector2Int v && this == v;
        public override int GetHashCode() => HashCode.Combine(x, y);
        public override string ToString() => $"({x}, {y})";
    }

    /// <summary>x to the right, y up, z ahead: left-handed.</summary>
    public struct Vector3
    {
        public float x, y, z;

        public Vector3(float x, float y, float z) => (this.x, this.y, this.z) = (x, y, z);

        public static Vector3 zero => default;
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 right => new Vector3(1f, 0f, 0f);
        public static Vector3 left => new Vector3(-1f, 0f, 0f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public static Vector3 back => new Vector3(0f, 0f, -1f);
        public float sqrMagnitude => Dot(this, this);
        public float magnitude => Mathf.Sqrt(sqrMagnitude);
        public Vector3 normalized => magnitude > 1e-5f ? this / magnitude : zero;

        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) =>
            new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a + (b - a) * Mathf.Clamp01(t);

        /// <summary>Round the arc between the two; between opposite ones there are many, and only Unity knows which.</summary>
        public static Vector3 Slerp(Vector3 a, Vector3 b, float t)
        {
            t = Mathf.Clamp01(t);
            float angle = Angle(a, b) * Mathf.Deg2Rad, size = Mathf.Lerp(a.magnitude, b.magnitude, t);
            if (angle < 1e-3f)
            {
                return Lerp(a, b, t);
            }

            if (angle > Mathf.PI - 1e-3f)
            {
                throw Quaternion.OnlyInUnity();
            }

            return (a.normalized * Mathf.Sin((1f - t) * angle) + b.normalized * Mathf.Sin(t * angle)) * (size / Mathf.Sin(angle));
        }

        /// <summary>Degrees between the two, 0 to 180.</summary>
        public static float Angle(Vector3 a, Vector3 b)
        {
            float size = Mathf.Sqrt(a.sqrMagnitude * b.sqrMagnitude);
            return size < 1e-15f ? 0f : (float)Math.Acos(Mathf.Clamp(Dot(a, b) / size, -1f, 1f)) * Mathf.Rad2Deg;
        }

        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float s) => new Vector3(a.x * s, a.y * s, a.z * s);
        public static Vector3 operator *(float s, Vector3 a) => a * s;
        public static Vector3 operator /(Vector3 a, float s) => new Vector3(a.x / s, a.y / s, a.z / s);
        public override string ToString() => $"({x:F2}, {y:F2}, {z:F2})";
    }

    public struct Quaternion
    {
        public float x, y, z, w;

        public Quaternion(float x, float y, float z, float w) => (this.x, this.y, this.z, this.w) = (x, y, z, w);

        public static Quaternion AngleAxis(float degrees, Vector3 axis)
        {
            float half = degrees * 0.5f * Mathf.Deg2Rad;
            Vector3 v = axis.normalized * Mathf.Sin(half);
            return new Quaternion(v.x, v.y, v.z, Mathf.Cos(half));
        }

        /// <summary>Round z, then x, then y.</summary>
        public static Quaternion Euler(float x, float y, float z) =>
            AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward);

        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);

        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
            a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x,
            a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);

        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            var u = new Vector3(q.x, q.y, q.z);
            Vector3 t = Vector3.Cross(u, v) * 2f;
            return v + t * q.w + Vector3.Cross(u, t);
        }

        // Used by code that is linked but not tested here. Test what needs them in Unity.
        public static Quaternion LookRotation(Vector3 forward, Vector3 up) => throw OnlyInUnity();
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => throw OnlyInUnity();
        internal static Exception OnlyInUnity() => new NotSupportedException("only in Unity: test this in a suite that Unity runs");
    }

    public struct Pose
    {
        public Vector3 position;
        public Quaternion rotation;

        public Pose(Vector3 position, Quaternion rotation) => (this.position, this.rotation) = (position, rotation);
    }
}
