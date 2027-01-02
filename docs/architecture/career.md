# 傭兵

`Scripts/Runtime/Career/` 管擁有什麼和存檔，`Scripts/Runtime/Jobs/` 管任務、報酬和商店。玩家用自己的角色和裝備接任務賺錢，用錢買武器、角色和坐騎。

## 流程

1. 競技場裡傳令兵（`Lobby/Messenger`）第一次會跑來找玩家，之後站在中古城鎮的閘門旁。看著他按 E、有逛街的閘門的「接活」、快速清單「直接出發」裡的「接活賺錢」都呼叫 `ArenaLobby.Work`，它用 `Duty.Begin` 把 `OnDuty` 設成 `true` 再進城。
2. 城裡的 `MenuLoadout` 看到 `OnDuty` 就加上 `SellswordTown`，由它放出給任務的人（`Giver`）、商店（`Shop`、`Ware`）、Tab 的問路頁（`Wayfinder`，裡面再進 `GearList` 裝備頁）。**場景檔不用改**，逛街時城鎮跟以前一樣。
3. 接下任務是 `Duty.Accept`：載入任務的場景，放一個 `JobRun` 進去。它用 `Tally` 記玩家造成的傷害和殺敵，分出勝負時用 `Settlement.Of` 結算，每個任務只付一次。單挑和會戰的結果頁改畫 `Settlement`；其他任務用 `SettlementScreen`。守護小鎮見 [raids.md](raids.md) 的「當成任務」。
4. 「繼續」是 `Duty.GoHome`，重新載入接任務的城鎮，所以城鎮會恢復原狀。中途放棄沒有報酬，也不會失去東西。

## 任務和報酬

- 任務都在 `JobBook`，給任務的人和商店都在 `TownBook`，價錢都在 `Prices`（角色先看名字，沒列的照等級）。三張表都用資產名字，`JobTests` 檢查名字都存在。`TownBook.Knight` 是坐鎮中世紀城鎮（市集）和堡壘（主樓門口）的聖十字騎士，佔掉一個原本守衛的位置，`Stock.TryDress` 找不到他時就照原本的守衛。任務的 `Id` 寫進存檔，不能改。
- 任務沒有先後，一開始就全部列出來；只有新兵訓練做過就不再出現（`Once`）。
- 難度跟競技場的設定走。`Job.Easy` 的任務（隊長的前兩個懸賞、第一次守護小鎮、城外巡邏，加上新兵訓練）敵人一律用簡單，自己人不變：敵人的 AI 用 `Duty.Difficulty`，不要直接讀 `DuelSettings.Difficulty`。
- `Payslip`：每 10 點傷害 1 枚、每殺一人 15 枚、完成獎勵、活著回來的獎勵（要打中過人）。失敗時只有前兩項。
- **加碼條件**：有同伴的任務（`Job.HasMates`：巡邏、營地、守城鎮、會戰、守羅馬）完成後自動結算，算法在 `Payslip.ForMates`：完成獎勵的一半 × 活著的比例，隊友每殺一人 3 枚、每 50 點傷害 1 枚，後兩項加起來不超過完成獎勵。沒打中過人就沒有，跟活著回來的獎勵一樣。誰是同伴由 `Tally.With` 在開打時記一次（`Score.Mates`），之後補上來的人不算。守羅馬只算自己的十人小隊，平民都不算。
- 傷害算**實際扣掉的血**（`Health.LastLoss`），致命一擊的 `HitInfo.Damage` 是無限大，不能直接用。敵人騎著的坐騎受傷也算傷害，殺掉坐騎不算殺敵。
- 新兵訓練是 `JobKind.Lesson`：`TrainingLessons.Assigned` 指定一門課，`Learned` 說學會了。接活時訓練場的武器只是借用，`Picks` 不寫回任何存檔。
- 會戰、守城、攻城是 `JobKind.Battle`：`Duty.Accept` 照任務做一份 `BattlePlan`，不讀也不改會戰選單的設定。殺堡壘裡的平民沒有錢。
- 強盜營地（`CampRun`）和巡邏（`PatrolRun`）都是 `Expedition`：在逛街的城鎮場景外面打，玩家用 `Duty` 的位置直接站在出發點。給任務的人和 `Job.Party` 跟著玩家（`Squad.Obey(Follow)`），一開打就自己打。強盜的外觀和武器用 `RaidSettings`。玩家倒下後看同伴打，三分鐘內沒分出勝負算失敗。
  - 營地：站位是 `CampSite.Posts`，第一個是頭子（`Job.Foe`），瞭望台上多一個弓手。平常只管靠近的人（瞭望台用 `Station.Only`），一有人動手就全部過來。城外騎馬巡邏的守衛會先移走，免得他們先打起來。頭子死了而且剩四分之一以下就贏，其他人逃走。
  - 巡邏：`Job.Stops` 第一個是起點，走完全部而且埋伏的人都死了才算完成。埋伏在中間哪一站是隨機的。
