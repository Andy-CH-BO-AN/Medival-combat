# 會戰

`Scripts/Runtime/Battles/`。玩家是其中一邊的一員，一邊全滅就結束。堡壘是攻城，勝負看平民，見 [siege.md](siege.md)。

## 流程

`BattleMatch.Prepare` 在載入場景前寫好計畫（`BattlePlan`、`BattleSettings`）。場景裡 `BattleMatch` 取代原本的單挑或逛街：列隊 → 倒數 → 開打 → 分出勝負。倒下的人不再起來。玩家倒下後由 `Spectator` 看還活著的隊友，換人、轉視角。

兩邊各有自己的人數（5、10、25、50、100）和兵種比例（劍盾、長矛、弓、騎兵）：`BattleSettings.Size(mine)`、`Shares(mine, field)`，進場後是 `BattlePlan.Men(mine)`、`SharesOf(mine)`。敵方沒調過就跟我方一樣，`TheirsArePicked` 之後才分開存。兩邊加起來超過 50 人選單會提醒可能很卡。

## 編隊與陣營

`Army` 生出兩邊的人：步兵、弓手、騎兵各自成隊，順序也是這樣，列隊時步兵在中間，騎兵在外側或後排（`BattleGround.Line`）。長矛兵每兩個有一個帶盾、單手拿矛。`Squad` 約十人一隊，有一個帶隊的點沿路線走，隊員站在自己的位置；碰上敵人就打，打完歸隊。`Sides` 讓自己人打不到自己人。

`AllegianceLight`：30 m 內自己人邊緣藍光、敵人橘光。鐵血模式關掉光，準心指到敵人仍會變紅。`BattleHud` 顯示剩餘人數（沉浸模式要按住 Tab）。號角提示見 [feedback.md](feedback.md)。

`BattleGround` 處理各場地怎麼擺陣：草地拉開距離、競技場騎兵上限、城鎮由城門攻入。堡壘是攻城，見 [siege.md](siege.md)。`Strays`、`Fallen` 處理走散和倒下的人。`Crowd` 避免疊在一起。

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
| 堡壘 | 只有攻方步兵在城外，由 `Siege` 決定，見 [siege.md](siege.md) |

**龜甲陣**（`AI/Testudo.cs`）：一隊一個。它只管位置：誰站哪裡、誰補上、幾個缺口算散。走去哪裡是 `Squad.MarchInRanks`，人在陣裡做什麼是 `DuelistBrain.Ranks.cs`。

- 草地上自己結陣的條件：在被箭射，或三騎以上衝過來；還沒在打，18 m 內也沒有敵方步兵。同一邊最多一半的持盾小隊結陣。敵方步兵到 12 m 就散開衝上去，附近還有騎兵時不散。
- 擋箭靠盾真的碰到箭，沒有另外減傷。隊友之間站得比兩個身體還近，所以互相不碰撞，離陣時還原。
- 陣中只刺不揮。騎兵衝來時，馬進到武器長度就刺。
- 玩家是 `Guest`：走近哪個位置，那個位置就是他的，不會被強制移動。
- **馬撞上來**：只問 `Testudo.Withstands(人, 坐騎)`，`MountMotor`（停不停）和 `Mount.Trample`（撞不撞得倒）都問它。正面和兩側撞不動，馬停在盾前約一公尺；三匹重的坐騎一起全速撞才會撞開（看動量，見 [mounts.md](mounts.md)）。從背後撞一律撞得倒。

**錐形陣**（`AI/Wedge.cs`）：每排多一騎，最多 15 騎，長槍在前。階段是整隊 → 衝鋒 → 穿過去 → 在後面集合 → 再衝。衝誰由 `Tactics` 挑：先挑弓手和散兵，避開正面的長矛隊和龜甲陣。人在裡面怎麼騎是 `DuelistBrain.Wedge.cs`；前面 10 m 有敵人時各自挑對手。玩家騎馬並下令「跟我走」加「結陣」時，他是箭頭，一次只有一隊能跟成錐形。

## 人多時省著算

`Thrift` 決定誰可以少算。看得到、55 m 內、6 m 內有敵人的人永遠全速（格子慢時看得更遠，因為每 6 格才看每個人一次）：

