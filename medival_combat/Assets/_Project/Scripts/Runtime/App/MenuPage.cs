using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// A page where somebody speaks: his name or the matter, what he says, and the answers. The words
    /// break into lines inside the shade, and what is under them moves down; a long page starts higher,
    /// so that its answers stay in the window.
    /// </summary>
    public static class MenuPage
    {
        /// <summary>The shade behind it. The window is never narrower than this (<see cref="MenuStyle.Fit"/>).</summary>
        public const float Shade = 1500f;

        private const float Left = 90f, TextLeft = 114f, TextWidth = 820f, AnswersWidth = 760f;
        private const float TitleHeight = 96f, Between = 10f, Apart = 28f, Edge = 40f;

        /// <param name="says">What he says, a paragraph each.</param>
        /// <param name="small">One more thing, smaller and set apart; null: nothing.</param>
        public static void Draw(string title, string[] says, string small, MenuList answers)
        {
            float height = TitleHeight + Apart + answers.Height;
            foreach (string line in says)
            {
                height += MenuStyle.HeightOf(line, MenuStyle.Speech, TextWidth) + Between;
            }

            if (small != null)
            {
                height += Apart + MenuStyle.HeightOf(small, MenuStyle.Small, TextWidth);
            }

            float y = Mathf.Max(Edge, Mathf.Min(MenuStyle.Height * 0.24f, MenuStyle.Height - Edge - height));
            MenuStyle.ShadeLeft(Shade);
            MenuStyle.Word(new Rect(TextLeft - 2f, y, 900f, 80f), title, MenuStyle.Name);
            y += TitleHeight;
            foreach (string line in says)
            {
                y += MenuStyle.Paragraph(TextLeft, y, TextWidth, line, MenuStyle.Speech, 0.9f) + Between;
            }

            if (small != null)
            {
                y += Apart;
                y += MenuStyle.Paragraph(TextLeft, y, TextWidth, small, MenuStyle.Small, 0.65f);
            }

            answers.Draw(Left, y + Apart, AnswersWidth); // last: a click may turn the page
        }
    }
}