- 切磋和拳賽（`Bouts`，`JobKind.Bout`）是 `BattleMatch` 的友誼賽（[battles.md](battles.md)），傷害和擊殺沒有錢，也不會激怒城鎮，打完回到原來站的地方（`Duty.WhereHeStands`）。
  - 切磋：每個給任務的人都有，看著鎮上步行的守衛也能按 E（`Challenge`，他就是第一個對手）。同伴和對手從那座城的雇人商店挑（`Bouts.MenOf`），老教官的在草地上打，元老的在競技場。贏過的人記在 `CareerData.beaten`。
  - 拳賽：`Giver.Person.KeepsTavern` 的人開。賭注在接下時先扣（`Job.Stake`、`PlayerCareer.TryPay`），`Completion` 含本金。對手照順序開放，贏過的彩金減半，贏過拳王才有大亂鬥。大亂鬥（`FriendlyBout.FreeForAll`）是六個人站一圈各打各的：每個人一個 `Sides.AloneAs(n)`，互相都是敵人，各自一隊。玩家倒下就輸，其他五個都倒下才贏。
- **雇來的同伴**（`Company`）：在酒館老闆那裡雇，種類和價錢在 `Company.Kinds`，存在 `CareerData.hired`。`Company.Muster` 在巡邏、營地（`Expedition`）和守城鎮（`DefenceRun`，加進 `TownRaids.Host`）把他們放成自己的一隊，一開始跟著玩家，用 `PlayerOrders` 指揮；草地會戰由 `BattlePlan.Hired` 帶進去，排在最前面，所以是「我這一隊」。攻城和守城（`BattlePlan.Hired`）加進玩家那一隊，因為 `Siege` 照隊伍編號分配城門和城牆，不能多插一隊；羅馬守城（`InvasionPlan.Hired`）是自己的一隊，`Garrison` 讓他們一開始跟著玩家，倒下不會補人。這兩種都不騎馬。單挑、錦標賽和比賽不帶；騎兵斥候戰會帶，沒有馬的借一匹。每個上場的人記在 `Score.Hired`，結算或放棄時 `CountTheFallen` 把倒下的從存檔拿掉。
- **從廣場出發的任務**都是 `Venture`（`Job.IsVenture`）。`Country` 記每個場地的廣場、朝向、城外繞一圈的路（`Round`，X、Z）和地形高度，五個場地都有。它負責準備 `NavGround`（兩個小鎮用 `TownRaids` 的，羅馬算整片鄉間）、把玩家放在隊伍前面、給他坐騎（沒有就借馬）、放人（`Raise`，步行和騎馬都行）、畫 ◆（`Waymark`，跟 `Expedition` 共用）和倒下後的旁觀。場地是草地或競技場時用單挑的場景，`JobRun.Awake` 先把單挑收掉。
  - 比賽（`RaceRun`，`JobKind.Race`）：同一條路分騎坐騎和路跑（`Job.OnFoot`）兩個任務。路跑 50 人、坐騎 30 人（連玩家，`JobBook.Runners`、`Riders`），角色和坐騎從 `Stock` 隨機挑，每個角落 20 到 30 個散兵，全部交給 `Thrift`。跑完的人到廣場後面散開（`_homes`），免得堵住終點。對手用 `Station.Races` 跑：不在站點停下，騎馬時全速，也不等前面的自己人。名次決定 `Score.Share`，前三名拿全部、一半、四分之一。
    - 交通管制（被管制的鎮民和守衛 `KeepsPlace`：散兵沒到身邊就不追，免得跑上賽道）：`RaceLane` 算出從廣場出城、從最後一個角落進城的路（`NavGround` 真的會走的那條，不是畫的路），最寬 7.4 公尺，到城門外 14 公尺為止，兩邊每 3.5 公尺一個士兵；窄到不足 4.5 公尺和城門裡不站人，貼著牆的那一側就是牆。整圈路線都不留其他人。`Cordon` 負責人：站在路上或會走過路上的居民、守衛、巡邏移到士兵後面看，放不下就移走；羅馬的路人（`RomanStreetFolk.MakeWay`）直接拿掉。離開場景就全部恢復，所以不用還原。
    - 排隊的士兵只有樣子：小鎮是複製那座城的守衛當下的姿勢（`Display.Copy(..., still: true)`，沒有 Animator、碰撞和腦），羅馬是錄好的衛兵。選手和馬都不會被他們擋住或減速，玩家靠近時他們往後退（`RaceLane.StepBack`）。不要加碰撞體：馬會把它當成牆而煞車。
    - 城門邊的散兵：角落離排隊的士兵不到 29 公尺時，那一隊沿路線往外移，移到會跟下一隊疊在一起就不放（目前是堡壘東門外那一隊），追人也不會追到士兵那裡。
    - 最快時間存在 `CareerData.raced`。走不到的角落會跳過並在 log 留警告。
  - 騎兵斥候戰（`SweepRun`，`JobKind.Scouts`，羅馬以外的地方；羅馬的 `scouts_rome` 是下一項）：接任務時選連自己 10、15 或 20 騎（`Job.With` 會照比例改敵人和報酬，草地還能選對手），誰騎什麼在 `Cavalry`。敵人分二到四隊，在 `Country.Round` 的角落來回巡邏（`Squad.Obey(Hold)`），75 公尺內看到人就放開去打。一隊剩三分之一以下時，剩下的用 `Station.Races` 逃到最後一隊，每到一個人就多兩騎。`PlayerOrders` 的「弓手」包括騎弓兵，「騎兵」只剩近戰的。玩家倒下後同伴自己打，五分鐘內沒打完算失敗。
  - 羅馬掃蕩斥候（`scouts_rome`，`MarchRun : SweepRun`，`JobKind.March`）：連自己 30 到 90 騎，一半近戰、三分之一騎弓、六分之一重騎兵。敵人紮三到五個營，不巡邏（`Camps`），順序不限，最後一個有頭子。出發前他們在廣場上沿著要走的路線排成兩騎一排的長列，繞著競技場往後排（`StandsAt`），玩家在大街口另一邊看他們出發。開始後各隊不跟玩家，自己一隊接一隊走大街出城：照隊形走會塞在凱旋門，所以每人一個 `Errand`（`WayOut`），兩騎一排各走各的車道，前面的先走。兩邊的人在門前匯合會互相讓路讓到死，所以一開始就排好，不要改回從兩邊進來，在門外三隊一排列陣（`SendOut`、`Outside`），途中玩家下了別的命令就照他的。玩家到門口、全員也列好陣後（`LeadThemselves`；走失的最多等 90 秒）他們自己一起打最近的營地，打完再打下一個，有頭子的最後；做法是 `Squad.Release` 加上 `Squad.WayTo` 只認目前的營地，要繞過城的路先走城外的中繼點（`Around`），不然會從這個城門進、那個城門出。營地的人不逃，打到最後一個。路上誰都不等誰（`RideToTheCamp`）：每人一個 `Errand`（`LongRide`），各隊並排直直騎到離所有敵人 115 公尺以上的集合點（`FindGathering`），排成一長列；八成五的人到了、一半的人到了 20 秒、第一個人等了 60 秒，或被敵人發現，就吹號一起衝（`AreCharging`），各打各的，不排楔形。這些隊沒有隊形裡的位置（`Squad.EachForHimself`）：整隊走時位置會跑到馬後面，馬就一直繞圈。下 1 或 2 的隊照玩家的（跟隨時位置在身後 25 公尺內就勒馬等它上來，不掉頭：`LetsItCome`），下 3 又回去自己打。全部打完後他們自己騎回門外，也是每人一個 `Errand`（`LongRide`），整隊走會在城牆轉角互相擋住。玩家在城裡叫人跟上時（例如凱旋）用 `PlayerOrders.InColumn` 兩騎一排：各隊沿著玩家走過的路跟上，還沒輪到的留在原地，不會往回騎去排隊。人都出了城門才散開，重騎兵排楔形。群眾用 `Onlookers.Line` 站在大街兩邊。全部倒下後要騎回城門裡（`Home`）才結束。
  - 羅馬騎兵出征（`march_rome`，`CampaignRun : Venture`，`JobKind.Campaign`）：三百精銳騎兵（連玩家；軍官 6、重騎兵 52、近戰 145、弓騎兵 96，腦袋一律用最難的設定）打一支五百人的日耳曼軍（步兵 400，其中弓手 60；騎兵 100），人數固定。
    - 誰站哪、走哪條線、在哪列陣和集合，全部在 `CampaignPlan`，只用城的尺寸算，不需要場景。改了門洞、凱旋門、大街或城門的寬度，要回來檢查這些線有沒有撞到東西。`Job.With` 給比較少的人時，隊數不變、每隊變小（測試用）。
    - 流程是 `Stage`：訓話 → 出城 → 列好陣等玩家 → 前進到集合點 → 衝鋒 → 回城。進場只等競技場裡的人（59 騎）站好，廣場的騎兵和敵軍在元老講話時一格一個放出來，`IsRaised` 之後才全部到齊。
    - 訓話：`SenatorsSpeech` 念台詞（點 E 跳過，騎出沙地也算），`Sendoff` 管看的人：元老在包廂、欄杆邊和大街兩側的市民，都是 `RomanStreetFolk`（動作 `Orate`、`Applaud`、`Cheer`）。大街和廣場上騎兵要走的地方用 `Cleared` 清空。
    - 出城：每人一個 `LaneRide`（一公尺一個點的線，`WayOut` 也是它），競技場的人兩個兩個出門洞，出來後分到四條車道：中間兩條走大門，兩邊各一條走小門（`RomanCityLayout.SideWay`）。廣場的人等他們過去才跟上，外圈走外側車道、內圈走中間，所以誰也不用穿過誰。出了城門才換成 `LongRide` 到自己的位置。
    - 前進和衝鋒：各騎各的直線，到敵人前 115 公尺排好（八成五到了，或等太久）才吹號。敵人的騎兵聽到號角就迎上來，步兵等到 45 公尺內或 12 秒後才放開。玩家太早靠近或先殺了人，敵軍會全部動起來，我方也立刻衝。衝鋒以後才能用 `PlayerOrders` 下令。沒有對手的人自己找最近的一隊（`See`，一格只看四隊），不排隊形。
    - 一開始就用 `Thrift` 和 `Mount.MeetsOnlyFighters`。F3 的讀數和 `frame-times.csv` 也接上了（地點是 `Campaign`）。
  - 騎槍比武（`JoustRun`，`JobKind.Joust`）：目前只在草地。一道矮欄杆，兩個人左手邊對左手邊衝過來，一場三趟，平手加賽，連打四個人（`JoustRun.Knights`）。`MeleeCombatant.Blunt` 設了以後騎槍不傷人，由裁判（`Judge`）算分並決定會不會落馬：兩匹馬的相對速度，刺身體乘 0.8，跟 `Knight.Sits`、`Throws` 比。騎槍本來是雙手武器，`WeaponDefinition.InOneHand` 做一份單手的，才能同時拿盾。對手不用 `DuelistBrain`，由 `Jouster` 騎。中途輸了照贏的場數給錢。
  - 弓箭對決（`BowDuelRun`，`JobKind.BowDuel`）：目前只在草地。對手是一般的 `DuelistBrain`，用 `Station.Rooted` 站定點射，`BowDuelRun` 每幾秒把定點換到木板後面或旁邊。對手在 `Archers`。輸了照贏的場數給錢（`Job.PaysForEach`，騎槍比武也是）。
  - 射箭比賽（`ButtsRun`，`JobKind.Butts`）：目前只在草地。對手不用腦，由 `Marksman` 射，準不準只看 `Rival.Spread`（度）。箭插在哪一圈由 `ArcheryButt.Worth` 算。有地形擋住時靶會自己墊高。名次決定 `Score.Share`，跟比賽一樣。
  - 護送商隊（`EscortRun`，`JobKind.Escort`）：從廣場沿 `Country.Round` 走前半圈，到了就結束。`CartWay` 把 `NavGround` 找到的路移到中間、轉角磨圓、每 2 公尺貼回地面（純規則，`CartWayTests`），`Wagon` 照著它走：馬在路線上，車軸跟在後面，不用物理。停車的理由都在 `WhyTheyStand`；強盜在 40 公尺內但 25 秒都沒人靠近時，車會繼續走，免得卡在到不了的人。埋伏在出城後平均分三段，每段一種（`Trap`），玩家走近、打到人，或車到了才出來（前一批還在車旁邊打時，只有車到了才算）。偷貨的用 `Errand.Leaves`，扛走的箱子在 `Robber.Crate`，離車 75 公尺就算丟了。貨剩多少決定 `Score.Share`。商人和護衛用會移動的 `Station` 跟著車。商人一下最多掉 8% 的血（`Health.MostAtOnce`），附近沒強盜時會慢慢補回來，小偷比同伴晚 5 秒出來。
