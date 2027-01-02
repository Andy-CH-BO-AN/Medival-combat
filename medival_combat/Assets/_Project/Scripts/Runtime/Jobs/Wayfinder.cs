using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Tells a stranger the way: he asks for somebody on the page behind Tab, and glowing footprints lead there
    /// over the ground, round whatever stands in between (<see cref="Trail"/>, <see cref="NavGround"/>). Until he
    /// has found that page it tells him of the key.
    /// </summary>
    public sealed class Wayfinder : MonoBehaviour
    {
        /// <summary>Somebody to go to. <see cref="At"/>: where one stands before him; null when he is not to be had any more.</summary>
        public sealed class Goal
        {
            public string What, Name;
            public Func<Vector3?> At;
            /// <summary>Comes after the others on the page.</summary>
            public bool Last;
        }

        private const string KnownKey = "MedievalCombat.AskedTheWay";
        /// <summary>He is there; he has left the way; whom he is looking for has gone elsewhere (m).</summary>
        private const float There = 3f, Strayed = 4.5f, Moved = 2.5f;
        /// <summary>How often a way is looked for at most, and how long one who knows the key is told of it again (s).</summary>
        private const float LooksEvery = 0.7f, Reminds = 10f;

        private static string _goOn; // the name of whom he was led to when the scene was loaded anew

        private string _awaited; // whom he is to be led to as soon as that one can be asked for

        private readonly List<Goal> _goals = new List<Goal>();
        private readonly List<Vector3> _way = new List<Vector3>();
        private Func<MeleeCombatant> _player;
        private Trail _trail;
        private Vector3 _end;
        private bool _laid, _learning;
        private float _nextLook, _since;
        private NavGround _own;
        private GUIStyle _style;

        /// <summary>To whom he is being led; null: to nobody.</summary>
        public Goal Leading { get; private set; }
        /// <summary>He wants to go to somebody who is not there yet.</summary>
        public bool IsAwaiting => _awaited != null;
        /// <summary>Where the footprints lie, the first one nearest to where he was.</summary>
        public IReadOnlyList<Vector3> Steps => _trail != null ? _trail.Steps : Array.Empty<Vector3>();
        /// <summary>Somebody can be asked for.</summary>
        public bool HasGoals => _goals.Count > 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => _goOn = null;

        /// <summary>Tells of the key once more, as if he had never used it.</summary>
        public static void Forget() => PlayerPrefs.DeleteKey(KnownKey);

        /// <param name="player">The player as he is now: he may change his body.</param>
        public void Begin(Func<MeleeCombatant> player)
        {
            _player = player;
            _trail = new GameObject("Trail").AddComponent<Trail>(); // under nothing: what the arena hides must not hide it
        }

        /// <summary>For a place where nobody else has worked out the ground: does it, in the background.</summary>
        public void Learn(Bounds bounds) => StartCoroutine(LearnTheGround(bounds));

        private IEnumerator LearnTheGround(Bounds bounds)
        {
            _learning = true;
            yield return NavGround.Prepare(bounds);
            _learning = false;
            _own = NavGround.Current;
        }

        private void OnEnable() => _since = Time.time;

        private void OnDisable()
        {
            if (_trail != null)
            {
                Stop();
                _trail.Hide();
            }
        }

        private void OnDestroy()
        {
            if (_trail != null)
            {
                Destroy(_trail.gameObject);
            }

            if (_learning || (_own != null && NavGround.Current == _own))
            {
                NavGround.Clear();
            }
        }

        // ------------------------------------------------------------------ whom to ask for

        public void Add(Giver.Person person, Transform man, Func<bool> listens) => Add(new Goal
        {
            What = person.Id == JobBook.Drill ? "新兵訓練" : "接任務", Name = person.Name,
            At = () => man != null && listens() ? man.position + man.forward * 1.4f : (Vector3?)null,
        });

        /// <param name="stand">As it was put up; null, and there is no such goal, when there was no room.</param>
        public void Add(Shop shop, Transform stand)
        {
            if (stand != null)
            {
                Add(new Goal
                {
                    What = shop.Kind switch { Goods.Soldier => "雇人", Goods.Mount => "買坐騎", Goods.Food => "買吃的", _ => "買武器" }, Name = shop.Name,
                    At = () => stand != null ? stand.TransformPoint(shop.Front) : (Vector3?)null,
                });
            }
        }

        public void Add(Goal goal)
        {
            _goals.Add(goal);
            if (goal.Name == _goOn || goal.Name == _awaited)
            {
                Lead(goal);
            }
        }

        /// <summary>The scene is about to be loaded anew, with him in it: then he is led on.</summary>
        public void GoOnAfterwards() => _goOn = Leading?.Name;

        public void Lead(Goal goal)
        {
            _goOn = _awaited = null;
            Leading = goal;
            _laid = false;
            _nextLook = 0f;
        }

        /// <summary>To whoever is called this; if there is no such one yet, as soon as there is, unless he thinks better of it.</summary>
        public void Lead(string name)
        {
            Goal goal = _goals.Find(one => one.Name == name);
            if (goal != null)
            {
                Lead(goal);
                return;
            }

            Stop();
            _awaited = name;
        }

        public void Stop()
        {
            Leading = null;
            _awaited = null;
        }

        /// <summary>He has just come: he is told of the key for a while.</summary>
        public void Remind() => _since = Time.time;

        /// <summary>The page behind Tab: everybody there is, and how far off.</summary>
        /// <param name="more">What else there is on that page.</param>
        public void Ask(Giver.Page show, Action close, params MenuRow[] more) => Ask(show, close, null, more);

        /// <param name="also">One more thing to say about it, or null.</param>
        public void Ask(Giver.Page show, Action close, string also, params MenuRow[] more)
        {
            PlayerPrefs.SetInt(KnownKey, 1);
            _since = float.NegativeInfinity;
            var answers = new MenuList { RowHeight = 50f };
            Vector3 here = Here(_player());
            foreach (Goal goal in _goals.OrderBy(one => one.Last))
            {
                Goal one = goal;
                Vector3? at = goal.At();
                if (at == null)
                {
                    continue; // dead, or he no longer speaks to him
                }

                string far = goal == Leading ? "正在帶路" : $"{Flat(at.Value - here).magnitude:0} 公尺";
                answers.Add(MenuRow.Do($"{goal.What}　{goal.Name}　{far}", () =>
                {
                    Lead(one);
                    close();
                }));
            }

            if (Leading != null || IsAwaiting)
            {
                answers.Add(MenuRow.Do("不用帶路了", () =>
                {
                    Stop();
                    close();
                }));
            }

            foreach (MenuRow row in more)
            {
                answers.Add(row);
            }

            const string follow = "選一個，地上會浮現發光的腳印，跟著走就到。";
            show("要去哪裡？", also == null ? new[] { follow } : new[] { follow, also }, answers.Add(MenuRow.Do("先不用", close)));
        }

        // ------------------------------------------------------------------ every frame

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Where he stands, or his mount for him.</summary>
        private static Vector3 Here(MeleeCombatant player) => player.Ride != null ? player.Ride.transform.position : player.transform.position;

        private void Update()
        {
            MeleeCombatant player = _player?.Invoke();
            if (player == null)
            {
                return;
            }

            Vector3 here = Here(player);
            Vector3? goal = Leading?.At();
            if (Leading != null && (goal == null || (Flat(goal.Value - here).sqrMagnitude < There * There && Mathf.Abs(goal.Value.y - here.y) < 2.5f)))
            {
                Stop(); // he is there, or nobody is
                goal = null;
            }

            if (goal != null)
            {
                bool lost = !_laid || _trail.Follow(here) > Strayed || (goal.Value - _end).sqrMagnitude > Moved * Moved;
                if (lost && Time.time >= _nextLook && !player.IsDead)
                {
                    _laid = false; // the old one goes out first
                    if (!_trail.IsSeen)
                    {
                        _nextLook = Time.time + LooksEvery;
                        _laid = Find(here, goal.Value, player.Ride != null);
                    }
                }
            }

            _trail.Glow(goal != null && _laid && !player.IsDead);
        }

        private bool Find(Vector3 here, Vector3 goal, bool riding)
        {
            NavGround ground = NavGround.Current;
            if (ground == null)
            {
                return false; // still being worked out
            }

            // In the saddle through no door too narrow for it, unless there is no other way.
            if (!ground.TryFindWay(here, goal, riding && ground.IsReachable(here, goal, true), _way))
            {
                return false;
            }

            _end = goal;
            _trail.Lay(here, _way);
            return _trail.Steps.Count > 0;
        }

        // ------------------------------------------------------------------ what is written

        /// <summary>For whoever draws the screen, while no page is open: which key to press, or that the way is being looked for.</summary>
        /// <param name="tellsOfTheKey">Not where something else already does.</param>
        public void Say(bool tellsOfTheKey = true)
        {
            if (Event.current.type != EventType.Repaint || !HasGoals)
            {
                return;
            }

            float shown = Time.time - _since;
            bool known = PlayerPrefs.GetInt(KnownKey, 0) != 0;
            bool led = Leading != null || IsAwaiting;
            string says = led ? ((Leading != null && _laid) || _trail.IsSeen ? null : "正在打聽怎麼走…")
                : tellsOfTheKey && (!known || shown < Reminds) ? $"按 {(MenuInput.UsingPad ? "View" : "Tab")} 問路：找工作、買武器、買坐騎、雇人" : null;
            if (says == null)
            {
                return;
            }

            if (_style == null || _style.font != MenuStyle.RowOn.font) // the font is made anew on each Play
            {
                _style = new GUIStyle(MenuStyle.RowOn) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
            }

            float alpha = led ? 0.85f : Mathf.Clamp01((shown - 1f) / 0.6f) * (known ? Mathf.Clamp01(Reminds - shown) : 1f);
            MenuStyle.Word(new Rect(0f, MenuStyle.Height * 0.16f, MenuStyle.Width, 52f), says, _style, MenuStyle.Gold, alpha);
        }
    }
}
