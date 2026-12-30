using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>The half that draws the list and takes the mouse. What the keys do is in MenuList.cs, tested without Unity (rules-tests).</summary>
    public sealed partial class MenuList
    {
        private const float ApartHeight = 26f, LabelWidth = 190f, ValueWidth = 330f;

        private Vector2 _mouse;
        private int _drawnAt = -10;

        /// <summary>How tall a row is; less for a long list, so that all of it is on the screen.</summary>
        public float RowHeight { get; set; } = 54f;

        public float Height
        {
            get
            {
                float height = (_rows.Count + Columns - 1) / Columns * RowHeight;
                foreach (MenuRow row in _rows)
                {
                    height += Columns == 1 && row.Apart ? ApartHeight : 0f;
                }

                return height;
            }
        }

        /// <summary>
        /// Draws the list with its top left corner here (menu units, after <see cref="MenuStyle.Fit"/>)
        /// and takes the mouse: what it moves over is picked out, a click is Enter, and on a choice a
        /// click on its left arrow, or a right click, goes back one.
        /// </summary>
        public void Draw(float x, float y, float width)
        {
            Event e = Event.current;
            bool moved = false;
            if (e.type == EventType.Repaint)
            {
                // Just opened, a mouse lying still under it picks nothing out.
                bool open = Time.frameCount - _drawnAt <= 1;
                _drawnAt = Time.frameCount;
                moved = open && (e.mousePosition - _mouse).sqrMagnitude > 1f;
                if (moved || !open)
                {
                    _mouse = e.mousePosition; // slow movement adds up until it counts
                }
            }

            float cell = width / Columns;
            float top = y;
            for (int i = 0; i < _rows.Count; i++)
            {
                MenuRow row = _rows[i];
                if (Columns == 1)
                {
                    top += row.Apart ? ApartHeight : 0f;
                }

                var rect = new Rect(x + i % Columns * cell, Columns == 1 ? top : y + i / Columns * RowHeight, cell, RowHeight);
                if (moved && rect.Contains(e.mousePosition))
                {
                    Selected = i;
                }

                if (e.type == EventType.MouseDown && rect.Contains(e.mousePosition))
                {
                    Selected = i;
                    e.Use();
                    Click(row, rect, e.mousePosition, e.button);
                    return; // it may have changed the page
                }

                if (e.type == EventType.Repaint)
                {
                    DrawRow(row, rect, i == Selected);
                }

                top += RowHeight;
            }
        }

        private void Click(MenuRow row, Rect rect, Vector2 at, int button)
        {
            float value = ValueLeft(row, rect);
            if (row.Step != null && (button == 1 || (at.x >= value && at.x < value + 40f)))
            {
                row.Step(-1);
            }
            else if (row.Step != null && row.Go != null && at.x >= value + ValueWidth - 40f && at.x < value + ValueWidth)
            {
                row.Step(1);
            }
            else if (button == 0)
            {
                Confirm();
            }
        }

        private static float ValueLeft(MenuRow row, Rect rect) => rect.x + 22f + (row.Label.Length > 0 ? LabelWidth : 0f);

        private static void DrawRow(MenuRow row, Rect rect, bool on)
        {
            if (on)
            {
                MenuStyle.Fill(new Rect(rect.x, rect.y + 9f, 5f, rect.height - 18f), MenuStyle.Blood);
            }

            float x = rect.x + 22f;
            if (row.Label.Length > 0)
            {
                MenuStyle.Word(new Rect(x, rect.y, LabelWidth, rect.height), row.Label, MenuStyle.RowLabel, on ? 0.95f : 0.6f);
                x += LabelWidth;
            }

            var value = new Rect(x, rect.y, rect.xMax - x, rect.height);
            if (row.Step != null)
            {
                if (on)
                {
                    MenuStyle.Word(new Rect(x, rect.y, 30f, rect.height), "◀", MenuStyle.RowLabel, 0.9f);
                    MenuStyle.Word(new Rect(x + ValueWidth - 30f, rect.y, 30f, rect.height), "▶", MenuStyle.RowLabel, 0.9f);
                }

                value = new Rect(x + 40f, rect.y, ValueWidth - 74f, rect.height);
            }

            MenuStyle.Word(value, row.Value(), on ? MenuStyle.RowOn : MenuStyle.Row, on ? 1f : 0.78f);
        }
    }
}