- 錦標賽是有 `Rounds` 的單挑：每贏一場顯示 `Settlement.Between`，`Duty.NextRound` 重新載入，`Score` 一路累積到最後才付錢。
- 羅馬城跟競技場同一個場景，所以 `RomanWork` 只在玩家走進城裡時放出元老和兩家店。這時 `OnDuty` 還是 `false`，買東西只改存檔，不影響競技場。
- 商店和給任務的人的位置只是大概，`FreeSpot` 會找最近的平坦空地。商店放不下就不放，人還是站在原來的位置，兩種都在 log 留一行警告。樹叢沒有碰撞體，`FreeSpot` 看不到，選位置時要自己避開，巡邏、路人和馬車的路線它會自己避開（`Rounds`：步行留 0.9 公尺，騎馬和馬車留 1.4 公尺），附近真的沒有別的空地才會放在路上，並在 log 留警告。攤位加貨會變寬，加完看一下位置
- 競技場問路：`RomanWork` 的 `Wayfinder` 一直都在，閘門由 `ArenaLobby` 加進去，羅馬城的人在城蓋好後、第一次有人問路時放上。玩家選了目標才算整座城的路（`RomanMob.WaysAreAskedFor`），開場不會多花時間。
- 問路：`Wayfinder` 記著每個給任務的人和商店（`Add`），選了就 `Lead`，用 `NavGround` 找路，`Trail` 把腳印一次鋪好貼在地上。腳印鋪好就不動，走到哪亮到哪是 `Trail.shader` 決定的。走偏 4.5 公尺或對方移動才重新找路，離 3 公尺內算到了。
  - 兩個小鎮的 `NavGround` 由 `TownRaids` 準備，羅馬城由 `RomanMob` 準備；堡壘沒有人準備，所以 `Wayfinder.Learn` 自己做。羅馬城的商店比 `NavGround` 晚出現，用 `NavMeshObstacle` 挖掉。
  - 從來沒按過 Tab 的玩家，畫面上方會一直提示；按過以後只在剛進城時提示 10 秒。「重新顯示提示」會一起重來。
