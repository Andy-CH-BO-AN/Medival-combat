using System;
using System.Collections.Generic;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Invasions;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>Every job there is, in the order they are offered. None waits for another: who is stuck on one can take the next.</summary>
    public static class JobBook
    {
        public const string Captain = "captain", Drill = "drill", Jarl = "jarl", Castellan = "castellan", Senator = "senator", Innkeeper = "innkeeper", RomanInnkeeper = "innkeeper_rome";

        public static readonly Job[] All =
        {
            new Job
            {
                Id = "bounty_bandit", Easy = true, Title = "懸賞：荒道劫匪", Giver = Captain, Kind = JobKind.Duel, Field = DuelField.Grassland,
                Brief = new[] { "城外草地上有個劫匪，專搶落單的商人。", "他只有一個人，拿一把單手劍。去把他解決掉。" },
                Foe = new Foe("Soldier_Bandit", "W_ArmingSword"),
            },
            new Job
            {
                Id = "bounty_raider", Easy = true, Title = "懸賞：峽灣掠襲者", Giver = Captain, Kind = JobKind.Duel, Field = DuelField.Grassland,
                Brief = new[] { "一個北方來的掠襲者在草地紮營，手斧配盾。", "斧頭會勾開你的盾牌，別一直舉著。" },
                Foe = new Foe("Soldier_VikingSoldierA", "W_HandAxe", "S_BerserkerShield"), Completion = 90,
            },
            new Job
            {
                Id = "bounty_warden", Title = "懸賞：暗影守望者", Giver = Captain, Kind = JobKind.Duel, Field = DuelField.MedievalTown,
                Brief = new[] { "有個拿長劍的逃兵混進城裡，沒人打得過他。", "你在廣場上跟他了結，我會把人清開。" },
                Foe = new Foe("Soldier_ShadowWarden", "W_Longsword"), Completion = 150, Survival = 40,
            },
            new Job
            {
                Id = "defend_town", Easy = true, Title = "守護小鎮", Giver = Captain, Kind = JobKind.Defence, Field = DuelField.MedievalTown,
                Raiders = 40, Gates = new[] { 0, 1 },
                Brief = new[] { "探子說有一幫強盜今天要來，大約四十個人，從南邊兩道門進來。", "我把人都留在城裡了，連我三十來個。鐘一響就跟我們一起守。", "守衛全倒下，小鎮就沒了；殺到他們逃跑，或撐過六分鐘就算贏。" },
                Completion = 120, Survival = 40,
            },
            new Job
            {
                Id = "defend_town_2", Title = "守護小鎮：大舉來襲", Giver = Captain, Kind = JobKind.Defence, Field = DuelField.MedievalTown,
                Raiders = 60, Gates = new[] { 0, 1, 2, 3 },
                Brief = new[] { "上次逃掉的人找來了幫手，大約六十個，四道門都會有人。", "我的人一個都沒少，但要分開守四道門，還是一個要打兩個。" },
                Completion = 260, Survival = 80,
            },

            new Job
            {
                Id = "patrol_town", Easy = true, Title = "巡邏：南邊的田和樹林", Giver = Captain, Kind = JobKind.Patrol, Field = DuelField.MedievalTown,
                Raiders = 4, Party = new[] { new Foe("Soldier_RomanSoldierB", "W_Spear_TwoHand") },
                Stops = new[] { new Vector2(30f, -40f), new Vector2(46f, -88f), new Vector2(5f, -74f), new Vector2(-70f, -99f), new Vector2(-46f, -62f) },
                Brief = new[] { "農夫說田邊有人在晃。你走一圈，每個地方都看過才算數。", "我跟一個長矛手陪你去。我猜會有三四個人躲在哪裡等我們。" },
                Completion = 70, Survival = 30,
            },
            new Job
            {
                Id = "camp_town", Title = "強盜營地", Giver = Captain, Kind = JobKind.Camp, Field = DuelField.MedievalTown,
                Raiders = 12, Foe = new Foe("Soldier_IronbloodWarlord", "W_Longsword"),
                Party = new[]
                {
                    new Foe("Soldier_RomanSoldierB", "W_Spear_TwoHand"), new Foe("Soldier_RomanInfantry", "W_ArmingSword", "S_Shield"),
                    new Foe("Soldier_RomanSoldierA", "W_ArmingSword", "S_Shield"), new Foe("Soldier_RomanSoldierB", "W_Bow"),
                },
                Brief = new[] { "西南邊樹林深處，小溪邊的空地，他們就住在那裡。連頭子大概十三個。", "我帶四個人跟你去。頭子在大帳篷前面，他一死，剩下的撐不了多久。", "入口旁邊有個瞭望台，上面有弓手，靠近時小心。" },
                Completion = 200, Survival = 70,
            },

            new Job
            {
                Id = "scouts_town", Title = "掃蕩：城外的騎馬強盜", Giver = Captain, Kind = JobKind.Scouts, Field = DuelField.MedievalTown, Mine = 15, Theirs = 20,
                Brief = new[] { "騎馬的強盜在城外繞，分成好幾隊，專搶商隊。", "我撥一隊騎兵給你，從廣場出發。剩兩三個人的時候他們會跑去找最後一隊。別讓他們跑掉。" },
                Completion = 220, Survival = 73,
            },
            Escort(Captain, DuelField.MedievalTown, "town", 300, "有個商人要往南走，三輛車，貨很值錢。最近那條路沒有人敢自己走。"),
            Race(true, Captain, DuelField.MedievalTown, "town", 160, "從廣場出發，出西南門，繞過強盜以前的營地和南邊的樹林，再從東邊的田跑回來。"),
            Race(false, Captain, DuelField.MedievalTown, "town", 160, "從廣場出發，出西南門，繞過強盜以前的營地和南邊的樹林，再從東邊的田跑回來。"),
            new Job
            {
                Id = "scouts_grass", Title = "騎兵演練：草地", Giver = Drill, Kind = JobKind.Scouts, Field = DuelField.Grassland, Mine = 15, Theirs = 20,
                Brief = new[] { "想練帶騎兵？草地夠大，對手你自己挑。", "這不是演戲，他們是真的來殺你的。" },
                Completion = 200, Survival = 66,
            },
            Escort(Drill, DuelField.Grassland, "grass", 280, "有個商人要穿過草地。四周都看得到人，人家也看得到他。"),
            new Job
            {
                Id = "joust", Title = "騎槍比武", Giver = Drill, Kind = JobKind.Joust, Field = DuelField.Grassland,
                Brief = new[]
                {
                    "草地上架好了欄杆，四個人排隊等著被撞下馬。馬、盾牌和鈍頭的長槍都借你，沒有人會受傷。",
                    "一場三趟。刺中盾一分，身體兩分，頭三分；撞下馬直接贏。平手就加賽。",
                    "刺到馬扣一分，第二次就算輸。跑得越快，撞得越重，頭最容易把人撞下去。",
                },
                Completion = 400, Survival = 0,
            },
            new Job
            {
                Id = "bow_duel", Title = "弓箭對決", Giver = Drill, Kind = JobKind.BowDuel, Field = DuelField.Grassland, OnFoot = true,
                Brief = new[]
                {
                    "草地中間拉一條繩子，你在這邊，他在那邊，兩個人都只有弓。先倒下的輸，這是真的箭。",
                    "場上有幾塊木板可以躲，要射就得站出來。越過繩子或離開場地算輸。",
                    "四個人，一個比一個準。一場打完有人幫你包紮。弓和箭都借你。",
                },
                Completion = 400, Survival = 0,
            },
            new Job
            {
                Id = "butts", Title = "射箭比賽", Giver = Drill, Kind = JobKind.Butts, Field = DuelField.Grassland, OnFoot = true,
                Brief = new[]
                {
                    "四個人排成一排，各射各的靶，沒有人會受傷。一共五輪，每輪兩枝箭，靶從十二公尺一路退到七十公尺。",
                    "紅心五分，越往外越少，第幾輪就乘幾倍，所以遠的靶最重要。箭會往下掉，遠的要瞄高一點。",
                    "不要踩過線，踩過去那一箭不算。弓和箭都借你。",
                },
                Completion = 160, Survival = 0,
            },
            Race(true, Drill, DuelField.Grassland, "grass", 120, "練武的草地，繞著外圍一整圈，回到中間。"),
            Race(false, Drill, DuelField.Grassland, "grass", 120, "練武的草地，繞著外圍一整圈，回到中間。"),

            Lesson(0, "sword", "新兵訓練：刀劍", 60, "去訓練場把木樁砍倒。百夫長會教你怎麼揮。"),
            Lesson(1, "bow", "新兵訓練：弓箭", 60, "去訓練場射中一個靶。弓在架上，借你用。"),
            Lesson(2, "lance", "新兵訓練：騎槍", 80, "騎上馬，放平長槍撞倒一個草人。馬和長槍都借你。"),
            Lesson(3, "mounted_bow", "新兵訓練：騎射", 80, "在馬上射中一個靶。能做到的人不多。"),
            Lesson(4, "ring", "新兵訓練：繩圈對打", 100, "到繩圈打贏一個教官。你是新兵，他們會讓著你一點。"),

            new Job
            {
                Id = "viking_bounty", Title = "懸賞：霜海劫掠者", Giver = Jarl, Kind = JobKind.Duel, Field = DuelField.VikingTown,
                Brief = new[] { "這人欠了我三條船，還敢回來。", "他用雙手矛，會跟你保持距離。貼上去打。" },
                Foe = new Foe("Soldier_VikingSoldierB", "W_Spear_TwoHand"), Completion = 90,
            },
            new Job
            {
                Id = "viking_champion", Title = "懸賞：英靈殿鬥士", Giver = Jarl, Kind = JobKind.Duel, Field = DuelField.VikingTown,
                Brief = new[] { "他說整個峽灣沒人打得過他的大斧。", "我不喜歡聽人吹牛。" },
                Foe = new Foe("Soldier_VikingChampion", "W_GreatAxe"), Completion = 220, Survival = 60,
            },
            new Job
            {
                Id = "defend_viking", Title = "守護維京城鎮", Giver = Jarl, Kind = JobKind.Defence, Field = DuelField.VikingTown,
                Raiders = 85, Gates = new[] { 0, 1 },
                Brief = new[] { "林子裡有煙，不是我們的人生的火。大概八十幾個。", "我留了五十個人沒出海，他們還是比我們多。跟我守住寨門。" },
                Completion = 220, Survival = 70,
            },

            new Job
            {
                Id = "patrol_viking", Title = "巡邏：寨牆外的雪地", Giver = Jarl, Kind = JobKind.Patrol, Field = DuelField.VikingTown,
                Raiders = 5, Party = new[] { new Foe("Soldier_VikingSoldierA", "W_HandAxe", "S_BerserkerShield") },
                Stops = new[] { new Vector2(-122f, -5f), new Vector2(-138f, -32f), new Vector2(-137f, 36f), new Vector2(-60f, 113f), new Vector2(-28f, 106f) },
                Brief = new[] { "昨晚雪地上有腳印，不是我們的人。從西門出去，繞到北門回來。", "我跟你走。他們要是在等我們，那更好。" },
                Completion = 100, Survival = 40,
            },
            new Job
            {
                Id = "camp_viking", Title = "雪地裡的強盜營地", Giver = Jarl, Kind = JobKind.Camp, Field = DuelField.VikingTown,
                Raiders = 15, Foe = new Foe("Soldier_DragonOathguard", "W_GreatAxe"),
                Party = new[]
                {
                    new Foe("Soldier_VikingSoldierA", "W_HandAxe", "S_BerserkerShield"), new Foe("Soldier_VikingSoldierB", "W_Spear_TwoHand"),
                    new Foe("Soldier_VikingInfantry", "W_ArmingSword", "S_DragonShield"), new Foe("Soldier_VikingInfantry", "W_Bow"),
                },
                Brief = new[] { "煙是從西北邊的樹林來的，結冰的小溪旁邊。連頭子十六個。", "我帶四個人。順著雪地上的路走進去，先殺頭子。" },
                Completion = 280, Survival = 90,
            },

            new Job
            {
                Id = "scouts_viking", Title = "掃蕩：山裡下來的強盜", Giver = Jarl, Kind = JobKind.Scouts, Field = DuelField.VikingTown, Mine = 15, Theirs = 20,
                Brief = new[] { "雪地上有馬蹄印，很多。他們從山上下來探路。", "帶我的人騎出去，一隊一隊收拾掉。剩兩三個人的時候他們會跑去找最後一隊。別讓他們跑掉。" },
                Completion = 240, Survival = 80,
            },
            Escort(Jarl, DuelField.VikingTown, "viking", 320, "船還沒修好，這批毛皮和魚乾只能走陸路。林子裡的人聞得到。"),
            Race(true, Jarl, DuelField.VikingTown, "viking", 180, "出西門，過雪地，到西北邊的樹林裡，再從北門回來。雪地裡看得到你，他們也是。"),
            Race(false, Jarl, DuelField.VikingTown, "viking", 180, "出西門，過雪地，到西北邊的樹林裡，再從北門回來。雪地裡看得到你，他們也是。"),
            new Job
            {
                Id = "scouts_fortress", Title = "掃蕩：敵方斥候", Giver = Castellan, Kind = JobKind.Scouts, Field = DuelField.Fortress, Mine = 15, Theirs = 20,
                Brief = new[] { "有人在數我的城牆有幾座塔。他們騎馬，分成好幾隊。", "帶騎士出去，一個都別放回去。剩兩三個人的時候他們會跑去找最後一隊。別讓他們跑掉。" },
                Completion = 240, Survival = 80,
            },
            Escort(Castellan, DuelField.Fortress, "fortress", 300, "城裡多出來的糧要賣到另一邊去。路要繞過城牆外面，牆上的弓手幫不了你。"),
            Race(true, Castellan, DuelField.Fortress, "fortress", 120, "從院子出正門，繞城牆外一整圈，從東門進來。"),
            Race(false, Castellan, DuelField.Fortress, "fortress", 120, "從院子出正門，繞城牆外一整圈，從東門進來。"),

            new Job
            {
                Id = "fortress_bounty", Title = "懸賞：無面鐵衛", Giver = Castellan, Kind = JobKind.Duel, Field = DuelField.Fortress,
                Brief = new[] { "一個不肯報名字的人在城裡向我的騎士挑戰，已經倒了三個。", "他從頭到腳都是鐵。找縫隙，或者砸他。" },
                Foe = new Foe("Soldier_MaskedRoman", "W_ArmingSword", "S_EagleShield"), Completion = 160, Survival = 40,
            },
            new Job
            {
                Id = "fortress_rider", Title = "懸賞：拜占庭鐵騎", Giver = Castellan, Kind = JobKind.Duel, Field = DuelField.Grassland,
                Brief = new[] { "有個騎士在草地上攔路，騎著重裝馬，拿軍旗槍。", "沒有馬也能打：等他衝過來閃開，砍馬腿。", "他一身鐵，刀和箭沒什麼用，帶大斧或長矛去。" },
                Foe = new Foe("Soldier_ByzantineCataphract", "W_BannerLance", "", "ArmouredHorse"), Completion = 450, Survival = 80,
            },
            new Job
            {
                Id = "siege_defend", Title = "守城", Giver = Castellan, Kind = JobKind.Battle, Field = DuelField.Fortress,
                Mine = BattleSettings.FullDefenders, Theirs = BattleSettings.FullAttackers, Civilians = BattleSettings.FullCivilians,
                Brief = new[] { "兩百多個人已經過了河，帶著衝車和雲梯，兩道城門和城牆會一起打。", "城裡連你一百個。別讓他們殺光裡面的平民。", "你倒下後戰鬥會繼續，守住了照樣有錢。" },
                Completion = 300, Survival = 100,
            },
            new Job
            {
                Id = "field_battle", Title = "草地會戰", Giver = Captain, Kind = JobKind.Battle, Field = DuelField.Grassland,
                Mine = 15, Theirs = 15, Bandits = true,
                Brief = new[] { "強盜的老巢找到了，他們也出來了，人數跟我們一樣。", "在草地上一次解決。" },
                Completion = 180, Survival = 60,
            },
            new Job
            {
                Id = "siege_attack", Title = "攻城", Giver = Jarl, Kind = JobKind.Battle, Field = DuelField.Fortress,
                Mine = BattleSettings.FullAttackers, Theirs = BattleSettings.FullDefenders, Civilians = BattleSettings.FullCivilians, Attacks = true,
                Brief = new[] { "南方的堡壘占了我們的牧場。船一回來就出發，兩百多個人，守軍大概一百個。", "過護城河、破城門、架雲梯，把堡壘拿下來。殺平民沒有錢。" },
                Completion = 350, Survival = 120,
            },

            new Job
            {
                Id = "tournament", Title = "角鬥士錦標賽", Giver = Senator, Kind = JobKind.Duel, Field = DuelField.Colosseum,
                Brief = new[] { "三場，一場接一場，中間治傷。輸一場就結束。", "先是劍盾，再來是長槍，最後是我的人。全贏才有獎金。" },
                Rounds = new[]
                {
                    new Foe("Soldier_RomanInfantry", "W_Gladius", "S_EagleShield"),
                    new Foe("Soldier_RomanSoldierB", "W_Spear_TwoHand"),
                    new Foe("Soldier_RomanCenturion", "W_Gladius", "S_LaurelShield"),
                },
                Completion = 300, Survival = 60,
            },
            new Job
            {
                Id = "tournament_heroes", Title = "英雄錦標賽", Giver = Senator, Kind = JobKind.Duel, Field = DuelField.Colosseum,
                Brief = new[] { "上次的觀眾還在喊你的名字。這次對手都是成名的人。", "四場，輸一場就結束。全贏的獎金很高。" },
                Rounds = new[]
                {
                    new Foe("Soldier_VikingChampion", "W_GreatAxe"),
                    new Foe("Soldier_ShadowWarden", "W_Longsword"),
                    new Foe("Soldier_DragonOathguard", "W_Longsword"),
                    new Foe("Soldier_IronbloodWarlord", "W_ArmingSword", "S_DragonShield"),
                },
                Completion = 800, Survival = 200,
            },
            new Job
            {
                Id = "scouts_rome", Title = "掃蕩：日耳曼斥候", Giver = Senator, Kind = JobKind.March, Field = DuelField.Colosseum, Mine = 60, Theirs = 75,
                Brief = new[]
                {
                    "日耳曼人的斥候在城外紮了好幾個營，天天數我們的城門開了幾次。",
                    "騎兵在廣場集合：近戰騎兵、騎弓兵，還有重騎兵。你帶他們走大街出東北門，到營地前先集合，吹號再一起衝。",
                    "先打哪個營你決定。全部打完，再帶他們回來。回來的人越多，錢越多。",
                },
                Completion = 900, Survival = 300,
            },
            new Job
            {
                Id = "march_rome", Title = "羅馬騎兵出征", Giver = Senator, Kind = JobKind.Campaign, Field = DuelField.Colosseum, Mine = 300, Theirs = 500,
                Brief = new[]
                {
                    "五百個日耳曼人就在東北門外，四百步兵、一百騎兵，都是正規的戰士。我們不等他們來。",
                    "三百精銳騎兵給你。先到競技場來，我說幾句話，大家宣個誓，然後你帶他們走大街出城，在門外列陣。",
                    "走到他們面前，集合，衝鋒。回來的人越多，錢越多。",
                },
                Completion = 2000, Survival = 600,
            },
            Escort(Senator, DuelField.Colosseum, "rome", 450, "有個商人要出東北門，往遠處的山坡去。日耳曼人在路上等的就是這種人。"),
            Race(true, Senator, DuelField.Colosseum, "rome", 320, "從競技場前的廣場出東北門，到六百公尺外的山坡，再從東南門回來。全城的人都下了注。"),
            Race(false, Senator, DuelField.Colosseum, "rome", 320, "從競技場前的廣場出東北門，到六百公尺外的山坡，再從東南門回來。全城的人都下了注。"),

            new Job
            {
                Id = "germanic_invasion", Title = "日耳曼人來了", Giver = Senator, Kind = JobKind.Invasion, Field = DuelField.Colosseum,
                Brief = new[]
                {
                    $"斥候剛回來。{Spoken(new InvasionPlan().All)}人，{Spoken(InvasionRoads.Gates)}座門都被圍了。",
                    "門擋不了多久。元老們躲在會堂、神廟、浴場，還有皇帝的包廂。他們要是都死了，羅馬就沒了。",
                    "今天倒下的人，不會再站起來。你也一樣。",
                    "挑個地方，替我們守住。",
                },
                Yes = "我來守", No = "還沒準備好",
                Completion = 300, Survival = 100,
            },
        };

        /// <summary>A number as somebody says it, up to 9999: 一千, 兩百五十.</summary>
        public static string Spoken(int number)
        {
            const string digits = "零一二三四五六七八九";
            string said = "";
            bool gap = false;
            foreach ((int unit, string name) in new[] { (1000, "千"), (100, "百"), (10, "十"), (1, "") })
            {
                int digit = number / unit % 10;
                if (digit == 0)
                {
                    gap = said.Length > 0;
                    continue;
                }

                bool two = digit == 2 && (unit >= 100 || number == 2);
                said += (gap ? "零" : "") + (unit == 10 && digit == 1 && said.Length == 0 ? "" : two ? "兩" : digits[digit].ToString()) + name;
                gap = false;
            }

            return said.Length > 0 ? said : "零";
        }

        private static Job Lesson(int number, string id, string title, int pays, string brief) => new Job
        {
            Id = "lesson_" + id, Title = title, Giver = Drill, Kind = JobKind.Lesson, Lesson = number, Once = true, Easy = true,
            Brief = new[] { brief }, Completion = pays, Survival = 0,
        };

        /// <summary>So many race against him: thirty in the saddle with him, fifty on foot.</summary>
        private const int Riders = 29, Runners = 49;

        /// <summary>The same way in the saddle and on foot; who has no mount is lent a horse.</summary>
        private static Job Race(bool riding, string giver, DuelField field, string id, int pays, string brief) => new Job
        {
            Id = (riding ? "ride_" : "run_") + id, Title = riding ? "坐騎比賽" : "路跑比賽", Giver = giver, Kind = JobKind.Race, Field = field, OnFoot = !riding, Racers = riding ? Riders : Runners,
            Brief = new[]
            {
                brief, $"{Spoken(riding ? Riders : Runners)}個人跟你比，什麼人{(riding ? "、騎什麼的" : "")}都有。每個檢查點都要到，那裡都有二三十個散兵，他們見人就打。",
                riding ? "馬快就跑得贏，但越快的越不耐打。坐騎死了就用跑的，或搶一匹沒人騎的。沒有坐騎，我借你一匹馬。" : "全程用跑的。穿得重跑得慢，穿得輕挨不了幾刀。",
            },
            Completion = pays, Survival = 0,
        };

        /// <summary>With three wagons half way round outside a place; who has no mount is lent a horse.</summary>
        private static Job Escort(string giver, DuelField field, string id, int pays, string brief) => new Job
        {
            Id = "escort_" + id, Title = "護送商隊", Giver = giver, Kind = JobKind.Escort, Field = field, Raiders = 36,
            Brief = new[]
            {
                brief, "十個護衛跟著車走。有強盜靠近，車就停下來；你離太遠，他們會等你。",
                "有的強盜不打架，扛了貨就跑，打倒他就拿得回來。商人活著到才算完成，貨少了要扣錢。",
            },
            Completion = pays, Survival = pays / 3,
        };

        public static Job Find(string id) => Array.Find(All, job => job.Id == id);

        /// <summary>What this person has for him: everything, but no drill twice.</summary>
        public static List<Job> From(string giver, PlayerCareer career)
        {
            var jobs = new List<Job>();
            foreach (Job job in All)
            {
                if (job.Giver == giver && !(job.Once && career.HasDone(job.Id)))
                {
                    jobs.Add(job);
                }
            }

            return jobs;
        }
    }
}
