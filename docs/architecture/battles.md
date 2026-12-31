# 會戰

`Scripts/Runtime/Battles/`。玩家是其中一邊的一員，一邊全滅就結束。堡壘是攻城，勝負看平民，見 [siege.md](siege.md)。

## 流程

`BattleMatch.Prepare` 在載入場景前寫好計畫（`BattlePlan`、`BattleSettings`）。場景裡 `BattleMatch` 取代原本的單挑或逛街：列隊 → 倒數 → 開打 → 分出勝負。倒下的人不再起來。玩家倒下後由 `Spectator` 看還活著的隊友，換人、轉視角。

兩邊各有自己的人數（5、10、25、50、100）和兵種比例（劍盾、長矛、弓、騎兵）：`BattleSettings.Size(mine)`、`Shares(mine, field)`，進場後是 `BattlePlan.Men(mine)`、`SharesOf(mine)`。敵方沒調過就跟我方一樣，`TheirsArePicked` 之後才分開存。兩邊加起來超過 50 人選單會提醒可能很卡。

## 編隊與陣營

`Army` 生出兩邊的人：步兵、弓手、騎兵各自成隊，順序也是這樣，列隊時步兵在中間，騎兵在外側或後排（`BattleGround.Line`）。長矛兵每兩個有一個帶盾、單手拿矛。`Squad` 約十人一隊，有一個帶隊的點沿路線走，隊員站在自己的位置；碰上敵人就打，打完歸隊。一隊只算一條路，窄的地方變成一路縱隊；離隊太遠的人才自己找路，每幀能算幾條由 `Host` 分配。敵我只在 `Sides` 判斷，近戰、箭、坐騎衝撞、AI 選目標都問它：自己人的武器和箭直接穿過，坐騎把自己人推到旁邊。

`AllegianceLight`：30 m 內自己人邊緣藍光、敵人橘光。顏色會蓋過底色，不然在雪地和白衣上看不見。鐵血模式關掉光，準心指到敵人仍會變紅。`BattleHud` 顯示剩餘人數（沉浸模式要按住 Tab）。號角提示見 [feedback.md](feedback.md)。

`BattleGround` 處理各場地怎麼擺陣：草地拉開距離、競技場騎兵上限、城鎮由城門攻入。堡壘是攻城，見 [siege.md](siege.md)。`Strays`：人擠人會把人壓進牆裡，卡住 4 秒就放回他最後站得住的地方。`Fallen`：倒下 5 秒後關掉元件和碰撞，最多留 80 具。`Crowd` 避免疊在一起。

## 玩家下令

`PlayerOrders`（`BattleMatch.Orders`）管 Tab 選的對象和 1 到 5 的命令，畫面在 `OrdersHud`。它只告訴 `Squad` 該站哪裡：

- `Squad.Obey(order, place, facing)`：跟隨每 0.3 秒給一次新位置，守住只給一次。`Release()` 回到自己判斷。`HoldsFire` 只管弓手。
- 有命令的小隊，隊伍的點不因為有人在打就停下。`IsOutOfBounds` 之外的敵人不理（步兵 12 m、騎兵 25 m，3 m 內一律自衛）。跟隨時隊伍的點走得比較前面，人才會用跑的。
- `DuelistBrain.Orders.cs`：離自己位置太遠就放下對手歸隊；弓手站在自己的位置上射，也不去佔塔。
- 有 `Station` 或在梯子上的人不受影響。平民的小隊不在名單裡。玩家倒下時 `Dismiss()`，全部回到自己判斷。

- `Command.Form`（4）只設 `Squad.Formed`（`AsItSees`、`Close`、`Loose`），真的結陣由 `Tactics` 做。

弓手佔塔見 [climbing.md](climbing.md)。騎兵 AI 見 [ai.md](ai.md)、[mounts.md](mounts.md)。

## 陣形

`Tactics` 每 0.2 秒替兩邊的小隊決定結不結陣。玩家的命令優先。

