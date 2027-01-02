using System;
using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.Career
{
    /// <summary>What can be owned.</summary>
    public enum Goods
    {
        Soldier,
        Weapon,
        Shield,
        Mount,
        /// <summary>Not owned once for all like the others: counted, and used up.</summary>
        Arrow,
        /// <summary>The same, but there is only so much room in his pack.</summary>
        Food,
    }

    /// <summary>
    /// The player as a sellsword: his money, the soldiers he can go as, his arms and mounts, and what he takes
    /// along. Saved after every change. In the arena none of this counts: there everything is free, see
    /// <see cref="OnDuty"/> and <see cref="Modes.PlayerKit"/>.
    /// </summary>
    public sealed class PlayerCareer
    {
        private static PlayerCareer s_current;

        private readonly CareerFile _file;
        private readonly CareerData _data;
        private bool _unsaved;

        public PlayerCareer(CareerFile file)
        {
            _file = file;
            _data = file.Load();
            _data.arrows ??= new int[ArrowRules.Kinds];
            Array.Resize(ref _data.arrows, ArrowRules.Kinds);
            for (int i = 0; i < ArrowRules.Kinds; i++)
            {
                _data.arrows[i] = Math.Max(0, _data.arrows[i]); // below 0 would be without end
            }

            _data.food ??= new int[FoodRules.Kinds];
            Array.Resize(ref _data.food, FoodRules.Kinds);
            for (int i = 0; i < FoodRules.Kinds; i++)
            {
                _data.food[i] = Math.Min(FoodRules.Room, Math.Max(0, _data.food[i]));
            }
        }

        /// <summary>The player's own, read when it is first asked for. Tests put another in its place, and null back.</summary>
        public static PlayerCareer Current
        {
            get => s_current ??= new PlayerCareer(CareerFile.Own);
            set => s_current = value;
        }

        /// <summary>He is out on a job: he fights with what he owns, until he is back in the arena.</summary>
        public static bool OnDuty { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() // statics survive when domain reload is off
        {
            s_current = null;
            OnDuty = false;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            Application.quitting -= SaveArrows;
            Application.quitting += SaveArrows;
        }

        private static void OnSceneUnloaded(Scene scene) => SaveArrows();

        /// <summary>Not after every shot: that would be a file in the middle of a fight. With every other change they are saved as well.</summary>
        private static void SaveArrows()
        {
            if (s_current != null && s_current._unsaved)
            {
                s_current.Save();
            }
        }

        private void Save()
        {
            _unsaved = false;
            _file.Save(_data);
        }

        public int Money => _data.money;

        public bool Rides => !string.IsNullOrEmpty(_data.mount);

        public void Earn(int money)
        {
            if (money > 0)
            {
                _data.money = (int)Math.Min(int.MaxValue, (long)_data.money + money);
                Save();
            }
        }

        /// <summary>Puts so much down. False, and nothing paid, when he has not got it.</summary>
        public bool TryPay(int price)
        {
            if (price < 0 || _data.money < price)
            {
                return false;
            }

            _data.money -= price;
            Save();
            return true;
        }

        /// <summary>He has beaten one of these in a trial of strength: they think well of him.</summary>
        public bool HasBeaten(string soldier) => _data.beaten != null && _data.beaten.Contains(soldier);

        public void Beat(IEnumerable<string> soldiers)
        {
            _data.beaten ??= new List<string>();
            foreach (string soldier in soldiers)
            {
                if (!string.IsNullOrEmpty(soldier) && !_data.beaten.Contains(soldier))
                {
                    _data.beaten.Add(soldier);
                }
            }

            Save();
        }

        /// <summary>The best he has done at this place; null: he has never held it.</summary>
        public HeldPost BestAt(string post) => _data.held?.Find(one => one.post == post);

        /// <summary>He has held this place so long (s), with so much credit for the senators and so many killed.</summary>
        /// <returns>True: longer than ever before.</returns>
        public bool Remember(string post, int seconds, int senators, int kills)
        {
            _data.held ??= new List<HeldPost>();
            HeldPost best = BestAt(post);
            if (best == null)
            {
                _data.held.Add(best = new HeldPost { post = post });
            }

            bool longer = seconds > best.seconds;
            (best.seconds, best.senators, best.kills) = (Math.Max(best.seconds, seconds), Math.Max(best.senators, senators), Math.Max(best.kills, kills));
            Save();
            return longer;
        }

        /// <summary>Those who go with him.</summary>
        public IReadOnlyList<HiredMan> Hired => _data.hired ??= new List<HiredMan>();
        public int HiredSoFar => _data.hiredSoFar;

        /// <summary>Pays him, and has him from now on. False, and nothing paid, without the money.</summary>
        public bool TryHire(string kind, string name, int fee)
        {
            if (!TryPay(fee))
            {
                return false;
            }

            _data.hired ??= new List<HiredMan>();
            _data.hired.Add(new HiredMan { kind = kind, name = name });
            _data.hiredSoFar++;
            Save();
            return true;
        }

        /// <summary>Buys him something to ride.</summary>
        public bool TryMount(HiredMan man, string mount, int price)
        {
            if (!TryPay(price))
            {
                return false;
            }

            man.mount = mount;
            Save();
            return true;
        }

        /// <summary>He has fallen, or been sent away.</summary>
        public void Part(HiredMan man)
        {
            if (_data.hired != null && _data.hired.Remove(man))
            {
                Save();
            }
        }

        /// <summary>His best time in this race (s); null: he has never come home from it.</summary>
        public float? BestTime(string race) => _data.raced?.Find(one => one.race == race)?.seconds;

        /// <summary>He has come home from this race in so many seconds.</summary>
        /// <returns>True: faster than ever before, and not for the first time.</returns>
        public bool RememberTime(string race, float seconds)
        {
            _data.raced ??= new List<RaceTime>();
            RaceTime best = _data.raced.Find(one => one.race == race);
            bool faster = best != null && seconds < best.seconds;
            if (best == null)
            {
                _data.raced.Add(best = new RaceTime { race = race, seconds = seconds });
            }

            best.seconds = Math.Min(best.seconds, seconds);
            Save();
            return faster;
        }

        public bool HasDone(string job) => _data.done.Contains(job);

        public int Level(Skill skill) => Skills.LevelAt(Points(skill));

        public int Points(Skill skill) => _data.practice != null && (int)skill < _data.practice.Length ? _data.practice[(int)skill] : 0;

        /// <summary>What a job brought him, and that it is done (null: it is not).</summary>
        /// <param name="practice">Points in each skill, by its number.</param>
        public void Settle(int money, string done, IReadOnlyList<float> practice)
        {
            if (_data.practice == null || _data.practice.Length != Skills.Count)
            {
                Array.Resize(ref _data.practice, Skills.Count);
            }

            for (int i = 0; i < Skills.Count; i++)
            {
                _data.practice[i] = (int)Math.Min(1000000f, _data.practice[i] + Math.Max(0f, practice[i]));
            }

            if (done != null && !_data.done.Contains(done))
            {
                _data.done.Add(done);
            }

            _data.money = (int)Math.Min(int.MaxValue, (long)_data.money + Math.Max(0, money));
            Save();
        }

        /// <summary>The captain's messenger has told him about the town; he comes running only once.</summary>
        public bool WasCalled
        {
            get => _data.called;
            set
            {
                if (_data.called != value)
                {
                    _data.called = value;
                    Save();
                }
            }
        }

        /// <summary>The messenger has told him about the senator; that he does only once too.</summary>
        public bool WasCalledToRome
        {
            get => _data.calledToRome;
            set
            {
                if (_data.calledToRome != value)
                {
                    _data.calledToRome = value;
                    Save();
                }
            }
        }

        /// <summary>It is counted, and bought again and again.</summary>
        public static bool IsUsedUp(Goods kind) => kind is Goods.Arrow or Goods.Food;

        /// <param name="id">As the catalog or roster names it: a weapon by its ItemId, so both grips of a spear are one thing.</param>
        public bool Owns(Goods kind, string id) => !string.IsNullOrEmpty(id) && !IsUsedUp(kind) && Owned(kind).Contains(id);

        /// <summary>Pays for it and has it. False, and nothing paid, when he has it already or not the money.</summary>
        public bool TryBuy(Goods kind, string id, int price)
        {
            if (IsUsedUp(kind) || string.IsNullOrEmpty(id) || price < 0 || Owns(kind, id) || _data.money < price)
            {
                return false;
            }

            _data.money -= price;
            Owned(kind).Add(id);
            Save();
            return true;
        }

        /// <summary>How many arrows of this kind he has.</summary>
        public int Arrows(ArrowKind kind) => _data.arrows[(int)kind];

        /// <summary>His arrows themselves: what he shoots is gone, and what he buys is there at once.</summary>
        public Quiver Quiver => new Quiver(_data.arrows, () => _unsaved = true);

        /// <summary>Pays for so many and has them, as often as he likes. False, and nothing paid, without the money.</summary>
        public bool TryBuyArrows(ArrowKind kind, int count, int price)
        {
            if (count <= 0 || price < 0 || _data.money < price)
            {
                return false;
            }

            _data.money -= price;
            _data.arrows[(int)kind] = (int)Math.Min(int.MaxValue, (long)_data.arrows[(int)kind] + count);
            Save();
            return true;
        }

        /// <summary>How many of these are in his pack.</summary>
        public int InPack(Food food) => _data.food[(int)food];

        public bool HasRoomFor(Food food) => InPack(food) < FoodRules.Room;

        /// <summary>Pays for one and puts it into his pack. False, and nothing paid, without the money or the room.</summary>
        public bool TryBuyFood(Food food, int price)
        {
            if (price < 0 || _data.money < price || !HasRoomFor(food))
            {
                return false;
            }

            _data.money -= price;
            _data.food[(int)food]++;
            Save();
            return true;
        }

        /// <summary>He has eaten or drunk one: it is gone. It is written down with the arrows.</summary>
        public bool TryEat(Food food)
        {
            if (InPack(food) <= 0)
            {
                return false;
            }

            _data.food[(int)food]--;
            _unsaved = true;
            return true;
        }

        /// <summary>
        /// Goes as this soldier, with these arms and this mount, from now on. False, and all stays as it was,
        /// when something of it is not his.
        /// </summary>
        /// <param name="second">The weapon to change to, an index into the catalog; −1 for none.</param>
        public bool TryTake(FighterPick pick, int second, SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts)
        {
            pick = pick.Checked(soldiers, weapons, mounts);
            if (!Owns(Goods.Soldier, soldiers.Id(pick.Look))
                || !Owns(Goods.Weapon, weapons.ItemId(pick.Weapon))
                || (second >= 0 && !Owns(Goods.Weapon, weapons.ItemId(second)))
                || (pick.Shield > 0 && !Owns(Goods.Shield, weapons.ShieldId(pick.Shield)))
                || (pick.Mount > 0 && !Owns(Goods.Mount, mounts.Id(pick.Mount))))
            {
                return false;
            }

            _data.soldier = soldiers.Id(pick.Look);
            _data.weapon = weapons.Id(pick.Weapon);
            _data.secondWeapon = second >= 0 && weapons.ItemId(second) != weapons.ItemId(pick.Weapon) ? weapons.Id(second) : "";
            _data.shield = pick.Shield > 0 ? weapons.ShieldId(pick.Shield) : "";
            _data.mount = pick.Mount > 0 ? mounts.Id(pick.Mount) : "";
            Save();
            return true;
        }

        /// <summary>
        /// What he takes along, by number. What is not in the lists any more he goes without; for his body and
        /// his weapon he has the first ones. A list that is not at hand (null) leaves its number at 0.
        /// </summary>
        public FighterPick Pick(SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts) => new FighterPick
        {
            Look = soldiers == null ? 0 : Known(soldiers.Find(_data.soldier), soldiers.Find(CareerData.FirstSoldier)),
            Weapon = weapons == null ? 0 : Known(weapons.Find(_data.weapon), weapons.Find(CareerData.FirstWeapon)),
            Shield = weapons == null ? 0 : weapons.FindShield(_data.shield),
            Mount = mounts == null ? 0 : mounts.Find(_data.mount),
        };

        /// <summary>The weapon he can change to, an index into the catalog; −1 for none.</summary>
        public int Second(WeaponCatalog weapons) => weapons.Find(_data.secondWeapon);

        /// <summary>The weapons he can change between: the one in his hand and the second one, if he has any.</summary>
        public WeaponDefinition[] Carried(WeaponCatalog weapons)
        {
            WeaponDefinition first = weapons.Get(Pick(null, weapons, null).Weapon);
            int second = Second(weapons);
            return second < 0 ? new[] { first } : new[] { first, weapons.Get(second) };
        }

        private static int Known(int index, int otherwise) => index >= 0 ? index : Mathf.Max(0, otherwise);

        private List<string> Owned(Goods kind) => kind switch
        {
            Goods.Soldier => _data.soldiers,
            Goods.Weapon => _data.weapons,
            Goods.Shield => _data.shields,
            Goods.Mount => _data.mounts,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "arrows and food are counted, see Arrows and InPack"),
        };
    }
}
