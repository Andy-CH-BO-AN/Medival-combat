using System.Collections;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using MedievalCombat.Modes;
using MedievalCombat.Raids;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A town as a sellsword finds it: somebody who has jobs, merchants with their goods, and Tab for what he
    /// takes along. <see cref="MenuLoadout"/> puts it there when the player is on duty, so that no scene has to
    /// know it; for whoever only looks round the town is as it always was.
    /// </summary>
    public sealed class SellswordTown : MonoBehaviour
    {
        private const float TextLine = 38f;

        private readonly MenuInput _input = new MenuInput();
        private MeleeCombatant _player;
        private PlayerInputReader _reader;
        private PlayerCombatInput _combat;
        private PauseMenu _pause;
        private TrainingLook _look;
        private TownRaids _raids;
        private string _title;
        private string[] _says;
        private Wayfinder _guide;
        private GearList _gear;
        private GUIStyle _corner;
        private int _worn, _ridden;
        private float _nextLook;

        /// <summary>The answers on show, or null.</summary>
        public MenuList Answers { get; private set; }
        public Giver[] Givers { get; private set; } = System.Array.Empty<Giver>();

        private IEnumerator Start()
        {
            _combat = FindAnyObjectByType<PlayerCombatInput>();
            _player = _combat.GetComponent<MeleeCombatant>();
            _reader = _combat.GetComponent<PlayerInputReader>();
            _look = TryGetComponent(out TrainingLook look) ? look : gameObject.AddComponent<TrainingLook>();
            _pause = FindAnyObjectByType<PauseMenu>();
            if (_pause != null)
            {
                _pause.LeaveBy("回到競技場", GameScenes.ToMainMenu, studio: false);
            }

            _raids = FindAnyObjectByType<TownRaids>();
            FighterPick now = Outfit.Now;
            (_worn, _ridden) = (now.Look, now.Mount);
            Outfit.Changed += OnOutfitChanged;
            yield return null; // the town has been built
            SetUp(gameObject.scene.name);
        }

        private void OnDestroy() => Outfit.Changed -= OnOutfitChanged;

        private void SetUp(string scene)
        {
            Transform town = FindTown();
            var holder = new GameObject("Sellsword").transform;
            _guide = gameObject.AddComponent<Wayfinder>();
            _guide.Begin(() => _player);
            var stands = new System.Collections.Generic.List<(Shop shop, Transform stand)>();
            foreach (Shop shop in TownBook.Shops)
            {
                if (shop.Scene == scene)
                {
                    stands.Add((shop, shop.Build(holder, Stock.Found)));
                }
            }

            var givers = new System.Collections.Generic.List<Giver>();
            foreach (Giver.Person person in TownBook.People)
            {
                if (town != null && person.Scene == scene)
                {
                    Giver giver = Giver.Build(person, town, Stock.Found, Talk);
                    givers.Add(giver);
                    _guide.Add(person, giver.transform, () => giver.Listens);
                }
            }

            Givers = givers.ToArray();
            foreach ((Shop shop, Transform stand) in stands)
            {
                _guide.Add(shop, stand);
            }

            if (_raids == null || !_raids.enabled) // else those who fall upon a town know the ground
            {
                _guide.Learn(BattleGround.Of(DuelField.Fortress));
            }
        }

        /// <summary>The object whose people stand by each other.</summary>
        private static Transform FindTown()
        {
            Component town = FindAnyObjectByType<MedievalTown>();
            town = town != null ? town : FindAnyObjectByType<VikingTown>();
            town = town != null ? town : FindAnyObjectByType<Fortress>();
            return town != null ? town.transform : null;
        }

        // ------------------------------------------------------------------ pages

        private void Talk(Giver giver) => Giver.Offer(giver.Who, Show, Close);

        private void Show(string title, string[] says, MenuList answers)
        {
            MenuInput.Take();
            _input.Reset();
            (_title, _says, Answers) = (title, says, answers);
            Hold(true);
        }

        private void Close()
        {
            MenuInput.Take();
            Answers = null;
            bool wasGear = _gear != null;
            _gear = null;
            Hold(false);
            if (wasGear)
            {
                ChangeClothes();
            }
        }

        private void AskTheWay() => _guide.Ask(Show, Close, MenuRow.Do("裝備和技能", OpenGear, apart: true));

        private void OpenGear()
        {
            _gear = new GearList();
            Show("裝備", new[] { $"你有 {PlayerCareer.Current.Money} 枚。角色共用這些武器和坐騎，只能帶買過的。" }, _gear.Build(ShowSkills, Close));
        }

        private void ShowSkills() => Show("技能", GearList.SkillLines(), new MenuList().Add(MenuRow.Do("回上一頁", OpenGear)));

        /// <summary>While a page is open he stands still, and the mouse is free for it.</summary>
        private void Hold(bool held)
        {
            if (held || !_player.IsDead) // the dead get their limbs back when they rise again
            {
                _reader.Suppressed = held;
                _combat.Suppressed = held;
            }

            _reader.ManageCursor = !held;
            _look.Held = held;
            if (_pause != null)
            {
                _pause.Allowed = !held;
            }

            Cursor.lockState = held ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = held;
        }

        /// <summary>Weapons go into his hands at once; for another body or mount see <see cref="ChangeClothes"/>.</summary>
        private void OnOutfitChanged()
        {
            PlayerKit.Arm(_player, Stock.Found.Weapons, Outfit.Now);
            if (Answers == null)
            {
                ChangeClothes();
            }
        }

        /// <summary>A body is put on before the scene begins: he shuts his eyes and stands there anew.</summary>
        private void ChangeClothes()
        {
            FighterPick now = Outfit.Now;
            if ((now.Look == _worn && now.Mount == _ridden) || _player.IsDead || IsInTrouble)
            {
                return;
            }

            Vector3 at = _player.Ride != null ? _player.Ride.transform.position : _player.transform.position; // not up in the saddle
            bool stays = now.Mount == 0 || (now.Mount == _ridden && _player.Ride != null);
            if (stays || FreeSpot.Find(at, Quaternion.Euler(0f, _player.transform.eulerAngles.y, 0f), new Vector3(0.7f, 1.2f, 1.5f), out at))
            {
                Duty.ComeBackHere(at, _player.transform.eulerAngles.y); // else, with a mount, where everybody comes in
            }

            (_worn, _ridden) = (now.Look, now.Mount);
            if (_guide != null)
            {
                _guide.GoOnAfterwards();
            }

            Blink.Into(gameObject.scene.name);
        }

        /// <summary>He is being fought: no time for other clothes.</summary>
        private bool IsInTrouble => (_raids != null && _raids.Current != TownRaids.State.Quiet)
            || System.Array.Exists(FindObjectsByType<TownVillagerBrain>(), one => one.IsProvoked && one.TryGetComponent(out Health health) && !health.IsDead);

        // ------------------------------------------------------------------ every frame

        private void Update()
        {
            if (_reader == null || Blink.IsBusy)
            {
                return;
            }

            if (Answers != null)
            {
                if (_player.IsDead)
                {
                    _gear = null;
                    Close();
                    return;
                }

                _reader.Suppressed = _combat.Suppressed = true; // getting up from a fall would give them back
                if (!MenuInput.Free)
                {
                    return;
                }

                _input.Read();
                if (_input.Back)
                {
                    Close();
                }
                else
                {
                    Answers.Handle(_input);
                }
            }
            else if (MenuInput.ListPressed && MenuInput.Free && !GamePause.IsPaused && !_player.IsDead && !IsInTrouble)
            {
                if (_guide != null)
                {
                    AskTheWay();
                }
            }
            else if (Time.time >= _nextLook)
            {
                _nextLook = Time.time + 1f;
                ChangeClothes(); // what he picked while they were after him
            }
        }

        private void OnGUI()
        {
            if (GamePause.IsPaused)
            {
                return;
            }

            MenuStyle.Fit();
            if (Answers != null)
            {
                MenuStyle.ShadeLeft(1300f);
                float y = MenuStyle.Height * 0.24f;
                MenuStyle.Word(new Rect(112f, y, 900f, 80f), _title, MenuStyle.Name);
                y += 96f;
                foreach (string line in _says)
                {
                    MenuStyle.Word(new Rect(114f, y, 1250f, TextLine), line, MenuStyle.RowLabel, 0.9f);
                    y += TextLine;
                }

                Answers.Draw(90f, y + 28f, 760f);
                return;
            }

            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            _corner ??= new GUIStyle(MenuStyle.Row) { fontSize = 22 };
            string keys = MenuInput.UsingPad ? "View 問路、裝備　　Start 設定" : "Tab 問路、裝備　　Esc 設定";
            MenuStyle.Word(new Rect(36f, MenuStyle.Height - 56f, 900f, 34f), $"{PlayerCareer.Current.Money} 枚　　{keys}", _corner, 0.6f);
            if (_guide != null && !_player.IsDead)
            {
                _guide.Say();
            }
        }
    }
}
