using System;
using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// One line of a <see cref="MenuList"/>: something to do (<see cref="Do"/>), something to
    /// choose from left to right (<see cref="Choose"/>), or a switch (<see cref="Switch"/>).
    /// </summary>
    public sealed class MenuRow
    {
        /// <summary>What it is, dim in front of the value; empty when the value says it all.</summary>
        public string Label { get; private set; }
        /// <summary>What it is set to, or what it does.</summary>
        public Func<string> Value { get; private set; }
        /// <summary>Takes the next (+1) or previous (−1) choice; null when there is nothing to choose.</summary>
        public Action<int> Step { get; private set; }
        /// <summary>What Enter does; null: the next choice.</summary>
        public Action Go { get; private set; }
        /// <summary>A held direction does not run on through the choices: each one costs something to show.</summary>
        public bool OneAtATime { get; private set; }
        /// <summary>Extra room above it, to set groups apart.</summary>
        public bool Apart { get; private set; }

        /// <summary>Enter does it.</summary>
        public static MenuRow Do(string text, Action go, bool apart = false) =>
            new MenuRow { Label = string.Empty, Value = () => text, Go = go, Apart = apart };

        /// <summary>Left and right change it; Enter does <paramref name="go"/>, or takes the next one.</summary>
        public static MenuRow Choose(string label, Func<string> value, Action<int> step, Action go = null, bool apart = false, bool oneAtATime = false) =>
            new MenuRow { Label = label, Value = value, Step = step, Go = go, Apart = apart, OneAtATime = oneAtATime };

        /// <summary>Right is on and left is off; Enter or a click changes it.</summary>
        public static MenuRow Switch(string label, Func<bool> get, Action<bool> set, bool apart = false) =>
            new MenuRow { Label = label, Value = () => get() ? "開" : "關", Step = way => set(way > 0), Go = () => set(!get()), Apart = apart };
    }

    /// <summary>
    /// A menu without buttons: a column of large words, one of them picked out, moved through with
    /// the keyboard, a gamepad or the mouse. With <see cref="Columns"/> above 1 it is a grid of
    /// words, for a long list seen all at once.
    /// </summary>
    public sealed class MenuList
    {
        private const float ApartHeight = 26f, LabelWidth = 190f, ValueWidth = 330f;

        private readonly List<MenuRow> _rows = new List<MenuRow>();
        private Vector2 _mouse;
        private int _drawnAt = -10;

        public MenuList(int columns = 1) => Columns = Mathf.Max(1, columns);

        public int Columns { get; }
        public IReadOnlyList<MenuRow> Rows => _rows;
        /// <summary>The place of the word picked out.</summary>
        public int Selected { get; private set; }

        public MenuList Add(MenuRow row)
        {
            _rows.Add(row);
            return this;
        }

        public void Select(int index)
        {
            if (_rows.Count > 0)
            {
                Selected = Mathf.Clamp(index, 0, _rows.Count - 1);
            }
        }

        // ------------------------------------------------------------------ doing

        /// <summary>Acts on this frame's keys (not on Back, which is the page's own).</summary>
        public void Handle(MenuInput input)
        {
            bool runsOn = input.IsRepeat && input.Step.y == 0 && Columns == 1 && _rows.Count > 0 && _rows[Selected].OneAtATime;
            if (input.Step != Vector2Int.zero && !runsOn)
            {
                Move(input.Step);
            }

            if (input.Confirm)
            {
                Confirm();
            }
        }

        /// <summary>
        /// Up and down pick another row, round the ends; left and right change the choice of the
        /// row, or in a grid go along it.
        /// </summary>
        public void Move(Vector2Int way)
        {
            if (_rows.Count == 0)
            {
                return;
            }

            if (Columns == 1 && way.y == 0)
            {
                _rows[Selected].Step?.Invoke(way.x);
                return;
            }

            if (way.y == 0)
            {
                Selected = Wrap(Selected + way.x, _rows.Count);
                return;
            }

            int to = Selected + way.y * Columns;
            if (to >= 0 && to < _rows.Count)
            {
                Selected = to;
                return;
            }

            // Round to the other end of the same column; the last line may be short of it.
            int column = Selected % Columns;
            int lastLine = (_rows.Count - 1) / Columns;
            int line = way.y > 0 ? (Selected / Columns < lastLine ? lastLine : 0) : lastLine;
            Selected = Mathf.Min(line * Columns + column, _rows.Count - 1);
        }

        /// <summary>Enter on the row picked out.</summary>
        public void Confirm()
        {
            if (_rows.Count == 0)
            {
                return;
            }

            MenuRow row = _rows[Selected];
            if (row.Go != null)
            {
                row.Go();
            }
            else
            {
                row.Step?.Invoke(1);
            }
        }

        private static int Wrap(int i, int count) => (i % count + count) % count;

        // ------------------------------------------------------------------ drawing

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