- 換武器馬上生效；換角色或坐騎會重新載入場景，人站回原地。被攻擊時先記著，沒事了才換。
- 接活時城鎮不會自己發生襲擊（`TownRaids`）。

## 箭矢

箭是消耗品（`Goods.Arrow`），存在 `CareerData.arrows`，每種一個數字。一開始有 20 枝一般箭，舊存檔也一樣。一次買 `Prices.Bundle` 枝，可以一直買。

- `PlayerCareer.Quiver` 跟存檔用同一個陣列：射掉就少，在店裡買了馬上能用。
- 射箭時不寫檔，換場景、離開遊戲或存別的東西時才一起存。
- 放棄任務，射掉的箭也不會回來。
- 新兵訓練的弓是借的，箭不算。

## 食物和背包

- `Career/Food`：四種食物（麵包、烤肉、麥酒、蜂蜜酒），每種最多帶 `FoodRules.Room` 份，份數存在 `CareerData.food`。用 `Goods.Food` 在 `Shop` 賣，價錢在 `Prices`。
- `Career/Nourishment`：吃喝後的效果和酒量，是純規則（`NourishmentTests`，不用開 Unity）。換場景會帶著走，`Duty.End` 清掉。`Jobs/Fed` 每幀把它套到玩家身上：補血、`Stamina.Fed`、`MeleeCombatant.Fare`、`HitReactions.Nerve`，喝多了鏡頭會晃。
- `Jobs/Backpack`：背包是世界裡真的東西，不是選單，遊戲也不會暫停。`PlayerKit.Arm` 在接活時發給玩家。打開時用 `MeleeCombatant.Work` 的 `Handhold`（`Stoop`、`Crouch`）讓人蹲下、手伸過去；東西擺在哪裡由 `PackModel.PlaceOf` 決定，位置固定，缺的留空圈。模型都是程式算的（`PackModel`、`Victuals`）。

