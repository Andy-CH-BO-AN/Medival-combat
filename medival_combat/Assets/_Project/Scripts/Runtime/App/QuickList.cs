using System;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// Everything that can be picked by hand in the arena, as one list for whoever knows what they
    /// want or cannot walk there: Tab (the gamepad's View) opens it, left and right change a row,
    /// Enter on a row spreads out all there is to choose, Esc goes back. It opens on 開打, so Tab and
    /// Enter is a fight.
    /// </summary>
    public sealed class QuickList : MonoBehaviour
    {
        private const float Left = 90f, ListWidth = 640f, GridWidth = 1080f, ShadeWidth = 1150f;

        private readonly MenuInput _input = new MenuInput();
        private Picks _picks;
        private Action _fight;
        private Action _train;
        private Action<string> _visit;
        private MenuList _list;
        private MenuList _grid;
        private string _gridName;
        private Func<int, string> _gridNote;

        public bool IsOpen { get; private set; }
        /// <summary>The list on show: the rows, or the choices of one of them.</summary>
        public MenuList List => _grid ?? _list;

        /// <summary>Raised as it opens and shuts.</summary>
        public event Action<bool> Shown;

        /// <param name="fight">Starts the duel on the field picked.</param>
        /// <param name="train">Goes to the training ground.</param>
        /// <param name="visit">Goes to this scene to look round.</param>
        public void Configure(Picks picks, Action fight, Action train, Action<string> visit)
        {
            _picks = picks;
            _fight = fight;
            _train = train;
            _visit = visit;
            _list = new MenuList().Add(MenuRow.Do("開打", () => Leave(_fight)));
            Row("武器", MyWeapon, apart: true);
            Row("盾牌", MyShield);
            Row("坐騎", MyMount);
            Row("角色", MyLook);
            Row("對手", TheirLook, apart: true);
            Row("對手武器", TheirWeapon);
            Row("對手盾牌", TheirShield);
            Row("對手坐騎", TheirMount);
            Row("難度", Difficulty);
            Row("場地", Field, apart: true);
            Row("天氣", Weather, oneAtATime: true);
            _list.Add(MenuRow.Do("訓練場", () => Leave(_train), apart: true))
                .Add(MenuRow.Do("逛中古城鎮", () => Leave(() => _visit(GameScenes.TownExplore))))
                .Add(MenuRow.Do("逛維京城鎮", () => Leave(() => _visit(GameScenes.ExploreVikingTown))))
                .Add(MenuRow.Do("逛中古堡壘", () => Leave(() => _visit(GameScenes.ExploreFortress))));
        }

        /// <summary>Something to choose: how many there are, which one it is, their names, and taking one.</summary>
        private readonly struct Choice
        {
            public readonly int Count;
            public readonly int Now;
            public readonly Func<int, string> Name;
            public readonly Action<int> Take;
            /// <summary>Why there is nothing to choose just now, or null.</summary>
            public readonly string Fixed;
            /// <summary>A few words on each, shown while it is picked out, or null.</summary>
            public readonly Func<int, string> Note;

            public Choice(int count, int now, Func<int, string> name, Action<int> take, string isFixed = null, Func<int, string> note = null)
            {
                Note = note;
                Count = count;
                Now = now;
                Name = name;
                Take = take;
                Fixed = isFixed;
            }
        }

        private void Row(string label, Func<Choice> choice, bool apart = false, bool oneAtATime = false)
        {
            _list.Add(MenuRow.Choose(label,
                () =>
                {
                    Choice c = choice();
                    return c.Fixed ?? c.Name(c.Now);
                },
                way =>
                {
                    Choice c = choice();
                    if (c.Fixed == null)
                    {
                        c.Take(((c.Now + way) % c.Count + c.Count) % c.Count);
                    }
                },
                () => Spread(label, choice()), apart, oneAtATime));
        }

        /// <summary>All there is to choose from, at once.</summary>
        private void Spread(string label, Choice c)
        {
            if (c.Fixed != null)
            {
                return;
            }

            _gridName = label;
            _gridNote = c.Note;
            _grid = new MenuList(3);
            for (int i = 0; i < c.Count; i++)
            {
                int taken = i;
                _grid.Add(MenuRow.Do(c.Name(i), () =>
                {
                    c.Take(taken);
                    _grid = null;
                }));
            }

            _grid.Select(c.Now);
        }

        // ------------------------------------------------------------------ what there is to choose

        private Choice MyWeapon() => new Choice(_picks.Weapons.Count, _picks.Mine.Weapon, i => _picks.Weapons.Get(i).DisplayName, i =>
        {
            FighterPick pick = _picks.Mine;
            pick.TakeWeapon(_picks.Weapons, i);
            _picks.SetMine(pick);
        });

        private Choice MyShield() => Shields(_picks.Mine, _picks.SetMine);

        private Choice MyMount() => Mounts(_picks.Mine, _picks.SetMine);

        private Choice MyLook() => new Choice(_picks.Soldiers.Count, _picks.Mine.Look, _picks.Soldiers.Name, i =>
        {
            FighterPick pick = _picks.Mine;
            pick.Look = i;
            _picks.SetMine(pick);
        }, note: Wears);

        /// <summary>What protects a soldier.</summary>
        private string Wears(int look) => look < _picks.Soldiers.Count ? _picks.Soldiers.Armour(look).Describe() : "每場來的人都不一樣";

        /// <summary>The last one is a random one.</summary>
        private Choice TheirLook()
        {
            int count = _picks.Soldiers.Count;
            return new Choice(count + 1, _picks.Theirs.Look < 0 ? count : _picks.Theirs.Look, i => i < count ? _picks.Soldiers.Name(i) : "隨機", i =>
            {
                FighterPick pick = _picks.Theirs;
                pick.Look = i < count ? i : FighterPick.Random;
                _picks.SetTheirs(pick);
            }, note: Wears);
        }

        private Choice TheirWeapon()
        {
            int count = _picks.Weapons.Count;
            return new Choice(count + 1, _picks.Theirs.RandomGear ? count : _picks.Theirs.Weapon, i => i < count ? _picks.Weapons.Get(i).DisplayName : "隨機", i =>
            {
                FighterPick pick = _picks.Theirs;
                if (i < count)
                {
                    pick.TakeWeapon(_picks.Weapons, i);
                }
                else
                {
                    pick.RandomGear = true;
                }

                _picks.SetTheirs(pick);
            });
        }

        private Choice TheirShield() => Shields(_picks.Theirs, _picks.SetTheirs);

        private Choice TheirMount() => Mounts(_picks.Theirs, _picks.SetTheirs);

        private Choice Shields(FighterPick of, Action<FighterPick> set)
        {
            WeaponCatalog weapons = _picks.Weapons;
            string isFixed = of.RandomGear ? "跟武器一起隨機" : FighterPick.CanCarryShield(weapons, of.Weapon) ? null : "武器要用雙手";
            return new Choice(weapons.Shields.Count + 1, of.Shield, i => i == 0 ? "不拿盾" : weapons.Shield(i).DisplayName, i =>
            {
                of.TakeShield(weapons, i);
                set(of);
            }, isFixed);
        }

        private Choice Mounts(FighterPick of, Action<FighterPick> set) =>
            new Choice(_picks.Mounts.Count + 1, of.Mount, i => i == 0 ? "步行" : _picks.Mounts.Name(i), i =>
            {
                of.Mount = i;
                set(of);
            });

        private static Choice Difficulty() => new Choice(3, (int)DuelSettings.Difficulty, i => DuelSettings.Label((DuelDifficulty)i),
            i => DuelSettings.Difficulty = (DuelDifficulty)i);

        private static Choice Field()
        {
            DuelField[] all = DuelSettings.Fields;
            return new Choice(all.Length, Array.IndexOf(all, DuelSettings.Field), i => DuelSettings.Label(all[i]),
                i => DuelSettings.Field = all[i], DuelSettings.AnyMounted ? "草地（有人騎馬）" : null);
        }

        private static Choice Weather()
        {
            WeatherKind[] all = WeatherSettings.All;
            return new Choice(all.Length + 1, WeatherSettings.Random ? all.Length : Array.IndexOf(all, WeatherSettings.Selected),
                i => i < all.Length ? WeatherSettings.Label(all[i]) : "隨機", i =>
                {
                    if (i < all.Length)
                    {
                        WeatherSettings.Selected = all[i];
                    }
                    else
                    {
                        WeatherSettings.Random = true;
                    }
                });
        }

        // ------------------------------------------------------------------ opening and shutting

        public void Open()
        {
            if (IsOpen || _list == null)
            {
                return;
            }

            MenuInput.Take();
            _input.Reset();
            _grid = null;
            _list.Select(0);
            IsOpen = true;
            Shown?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            MenuInput.Take();
            _grid = null;
            IsOpen = false;
            Shown?.Invoke(false);
        }

        private void Leave(Action where)
        {
            Close();
            where();
        }

        private void Update()
        {
            if (!IsOpen || !MenuInput.Free)
            {
                return;
            }

            _input.Read();
            if (MenuInput.ListPressed)
            {
                Close();
            }
            else if (!_input.Back)
            {
                List.Handle(_input);
            }
            else if (_grid != null)
            {
                _grid = null;
            }
            else
            {
                Close();
            }
        }

        private void OnGUI()
        {
            if (!IsOpen)
            {
                return;
            }

            GUI.depth = -5;
            MenuStyle.Fit();
            MenuStyle.ShadeLeft(ShadeWidth);
            if (_grid != null)
            {
                float top = MenuStyle.Height * 0.3f;
                MenuStyle.Word(new Rect(Left + 22f, top - 104f, ListWidth, 80f), _gridName, MenuStyle.Name);
                _grid.Draw(Left, top, GridWidth);
                if (_gridNote != null && _grid != null) // a click may just have shut it
                {
                    MenuStyle.Word(new Rect(Left + 22f, top + _grid.Height + 18f, GridWidth, 40f), _gridNote(_grid.Selected), MenuStyle.Row, 0.85f);
                }

                return;
            }

            _list.Draw(Left, Mathf.Max(20f, (MenuStyle.Height - _list.Height) * 0.5f), ListWidth);
        }
    }
}