| 場地 | 龜甲陣、錐形陣 |
| --- | --- |
| 草地 | 自己判斷，也聽命令 |
| 競技場、入侵 | 只聽命令；錐形陣衝一次就散開打 |
| 城鎮 | 不結 |
| 堡壘 | 自己結的只有攻方步兵在城外（`Siege.MayCloseUp`）；玩家下令時兩邊步兵在空地都結（`Siege.HasRoom`）。見 [siege.md](siege.md) |

**龜甲陣**（`AI/Testudo.cs`）：一隊一個。它只管位置：誰站哪裡、誰補上、幾個缺口算散。走去哪裡是 `Squad.MarchInRanks`，人在陣裡做什麼是 `DuelistBrain.Ranks.cs`。

- 草地上自己結陣的條件：在被箭射，或三騎以上衝過來；還沒在打，18 m 內也沒有敵方步兵。同一邊最多一半的持盾小隊結陣。敵方步兵到 12 m 就散開衝上去，附近還有騎兵時不散。
- 擋箭靠盾真的碰到箭，沒有另外減傷。隊友之間站得比兩個身體還近，所以互相不碰撞，離陣時還原。
- 陣中能刺的只刺不揮；不能刺的單手斧用揮的，舉盾在前時從盾緣上方往下砍，舉盾過頭時在盾下橫砍。斧頭搆不遠，站中間通常打不到人。騎兵衝來時，馬進到武器長度就出手。
- 前排或兩側的人盾碎了，0.5 秒後跟陣中有盾、站著的人換位（`Relieve`）：先找正後方，再找最近的。換下來的人留在中間，不算缺口。中間沒有盾可換就留在原位；全隊剩不到 4 面盾就散陣。玩家盾碎了不會被換走。
- 玩家是 `Guest`：走近哪個位置，那個位置就是他的，不會被強制移動。
- **馬撞上來**：跟撞一般步兵一樣，沒有特別規則。前排或兩側倒了兩個就散陣。

**錐形陣**（`AI/Wedge.cs`）：每排多一騎，最多 15 騎，長槍在前。階段是整隊 → 衝鋒 → 穿過去 → 在後面集合 → 再衝。衝誰由 `Tactics` 挑：只看距離，挑最近而且衝得到的一隊，不分兵種和陣形，也不管有沒有友軍在衝。人在裡面怎麼騎是 `DuelistBrain.Wedge.cs`；前面 10 m 有敵人時各自挑對手。衝進人堆後不停下來一對一打，會被圍住，所以一路騎到另一邊再集合。人數相同時騎兵贏步兵是刻意的。玩家騎馬並下令「跟我走」加「結陣」時，他是箭頭，一次只有一隊能跟成錐形。

## 人多時省著算

`Thrift` 決定誰可以少算。看得到、55 m 內、6 m 內有敵人的人永遠全速（格子慢時看得更遠，因為每 6 格才看每個人一次）：