## 技能

`Career/Skills`：單手、雙手、弓、盾、騎馬，各 30 級，總點數 `30 × (級−1)²`。單手和雙手每級傷害 +5%，5 級和 10 級各多一項小好處。格擋時機和打頭的規則不變，對手也不跟著變強。

- 練法：打掉敵人多少血就得多少點，算在當時的握法上；騎在馬上打也算騎馬；用盾擋下敵人一擊 25 點；上完一門新兵訓練 150 點。`Tally` 記在 `Score.Practice`，結算時才存檔，放棄任務就沒有。
- 體魄：`Skills.Body`，等於最高的一項技能，不另外存。血量每級 +5%、耐力 +3.5%、受擊門檻 +4.5%，20 級起輕傷不打斷動作。
- 擋不住：敵人格擋玩家的刀時，耐力花費乘上 `Practice.Press`（跟傷害同樣的倍率）。箭不算。
- 血量和耐力放在 `Health.Growth`、`Stamina.Growth`，跟角色本身的 `SetMax` 分開，先換角色或先套技能都一樣。
- 效果：`Skills.At` 做出一份 `Practice`，`PlayerKit.Arm` 放到玩家的 `MeleeCombatant.Practice` 上，身體的部分由 `PlayerKit.Train` 套到 `Health`、`Stamina`、`HitReactions.Steadiness`。其他人都是 `Practice.None`。騎上坐騎時一起交給 `MountMotor`。
- 任務裡和逛街時一定算技能。逛街由 `MenuLoadout` 決定（訓練場不算），羅馬城由 `SparePractice` 看玩家走出競技場沒有（`RomanCityView.Outside`），走回沙地就恢復；羅馬人還在追他時（`RomanMob.IsRoused`）到打完為止都算。
- 競技場的決鬥和會戰預設不算技能。快速清單「換裝備和對手」裡的「我的技能」可以打開（`DuelSettings.UseSkills`），只影響玩家。競技場不會得到點數。
- 沒接任務時打營地的強盜、來襲的強盜、城鎮居民和羅馬城路人（`SparePractice`）得到一半的點數，沒有錢。4 秒沒打鬥或離開場景就存檔，逛街和接活閒逛都算。漲了的技能馬上有作用；裝備照樣是競技場規則，全部免費。

