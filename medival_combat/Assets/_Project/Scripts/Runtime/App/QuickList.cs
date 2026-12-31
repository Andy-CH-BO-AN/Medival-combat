using System;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// Everything that can be picked by hand in the arena, for whoever knows what they want or cannot
    /// walk there: Tab (the gamepad's View) opens a short page of what there is to do, and the rest lies
    /// behind it. Left and right change a row, Enter on a row spreads out all there is to choose, Esc
    /// goes back. On the sand it opens on 開打, so Tab and Enter is a fight.
    /// </summary>
    public sealed class QuickList : MonoBehaviour
    {
        private const float Left = 90f, ListWidth = 640f, GridWidth = 1080f, ShadeWidth = 1150f;

        private enum Page
        {
            /// <summary>The few big things to do; every other page is behind one of them.</summary>
            Home,
            /// <summary>Who fights whom, with what and where.</summary>
            Duel,
            Battle,
            /// <summary>Places to go to at once.</summary>
            Away,
        }

        private readonly MenuInput _input = new MenuInput();
        private Picks _picks;
        private Action _fight;
        private Action _train;
        private Action _goToBattle;
        private Action<string> _visit;
        private Action _work;
        private Action _way;
        private Func<bool> _inTheCity;
        private MenuList _home;
        private MenuList _duel;
        private MenuList _away;
        private MenuList _battle;
        private Page _page;
        private bool _battleIsSiege;
        private MenuList _army; // the page of one side's army, or null
        private bool _armyIsMine;
        private Action _battleBack; // opened at the battle page: back leads there, not to the first page
        private MenuList _grid;
        private string _gridName;
        private Func<int, SoldierCard?> _gridCard;

        public bool IsOpen { get; private set; }
        /// <summary>The list on show: the rows of the page, or the choices of one of them.</summary>
        public MenuList List => _grid ?? _page switch { Page.Duel => _duel, Page.Battle => _army ?? _battle, Page.Away => _away, _ => _home };

        /// <summary>Raised as it opens and shuts.</summary>
        public event Action<bool> Shown;

        /// <param name="fight">Starts the duel on the field picked.</param>
        /// <param name="battle">Starts the battle of squads picked on its own page.</param>
        /// <param name="train">Goes to the training ground.</param>
        /// <param name="visit">Goes to this scene to look round.</param>
        /// <param name="work">Goes to the town where a sellsword finds work.</param>
        /// <param name="way">Asks for the way to somebody or to a gate.</param>
        /// <param name="inTheCity">He walks about in the city: then the way comes before the fight.</param>
        public void Configure(Picks picks, Action fight, Action battle, Action train, Action<string> visit, Action work, Action way, Func<bool> inTheCity)
        {
            _picks = picks;
            _fight = fight;
            _goToBattle = battle;
            _train = train;
            _visit = visit;
            _work = work;
            _way = way;
            _inTheCity = inTheCity;
            BuildHomePage();
            BuildBattlePage();
            _duel = new MenuList { RowHeight = 48f }.Add(MenuRow.Do("開打", () => Leave(_fight)));
            Row("武器", MyWeapon, apart: true);
            Row("盾牌", MyShield);
            Row("坐騎", MyMount);
            Row("角色", MyLook);
            _duel.Add(MenuRow.Switch("我的技能", () => DuelSettings.UseSkills, on => DuelSettings.UseSkills = on));
            Row("對手", TheirLook, apart: true);
            Row("對手武器", TheirWeapon);
            Row("對手盾牌", TheirShield);
            Row("對手坐騎", TheirMount);
            Row("難度", Difficulty);
            Row("場地", Field, apart: true);
            Row("天氣", Weather, oneAtATime: true);
            _duel.Add(MenuRow.Do("回上一頁", () => Show(Page.Home), apart: true));

            _away = new MenuList().Add(MenuRow.Do("接活賺錢", () => Leave(_work)))
                .Add(MenuRow.Do("訓練場", () => Leave(_train)))
                .Add(MenuRow.Do("逛中古城鎮", () => Leave(() => _visit(GameScenes.TownExplore))))
                .Add(MenuRow.Do("逛維京城鎮", () => Leave(() => _visit(GameScenes.ExploreVikingTown))))
                .Add(MenuRow.Do("逛中古堡壘", () => Leave(() => _visit(GameScenes.ExploreFortress))))
                .Add(MenuRow.Do("回上一頁", () => Show(Page.Home), apart: true));
        }

        /// <summary>What he most likely wants comes first: on the sand the fight, in the city the way.</summary>
        private void BuildHomePage()
        {
            MenuRow fight = MenuRow.Do("開打", () => Leave(_fight)), way = MenuRow.Do("找路", () => Leave(_way));
            bool lost = _inTheCity();
            _home = new MenuList().Add(lost ? way : fight);
            if (lost)
            {
                _home.Add(fight);
            }

            _home.Add(MenuRow.Do("換裝備和對手", () => Show(Page.Duel))).Add(MenuRow.Do("會戰", () => Show(Page.Battle)));
            if (!lost)
            {
                _home.Add(way);
            }

            _home.Add(MenuRow.Do("直接出發", () => Show(Page.Away)));
        }

        /// <summary>The fight behind 開打, in a line.</summary>
        private string FightNote() => $"對 {_picks.TheirName}，{DuelSettings.Label(DuelSettings.Difficulty)}，{DuelSettings.Label(DuelSettings.Field)}";

        /// <summary>The battle of squads: you go as you are picked on the page of the duel.</summary>
        private void BuildBattlePage()
        {
            _battleIsSiege = BattleSettings.IsSiege(BattleSettings.Field);
            _battle = new MenuList().Add(MenuRow.Do("開打", () => Leave(_goToBattle)));
            Row(_battle, "場地", BattleField, apart: true);
            Row(_battle, "天氣", Weather, oneAtATime: true);
            Row(_battle, "難度", Difficulty);
            if (_battleIsSiege)
            {
                Row(_battle, "你要", SideOfTheWall);
                Row(_battle, "攻方人數", () => Number(BattleSettings.AttackerNumbers, BattleSettings.Attackers, n => BattleSettings.Attackers = n));
                Row(_battle, "守軍人數", () => Number(BattleSettings.DefenderNumbers, BattleSettings.Defenders, n => BattleSettings.Defenders = n));
                Row(_battle, "平民人數", () => Number(BattleSettings.CivilianNumbers, BattleSettings.Civilians, n => BattleSettings.Civilians = n));
            }

            _battle.Add(MenuRow.Switch("鐵血模式", () => BattleSettings.Hardcore, on => BattleSettings.Hardcore = on))
                .Add(MenuRow.Choose("我方軍隊", () => Summary(true), null, () => ShowArmy(true), apart: true))
                .Add(MenuRow.Choose("敵方軍隊", () => Summary(false), null, () => ShowArmy(false)))
                .Add(MenuRow.Do("回上一頁", LeaveBattlePage, apart: true));
        }

        /// <summary>How many of one side there are and of what; where a fortress is stormed the numbers are on the page before.</summary>
        private void ShowArmy(bool mine)
        {
            _armyIsMine = mine;
            _army = new MenuList();
            if (!_battleIsSiege)
            {
                Row(_army, "人數", () => Number(BattleSettings.Sizes, BattleSettings.Size(mine), n => BattleSettings.SetSize(mine, n)));
            }

            foreach (TroopKind kind in BattleSettings.Kinds)
            {
                TroopKind of = kind;
                if (of == TroopKind.Rider && BattleSettings.MostRiders(BattleSettings.Field) == 0)
                {
                    continue;
                }

                Row(_army, BattleSettings.Label(kind), () => Troops(mine, of), apart: kind == TroopKind.Sword && !_battleIsSiege);
            }

            if (!mine)
            {
                _army.Add(MenuRow.Do("跟我方一樣", BattleSettings.MatchTheirsToMine, apart: true));
            }

            _army.Add(MenuRow.Do("回上一頁", () => _army = null, apart: mine));
        }

        /// <summary>The men this side gets as it is picked, by kind. You come on top of yours.</summary>
        private int[] Counted(bool mine)
        {
            DuelField field = BattleSettings.Field;
            bool youRide = mine && !_battleIsSiege && _picks.Mine.Mount > 0;
            int knights = _battleIsSiege && mine != BattleSettings.PlayerAttacks ? BattleSettings.FromGarrison(BattleSettings.KeepGuards(BattleSettings.Defenders)) : 0;
            return Army.Count(BattleSettings.Men(mine, field) - (mine ? 1 : 0) - knights, BattleSettings.Shares(mine, field), BattleSettings.MostRiders(field) - (youRide ? 1 : 0));
        }

        private string Summary(bool mine)
        {
            int[] counts = Counted(mine);
            IEnumerable<string> kinds = BattleSettings.Kinds.Where(k => counts[(int)k] > 0).Select(BattleSettings.ShortLabel);
            return $"{BattleSettings.Men(mine, BattleSettings.Field)} 人：{string.Join("、", kinds)}";
        }

        private string ArmyNote(bool mine)
        {
            int[] counts = Counted(mine);
            IEnumerable<string> kinds = BattleSettings.Kinds.Where(k => counts[(int)k] > 0).Select(k => $"{BattleSettings.Label(k)} {counts[(int)k]}");
            return string.Join("、", kinds) + (mine ? "，加上你。" : "。");
        }

        /// <summary>The storming of the fortress has rows of its own; whoever was on one stays there.</summary>
        private void PickBattleField(DuelField field)
        {
            BattleSettings.Field = field;
            if (BattleSettings.IsSiege(field) != _battleIsSiege)
            {
                int row = _battle.Selected;
                BuildBattlePage();
                _battle.Select(row);
            }
        }

        private void Show(Page page)
        {
            _page = page;
            _army = null;
            List.Select(0);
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
            /// <summary>What there is to know of each, shown while it is picked out, or null.</summary>
            public readonly Func<int, SoldierCard?> Card;

            public Choice(int count, int now, Func<int, string> name, Action<int> take, string isFixed = null, Func<int, SoldierCard?> card = null)
            {
                Card = card;
                Count = count;
                Now = now;
                Name = name;
                Take = take;
                Fixed = isFixed;
            }
        }

        private void Row(string label, Func<Choice> choice, bool apart = false, bool oneAtATime = false) =>
            Row(_duel, label, choice, apart, oneAtATime);

        private void Row(MenuList list, string label, Func<Choice> choice, bool apart = false, bool oneAtATime = false)
        {
            list.Add(MenuRow.Choose(label,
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
            _gridCard = c.Card;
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
        }, card: Card);

        private SoldierCard? Card(int look) => look < _picks.Soldiers.Count ? new SoldierCard(_picks.Soldiers, look) : (SoldierCard?)null;

        /// <summary>The last one is a random one.</summary>
        private Choice TheirLook()
        {
            int count = _picks.Soldiers.Count;
            return new Choice(count + 1, _picks.Theirs.Look < 0 ? count : _picks.Theirs.Look, i => i < count ? _picks.Soldiers.Name(i) : "隨機", i =>
            {
                FighterPick pick = _picks.Theirs;
                pick.Look = i < count ? i : FighterPick.Random;
                _picks.SetTheirs(pick);
            }, card: Card);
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
                i => DuelSettings.Field = all[i]);
        }

        private Choice BattleField()
        {
            DuelField[] all = BattleSettings.Fields;
            return new Choice(all.Length, Array.IndexOf(all, BattleSettings.Field), i => DuelSettings.Label(all[i]), i => PickBattleField(all[i]));
        }

        private static Choice Number(int[] all, int now, Action<int> take) => new Choice(all.Length, Array.IndexOf(all, now), i => $"{all[i]} 人", i => take(all[i]));

        private static Choice SideOfTheWall() =>
            new Choice(2, BattleSettings.PlayerAttacks ? 1 : 0, i => i == 0 ? "守城" : "攻城", i => BattleSettings.PlayerAttacks = i == 1);

        private static Choice Troops(bool mine, TroopKind kind) => new Choice(BattleSettings.MostShare + 1, BattleSettings.Share(mine, kind),
            BattleSettings.ShareLabel, i => BattleSettings.SetShare(mine, kind, i));

        /// <summary>What is worth knowing before this battle, or nothing.</summary>
        private static string BattleNote()
        {
            string note = BattleSettings.Hardcore ? "鐵血模式：沒有光替你認人。" : "";
            DuelField field = BattleSettings.Field;
            bool siege = BattleSettings.IsSiege(field);
            int all = BattleSettings.Men(true, field) + BattleSettings.Men(false, field) + (siege ? BattleSettings.Civilians : 0);
            note = (all > 2 * BattleSettings.SmoothUpTo ? $"共 {all} 人，可能會很卡。" : "") + note;
            if (siege)
            {
                return $"平民死光，攻方就贏。兩邊都步行，正門和城牆有 {BattleSettings.KeepGuards(BattleSettings.Defenders)} 個騎士守著。" + note;
            }

            int riders = BattleSettings.MostRiders(field);
            return riders < Mathf.Max(BattleSettings.Size(true), BattleSettings.Size(false)) ? note + $"競技場每邊最多 {riders} 個騎兵。" : note;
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

        public void Open() => Open(null);

        /// <summary>Straight to the page of the battle, with this field picked.</summary>
        /// <param name="back">Done as the page is left again without a battle.</param>
        public void OpenBattle(DuelField field, Action back)
        {
            PickBattleField(field);
            Open(back);
        }

        private void Open(Action battleBack)
        {
            if (IsOpen || _home == null)
            {
                return;
            }

            MenuInput.Take();
            _input.Reset();
            _grid = null;
            _battleBack = battleBack;
            BuildHomePage();
            Show(battleBack != null ? Page.Battle : Page.Home);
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

        private void LeaveBattlePage()
        {
            if (_battleBack != null)
            {
                Leave(_battleBack);
            }
            else
            {
                Show(Page.Home);
            }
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
            else if (_page == Page.Battle && _army != null)
            {
                _army = null;
            }
            else if (_page == Page.Battle)
            {
                LeaveBattlePage();
            }
            else if (_page != Page.Home)
            {
                Show(Page.Home);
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
                if (_grid != null) // a click may just have shut it
                {
                    _gridCard?.Invoke(_grid.Selected)?.Draw(new Rect(Left + 22f, top + _grid.Height + 24f, 800f, SoldierCard.Height), MenuStyle.Row);
                }

                return;
            }

            if (_page != Page.Duel)
            {
                MenuList page = List;
                (string name, string note) = _page switch
                {
                    Page.Home => ("要做什麼？", FightNote()),
                    Page.Away => ("直接出發", "馬上就到，不用走路。"),
                    _ => _army == null ? ("會戰", BattleNote()) : (_armyIsMine ? "我方軍隊" : "敵方軍隊", ArmyNote(_armyIsMine)),
                };
                float y = Mathf.Max(140f, (MenuStyle.Height - page.Height) * 0.5f);
                MenuStyle.Word(new Rect(Left + 22f, y - 104f, ListWidth, 80f), name, MenuStyle.Name);
                MenuStyle.Word(new Rect(Left + 22f, y + page.Height + 16f, ShadeWidth - Left, 40f), note, MenuStyle.Row, MenuStyle.Gold);
                page.Draw(Left, y, ListWidth); // last: a click may turn the page
                return;
            }

            _duel.Draw(Left, Mathf.Max(20f, (MenuStyle.Height - _duel.Height) * 0.5f), ListWidth);
        }
    }
}
