using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// The few words of the arena: the name of what is looked at, standing over it, what E and F do
    /// with it, and in a corner the three keys that are always there.
    /// </summary>
    internal static class LobbyWords
    {
        private static GUIStyle _title;
        private static GUIStyle _small;
        private static GUIStyle _corner;

        private static void Ensure()
        {
            if (_title != null && _title.font == MenuStyle.Name.font) // the font is made anew on each Play
            {
                return;
            }

            _title = new GUIStyle(MenuStyle.Name) { fontSize = 46, alignment = TextAnchor.MiddleCenter };
            _small = new GUIStyle(MenuStyle.Row) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            _corner = new GUIStyle(MenuStyle.Row) { fontSize = 22 };
        }

        public static void Crosshair() =>
            MenuStyle.Fill(new Rect(MenuStyle.Width * 0.5f - 2f, MenuStyle.Height * 0.5f - 2f, 4f, 4f), new Color(1f, 1f, 1f, 0.75f));

        public static void Keys()
        {
            Ensure();
            string text = MenuInput.UsingPad ? "View 開打、找路　　Start 設定" : "Enter 開打　　Tab 開打、找路　　Esc 設定";
            MenuStyle.Word(new Rect(36f, MenuStyle.Height - 56f, 700f, 34f), text, _corner, 0.6f);
        }

        /// <summary>Over the thing itself, kept on the screen.</summary>
        public static void Name(Spot spot)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            Ensure();
            Vector3 screen = camera.WorldToScreenPoint(spot.Point + Vector3.up * spot.NameHeight);
            if (screen.z <= 0f)
            {
                return;
            }

            const float width = 760f, half = width * 0.5f;
            Vector2 at = MenuStyle.FromScreen(screen);
            float x = Mathf.Clamp(at.x, 260f, MenuStyle.Width - 260f);
            // Never over the crosshair, which is on the thing.
            SoldierCard? card = spot.Card;
            float bottom = Mathf.Clamp(at.y, card != null ? 170f + SoldierCard.Height : 170f, MenuStyle.Height * 0.5f - 30f);

            string keys = null;
            if (spot.MineVerb != null)
            {
                keys = (MenuInput.UsingPad ? "Y " : "E ") + spot.MineVerb;
            }

            if (spot.TheirVerb != null)
            {
                keys = (keys != null ? keys + "　　" : "") + (MenuInput.UsingPad ? "LB " : "F ") + spot.TheirVerb;
            }

            float y = bottom;
            if (keys != null)
            {
                y -= 34f;
                MenuStyle.Word(new Rect(x - half, y, width, 34f), keys, _small);
            }

            if (card is { } about)
            {
                y -= SoldierCard.Height;
                about.Draw(new Rect(x - 330f, y, 660f, SoldierCard.Height), _small, 0.9f);
            }

            if (!string.IsNullOrEmpty(spot.Trait))
            {
                y -= 32f;
                MenuStyle.Word(new Rect(x - half, y, width, 32f), spot.Trait, _small, 0.75f);
            }

            MenuStyle.Word(new Rect(x - half, y - 60f, width, 60f), spot.Title, _title);
        }
    }
}
