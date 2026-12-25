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
    /// is shut. Each stretch between two keys goes to the log as one line. (In a battle: FrameReadout.)
    /// </summary>
    public sealed class CityReadout : MonoBehaviour
    {
        private const float RefreshEvery = 0.5f;
        /// <summary>The first moments after a key are not counted, and a shorter stretch than this is not written down (s).</summary>
        private const float Settles = 1f, ShortestLine = 3f;
        /// <summary>It speaks of the last so many frames.</summary>
        private const int Shown = 600;

        private readonly Queue<float> _frames = new Queue<float>(Shown);
        private readonly List<float> _sorted = new List<float>(Shown);
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private Colosseum _colosseum;
        private double _main, _render, _gpu;
        private int _timed;
        private float _from, _nextText;
        private string _text = string.Empty;
        private GUIStyle _style;

        public bool IsOn { get; private set; }

        public void Watch(Colosseum colosseum) => _colosseum = colosseum;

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
                StartOver();
            }

            if (!IsOn)
            {
                return;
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

            _frames.Enqueue(Time.unscaledDeltaTime * 1000f);
            if (FrameTimingManager.GetLatestTimings(1, _timing) > 0)
            {
                _main += _timing[0].cpuMainThreadFrameTime;
                _render += _timing[0].cpuRenderThreadFrameTime;
                _gpu += _timing[0].gpuFrameTime;
                _timed++;
            }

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
            (_main, _render, _gpu, _timed) = (0.0, 0.0, 0.0, 0);
            _from = Time.unscaledTime + Settles;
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

        private string Text()
        {
            _sorted.Clear();
            _sorted.AddRange(_frames);
            _sorted.Sort();
            float sum = 0f;
            foreach (float frame in _sorted)
            {
                sum += frame;
            }

            float average = sum / Mathf.Max(1, _sorted.Count), slow = _sorted.Count > 0 ? _sorted[(_sorted.Count - 1) * 95 / 100] : 0f;
            string Each(double all) => (_timed > 0 ? all / _timed : 0.0).ToString("0.0");
            string place = "城還沒蓋好";
            RomanCityView view = _colosseum != null ? _colosseum.City : null;
            if (view != null && _colosseum.CityStands)
            {
                (int fine, int plain, int hidden) = view.Count();
                RomanStreetFolk folk = _colosseum.Folk;
                place = $"{(view.Outside ? "人在城裡" : "人在場內")}　場內{(view.ArenaMoves ? "更新" : "停")}　場外{(view.CityMoves ? "更新" : "停")}　"
                    + $"街區 細 {fine}／粗 {plain}／不畫 {hidden}　行人 {(view.CityMoves && folk != null ? folk.Drawn : 0)}／{(folk != null ? folk.Count : 0)}";
            }

            return $"每格 {average:0.0} ms（{1000f / Mathf.Max(average, 0.01f):0} fps）　95% {slow:0.0}\n"
                + $"主執行緒 {Each(_main)}　繪圖執行緒 {Each(_render)}　GPU {Each(_gpu)}\n"
                + place + "\n"
                + $"省效能 {(RomanCityView.Sparing ? "開" : "關")}（Fn+F4 切換）";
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
            MenuStyle.Fill(new Rect(20f, 90f, 860f, 128f), new Color(0f, 0f, 0f, 0.6f));
            GUI.Label(new Rect(32f, 96f, 840f, 120f), _text, _style);
        }
    }
}