## 兩套規則

| | 競技場 | 任務中 |
| --- | --- | --- |
| `PlayerCareer.OnDuty` | `false` | `true` |
| 裝備從哪來 | `DuelSettings`，全部免費 | `PlayerCareer`，只有買過的 |
| 滾輪換武器 | 場景給的全部武器 | 身上帶的兩把 |

- `PlayerKit`（`Modes/`）決定用哪一邊。`DuelMatch`、`MenuLoadout` 都問它；會戰的裝備在 `BattlePlan.Player`，由準備計畫的人用 `PlayerKit.Pick` 填，上場時用 `PlayerKit.Arm`。
- `ArenaLobby` 一開始就呼叫 `Duty.End` 把 `OnDuty` 設回 `false`，所以從競技場出去的每一場都是競技場的規則。
- 兩邊的選擇分開存，互不影響。

## 擁有和攜帶

`PlayerCareer`：`Earn` 賺錢、`TryBuy` 買、`Owns` 有沒有、`TryTake` 換上（只能用有的）、`Pick` 現在帶什麼。每次改變都馬上存檔。角色的盔甲和能力值跟著角色走，見 [hits.md](hits.md)。

## 存檔

`CareerFile` 存成 `persistentDataPath/career.json`，內容是 `CareerData`。

- **用資產的名字記東西**，例如 `W_ArmingSword`、`Soldier_NordicWarrior`，不用清單裡的編號，所以清單可以重排。武器、盾、坐騎 prefab、士兵 prefab **不能改名**，改了玩家就會失去那樣東西。
- 同一把矛的兩種握法是同一樣東西：買賣用 `WeaponCatalog.ItemId`，記得怎麼握用 `Id`。
- 先寫到 `.new` 再換掉舊檔，前一份留成 `.bak`。讀不出來的檔案移到 `.unreadable`，改用備份。
- 加新欄位不用動 `CareerData.Latest`，舊檔讀進來就是預設值。改變舊欄位的意思時才加一，並在 `CareerFile` 轉換。

測試：`CareerTests`、`JobTests`，入口在 `ArenaLobbyTests`。
