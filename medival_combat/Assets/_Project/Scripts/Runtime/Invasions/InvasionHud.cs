using System.Linq;
using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// Nothing is written while they fight. A line tells what is coming when the horn is blown, and when he has fallen
    /// how long it takes until he is back, or for a moment how he may look on; how it stands is shown for as long as Tab is held.
    /// </summary>
    public sealed class InvasionHud : MonoBehaviour
    {
        private const float TellSeconds = 7f, FadeSeconds = 1.2f, LooksOnSeconds = 10f;

        private Invasion _invasion;
        private GUIStyle _line;

        private void Awake() => _invasion = GetComponent<Invasion>();

        /// <summary>Minutes and seconds.</summary>
        public static string Clock(float seconds)
        {
            int whole = Mathf.FloorToInt(Mathf.Max(0f, seconds));
            return $"{whole / 60} 分 {whole % 60:00} 秒";
        }

        private void OnGUI()
        {
            if (GamePause.IsPaused || Event.current.type != EventType.Repaint || _invasion.Current == Invasion.State.Over)
            {
                return;
            }

            MenuStyle.Fit();
            _line ??= new GUIStyle(MenuStyle.Row) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            if (_invasion.Current == Invasion.State.DrawingUp)
            {
                MenuStyle.Fill(new Rect(0f, 0f, MenuStyle.Width, MenuStyle.Height), Color.black);
                Say("城外揚起了塵土……", MenuStyle.Height * 0.5f, 0.8f);
                return;
            }

            if (_invasion.Player.IsDead && (_invasion.IsAwaited || _invasion.SinceHeFell < LooksOnSeconds || MenuInput.ListHeld))
            {
                string others = !_invasion.IsWatching ? string.Empty : MenuInput.UsingPad ? "　　肩鍵換人看" : "　　A、D 換人看";
                string back = _invasion.IsAwaited ? $"，{Mathf.CeilToInt(_invasion.ReturnsIn)} 秒後從競技場再出來" : string.Empty;
                Say("你倒下了" + back + others, MenuStyle.Height - 80f, 0.7f);
            }

            float since = _invasion.SinceState;
            if (_invasion.Current == Invasion.State.Horn && since < TellSeconds && !MenuInput.ListHeld)
            {
                float alpha = Mathf.Clamp01((TellSeconds - since) / FadeSeconds);
                Say($"號角響了，日耳曼人快到了。守住{_invasion.Plan.Post.Name}", 56f, alpha * 0.95f);
                Say(MenuInput.UsingPad ? "按住 View 看元老" : "按住 Tab 看小隊的命令和元老", 100f, alpha * 0.8f);
            }
            else if (MenuInput.ListHeld)
            {
                Say(_invasion.Current == Invasion.State.Horn ? $"還有 {Mathf.CeilToInt(_invasion.Plan.Warning - since)} 秒" : $"撐了 {Clock(_invasion.Held)}", 56f, 0.95f);
                Say("元老　" + string.Join("　", _invasion.Senators.Refuges.Select(r => $"{r.Name} {r.Left}")) + (_invasion.Senators.Led > 0 ? $"　跟著你 {_invasion.Senators.Led}" : string.Empty), 100f, 0.8f);
                string lost = string.Join("　", _invasion.Garrison.Places.Where(p => p.Lost).Select(p => p.Name));
                if (lost.Length > 0)
                {
                    Say("失守　" + lost, 140f, 0.8f);
                }
            }
        }

        private void Say(string what, float top, float alpha) => MenuStyle.Word(new Rect(0f, top, MenuStyle.Width, 40f), what, _line, alpha);
    }
}
