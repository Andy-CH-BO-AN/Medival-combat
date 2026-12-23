using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.App
{
    /// <summary>
    /// Title screen, one page at a time. First the modes: 1 vs 1 duel, the training ground, the
    /// two towns to walk about in, the animation studio, and quit, over a slowly turning camera. A mode that is fought opens the
    /// page to pick the fighters on (you, and in a duel the opponent, the field and the difficulty), who
    /// stand between the panels as picked. Enter goes on, Esc goes back. The sound switch is in
    /// the top right corner, with the blood, motion blur and depth of field switches under it on
    /// the first page. Drawn with IMGUI.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        [Tooltip("Turns this transform (the camera rig) slowly for a living backdrop.")]
        [SerializeField] private Transform orbit;
        [SerializeField] private float orbitDegreesPerSecond = 3f;
        [Tooltip("Weapons to pick from.")]
        [SerializeField] private WeaponCatalog weapons;
        [SerializeField] private SoldierRoster soldiers;
        [SerializeField] private MountRoster mounts;
        [Tooltip("The NPC fighter that shows what is picked (its brain is switched off).")]
        [SerializeField] private GameObject fighterPrefab;

        [Header("Picking the fighters")]
        [Tooltip("Where the camera stands (rig space, the rig turned to 0°) while fighters are picked.")]
        [SerializeField] private Vector3 pickCameraPosition = new Vector3(0f, 1.25f, -5.6f);
        [SerializeField] private float pickCameraPitch = 3f;
        [SerializeField] private float pickCameraFieldOfView = 34f;
        [Tooltip("How far each duellist stands from the middle, and how much he turns towards the other.")]
        [SerializeField] private float pickSpacing = 0.72f;
        [SerializeField] private float pickTurn = 25f;
        [Tooltip("The camera's place, and how far apart they stand, when one of them rides.")]
        [SerializeField] private Vector3 pickMountedCameraPosition = new Vector3(0f, 1.9f, -8.6f);
        [SerializeField] private float pickMountedSpacing = 1.05f;

        public enum Page
        {
            Modes,
            Duel,
            Training,
            Town,
            VikingTown,
        }

        private readonly List<GameObject> _backdrop = new List<GameObject>();
        private Camera _camera;
        private Pose _orbitView;
        private float _orbitFieldOfView;
        private FighterPick _mine;
        private FighterPick _theirs;
        private GUIStyle _question;

        public Page Current { get; private set; }
        /// <summary>The fighter shown as yours, and the opponent's; null while none is (or for a random body).</summary>
        public MeleeCombatant Mine { get; private set; }
        public MeleeCombatant Theirs { get; private set; }

        private void Start()
        {
            GamePause.Reset();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            foreach (DuelistBrain brain in FindObjectsByType<DuelistBrain>())
            {
                if (brain.gameObject.scene == gameObject.scene)
                {
                    _backdrop.Add(brain.gameObject);
                }
            }

            _camera = orbit.GetComponentInChildren<Camera>();
            _orbitView = new Pose(_camera.transform.localPosition, _camera.transform.localRotation);
            _orbitFieldOfView = _camera.fieldOfView;
        }

        private void Update()
        {
            if (Current == Page.Modes)
            {
                orbit.Rotate(0f, orbitDegreesPerSecond * Time.unscaledDeltaTime, 0f, Space.World);
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                if (Current == Page.Modes)
                {
                    Open(Page.Duel);
                }
                else
                {
                    Go();
                }
            }
            else if (keyboard.escapeKey.wasPressedThisFrame && Current != Page.Modes)
            {
                Open(Page.Modes);
            }
        }

        // ------------------------------------------------------------------ pages

        public void Open(Page page)
        {
            Current = page;
            bool picking = page != Page.Modes;
            foreach (GameObject fighter in _backdrop)
            {
                fighter.SetActive(!picking);
            }

            if (picking)
            {
                orbit.rotation = Quaternion.identity;
                _camera.transform.localRotation = Quaternion.Euler(pickCameraPitch, 0f, 0f);
                _camera.fieldOfView = pickCameraFieldOfView;
            }
            else
            {
                _camera.transform.localPosition = _orbitView.position;
                _camera.transform.localRotation = _orbitView.rotation;
                _camera.fieldOfView = _orbitFieldOfView;
            }

            _mine = new FighterPick
            {
                Look = DuelSettings.PlayerLook,
                Weapon = DuelSettings.PlayerWeapon,
                Shield = DuelSettings.PlayerShield,
                Mount = DuelSettings.PlayerMount,
            }.Checked(soldiers, weapons, mounts);
            _theirs = new FighterPick
            {
                Look = DuelSettings.OpponentLook,
                Weapon = DuelSettings.OpponentWeapon,
                Shield = DuelSettings.OpponentShield,
                RandomGear = DuelSettings.OpponentRandom,
                Mount = DuelSettings.OpponentMount,
            }.Checked(soldiers, weapons, mounts);
            StandBack();
            ShowMine();
            ShowTheirs();
        }

        /// <summary>Your own pick: remembered, and shown.</summary>
        public void PickMine(FighterPick pick)
        {
            bool moved = pick.Mount > 0 != _mine.Mount > 0;
            _mine = pick.Checked(soldiers, weapons, mounts);
            DuelSettings.PlayerLook = _mine.Look;
            DuelSettings.PlayerWeapon = _mine.Weapon;
            DuelSettings.PlayerShield = _mine.Shield;
            DuelSettings.PlayerMount = _mine.Mount;
            StandBack();
            ShowMine();
            if (moved)
            {
                ShowTheirs(); // they stand further apart
            }
        }

        /// <summary>The opponent's pick: remembered, and shown.</summary>
        public void PickTheirs(FighterPick pick)
        {
            bool moved = pick.Mount > 0 != _theirs.Mount > 0;
            _theirs = pick.Checked(soldiers, weapons, mounts);
            DuelSettings.OpponentLook = _theirs.Look;
            DuelSettings.OpponentWeapon = _theirs.Weapon;
            DuelSettings.OpponentShield = _theirs.Shield;
            DuelSettings.OpponentRandom = _theirs.RandomGear;
            DuelSettings.OpponentMount = _theirs.Mount;
            StandBack();
            ShowTheirs();
            if (moved)
            {
                ShowMine();
            }
        }

        /// <summary>Someone shown rides: he needs more room.</summary>
        private bool ShowsMount => _mine.Mount > 0 || (Current == Page.Duel && _theirs.Mount > 0);

        private void StandBack()
        {
            if (Current != Page.Modes)
            {
                _camera.transform.localPosition = ShowsMount ? pickMountedCameraPosition : pickCameraPosition;
            }
        }

        private void ShowMine() => Mine = Show(Mine, Current != Page.Modes, _mine, Current == Page.Duel ? -1 : 0);

        private void ShowTheirs() => Theirs = Show(Theirs, Current == Page.Duel, _theirs, 1);

        /// <summary>Puts a fighter on his side (−1 left, 0 the middle, 1 right), in place of the one shown before.</summary>
        private MeleeCombatant Show(MeleeCombatant before, bool shown, FighterPick pick, int side)
        {
            FighterPick.Remove(before);
            return shown
                ? pick.Stand(fighterPrefab, soldiers, weapons, transform, Spot(side), Quaternion.Euler(0f, 180f + side * pickTurn, 0f), mounts)
                : null;
        }

        private Vector3 Spot(int side) => new Vector3(side * (ShowsMount ? pickMountedSpacing : pickSpacing), 0f, 0f);

        /// <summary>Starts the mode whose fighters are being picked.</summary>
        private void Go() => GameScenes.Load(Current switch
        {
            Page.Training => DuelSettings.TrainingScene,
            Page.Town => GameScenes.TownExplore,
            Page.VikingTown => GameScenes.ExploreVikingTown,
            _ => DuelSettings.Scene,
        });

        // ------------------------------------------------------------------ drawing

        private void OnGUI()
        {
            MenuStyle.Fit();
            if (MenuStyle.Toggle(Corner(0), SoundSettings.Label, SoundSettings.Enabled))
            {
                SoundSettings.Enabled = !SoundSettings.Enabled;
            }

            if (Current == Page.Modes)
            {
                DrawEffectSwitches();
                DrawModes();
            }
            else
            {
                DrawPicking(Current == Page.Duel);
            }
        }

        /// <summary>The place of a switch in the top right corner, counted downwards.</summary>
        private static Rect Corner(int row) => new Rect(MenuStyle.Width - 170f, 20f + row * 50f, 150f, 40f);

        /// <summary>Only on the first page: the opponent's panel takes their place on the others.</summary>
        private static void DrawEffectSwitches()
        {
            if (MenuStyle.Toggle(Corner(1), EffectSettings.BloodLabel, EffectSettings.Blood))
            {
                EffectSettings.Blood = !EffectSettings.Blood;
            }

            if (MenuStyle.Toggle(Corner(2), EffectSettings.MotionBlurLabel, EffectSettings.MotionBlur))
            {
                EffectSettings.MotionBlur = !EffectSettings.MotionBlur;
            }

            if (MenuStyle.Toggle(Corner(3), EffectSettings.DepthOfFieldLabel, EffectSettings.DepthOfField))
            {
                EffectSettings.DepthOfField = !EffectSettings.DepthOfField;
            }
        }

        private void DrawModes()
        {
            const float width = 560f, height = 710f;
            float x = (MenuStyle.Width - width) * 0.5f;
            float y = (MenuStyle.Height - height) * 0.5f;
            MenuStyle.Panel(new Rect(x - 30f, y - 20f, width + 60f, height + 40f));
            GUI.Label(new Rect(x, y, width, 70f), "中世紀決鬥", MenuStyle.Title);
            GUI.Label(new Rect(x, y + 68f, width, 30f), "MEDIEVAL COMBAT", MenuStyle.Subtitle);
            y += 124f;
            if (GUI.Button(new Rect(x, y, width, 62f), "1 vs 1  單挑", MenuStyle.Button))
            {
                Open(Page.Duel);
            }

            if (GUI.Button(new Rect(x, y + 74f, width, 62f), "訓練場", MenuStyle.Button))
            {
                Open(Page.Training);
            }

            if (GUI.Button(new Rect(x, y + 148f, width, 62f), "中古城鎮（自由探索）", MenuStyle.Button))
            {
                Open(Page.Town);
            }

            if (GUI.Button(new Rect(x, y + 222f, width, 62f), "維京城鎮（自由探索）", MenuStyle.Button))
            {
                Open(Page.VikingTown);
            }

            if (GUI.Button(new Rect(x, y + 296f, width, 62f), "動畫檢視室", MenuStyle.Button))
            {
                GameScenes.Load(GameScenes.Studio);
            }

            if (GUI.Button(new Rect(x, y + 370f, width, 62f), "離開", MenuStyle.Button))
            {
                GameScenes.Quit();
            }

            GUI.Label(new Rect(x - 20f, y + 446f, width + 40f, 110f),
                "滑鼠移動選方向、左鍵揮砍、右鍵格擋（剛好擋下是 parry）\nQ 刺擊、R 盾擊、V 踢、F 換握法、滾輪換武器、Esc 暫停\n弓：按住左鍵或 Q 拉弓、放開射箭、右鍵放下\n騎馬：W 加速、S 減速、A D 轉彎、Shift 全速、長按 E 上下馬", MenuStyle.Text);
        }

        private void DrawPicking(bool duel)
        {
            const float margin = 28f, top = 84f;
            float w = MenuStyle.Width, h = MenuStyle.Height;
            FighterPick mine = _mine;
            if (FighterPicker.Draw(margin, top, "你", ref mine, soldiers, weapons, mounts, false))
            {
                PickMine(mine);
            }

            if (duel)
            {
                if (_theirs.Look < 0)
                {
                    _question ??= new GUIStyle(MenuStyle.Title) { fontSize = 190 };
                    Vector2 chest = MenuStyle.FromScreen(_camera.WorldToScreenPoint(Spot(1) + Vector3.up * 1.05f));
                    GUI.Label(new Rect(chest.x - 120f, chest.y - 120f, 240f, 240f), "？", _question);
                }

                FighterPick theirs = _theirs;
                if (FighterPicker.Draw(w - margin - FighterPicker.Width, top, "對手", ref theirs, soldiers, weapons, mounts, true))
                {
                    PickTheirs(theirs);
                }
            }

            string pageTitle = Current switch
            {
                Page.Duel => "1 vs 1  單挑",
                Page.Town => "中古城鎮",
                Page.VikingTown => "維京城鎮",
                _ => "訓練場",
            };
            string goLabel = Current switch
            {
                Page.Duel => "開始決鬥",
                Page.Town or Page.VikingTown => _mine.Mount > 0 ? "步行進入城鎮" : "進入城鎮", // nobody rides in the towns
                _ => "進入訓練場",
            };

            MenuStyle.Panel(new Rect(w * 0.5f - 200f, 10f, 400f, 68f));
            GUI.Label(new Rect(w * 0.5f - 200f, 10f, 400f, 68f), pageTitle, MenuStyle.Title);

            // Between the panels, at the bottom: weather, field and difficulty (duel), back and go.
            float width = Mathf.Min(560f, w - 2f * (margin + FighterPicker.Width + 20f));
            float x = (w - width) * 0.5f;
            float y = h - 28f - 64f;
            float back = width * 0.3f;
            const float weatherHeight = 114f;
            float panelTop = (duel ? y - 178f : y - 14f) - weatherHeight;
            MenuStyle.Panel(new Rect(x - 14f, panelTop, width + 28f, y + 64f + 14f - panelTop));
            if (GUI.Button(new Rect(x, y, back, 64f), "返回", MenuStyle.Button))
            {
                Open(Page.Modes);
                return;
            }

            if (MenuStyle.Go(new Rect(x + back + 12f, y, width - back - 12f, 64f), goLabel))
            {
                Go();
                return;
            }

            if (duel)
            {
                y -= 54f;
                float third = (width - 20f) / 3f;
                for (int i = 0; i < 3; i++)
                {
                    var difficulty = (DuelDifficulty)i;
                    if (MenuStyle.Toggle(new Rect(x + i * (third + 10f), y, third, 42f), DuelSettings.Label(difficulty), difficulty == DuelSettings.Difficulty))
                    {
                        DuelSettings.Difficulty = difficulty;
                    }
                }

                GUI.Label(new Rect(x, y - 32f, width, 28f), "對手難度", MenuStyle.Text);
                y -= 84f;
                DuelField[] fields = DuelSettings.Fields;
                float cell = (width - 10f * (fields.Length - 1)) / fields.Length;
                bool ride = DuelSettings.AnyMounted;
                GUI.enabled = !ride;
                for (int i = 0; i < fields.Length; i++)
                {
                    bool on = fields[i] == (ride ? DuelField.Grassland : DuelSettings.Field);
                    if (MenuStyle.Toggle(new Rect(x + i * (cell + 10f), y, cell, 42f), DuelSettings.Label(fields[i]), on))
                    {
                        DuelSettings.Field = fields[i];
                    }
                }

                GUI.enabled = true;
                GUI.Label(new Rect(x, y - 32f, width, 28f), ride ? "場地（有人騎馬就用草地）" : "場地", MenuStyle.Text);
                y -= 42f;
            }
            else
            {
                y -= 10f;
            }

            DrawWeatherPicker(x, y - weatherHeight + 8f, width);
        }

        private static void DrawWeatherPicker(float x, float top, float width)
        {
            GUI.Label(new Rect(x, top, width, 26f), "天氣", MenuStyle.Text);
            const int cols = 4;
            const float gap = 6f;
            const float cellH = 36f;
            float cellW = (width - gap * (cols - 1)) / cols;
            float rowY = top + 28f;
            bool isRandom = WeatherSettings.Random;
            WeatherKind selected = WeatherSettings.Selected;

            for (int i = 0; i < WeatherSettings.All.Length; i++)
            {
                WeatherKind kind = WeatherSettings.All[i];
                var rect = new Rect(x + (i % cols) * (cellW + gap), rowY + (i / cols) * (cellH + gap), cellW, cellH);
                if (MenuStyle.Toggle(rect, WeatherSettings.Label(kind), !isRandom && selected == kind))
                {
                    WeatherSettings.Selected = kind;
                }
            }

            int rIdx = WeatherSettings.All.Length;
            var randomRect = new Rect(x + (rIdx % cols) * (cellW + gap), rowY + (rIdx / cols) * (cellH + gap), cellW, cellH);
            if (MenuStyle.Toggle(randomRect, "隨機", isRandom))
            {
                WeatherSettings.Random = true;
            }
        }
    }
}
