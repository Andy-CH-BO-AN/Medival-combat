using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>Shows the player where to go, in the middle of what he sees.</summary>
    internal static class Waymark
    {
        /// <summary>Over the place itself; at the edge of the picture when it is not in it. To be drawn in menu units.</summary>
        public static void Draw(Vector3 goal, Vector3 from, GUIStyle line)
        {
            Camera eyes = Camera.main;
            if (eyes == null)
            {
                return;
            }

            Vector3 seen = eyes.WorldToScreenPoint(goal + Vector3.up * 2.6f);
            Vector2 at = MenuStyle.FromScreen(seen);
            if (seen.z < 0f)
            {
                at = new Vector2(at.x < MenuStyle.Width * 0.5f ? MenuStyle.Width : 0f, MenuStyle.Height * 0.5f); // behind him: turn this way
            }

            at.x = Mathf.Clamp(at.x, 90f, MenuStyle.Width - 90f);
            at.y = Mathf.Clamp(at.y, 110f, MenuStyle.Height - 140f);
            Vector3 way = goal - from;
            float far = new Vector2(way.x, way.z).magnitude;
            MenuStyle.Word(new Rect(at.x - 100f, at.y - 34f, 200f, 32f), "◆", line, MenuStyle.Gold);
            MenuStyle.Word(new Rect(at.x - 100f, at.y - 6f, 200f, 32f), $"{far:0} m", line, 0.85f);
        }
    }
}