- 28 m 外每秒擺 15 次姿勢，55 m 外 8 次，鏡頭外（8 m 以上）4 次。`SoldierBody.PoseEvery`，中間保留上一次的姿勢；揮刀、格擋、受擊、爬梯、推器械時一律每幀算。
- 看不到的人，擺姿勢和站著探地的間隔除了秒數，還至少隔 5 格（12 m 外、旁邊有敵人的，姿勢至少隔 3 格）。只看秒數的話，格子一長就會變成每格都算，剛好在最忙的時候省不到。看得到的人不受影響。
- 看不到、12 m 以外的人，每 2 或 3 格才動一次，一次補足中間的時間，打鬥中也一樣（一格短於 18 ms 時不省）。思考、走路、武器、姿勢和坐騎都看同一個 `MeleeCombatant.Beat`，騎著的馬跟騎手同拍，所以身體不會散開。鏡頭一轉到他，下一格就恢復。
- 「看不到」包含被牆、房子擋住的人：25 m 外的人每次輪到時從鏡頭打三條線（他和左右兩側），三條都被場景擋住才算。
- 同樣這些看不到的人，手不去貼住武器（`SoldierBody.LeavesHands`），手臂留在動畫的姿勢。那是擺姿勢最貴的一步。武器自己走，不掛在手上，所以照樣打得到人，也擋得住。爬梯、推器械、舉盾過頭和正在換手的人照算。鏡頭一轉到他，同一格就要握好：`isVisible` 只知道上一張圖有誰，會晚一格，所以這裡看的是 `Glance`。
- 45 m 外不投影，30 m 外皮膚只跟兩根骨頭。
- 站著等、20 m 內沒有敵人、又遠或看不到的人，思考次數減半。站著的人和坐騎腳下探地放慢。
- 坐騎跟騎手一起省（`MountBody.PoseEvery`、影子、皮膚），沒有騎手的馬自己算距離，玩家的坐騎從來不省。45 m 內在跑的馬每秒至少擺 15 次，蹄聲是看腳的位置發的。
- 馬每秒看 15 次前面有沒有牆、腳下的坡，中間照上次看到的扣掉走過的距離。
- 80 人以上時，一格裡碰撞體只在武器要打人之前對齊一次（`MeleeCombatant.SyncRoughly`、`SyncForArrows`）；馬撞人先用腳下的位置判斷。
- 一格超過 40 ms 時，物理一步從 0.02 秒放長到 1/30 秒，回到 30 ms 以下才還原。只有倒下的人和掉落的武器靠它，不放長的話，慢的一格要補算好幾步，會越來越慢。一格超過 100 ms 時再放長，讓一格最多 3 步，但不超過 1/15 秒：再長，倒下的人手腳會散開。
- 80 人以上時，3 秒沒有東西靠近的人，身上 11 塊受擊區整組停用（`Mannequin.PutLimbsAway`，每次輪到時由 `Thrift` 收）。人多時，物理的時間大半花在這些剛體上。
- 80 人以上時，站著不動滿 1 秒的人，走路用的 `CharacterController` 換成一個同樣大小的 `CapsuleCollider`（`FirstPersonMotor.MayTakeRoot`，由 `Thrift` 決定誰可以）。任何人走一步，Unity 都要看過場上每一個開著的 `CharacterController`，所以少一個，大家的每一步都便宜一點。
- 看不到的人連走路也用膠囊（`FirstPersonMotor.Lightly.cs`）：看前面有沒有東西、腳下有沒有地，然後直接移過去。前面有牆或器械、旁邊有馬、高低差超過 0.35 m、被推或跳起的那一步，才換回 `CharacterController`。

**受擊區收起來的人，要先叫醒才打得到。** 不預測誰快被打，而是由要打人的那一方先叫：揮砍（`FindNearBlades`）、盾擊和踢（`ShoveStrike`）、箭（`Arrow`）、拉弓瞄準（`Sight`）、馬撞人（`LookAhead`）在問物理之前都先呼叫 `Mannequin.RouseAlong`。以後新增會問到受擊區的射線或範圍檢查，也要先叫，不然會穿過去。`SquadTests` 的 `BladeArrowAndHorse_…(True)` 測這件事。叫醒時先擺回站姿再啟用，因為關節會把啟用那一刻的姿勢當成伸直。身上插著箭或掛著東西的人不收，不然那些東西會跟著不見。

**換成膠囊的人不用叫醒。** 別人照樣撞得到他。看得到的人自己一動就換回來，看不到的人遇到複雜的一步才換。改到這裡時要注意：

- 問「這是不是一個人的身體」用 `FirstPersonMotor.IsSomebody`，不要只問 `is CharacterController`。
- `Physics.IgnoreCollision` 是記在 `CharacterController` 上的，膠囊不知道。要讓誰穿過他之前先呼叫 `Uproot`；龜甲陣裡、推器械、正在讓路、倒地和爬起來的人都不換。
- 看不到的人移動後，物理要到下次對齊才知道。所以人群裡走一步之前，先用 `Crowd.Near` 照每個人現在的位置繞開（`RoundOthers`），用 `CharacterController` 走的那一步也一樣。只問物理的話，兩個人會疊在一起。
- 站著時只往下探地。腳下的地動了，或有器械、城門碰到他，就換回來讓他自己站開。站在台階邊或倒下的人身上的也不換：那個人之後會被清掉，他會停在半空中。

被省略的 `Animator` 在要擺姿勢的那一格才打開，用 `speed` 補回時間。不要自己呼叫 `Animator.Update`，那會變成單執行緒。

人多時最花時間的是主執行緒上的腳本，不是畫面。已經省下來的，改的時候不要弄丟：

