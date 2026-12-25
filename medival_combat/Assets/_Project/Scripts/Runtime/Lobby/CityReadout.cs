using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Arena;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// For whoever looks into how smoothly the arena and its city run, not for players: F3 shows how long the
    /// frames take, F4 turns <see cref="RomanCityView.Sparing"/> off and on to compare; it is on again once this
    /// is shut. What it shows at a key goes to the log as one line. (In a battle: FrameReadout.) A drawn bow's closed-in
    /// view (<see cref="FarSight"/>) is counted by itself, and its last result stays on show: nobody holds a bow for long.
    /// </summary>
    public sealed class CityReadout : MonoBehaviour
    {
        private const float RefreshEvery = 0.5f;
        /// <summary>The first moments after a key are not counted, and a shorter stretch than this is not written down (s).</summary>
        private const float Settles = 1f, SettlesFar = 0.5f, ShortestLine = 3f;
        /// <summary>It speaks of the last so many frames, in the log too: stand still or walk on for ten seconds before F4.</summary>
        private const int Shown = 600;

        private readonly Queue<Frame> _frames = new Queue<Frame>(Shown);
        private readonly List<float> _sorted = new List<float>(Shown);
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private Colosseum _colosseum;
        private RomanMob _mob;
        private float _from, _nextText;
        private string _text = string.Empty, _lastFar;
        private bool _far;
        private GUIStyle _style;

        /// <summary>How long one frame took, and its two threads and the graphics card (ms; 0 where nobody can tell).</summary>
        private readonly struct Frame
        {
            public readonly float All, Main, Render, Gpu;

            public Frame(float all, float main, float render, float gpu) => (All, Main, Render, Gpu) = (all, main, render, gpu);
        }

        public bool IsOn { get; private set; }

        public void Watch(Colosseum colosseum, RomanMob mob) => (_colosseum, _mob) = (colosseum, mob);

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys != null && keys.f3Key.wasPressedThisFrame)
            {
                Show(!IsOn);
            }
            else if (IsOn && keys != null && keys.f4Key.wasPressedThisFrame)
            {
                WriteDown();
                RomanCityView.Sparing = !RomanCityView.Sparing;
                _lastFar = null; // it was measured the other way
                StartOver();
            }

            if (!IsOn)
            {
                return;
            }

            if (FarSight.IsOpen != _far)
            {
                WriteDown();
                if (_far && _frames.Count > 0)
                {
                    _lastFar = Average(out _);
                }

                _far = FarSight.IsOpen;
                StartOver();
            }

            FrameTimingManager.CaptureFrameTimings();
            if (GamePause.IsPaused || Time.unscaledTime < _from)
            {
                return;
            }

            if (_frames.Count == Shown)
            {
                _frames.Dequeue();
            }

            FrameTiming timing = FrameTimingManager.GetLatestTimings(1, _timing) > 0 ? _timing[0] : default;
            _frames.Enqueue(new Frame(Time.unscaledDeltaTime * 1000f, (float)timing.cpuMainThreadFrameTime, (float)timing.cpuRenderThreadFrameTime, (float)timing.gpuFrameTime));
            if (Time.unscaledTime >= _nextText)
            {
                _nextText = Time.unscaledTime + RefreshEvery;
                _text = Text();
            }
        }

        private void OnDestroy()
        {
            if (IsOn)
            {
                Show(false);
            }
        }

        private void Show(bool on)
        {
            IsOn = on;
            _lastFar = null;
            if (!on)
            {
                WriteDown();
                RomanCityView.Sparing = true;
            }

            StartOver();
        }

        private void StartOver()
        {
            _frames.Clear();
            _from = Time.unscaledTime + (_far ? SettlesFar : Settles);
            _nextText = _from + RefreshEvery;
            _text = "量測中…";
        }

        private void WriteDown()
        {
            if (_frames.Count > 0 && Time.unscaledTime >= _from + ShortestLine)
            {
                Debug.Log("City frame times: " + Text().Replace('\n', ' '));
            }
        }

        /// <summary>How long the counted frames took.</summary>
        private string Average(out float average)
        {
            _sorted.Clear();
            float all = 0f;
            foreach (Frame frame in _frames)
            {
                _sorted.Add(frame.All);
                all += frame.All;
            }

            _sorted.Sort();
            average = all / Mathf.Max(1, _sorted.Count);
            float slow = _sorted.Count > 0 ? _sorted[(_sorted.Count - 1) * 95 / 100] : 0f;
            return $"每格 {average:0.0} ms（{1000f / Mathf.Max(average, 0.01f):0} fps）　95% {slow:0.0}";
        }

        private string Text()
        {
            string all = Average(out float average);
            float main = 0f, render = 0f, gpu = 0f;
            int timed = 0; // the graphics card does not answer for every frame
            foreach (Frame frame in _frames)
            {
                (main, render, gpu) = (main + frame.Main, render + frame.Render, gpu + frame.Gpu);
                timed += frame.Gpu > 0f ? 1 : 0;
            }

            int count = Mathf.Max(1, _frames.Count);
            // From the first command to the last, and on a Mac the picture before may still be in its way: then it is longer than the frame.
            string card = timed > 0 ? $"{gpu / timed:0.0}{(gpu / timed > average ? "（含排隊，看每格）" : string.Empty)}" : "沒有數字";
            string place = "城還沒蓋好";
            RomanCityView view = _colosseum != null ? _colosseum.City : null;
            if (view != null && _colosseum.CityStands)
            {
                (int fine, int plain, int hidden) = view.Count();
                RomanStreetFolk folk = _colosseum.Folk;
                int whole = (view.CityMoves && folk != null ? folk.Whole : 0) + (_colosseum.NearPublic != null ? _colosseum.NearPublic.Folk.Whole : 0);
                place = $"{(view.Outside ? "人在城裡" : "人在場內")}　場內{(view.ArenaMoves ? "更新" : "停")}　場外{(view.CityMoves ? "更新" : "停")}　"
                    + $"街區 細 {fine}／粗 {plain}／不畫 {hidden}　行人 {(view.CityMoves && folk != null ? folk.Drawn : 0)}／{(folk != null ? folk.Count : 0)}　近看 {whole}"
                    + (_mob != null && _mob.IsRoused ? $"　追打 {_mob.Hunters}（能出手 {_mob.Fighters}）倒下 {_mob.Dead}" : string.Empty);
            }

            return $"{(_far ? "拉近中　" : string.Empty)}{all}\n"
                + $"主執行緒 {main / count:0.0}　繪圖執行緒 {render / count:0.0}　GPU {card}\n"
                + place + "\n"
                + $"省效能 {(RomanCityView.Sparing ? "開" : "關")}（Fn+F4 切換）"
                + (_lastFar != null ? "\n上次拉近　" + _lastFar : string.Empty);
        }

        private void OnGUI()
        {
            if (!IsOn || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.UpperLeft };
            _style.normal.textColor = Color.white;
            MenuStyle.Fill(new Rect(20f, 90f, 940f, _lastFar != null ? 212f : 176f), new Color(0f, 0f, 0f, 0.6f));
            GUI.Label(new Rect(32f, 98f, 920f, 200f), _text, _style);
        }
    }
}
