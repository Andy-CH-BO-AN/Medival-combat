using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>Shared IMGUI look for the menus: dark panel, large buttons, gold titles.</summary>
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

        public static GUIStyle Title { get { Ensure(); return _title; } }
        public static GUIStyle Subtitle { get { Ensure(); return _subtitle; } }
        public static GUIStyle Button { get { Ensure(); return _button; } }
        public static GUIStyle Text { get { Ensure(); return _text; } }

        private static void Ensure()
        {
            if (_title == null || _panel == null)
            {
                _panel = Solid(new Color(0.06f, 0.05f, 0.04f, 0.78f));
                _buttonNormal = Solid(new Color(0.22f, 0.16f, 0.1f, 0.95f));
                _buttonHover = Solid(new Color(0.42f, 0.28f, 0.12f, 0.98f));
                _buttonOn = Solid(new Color(0.62f, 0.42f, 0.14f, 1f));

                _title = new GUIStyle(GUI.skin.label) { fontSize = 54, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _title.normal.textColor = Gold;
                _subtitle = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
                _subtitle.normal.textColor = new Color(0.9f, 0.86f, 0.78f);
                _text = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = true };
                _text.normal.textColor = new Color(0.85f, 0.82f, 0.75f);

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

        private static GUIStyle _small;
        private static GUIStyle SmallButton => _small ??= new GUIStyle(Button) { fontSize = 18 };

        /// <summary>Dims the whole screen.</summary>
        public static void Shade(float alpha)
        {
            Ensure();
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        public static void Panel(Rect rect)
        {
            Ensure();
            GUI.DrawTexture(rect, _panel);
        }

        private static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