- 握持、武器和盾牌避開身體的計算在 `PoseMath`，用 Burst 編譯。那裡只放純計算，不碰場景物件。
- 手指繞握柄的角度，握柄在手裡的方向變了才重算（`Wrap`）。
- 揮砍先挑出碰得到的人（`FindNearBlades`），不要在每一小步裡問全部的人。誰拿著武器、眼睛在哪裡，一格只查一次。自己人、沒在揮也沒在擋的人，挑的時候就去掉：沒有人會在別人揮到一半時才開始揮或擋。如果以後有動作會在 `LateUpdate` 裡開始攻擊或格擋，這條就不成立，要一起改。
- 一格裡分好幾小步算時，武器和盾牌只在最後一步擺到位置上。例外是下一步要從目前位置接著算的動作（`GoesOnFromHeld`：全身揮砍、盾擊和踢、弓、夾槍）。
- 找敵人用 `Crowd.Foes`，不要用 `Crowd.Near` 再自己濾掉朋友。它記得每 4 m 一格、每 16 m 一塊有哪些陣營，整塊都是自己人就跳過。要看很遠時先看近的一圈，不夠再加倍。
- 只跟一個人有關的事，訂閱他自己的事件（例如 `MeleeCombatant.BlowMet`），不要每個人都訂閱靜態的 `AnyContact`。
- 某個人的骨頭要馬上告訴物理時，只搬他的（`Mannequin.PlaceInPhysics`），不要呼叫 `Physics.SyncTransforms`。
- 高低差超過一層樓時，`NavGround.IsStraight` 先看直線走到底停在哪一層，不同層才算整條路。到不到得了某人的答案記 2 秒，站在旁邊、走得過去的人共用（`DuelistBrain.IsKnown`）。
- `Physics.SyncTransforms` 在 200 人時一次約 1.5 ms。箭每幀共用一次，騎馬的也是共用，不要每個人各叫一次。

新增每個人每幀都要跑的東西時，想一下能不能跟著 `SoldierBody.IsSpared` 一起停。會讓人往前走一步的東西（用到 `deltaTime` 的）要看 `Beat.IsOn` 和 `Beat.DeltaTime`，不能直接用 `Time.deltaTime`，不然他會比別的部分快或慢。

拉弓拉近時，畫面裡的人算近 2.5 倍（`FarSight`，見 [archery.md](archery.md)），所以遠處被瞄準的人也是每格擺姿勢。

## 量每格時間

會戰裡按 F3（Mac 上通常是 Fn+F3）顯示每格時間和花在哪裡；F4 開關 `Thrift` 做比較，收起來後會自動開回去。每一段（按 F3、F4 或打完為止，3 秒以上）寫一行到 `Application.persistentDataPath` 的 `frame-times.csv`，打包後在 Mac 上是 `~/Library/Application Support/com.Unity-Technologies.URP-Blank/`（用的是 bundle id，不要改，`career.json` 存檔也在那裡）。正式版也有。

欄位有兩組，不能全部加起來：

- 引擎的階段，依序是 `physics_ms`（一格裡所有步加起來，次數在 `physics_steps`）、`update_ms`、`animation_ms`、`late_ms`、`draw_ms`。`FrameLoop` 量的時候才插進 player loop。`ms` 減掉這五個是還沒量到的。
- 我們的程式：`thoughts_ms`、`steps_ms`、`poses_ms`、`weapons_ms`、`mounts_ms`、`bodies_ms`（被打的碰撞體）、`squads_ms`（小隊、入侵的指揮）、`marks_ms`（傷口、聲音、腳印）（`FrameCosts`），都包含在 `update_ms` 和 `late_ms` 裡面。`syncs_ms` 是一格中間對齊碰撞體，已經算在觸發它的武器或坐騎裡。

接著三欄是平均人數：`spared` 少擺姿勢，`seldom` 不是每格都動，`hidden` 是其中被牆擋住的。最後的 `stuck` 是那一刻走不動的小隊數，只有入侵會算。

測試：`BattleTests`、`SquadTests`、陣形在 `FormationTests`；會戰選單在 `ArenaLobbyTests`。
