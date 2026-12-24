using MedievalCombat.App;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.UI
{
    /// <summary>
    /// The signs of the fight without words: a dot to aim with, a notch where the next cut goes, an
    /// arc towards whoever struck you, a cross while you can do nothing, thin bars. Each has a shape
    /// of its own, so none of them hangs on its colour alone.
    /// </summary>
    internal static class CombatSigns
    {
        public static readonly Color Plain = new Color(1f, 1f, 1f, 0.85f);
        public static readonly Color Bad = new Color(1f, 0.3f, 0.2f);
        public static readonly Color Good = new Color(0.4f, 1f, 0.5f);
        public static readonly Color Strike = new Color(1f, 0.6f, 0.2f);

        private static readonly Color Red = new Color(0.6f, 0f, 0f);
        private static Texture2D s_across, s_down; // fading from the first pixel to the last

        private const float NotchFrom = 26f, ArcRadius = 104f;
        private static readonly Color Rim = new Color(0f, 0f, 0f, 0.6f);

        public static void Dot(Vector2 at, Color color)
        {
            MenuStyle.Fill(new Rect(at.x - 3f, at.y - 3f, 6f, 6f), Rim);
            MenuStyle.Fill(new Rect(at.x - 2f, at.y - 2f, 4f, 4f), color);
        }

        /// <summary>Where a cut goes. Doubled when it comes faster, after a parry.</summary>
        public static void Notch(Vector2 center, SwingDirection direction, Color color, bool doubled)
        {
            float degrees = (int)direction * 45f;
            Bar(center, degrees, NotchFrom, 5f, 14f, color);
            if (doubled)
            {
                Bar(center, degrees, NotchFrom + 19f, 5f, 14f, color);
            }
        }

        /// <summary>Round the crosshair, on the side the blow came from (degrees clockwise from straight ahead).</summary>
        public static void Arc(Vector2 center, float degrees, float alpha)
        {
            Color color = Bad;
            color.a = alpha;
            for (int i = -2; i <= 2; i++)
            {
                Bar(center, degrees + i * 11f, ArcRadius, 21f, 7f - Mathf.Abs(i), color);
            }
        }

        /// <summary>Nothing can be done just now.</summary>
        public static void Cross(Vector2 center, Color color)
        {
            for (float degrees = 45f; degrees < 360f; degrees += 90f)
            {
                Bar(center, degrees, 9f, 5f, 17f, color);
            }
        }

        /// <summary>A guard breaking: a line over the crosshair whose halves fall apart (age from 0 to 1).</summary>
        public static void Split(Vector2 center, float age, Color color)
        {
            color.a *= 1f - age * age;
            float apart = 8f + 26f * age;
            Bar(center + new Vector2(-apart, -84f), -90f - 25f * age, 0f, 7f, 34f, color);
            Bar(center + new Vector2(apart, -84f), 90f + 25f * age, 0f, 7f, 34f, color);
        }

        /// <summary>Red fading out from one edge of <paramref name="rect"/>: its left (or top), or the far one.</summary>
        public static void Edge(Rect rect, bool upright, bool far, float alpha)
        {
            if (alpha <= 0.01f)
            {
                return;
            }

            Texture2D fade = upright ? s_down != null ? s_down : s_down = Fade(true) : s_across != null ? s_across : s_across = Fade(false);
            // Texture rows run upwards, the menu's downwards.
            Rect part = upright ? (far ? new Rect(0f, 0f, 1f, 1f) : new Rect(0f, 1f, 1f, -1f)) : (far ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f));
            Color previous = GUI.color;
            GUI.color = new Color(Red.r, Red.g, Red.b, alpha);
            GUI.DrawTextureWithTexCoords(rect, fade, part);
            GUI.color = previous;
        }

        private static Texture2D Fade(bool upright)
        {
            const int steps = 64;
            var fade = new Texture2D(upright ? 1 : steps, upright ? steps : 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            for (int i = 0; i < steps; i++)
            {
                float left = 1f - i / (steps - 1f);
                fade.SetPixel(upright ? 0 : i, upright ? i : 0, new Color(1f, 1f, 1f, left * left));
            }

            fade.Apply();
            return fade;
        }

        /// <summary>A thin bar. Broken in the middle when what is left will not do.</summary>
        public static void Thin(Rect rect, float fraction, Color fill, bool broken = false)
        {
            fraction = Mathf.Clamp01(fraction);
            MenuStyle.Fill(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), Rim);
            MenuStyle.Fill(new Rect(rect.x, rect.y, rect.width * fraction, rect.height), fill);
            if (broken)
            {
                MenuStyle.Fill(new Rect(rect.center.x - 4f, rect.y - 4f, 8f, rect.height + 8f), new Color(0f, 0f, 0f, 0.95f));
            }
        }

        /// <summary>A bar standing <paramref name="from"/> away from the centre, turned round it with its foot towards it.</summary>
        private static void Bar(Vector2 center, float degrees, float from, float width, float length, Color color)
        {
            Matrix4x4 before = GUI.matrix;
            GUI.matrix = before * Matrix4x4.TRS(center, Quaternion.Euler(0f, 0f, degrees), Vector3.one);
            var rim = Rim;
            rim.a *= color.a;
            MenuStyle.Fill(new Rect(-width * 0.5f - 1.5f, -from - length - 1.5f, width + 3f, length + 3f), rim);
            MenuStyle.Fill(new Rect(-width * 0.5f, -from - length, width, length), color);
            GUI.matrix = before;
        }

        /// <summary>Which way a point is from where he looks: degrees clockwise from straight ahead, for <see cref="Arc"/>.</summary>
        public static float Bearing(Vector3 forward, Vector3 to)
        {
            float bearing = (Mathf.Atan2(to.x, to.z) - Mathf.Atan2(forward.x, forward.z)) * Mathf.Rad2Deg;
            return Mathf.Repeat(bearing + 180f, 360f) - 180f;
        }
    }
}
