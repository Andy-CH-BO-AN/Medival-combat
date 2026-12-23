using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// Shared IMGUI look for the menus: large words on a dark shade (<see cref="MenuList"/>), and the
    /// older panels and buttons.
    /// </summary>
    public static class MenuStyle
    {
        private static GUIStyle _title;
        private static GUIStyle _subtitle;
        private static GUIStyle _button;
        private static GUIStyle _selected;
        private static GUIStyle _text;
        private static Texture2D _panel;
        private static Texture2D _buttonNormal;
        private static Texture2D _buttonHover;
        private static Texture2D _buttonOn;

        public static readonly Color Gold = new Color(0.95f, 0.78f, 0.36f);

        private static GUIStyle _heading;
        private static GUIStyle _section;

        /// <summary>
        /// The menus are laid out for a window this high (and at least this wide); <see cref="Fit"/> scales
        /// them to the real one, so they are as easy to read on a Retina screen as in a small window.
        /// </summary>
        private const float DesignHeight = 1080f, DesignWidth = 1500f;

        public static float Scale => Mathf.Max(0.1f, Mathf.Min(Screen.height / DesignHeight, Screen.width / DesignWidth));
        /// <summary>The window's size in menu units.</summary>
        public static float Width => Screen.width / Scale;
        public static float Height => Screen.height / Scale;

        /// <summary>Call first in OnGUI: from here on, everything is drawn in menu units.</summary>
        public static void Fit() => GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));

        /// <summary>A screen point (pixels, y up, as cameras give it) in menu units, y down.</summary>
        public static Vector2 FromScreen(Vector3 point) => new Vector2(point.x, Screen.height - point.y) / Scale;

        /// <summary>The name of a panel.</summary>
        public static GUIStyle Heading { get { Ensure(); return _heading; } }
        /// <summary>The name of a group of buttons.</summary>
        public static GUIStyle Section { get { Ensure(); return _section; } }
        public static GUIStyle Title { get { Ensure(); return _title; } }
        public static GUIStyle Subtitle { get { Ensure(); return _subtitle; } }
        public static GUIStyle Button { get { Ensure(); return _button; } }
        public static GUIStyle Text { get { Ensure(); return _text; } }

        private static void Ensure()
        {
            if (_title == null || _panel == null)
            {
                _panel = Solid(new Color(0.1f, 0.08f, 0.06f, 0.965f));
                _buttonNormal = Solid(new Color(0.29f, 0.22f, 0.15f, 0.97f));
                _buttonHover = Solid(new Color(0.46f, 0.32f, 0.16f, 0.98f));
                _buttonOn = Solid(new Color(0.72f, 0.5f, 0.16f, 1f));

                _title = new GUIStyle(GUI.skin.label) { fontSize = 54, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _title.normal.textColor = Gold;
                _subtitle = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
                _subtitle.normal.textColor = new Color(0.9f, 0.86f, 0.78f);
                _text = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                _text.normal.textColor = new Color(0.85f, 0.82f, 0.75f);

                _heading = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
                _heading.normal.textColor = Gold;
                _section = new GUIStyle(_text) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };

                _button = new GUIStyle(GUI.skin.button) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _button.normal.background = _buttonNormal;
                _button.hover.background = _buttonHover;
                _button.active.background = _buttonOn;
                _button.focused.background = _buttonNormal;
                _button.normal.textColor = _button.focused.textColor = new Color(0.95f, 0.9f, 0.8f);
                _button.hover.textColor = _button.active.textColor = Color.white;

                _selected = new GUIStyle(_button) { fontSize = 18 };
                _selected.normal.background = _selected.focused.background = _buttonOn;
                _selected.normal.textColor = _selected.focused.textColor = Color.white;
            }
        }

        /// <summary>A smaller button that looks pressed when <paramref name="on"/>.</summary>
        public static bool Toggle(Rect rect, string label, bool on)
        {
            Ensure();
            GUIStyle style = on ? _selected : SmallButton;
            return GUI.Button(rect, label, style);
        }

        /// <summary>The button that goes on: large and gold.</summary>
        public static bool Go(Rect rect, string label)
        {
            Ensure();
            _go ??= new GUIStyle(_selected) { fontSize = 26 };
            return GUI.Button(rect, label, _go);
        }

        // ------------------------------------------------------------------ words without buttons

        /// <summary>What is picked out.</summary>
        public static readonly Color Blood = new Color(0.86f, 0.13f, 0.2f);
        /// <summary>Words.</summary>
        public static readonly Color Paper = new Color(0.98f, 0.94f, 0.86f);

        /// <summary>
        /// A heavy song-style face for the few large words. It is taken from the system (macOS has
        /// Songti), so no font file is in the project; where none of these is there, Unity uses its own.
        /// </summary>
        private static readonly string[] DisplayFonts = { "Songti TC", "Songti SC", "STSong", "Noto Serif CJK TC", "PMingLiU" };

        private static Font _display;
        private static GUIStyle _name;
        private static GUIStyle _row;
        private static GUIStyle _rowOn;
        private static GUIStyle _rowLabel;
        private static Texture2D _fade;

        /// <summary>The largest words: a title, the name of what you look at.</summary>
        public static GUIStyle Name { get { EnsureWords(); return _name; } }
        public static GUIStyle Row { get { EnsureWords(); return _row; } }
        public static GUIStyle RowOn { get { EnsureWords(); return _rowOn; } }
        public static GUIStyle RowLabel { get { EnsureWords(); return _rowLabel; } }

        private static void EnsureWords()
        {
            if (_name != null && _fade != null && _display != null)
            {
                return;
            }

            _display = Font.CreateDynamicFontFromOSFont(DisplayFonts, 64);
            _name = new GUIStyle(GUI.skin.label) { font = _display, fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow };
            _rowOn = new GUIStyle(_name) { fontSize = 38 };
            _row = new GUIStyle(GUI.skin.label) { fontSize = 27, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow };
            _rowLabel = new GUIStyle(_row) { fontSize = 24 };

            // Dark on the left, clear on the right.
            _fade = new Texture2D(64, 1, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 64; i++)
            {
                float t = 1f - i / 63f;
                _fade.SetPixel(i, 0, new Color(1f, 1f, 1f, t * t * (3f - 2f * t)));
            }

            _fade.Apply();
        }

        /// <summary>Words with a soft shadow, so they read on sand and sky alike.</summary>
        public static void Word(Rect rect, string text, GUIStyle style, float alpha = 1f) => Word(rect, text, style, Paper, alpha);

        public static void Word(Rect rect, string text, GUIStyle style, Color color, float alpha = 1f)
        {
            if (string.IsNullOrEmpty(text) || alpha <= 0f)
            {
                return;
            }

            style.normal.textColor = style.hover.textColor = new Color(0.06f, 0.01f, 0.02f, 0.75f * alpha);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);
            color.a = alpha;
            style.normal.textColor = style.hover.textColor = color; // under the mouse too
            GUI.Label(rect, text, style);
        }

        /// <summary>A plain rectangle.</summary>
        public static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        /// <summary>Shades the left of the screen, where the words stand, and leaves the rest to be seen.</summary>
        public static void ShadeLeft(float width, float alpha = 0.92f)
        {
            EnsureWords();
            Color previous = GUI.color;
            GUI.color = new Color(0.07f, 0.02f, 0.03f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, width * 0.55f, Height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(width * 0.55f, 0f, width * 0.45f, Height), _fade);
            GUI.color = previous;
        }

        private static GUIStyle _go;
        private static GUIStyle _small;
        private static GUIStyle SmallButton => _small ??= new GUIStyle(Button) { fontSize = 18 };

        /// <summary>Dims the whole screen (after <see cref="Fit"/>).</summary>
        public static void Shade(float alpha)
        {
            Ensure();
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Width, Height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        public static void Panel(Rect rect)
        {
            Ensure();
            GUI.DrawTexture(rect, _panel);
        }

        /// <summary>
        /// A plain texture that looks this colour on screen. With linear rendering the GUI brightens the
        /// texture's values twice on their way there, so they are darkened as often (in half floats, which
        /// keep such dark values apart).
        /// </summary>
        private static Texture2D Solid(Color color)
        {
            color = QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear.linear : color;
            var texture = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
