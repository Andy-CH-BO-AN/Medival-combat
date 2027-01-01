using System;
using MedievalCombat.App;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// What the senator has to say before they ride out, line by line in the lower part of the picture, and the oath that
    /// all of them swear after him. It goes on by itself; who has heard enough says so.
    /// </summary>
    internal sealed class SenatorsSpeech : MonoBehaviour
    {
        /// <summary>One line: who says it, for how long it stands there (s), and what goes with it.</summary>
        private readonly struct Line
        {
            public readonly string Who, Says;
            public readonly float Seconds;
            public readonly bool Cheered, Arms;

            public Line(string says, float seconds, bool cheered = false, bool arms = false, string who = Senator) => (Who, Says, Seconds, Cheered, Arms) = (who, says, seconds, cheered, arms);
        }

        private const string Senator = "元老", All = "三百騎";

        private static readonly Line[] Lines =
        {
            new Line("羅馬的兒子們！元老院……呃，元老院和人民，都看著你們。", 5.5f, cheered: true),
            new Line("我的祖父打過日耳曼人，我的父親也打過。我本來也要去，只是膝蓋不好。", 6f),
            new Line("五百個日耳曼人就在城外。他們沒有浴場，沒有葡萄酒，連柱子都沒有！", 6f, cheered: true),
            new Line("今天出征的是三百個人。夠不夠？元老院討論了三天，認為夠。", 5.5f),
            new Line("舉起你們的武器，跟著我說：", 3f),
            new Line("以羅馬之名：不退，不散，不丟下同伴！", 5f, cheered: true, arms: true, who: All),
            new Line("去吧！打贏了，凱旋門上刻你們的名字。字不大，但是會刻。", 6f, cheered: true),
        };

        /// <summary>E in the saddle counts when it is let go this soon: held, it gets him off (s).</summary>
        private const float TapSeconds = 0.38f;
        /// <summary>He clears his throat first (s), and a line comes and goes this fast (1/s).</summary>
        private const float Before = 1.6f, Fades = 3f;

        private Sendoff _people;
        private Action _arms;
        private InputAction _interact;
        private GUIStyle _name, _words, _skip;
        private int _at = -1;
        private float _since, _pressedAt = float.NegativeInfinity;

        public bool IsOver { get; private set; }

        /// <param name="arms">They raise their arms to the oath.</param>
        public void Begin(Sendoff people, Action arms)
        {
            (_people, _arms, _since) = (people, arms, Time.time);
            _interact = InputSystem.actions != null ? InputSystem.actions.FindActionMap("Player", throwIfNotFound: false)?.FindAction("Interact") : null;
        }

        /// <summary>He has said all he had to say, or nobody listens any more.</summary>
        public void Finish()
        {
            if (IsOver)
            {
                return;
            }

            IsOver = true;
            _people.Speaks = false;
            _people.CheersInTheArena = true; // they see them off
        }

        private void Update()
        {
            if (IsOver || GamePause.IsPaused)
            {
                return;
            }

            if (IsTapped())
            {
                Finish();
                return;
            }

            if (Time.time < _since + (_at < 0 ? Before : Lines[_at].Seconds))
            {
                return;
            }

            _since = Time.time;
            if (++_at >= Lines.Length)
            {
                Finish();
                return;
            }

            Line line = Lines[_at];
            _people.Speaks = line.Who == Senator;
            _people.CheersInTheArena = line.Cheered;
            if (line.Arms)
            {
                _arms();
            }
        }

        private bool IsTapped()
        {
            if (_interact == null)
            {
                return false;
            }

            if (_interact.WasPressedThisFrame())
            {
                _pressedAt = Time.time;
            }

            return _interact.WasReleasedThisFrame() && Time.time - _pressedAt < TapSeconds;
        }

        private void OnGUI()
        {
            if (IsOver || _at < 0 || GamePause.IsPaused || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            _name ??= new GUIStyle(MenuStyle.Row) { fontSize = 24, alignment = TextAnchor.MiddleCenter };
            _words ??= new GUIStyle(MenuStyle.Speech) { fontSize = 32, alignment = TextAnchor.UpperCenter };
            _skip ??= new GUIStyle(MenuStyle.Row) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            Line line = Lines[_at];
            float gone = Time.time - _since, alpha = Mathf.Clamp01(Mathf.Min(gone, line.Seconds - gone) * Fades);
            const float wide = 1000f;
            float left = (MenuStyle.Width - wide) * 0.5f, top = MenuStyle.Height - 220f;
            MenuStyle.Word(new Rect(left, top, wide, 32f), line.Who, _name, MenuStyle.Gold, alpha);
            MenuStyle.Word(new Rect(left, top + 38f, wide, 90f), $"「{line.Says}」", _words, alpha);
            MenuStyle.Word(new Rect(left, MenuStyle.Height - 60f, wide, 28f), (MenuInput.UsingPad ? "Y" : "E") + "　不聽了，出發", _skip, 0.6f);
        }
    }
}
