using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using MedievalCombat.UI;
using UnityEngine;
using L = MedievalCombat.Arena.TrainingLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The five drills of the training ground, taught by those who stand there. The next master calls the
    /// player over; near him, or on E, the drill begins: he shows it (see <see cref="DrillMaster"/>) and
    /// tells the player what to do and with which key, one short line at a time, from whatever the player
    /// has in his hands and under him just then. The three at the ring teach the last drill themselves.
    /// Progress is remembered, and the settings' hint reset clears it. Any drill can be had again or skipped.
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public sealed class TrainingLessons : MonoBehaviour
    {
        public const string PrefsKey = "MedievalCombat.TrainingLessons";

        private const int Sword = 0, Bow = 1, Lance = 2, MountedBow = 3, Ring = 4, Count = 5;

        /// <summary>A drill begins by itself this near its master (m).</summary>
        private static readonly float[] Near = { 6.5f, 4.5f, 8f, 8f, 9f };
        /// <summary>A line stays this long (s), and is said again this long after, no more often than this.</summary>
        private const float LineSeconds = 5.5f, AgainAfter = 25f;
        private const int Times = 3;

        [Tooltip("Whom the masters are made from: the duelist.")]
        [SerializeField] private GameObject fighterPrefab;

        private TrainingYard _yard;
        private TrainingDuel _duel;
        private DrillMaster _swordMaster, _bowMaster, _horseMaster;
        private MeleeCombatant _player;
        private int _active = -1;
        private int _last = -1;
        /// <summary>The drill a challenge at the ring broke off: it goes on when he loses there.</summary>
        private int _brokenOff = -1;
        private bool _dueling;
        private string _wanted;
        private int _told;
        private float _tellAt;
        private int _called;
        private float _callAt;
        private float _restUntil;

        private GUIStyle _style;
        private string _line;
        private float _saidAt = float.NegativeInfinity;

        public GameObject FighterPrefab
        {
            get => fighterPrefab;
            set => fighterPrefab = value;
        }

        /// <summary>The one drill he is here for, on a job; −1: all, one after the other.</summary>
        public int Assigned { get; set; } = -1;
        /// <summary>Raised when a drill is done, also one he has done before.</summary>
        public event System.Action<int> Learned;

        internal MeleeCombatant Player => _player;

        /// <summary>What is being said, as it is written on the screen; null when nobody speaks.</summary>
        public string Line => Time.time < _saidAt + LineSeconds ? _line : null;

        public static bool IsDone(int lesson) => (PlayerPrefs.GetInt(PrefsKey, 0) & (1 << lesson)) != 0;

        public static void Forget()
        {
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
        }

        private void Start()
        {
            _yard = GetComponent<TrainingYard>();
            _duel = GetComponent<TrainingDuel>();
            var input = FindAnyObjectByType<PlayerCombatInput>();
            _player = input != null ? input.GetComponent<MeleeCombatant>() : null;
            MeleeCombatant.AnyHitLanded += OnHit;
            Health.AnyDamaged += OnDamaged;
            if (_duel != null)
            {
                _duel.Challenged += OnChallenged;
            }

            // Let him look round first.
            _restUntil = Time.time + 1.5f;
            _callAt = Time.time + 2f;
            if (_player != null && fighterPrefab != null && _yard != null)
            {
                PlaceMasters();
            }
        }

        private void OnDestroy()
        {
            MeleeCombatant.AnyHitLanded -= OnHit;
            Health.AnyDamaged -= OnDamaged;
            if (_duel != null)
            {
                _duel.Challenged -= OnChallenged;
            }
        }

        // ------------------------------------------------------------------ the masters

        private void PlaceMasters()
        {
            int bow = _yard.Weapons.IndexOf("弓");
            // Whoever is new here is met on his way in.
            Vector3 first = IsDone(Sword) ? L.SwordMaster : L.Greeting;
            _swordMaster = Place(DrillMaster.Craft.Sword, "百夫長", "單手劍", 1, 0, bow, first, 200f);
            _bowMaster = Place(DrillMaster.Craft.Bow, "暗影守望者", "弓", 0, 0, bow, L.BowMaster, 200f);
            _horseMaster = Place(DrillMaster.Craft.Horse, "拜占庭鐵騎", "軍旗槍", 0, 2, bow, L.HorseMaster, 250f);
        }

        private DrillMaster Place(DrillMaster.Craft craft, string look, string weapon, int shield, int mount, int bow, Vector3 at, float yaw)
        {
            var master = new GameObject($"DrillMaster_{craft}").AddComponent<DrillMaster>();
            master.transform.SetParent(transform, false);
            var pick = new FighterPick { Look = _yard.Soldiers.IndexOf(look), Weapon = _yard.Weapons.IndexOf(weapon), Shield = shield, Mount = mount };
            master.Take(this, craft, pick, bow, L.OnGround(at.x, at.z), yaw);
            return master;
        }

        internal MeleeCombatant Stand(FighterPick pick, Vector3 at, Quaternion rotation, Transform parent) =>
            pick.Stand(fighterPrefab, _yard.Soldiers, _yard.Weapons, parent, at + Vector3.up * 0.05f, rotation, _yard.Mounts);

        internal void Arm(MeleeCombatant man, FighterPick pick)
        {
            if (man.Weapon != _yard.Weapons.Get(pick.Weapon))
            {
                _yard.Weapons.Arm(man, pick.Weapon, pick.Shield);
            }
        }

        private DrillMaster MasterOf(int lesson) => lesson switch
        {
            Sword => _swordMaster,
            Bow => _bowMaster,
            Lance or MountedBow => _horseMaster,
            _ => null,
        };

        /// <summary>Which of the two the horseman teaches now: the one under way, else the one not yet learnt, else the other than last time.</summary>
        private int LessonOf(DrillMaster master)
        {
            if (master == _swordMaster)
            {
                return Sword;
            }

            if (master == _bowMaster)
            {
                return Bow;
            }

            if (_active == Lance || _active == MountedBow)
            {
                return _active;
            }

            return IsDone(Lance) && (!IsDone(MountedBow) || _last == Lance) ? MountedBow : Lance;
        }

        internal string VerbOf(DrillMaster master)
        {
            int lesson = LessonOf(master);
            return lesson == _active ? "再看一次" : IsDone(lesson) ? "再練一次" : "受教";
        }

        /// <summary>The player asked him to teach, or to show it again.</summary>
        internal void Ask(DrillMaster master) => Begin(LessonOf(master));

        // ------------------------------------------------------------------ the course of a drill

        public void Begin(int lesson)
        {
            if (lesson < 0 || lesson >= Count)
            {
                return;
            }

            bool again = lesson == _active;
            _active = lesson;
            _wanted = null;
            _tellAt = Time.time;
            DrillMaster master = MasterOf(lesson);
            if (master == null)
            {
                return;
            }

            if (lesson == Sword)
            {
                master.MoveTo(L.OnGround(L.SwordMaster.x, L.SwordMaster.z), 200f);
            }

            master.Show(withBow: lesson == MountedBow);
            if (!again)
            {
                Say(master.Title, lesson switch
                {
                    Sword => IsDone(Sword) ? "再來？好，看著。" : "新來的？跟我來，先學砍人。",
                    Bow => "站到欄杆後面。看我怎麼射。",
                    Lance => "站遠點，看我衝一趟。",
                    _ => "這回換弓。看我在馬上怎麼射。",
                });
                _tellAt = Time.time + 4f;
            }
        }

        private void Update()
        {
            if (_player == null || GamePause.IsPaused || _player.IsDead || Time.time < _restUntil)
            {
                return;
            }

            if (_dueling && !_duel.Fighting)
            {
                _dueling = false;
                if (_active == Ring)
                {
                    _active = _brokenOff;
                    _wanted = null;
                }
            }

            if (_active >= 0)
            {
                Guide();
                return;
            }

            int next = NextUnfinished();
            if (next < 0)
            {
                return;
            }

            if (IsNear(next))
            {
                Begin(next);
            }
            else if (_called < Times && Time.time >= _callAt)
            {
                _called++;
                _callAt = Time.time + AgainAfter;
                Say(Speaker(next), next switch
                {
                    Sword => "新來的？過來，先學怎麼砍人。",
                    Bow => "手上有勁了？來，試試弓。",
                    Lance => "馬下的本事夠了。過來，學騎槍。",
                    MountedBow => "還沒完。這回在馬上拉弓。",
                    _ => "就差一場硬仗。繩圈這邊，過來。",
                });
            }
        }

        private bool IsNear(int lesson)
        {
            Vector3 at = _player.transform.position;
            DrillMaster master = MasterOf(lesson);
            Vector3 place = master != null ? master.Place : lesson == Ring && _duel != null ? _duel.Nearest(at)?.transform.position ?? Vector3.positiveInfinity : Vector3.positiveInfinity;
            return new Vector2(place.x - at.x, place.z - at.z).magnitude < Near[lesson];
        }

        private string Speaker(int lesson)
        {
            DrillMaster master = MasterOf(lesson);
            return master != null ? master.Title : _duel != null && _player != null ? _duel.Nearest(_player.transform.position)?.Title : null;
        }

        /// <summary>Says what is to be done next, once at every change and now and then again.</summary>
        private void Guide()
        {
            string want = Want(_active, MenuInput.UsingPad, out FirstTimeHints.Hint? key);
            if (want != _wanted)
            {
                _wanted = want;
                _told = 0;
                _tellAt = Mathf.Max(_tellAt, Time.time + 0.4f);
            }

            if (want == null || _told >= Times || Time.time < _tellAt)
            {
                return;
            }

            _told++;
            _tellAt = Time.time + AgainAfter;
            Say(Speaker(_active), want);
            if (key != null && !FirstTimeHints.IsSeen(key.Value))
            {
                FirstTimeHints.SetSeen(key.Value); // he has just been told
            }

            if (_active == Bow && key == FirstTimeHints.Hint.Draw && !FirstTimeHints.IsSeen(FirstTimeHints.Hint.LookFar))
            {
                FirstTimeHints.SetSeen(FirstTimeHints.Hint.LookFar); // in the same breath
            }
        }

        /// <summary>What the player lacks for this drill, or how it is done once he has it all.</summary>
        private string Want(int lesson, bool pad, out FirstTimeHints.Hint? key)
        {
            key = null;
            WeaponDefinition weapon = _player.Weapon;
            bool riding = _player.Ride != null, bow = _player.HasBow;
            switch (lesson)
            {
                case Sword when weapon == null || weapon.IsBareHanded || bow:
                    return "空手怎麼砍？去架上拿把刀劍。";
                case Sword when !weapon.AllowsSwings:
                    key = FirstTimeHints.Hint.Stab;
                    return pad ? "長槍是用刺的，按 X。把木樁放倒。" : "長槍是用刺的，按左鍵。把木樁放倒。";
                case Sword:
                    key = FirstTimeHints.Hint.Swing;
                    return pad ? "右搖桿往一邊甩，按 X 砍。把木樁砍倒。" : "滑鼠往一邊甩，按左鍵砍。把木樁砍倒。";
                case Bow when !bow:
                    return "架上有弓，去拿一把。";
                case Bow:
                    key = FirstTimeHints.Hint.Draw;
                    return pad ? "按住 X 拉滿，放開。看不清楚，就再按下左搖桿。" : "按住左鍵拉滿，放開。看不清楚，就再按住 Shift。";
                case Lance when weapon == null || !weapon.Couchable:
                    return "先去架上拿支長槍。";
                case Lance when !riding:
                case MountedBow when bow && !riding:
                    key = FirstTimeHints.Hint.Mount;
                    return pad ? "馬廄裡挑一匹，長按 Y 上去。" : "馬廄裡挑一匹，長按 E 上去。";
                case Lance:
                    key = FirstTimeHints.Hint.Couch;
                    return pad ? "跑起來，按住 RB 放平槍，撞倒路邊的草人。" : "跑起來，按住 Q 放平槍，撞倒路邊的草人。";
                case MountedBow when !bow:
                    return riding ? "換把弓。騎到架子邊拿就行。" : "先去架上拿把弓。";
                case MountedBow:
                    key = FirstTimeHints.Hint.Draw;
                    return pad ? "邊騎邊射。按住 X 拉弓，放開。" : "邊騎邊射。按住左鍵拉弓，放開。";
                default:
                    return _duel == null || _duel.Fighting ? null : pad ? "看著我們其中一個，按 Y。" : "看著我們其中一個，按 E。";
            }
        }

        private void OnChallenged(TrainingInstructor instructor)
        {
            _brokenOff = _active;
            _dueling = true;
            _active = Ring;
            _wanted = null;
            _tellAt = Time.time + LineSeconds;
            Say(instructor.Title, "進繩圈。別客氣，用全力。");
        }

        // ------------------------------------------------------------------ done

        private void OnHit(MeleeCombatant attacker, HitInfo hit, HitZone zone)
        {
            if (_player == null || attacker != _player || zone == null || hit.Weapon == null || !hit.Weapon.IsBow
                || zone.GetComponentInParent<TrainingDummy>() is not { } dummy || !dummy.name.StartsWith("Target_", System.StringComparison.Ordinal))
            {
                return;
            }

            if (_active == Bow || (_active == MountedBow && _player.Ride != null))
            {
                Finish();
            }
        }

        private void OnDamaged(Health health, HitInfo hit)
        {
            if (_player == null || _active < 0 || !health.IsDead || hit.Attacker != _player.gameObject)
            {
                return;
            }

            bool dummy = health.TryGetComponent(out TrainingDummy _);
            bool done = _active switch
            {
                Sword => (dummy || health.TryGetComponent(out SparringPartner _)) && (hit.Weapon == null || !hit.Weapon.IsBow),
                Lance => dummy && _player.Ride != null && hit.Kind == AttackKind.Lance,
                Ring => health.TryGetComponent(out TrainingInstructor _),
                _ => false,
            };
            if (done)
            {
                Finish();
            }
        }

        private void Finish()
        {
            int lesson = _active;
            bool before = IsDone(lesson);
            string who = Speaker(lesson);
            PlayerPrefs.SetInt(PrefsKey, PlayerPrefs.GetInt(PrefsKey, 0) | (1 << lesson));
            PlayerPrefs.Save();
            _last = lesson;
            _active = -1;
            _called = 0;
            _restUntil = Time.time + LineSeconds;
            _callAt = Time.time + AgainAfter;

            Learned?.Invoke(lesson);
            if (lesson == Assigned)
            {
                Assigned = Count; // nothing more today
                Say(who, "行了，回去吧。跟他說我沒話講。");
                return;
            }

            int next = NextUnfinished();
            if (next < 0)
            {
                Say(who, before ? "不錯，手沒生。" : "能撐到最後的才算兵。你算一個。");
                return;
            }

            string praise = lesson switch
            {
                Sword => "砍得不錯。",
                Bow => "中了。",
                Lance => "好一槍！",
                MountedBow => "馬上也能射中，行了。",
                _ => "打得好。",
            };
            Say(who, praise + next switch
            {
                Sword => "木樁那邊，從刀劍練起。",
                Bow => "欄杆邊有人等著教你射箭。",
                Lance => "去找馬上那位，學騎槍。",
                MountedBow => lesson == Lance ? "再來，在馬上拉弓。" : "去找馬上那位，學騎射。",
                _ => "去繩圈那邊，找人打一場。",
            });
        }

        private int NextUnfinished()
        {
            if (Assigned >= 0)
            {
                return Assigned < Count ? Assigned : -1;
            }

            for (int i = 0; i < Count; i++)
            {
                if (!IsDone(i))
                {
                    return i;
                }
            }

            return -1;
        }

        // ------------------------------------------------------------------ the words

        internal void Say(string who, string line)
        {
            _line = string.IsNullOrEmpty(who) ? line : $"{who}：「{line}」";
            _saidAt = Time.time;
        }

        private void OnGUI()
        {
            string line = Line;
            if (line == null || GamePause.IsPaused || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            if (_style == null || _style.font != MenuStyle.RowOn.font) // the font is made anew on each Play
            {
                _style = new GUIStyle(MenuStyle.RowOn) { fontSize = 32, alignment = TextAnchor.MiddleCenter };
            }

            // Above the line of the first-time hints.
            float age = Time.time - _saidAt, alpha = Mathf.Clamp01(Mathf.Min(age / 0.25f, (LineSeconds - age) / 0.6f));
            MenuStyle.Word(new Rect(0f, MenuStyle.Height - 232f, MenuStyle.Width, 50f), line, _style, alpha);
        }
    }
}
