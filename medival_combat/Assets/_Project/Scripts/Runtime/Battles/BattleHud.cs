using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// How the battle stands: how many are left on each side (yours with a blue wedge, theirs with an
    /// orange diamond, so that it does not hang on the colour alone; with a little house beside its side, the
    /// civilians of the fortress), the countdown and the result. In the
    /// Body style the gong and the horns tell it (<see cref="FightSignals"/>), and the numbers show while Tab is held.
    /// </summary>
    public sealed class BattleHud : MonoBehaviour
    {
        /// <summary>Without words: how long the keys to watch others with are shown (s).</summary>
        private const float KeysSeconds = 8f;

        private BattleMatch _match;
        private float _watchingSince = float.PositiveInfinity;
        private Texture2D _wedge, _diamond, _house;
        private GUIStyle _big, _count, _small;

        private void Awake()
        {
            _match = GetComponent<BattleMatch>();
            _wedge = Shape((x, y) => y > 0.12f && Mathf.Abs(x - 0.5f) < (y - 0.12f) * 0.55f);
            _diamond = Shape((x, y) => Mathf.Abs(x - 0.5f) + Mathf.Abs(y - 0.5f) < 0.48f);
            _house = Shape((x, y) => y < 0.55f ? y > 0.08f && Mathf.Abs(x - 0.5f) < 0.3f : Mathf.Abs(x - 0.5f) < (0.95f - y) * 1.1f);
        }

        private void OnDestroy()
        {
            Destroy(_wedge);
            Destroy(_diamond);
            Destroy(_house);
        }

        /// <summary>White inside with a dark rim, to be tinted. (0, 0) is the lower left corner.</summary>
        private static Texture2D Shape(System.Func<float, float, bool> inside)
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < size; x++)
            {
                for (int y = 0; y < size; y++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    bool rim = !inside(0.5f + (u - 0.5f) * 1.35f, 0.5f + (v - 0.5f) * 1.35f);
                    texture.SetPixel(x, y, !inside(u, v) ? Color.clear : rim ? new Color(0f, 0f, 0f, 0.75f) : Color.white);
                }
            }

            texture.Apply();
            return texture;
        }

        // ------------------------------------------------------------------ drawing

        private void OnGUI()
        {
            if (GamePause.IsPaused)
            {
                return;
            }

            MenuStyle.Fit();
            _big ??= new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _count ??= new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _small ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            if (_match.ShowingResult)
            {
                DrawResult();
                return;
            }

            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            if (_match.Current == BattleMatch.State.DrawingUp)
            {
                Say("整隊中…", MenuStyle.Gold, _big, MenuStyle.Height * 0.28f, 80f);
                return;
            }

            bool words = CueSettings.Words;
            if (CueSettings.Style != CueStyle.Body || !SoundSettings.Enabled || AsksForCounts)
            {
                DrawCounts(words);
            }

            if (_match.Current == BattleMatch.State.Countdown && FightSignals.WritesCountdown)
            {
                Say(Mathf.CeilToInt(_match.CountdownRemaining).ToString(), MenuStyle.Gold, _big, MenuStyle.Height * 0.28f, 80f);
                if (words)
                {
                    Say(WhatToDo(), Color.white, _small, MenuStyle.Height * 0.28f + 84f, 30f);
                }
            }
            else if (words && _match.Current == BattleMatch.State.Fighting && _match.SinceState < 1f)
            {
                Say("開打！", new Color(1f, 0.85f, 0.4f, 1f - _match.SinceState), _big, MenuStyle.Height * 0.28f, 80f);
            }

            if (_match.Orders != null && _match.Orders.IsShown)
            {
                DrawOrders(_match.Orders);
            }

            MeleeCombatant watched = _match.Spectator.enabled ? _match.Spectator.Watched : null;
            if (watched != null)
            {
                _watchingSince = Mathf.Min(_watchingSince, Time.time);
                if (words)
                {
                    Say($"你倒下了，正在看 {watched.name}", Color.white, _small, MenuStyle.Height - 110f, 30f);
                }
                else if (Time.time > _watchingSince + KeysSeconds)
                {
                    return;
                }

                Say(MenuInput.UsingPad ? "LB、RB 換人" : "A、D 換人，滑鼠轉視角", new Color(1f, 1f, 1f, 0.75f), _small, MenuStyle.Height - 78f, 30f);
            }
        }

        /// <summary>He holds the key that shows how many are left, where only the horns tell it otherwise.</summary>
        public static bool AsksForCounts => MenuInput.ListHeld;

        private static void Say(string text, Color color, GUIStyle style, float top, float height)
        {
            style.normal.textColor = new Color(0f, 0f, 0f, color.a * 0.7f);
            GUI.Label(new Rect(2f, top + 2f, MenuStyle.Width, height), text, style);
            style.normal.textColor = color;
            GUI.Label(new Rect(0f, top, MenuStyle.Width, height), text, style);
        }

        private void DrawCounts(bool words)
        {
            float middle = MenuStyle.Width * 0.5f;
            bool civilians = _match.Civilians.Count > 0, ours = _match.GuardsCivilians;
            MenuStyle.Fill(new Rect(middle - (civilians && ours ? 380f : 190f), 20f, civilians ? 570f : 380f, 48f), new Color(0f, 0f, 0f, 0.5f));
            Side(_wedge, words ? "我方" : null, _match.Standing(true), AllegianceLight.Friend, middle - 180f);
            Side(_diamond, words ? "敵方" : null, _match.Standing(false), AllegianceLight.Enemy, middle + 10f);
            if (civilians)
            {
                Side(_house, words ? "平民" : null, _match.CiviliansStanding, ours ? AllegianceLight.Friend : AllegianceLight.Enemy, middle + (ours ? -370f : 200f));
            }
        }

        private void Side(Texture2D mark, string label, int count, Color color, float left)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(left, 33f, 22f, 22f), mark);
            GUI.color = previous;
            _small.normal.textColor = Color.white;
            if (label != null)
            {
                GUI.Label(new Rect(left + 26f, 20f, 60f, 48f), label, _small);
            }

            _count.normal.textColor = color;
            GUI.Label(new Rect(left + 86f, 20f, 84f, 48f), count.ToString(), _count);
        }

        /// <summary>Whom he talks to, what he can tell them, and what they were told last; and where they were sent.</summary>
        private void DrawOrders(PlayerOrders orders)
        {
            const float left = 60f, width = 330f, line = 38f;
            float top = MenuStyle.Height * 0.36f;
            MenuStyle.Fill(new Rect(left - 20f, top - 14f, width, 328f), new Color(0f, 0f, 0f, 0.5f));
            (int free, int busy) = orders.Count(orders.Selected);
            MenuStyle.Word(new Rect(left, top, width, 44f), $"{PlayerOrders.Name(orders.Selected)}　{free} 人", MenuStyle.Row, MenuStyle.Gold);
            float y = top + 48f;
            foreach (string what in new[] { "1　跟我走", "2　守準心指的地方", "3　進攻", orders.AreClosed ? "4　散開" : "4　結陣", orders.HoldsFire ? "5　放箭" : "5　停火", "Tab　換一群人" })
            {
                MenuStyle.Word(new Rect(left, y, width, line), what, MenuStyle.RowLabel, 0.9f);
                y += line;
            }

            string say = orders.Said.Length > 0 ? orders.Said : busy > 0 ? $"另有 {busy} 人有任務" : string.Empty;
            MenuStyle.Word(new Rect(left, y, width, line), say, MenuStyle.RowLabel, AllegianceLight.Friend);

            Camera view = Camera.main;
            if (orders.Marked == null || view == null)
            {
                return;
            }

            Vector3 at = view.WorldToScreenPoint(orders.Marked.Value + Vector3.up * 0.4f);
            if (at.z > 0f)
            {
                Vector2 middle = MenuStyle.FromScreen(at);
                Color previous = GUI.color;
                GUI.color = AllegianceLight.Friend;
                GUI.DrawTexture(new Rect(middle.x - 16f, middle.y - 32f, 32f, 32f), _wedge);
                GUI.color = previous;
            }
        }

        private string WhatToDo()
        {
            string tell = BattleSettings.Hardcore ? "看清楚再出手，" : "藍光是自己人，";
            return tell + (_match.Plan.IsSiege ? _match.GuardsCivilians ? "別讓敵人殺光城堡裡的平民" : "攻進城堡，一個平民都別留"
                : BattleSettings.Hardcore ? "打倒所有敵人" : "打倒所有發橘光的人");
        }

        private string AfterTheSiege()
        {
            bool saved = _match.Won == _match.GuardsCivilians;
            int civilians = _match.CiviliansStanding;
            string how = saved ? $"城堡守住了，{civilians} 個平民活了下來" : "城堡裡的平民一個都不剩";
            return _match.Won && _match.Player.IsDead ? "你倒下了，但" + how : how;
        }

        private void DrawResult()
        {
            if (_match.Settlement != null)
            {
                _match.Settlement.Draw();
                return;
            }

            const float left = 90f, width = 700f;
            MenuStyle.ShadeLeft(1150f);
            float y = MenuStyle.Height * 0.36f;
            MenuStyle.Word(new Rect(left + 22f, y - 146f, width, 80f), _match.Won ? "勝利" : "敗北", MenuStyle.Name, _match.Won ? MenuStyle.Gold : MenuStyle.Blood);
            string say = _match.Civilians.Count > 0 ? AfterTheSiege() : _match.Won
                ? _match.Player.IsDead ? $"你倒下了，但我方贏了，還有 {_match.Standing(true)} 人站著" : $"敵方全倒，我方還有 {_match.Standing(true)} 人站著"
                : $"我方全倒，敵方還有 {_match.Standing(false)} 人站著";
            MenuStyle.Word(new Rect(left + 24f, y - 62f, width, 34f), say, MenuStyle.Row, 0.8f);
            _match.Result?.Draw(left, y, width);
        }
    }
}
