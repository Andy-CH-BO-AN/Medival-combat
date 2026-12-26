using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using MedievalCombat.App;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// For whoever looks into how smoothly a battle runs, not for players: F3 shows how long the frames take and
    /// what the time goes to, F4 turns <see cref="Thrift"/> off and on to compare; it is on again once this is shut. Every stretch between two of
    /// these keys, or until the battle is decided, becomes a line in a file.
    /// </summary>
    public sealed class FrameReadout : MonoBehaviour
    {
        public const string FileName = "frame-times.csv";

        private const float RefreshEvery = 0.5f;
        /// <summary>The first moments after a key are not counted (s).</summary>
        private const float Settles = 1f;
        /// <summary>A stretch shorter than this is not worth a line (s).</summary>
        private const float ShortestLine = 3f;

        private static readonly string[] PartNames = { "思考", "走動", "姿勢", "武器", "坐騎", "身體", "對齊", "小隊", "痕跡", "物理", "Update", "動畫", "LateUpdate", "畫面" };

        private const string Heading = "time,field,mine,theirs,civilians,mine_left,theirs_left,thrift,frames,ms,ms_p95,ms_p99,main_ms,render_ms,gpu_ms,"
            + "thoughts_ms,steps_ms,poses_ms,weapons_ms,mounts_ms,bodies_ms,syncs_ms,squads_ms,marks_ms,physics_ms,update_ms,animation_ms,late_ms,draw_ms,physics_steps,spared,seldom,hidden,stuck";

        /// <summary>What is on show speaks of so many frames, the line in the file of all.</summary>
        private const int Shown = 600;

        private readonly List<float> _frames = new List<float>(20000), _sorted = new List<float>(20000);
        private readonly float[] _parts = new float[FrameCosts.Parts], _sums = new float[FrameCosts.Parts];
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private Func<Heads> _count;
        private Thrift _thrift;
        private double _main, _render, _gpu;
        private int _timed, _steps;
        private int _counted, _spared, _seldom, _hidden;
        private float _from, _nextText;
        private string _text = string.Empty;
        private GUIStyle _style;

        /// <summary>Counting, and on show.</summary>
        public bool IsOn { get; private set; }
        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>Who is about: men on both sides and civilians, all there were and those who stand.</summary>
        public struct Heads
        {
            public string Place;
            public int Mine, Theirs, Civilians, MineLeft, TheirsLeft, CiviliansLeft;
            public bool Over;
            /// <summary>Squads who have made no headway for a while though they are to go somewhere.</summary>
            public int Stuck;
        }

        public void Watch(BattleMatch match, Thrift thrift) => Watch(() => new Heads
        {
            Place = match.Plan.Field.ToString(), Mine = match.Plan.Men(true), Theirs = match.Plan.Men(false), Civilians = match.Civilians.Count,
            MineLeft = match.Standing(true), TheirsLeft = match.Standing(false), CiviliansLeft = match.CiviliansStanding, Over = match.Current == BattleMatch.State.Over,
        }, thrift);

        public void Watch(Func<Heads> count, Thrift thrift) => (_count, _thrift) = (count, thrift);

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
                Thrift.On = !Thrift.On;
                StartOver();
            }

            if (!IsOn)
            {
                return;
            }

            if (_count().Over)
            {
                Show(false);
                return;
            }

            for (int i = 0; i < _parts.Length; i++)
            {
                _parts[i] = FrameCosts.Take((FrameCosts.Part)i); // of the frame before this one
            }

            int steps = FrameCosts.TakeSteps();
            FrameTimingManager.CaptureFrameTimings();
            if (GamePause.IsPaused || Time.unscaledTime < _from)
            {
                return;
            }

            _frames.Add(Time.unscaledDeltaTime * 1000f);
            _steps += steps;
            for (int i = 0; i < _parts.Length; i++)
            {
                _sums[i] += _parts[i];
            }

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
                (int spared, int seldom, int hidden) = _thrift.Count();
                (_counted, _spared, _seldom, _hidden) = (_counted + 1, _spared + spared, _seldom + seldom, _hidden + hidden);
                _text = Text(spared, seldom, hidden);
            }
        }

        private void Show(bool on)
        {
            IsOn = FrameCosts.On = on;
            FrameLoop.Watch(on);
            if (!on)
            {
                WriteDown();
                Thrift.On = true;
            }

            StartOver();
        }

        private void StartOver()
        {
            _frames.Clear();
            Array.Clear(_sums, 0, _sums.Length);
            (_main, _render, _gpu, _timed, _steps) = (0.0, 0.0, 0.0, 0, 0);
            (_counted, _spared, _seldom, _hidden) = (0, 0, 0, 0);
            _from = Time.unscaledTime + Settles;
            _nextText = _from + RefreshEvery;
            _text = "量測中…";
        }

        private void OnDestroy()
        {
            if (IsOn)
            {
                FrameCosts.On = false;
                FrameLoop.Watch(false);
                WriteDown();
                Thrift.On = true;
            }
        }

        // ------------------------------------------------------------------ what it comes to

        /// <summary>The average, and what 95 and 99 of a hundred frames do not go over (ms).</summary>
        private (float average, float p95, float p99) OfTheLast(int count)
        {
            _sorted.Clear();
            float sum = 0f;
            for (int i = Mathf.Max(0, _frames.Count - count); i < _frames.Count; i++)
            {
                _sorted.Add(_frames[i]);
                sum += _frames[i];
            }

            if (_sorted.Count == 0)
            {
                return default;
            }

            _sorted.Sort();
            float At(float share) => _sorted[Mathf.Clamp(Mathf.CeilToInt(share * _sorted.Count) - 1, 0, _sorted.Count - 1)];
            return (sum / _sorted.Count, At(0.95f), At(0.99f));
        }

        private float Each(double sum, int count) => count > 0 ? (float)(sum / count) : 0f;

        private string Text(int spared, int seldom, int hidden)
        {
            (float average, float p95, float p99) = OfTheLast(Shown);
            string parts = string.Empty;
            for (int i = 0; i < _sums.Length; i++)
            {
                parts += (i == (int)FrameCosts.Part.Physics || i == (int)FrameCosts.Part.Bodies ? "\n" : string.Empty) + $"{PartNames[i]} {Each(_sums[i], _frames.Count):0.0}　";
            }

            Heads heads = _count();
            return $"每格 {average:0.0} ms（{1000f / Mathf.Max(average, 0.01f):0} fps）　95% {p95:0.0}　99% {p99:0.0}\n"
                + $"主執行緒 {Each(_main, _timed):0.0}　繪圖執行緒 {Each(_render, _timed):0.0}　GPU {Each(_gpu, _timed):0.0}\n"
                + parts + $"物理每格 {Each(_steps, _frames.Count):0.0} 次\n"
                + $"站著 {heads.MineLeft}／{heads.TheirsLeft}／平民 {heads.CiviliansLeft}　少擺姿勢 {spared} 人、少算 {seldom} 人，其中牆後 {hidden} 人　卡住 {heads.Stuck} 隊（{(Thrift.On ? "開" : "關")}，Fn+F4 切換）";
        }

        /// <summary>One line for this stretch, under a heading when the file is new.</summary>
        private void WriteDown()
        {
            if (_frames.Count == 0 || Time.unscaledTime < _from + ShortestLine)
            {
                return;
            }

            (float average, float p95, float p99) = OfTheLast(int.MaxValue);
            Heads heads = _count();
            string Number(float n) => n.ToString("0.00", CultureInfo.InvariantCulture);
            var cells = new List<string>
            {
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), heads.Place,
                heads.Mine.ToString(), heads.Theirs.ToString(), heads.Civilians.ToString(),
                heads.MineLeft.ToString(), heads.TheirsLeft.ToString(), Thrift.On ? "on" : "off", _frames.Count.ToString(),
                Number(average), Number(p95), Number(p99), Number(Each(_main, _timed)), Number(Each(_render, _timed)), Number(Each(_gpu, _timed)),
            };
            foreach (float sum in _sums)
            {
                cells.Add(Number(Each(sum, _frames.Count)));
            }

            cells.Add(Number(Each(_steps, _frames.Count)));
            cells.Add(Number(Each(_spared, _counted)));
            cells.Add(Number(Each(_seldom, _counted)));
            cells.Add(Number(Each(_hidden, _counted)));
            cells.Add(heads.Stuck.ToString());
            string line = string.Join(",", cells);
            try
            {
                if (!HasHeading())
                {
                    File.AppendAllText(FilePath, Heading + "\n");
                }

                File.AppendAllText(FilePath, line + "\n");
                Debug.Log($"Frame times written to {FilePath}: {line}");
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"Frame times not written: {problem.Message} ({line})");
            }
        }

        /// <summary>The last heading in the file is this one; one from an older build has fewer columns.</summary>
        private static bool HasHeading()
        {
            string last = null;
            if (File.Exists(FilePath))
            {
                foreach (string line in File.ReadLines(FilePath))
                {
                    last = line.StartsWith("time,", StringComparison.Ordinal) ? line : last;
                }
            }

            return last == Heading;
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
            MenuStyle.Fill(new Rect(20f, 90f, 860f, 188f), new Color(0f, 0f, 0f, 0.6f));
            GUI.Label(new Rect(32f, 96f, 840f, 180f), _text, _style);
        }
    }
}