- 28 m 外每秒擺 15 次姿勢，55 m 外 8 次，鏡頭外（8 m 以上）4 次。`SoldierBody.PoseEvery`，中間保留上一次的姿勢；揮刀、格擋、受擊、爬梯、推器械時一律每幀算。
- 看不到、12 m 以外的人，每 2 或 3 格才動一次，一次補足中間的時間，打鬥中也一樣（一格短於 18 ms 時不省）。思考、走路、武器、姿勢和坐騎都看同一個 `MeleeCombatant.Beat`，騎著的馬跟騎手同拍，所以身體不會散開。鏡頭一轉到他，下一格就恢復。
- 「看不到」包含被牆、房子擋住的人：25 m 外的人每次輪到時從鏡頭打三條線（他和左右兩側），三條都被場景擋住才算。
- 45 m 外不投影，30 m 外皮膚只跟兩根骨頭。
- 站著等、20 m 內沒有敵人、又遠或看不到的人，思考次數減半。站著的人和坐騎腳下探地放慢。
- 坐騎跟騎手一起省（`MountBody.PoseEvery`、影子、皮膚），沒有騎手的馬自己算距離，玩家的坐騎從來不省。45 m 內在跑的馬每秒至少擺 15 次，蹄聲是看腳的位置發的。
- 馬每秒看 15 次前面有沒有牆、腳下的坡，中間照上次看到的扣掉走過的距離。
- 80 人以上時，一格裡碰撞體只在武器要打人之前對齊一次（`MeleeCombatant.SyncRoughly`、`SyncForArrows`）；馬撞人先用腳下的位置判斷。
- 一格超過 40 ms 時，物理一步從 0.02 秒放長到 1/30 秒，回到 30 ms 以下才還原。只有倒下的人和掉落的武器靠它，不放長的話，慢的一格要補算好幾步，會越來越慢。

新增每個人每幀都要跑的東西時，想一下能不能跟著 `SoldierBody.IsSpared` 一起停。會讓人往前走一步的東西（用到 `deltaTime` 的）要看 `Beat.IsOn` 和 `Beat.DeltaTime`，不能直接用 `Time.deltaTime`，不然他會比別的部分快或慢。

拉弓拉近時，畫面裡的人算近 2.5 倍（`FarSight`，見 [archery.md](archery.md)），所以遠處被瞄準的人也是每格擺姿勢。

## 量每格時間

會戰裡按 F3（Mac 上通常是 Fn+F3）顯示每格時間和花在哪裡；F4 開關 `Thrift` 做比較，收起來後會自動開回去。每一段（按 F3、F4 或打完為止，3 秒以上）寫一行到 `Application.persistentDataPath` 的 `frame-times.csv`，打包後在 Mac 上是 `~/Library/Application Support/com.Unity-Technologies.URP-Blank/`（用的是 bundle id，不要改，`career.json` 存檔也在那裡）。正式版也有。

欄位有兩組，不能全部加起來：

- 引擎的階段，依序是 `physics_ms`（一格裡所有步加起來，次數在 `physics_steps`）、`update_ms`、`animation_ms`、`late_ms`、`draw_ms`。`FrameLoop` 量的時候才插進 player loop。`ms` 減掉這五個是還沒量到的。
- 我們的程式：`thoughts_ms`、`steps_ms`、`poses_ms`、`weapons_ms`、`mounts_ms`、`bodies_ms`（被打的碰撞體）、`squads_ms`（小隊、入侵的指揮）、`marks_ms`（傷口、聲音、腳印）（`FrameCosts`），都包含在 `update_ms` 和 `late_ms` 裡面。`syncs_ms` 是一格中間對齊碰撞體，已經算在觸發它的武器或坐騎裡。

接著三欄是平均人數：`spared` 少擺姿勢，`seldom` 不是每格都動，`hidden` 是其中被牆擋住的。最後的 `stuck` 是那一刻走不動的小隊數，只有入侵會算。

測試：`BattleTests`、`SquadTests`、陣形在 `FormationTests`；會戰選單在 `ArenaLobbyTests`。
