# 攻城

`Scripts/Runtime/Sieges/`。在堡壘打會戰就是攻城。`BattleMatch` 建好場地後加上 `Siege`，由它管城門、器械和兩邊的人去哪裡。

## 流程

1. `Fortress.MakeReadyForSiege`：吊橋升起、閘門放下、門關上，壕溝不能走（`RidingLimits.DitchBarsAll`）。
2. 攻方在 53 m 外列隊（`SiegeLayout`）。`Squad.WayTo` 說能不能去打某一隊敵人：沒有路進去以前，小隊留在 `Squad.Waits`。
3. `BridgeCart` 推到壕溝邊，把橋板伸過去放下。放好以後它就是地面，`NavGround.Refresh` 在背景重算路線。
4. 城門：`Ram` 過橋，依序撞壞吊橋、閘門、門（`CastleGate.Strike`），再推進中庭讓出門口。
5. 城牆：每把 `AssaultLadder` 有自己的橋板車，三台並排成一座寬橋。四個人把梯子抬到牆腳（別的城牆實作 `IScaledWall` 就能用，見 `invasion.md`），立起來靠在城垛的缺口（`Fortress.CrenelsAt`）。
6. 門開了，或有梯子架好了，小隊去找最近的敵人。20 秒後，雲梯還沒架好的小隊也從別處進去。城門前的小隊等槌車撞，最多 100 秒；槌車的人不解散，一直撞到門破。

攻方在城外排龜甲陣：開打 3 秒後，每個進攻點最前面一隊（有三隊以上能結陣時兩隊）結陣，跟在器械後面推進到離牆 26 m，讓開器械的路。那裡有路進去了（`Storm.IsOpen`）就散開衝過去。被叫去推器械的人直接離陣，但會先找沒結陣的人。守方不會自己結陣。

玩家按 4 時，攻守兩邊的步兵在城外和院子的空地都能結，城門破了也一樣。空地由 `FortressLayout.IsRoomy` 決定：城牆內 6 m 到牆外 15 m（城門、橋、壕溝）、牆上、屋裡和院子裡的建物旁邊都不算。結了陣的小隊走到那裡會先散開，過了再結。有 `Station` 的人（守在牆上的）不進陣。

攻方人數決定打哪裡（`SiegeLayout.Of`）：先是正門，然後依序加上正門一側的城牆、東門、正門另一側的城牆。

## 守門的人和騎士

- 城門後兩側各有一隊步兵（`Squad.GuardsGate`）。槌車還有人推且門還沒破時，他們不管城牆上的事，只打來到 9 m 內的人（`Squad.Ignores`）。門一破掉就立刻進攻，不等槌車推進院子；15 秒沒人碰器械也會自己判斷。
- 守軍的素質比攻方高一級（`Army.Muster` 的 `garrison`）：一般兵從老兵和菁英抽，隊長一定是英雄。攻方跟其他會戰一樣，一般兵從士兵和老兵抽，隊長是菁英或英雄。
- 玩家下令 3（進攻）會解除 `GuardsGate`。兩邊都沒有騎兵（`BattleSettings.MostRiders`），選單也不能選。
- 步行的聖十字騎士（`Army.Knights`、`BattleSettings.KeepGuards`、`SiegeLayout.KeepGuard`）一半拿釘頭錘和盾、一半拿雙手長劍。10 個另外加，再從守軍裡抽十分之一（最多 10 個，頂替原本的騎兵，`BattleSettings.FromGarrison`），所以 100 個守軍時是 20 個騎士、總共 110 人。有雲梯進攻點時，一半上城牆擋雲梯（補在缺口中央，其餘缺口空位再由步兵補齊），另一半交錯排兩列封住正門門口，正門一破就跟著進攻（`Siege.GuardTheKeep`）。

## 勝負和平民

- 平民死光，攻方贏，不管還剩幾個守軍。攻方倒光，守方贏（`BattleMatch.IsDecided`）。守軍倒光不算結束。
- `Civilians`：平民從城堡門口跑進七個房間（`Fortress.Rooms`），站在離門最遠的角落。敵人進了房間，或有人被打，那一間的人就拿單手劍打回去；5 秒沒事再退回角落。做法是 `Station.Only`：打的時候只認這個房間裡的人，躲著的時候 `Leash` 是 0。
- 每個房間是一隊，攻方小隊會像找守軍一樣去找他們，所以最後一個也找得到。
- 敵人踏進城堡主樓時敲鐘。
- 人數在 `BattlePlan.Attackers`／`Defenders`／`Civilians`，預設 230／100／30（`BattleSettings.Full…`），傭兵的守城、攻城任務也用這組人數。玩家永遠是 `Sides.First`，`BattlePlan.PlayerAttacks` 決定哪邊攻。
- 攻方只剩玩家一人時，沒有人能推器械，守軍會自己開門出來找他（`Siege.ComeOut`）。

## 器械

`SiegeEngine`：有人把手放上去才會動，人越多越快。推的人用 `Station.Work`（`Handhold`）跟著走，武器背在背上；敵人到面前就放手打。推的人倒下，`Siege` 找最近有空的人補上。兩個人互換位置能少走路就換（`SiegeEngine.ChangePlaces`）：人會互相擋住，站好的人中間擠不過去。器械打不壞，擋它只能射推它的人。

模型在 `Fortress.Engines.cs`，用和堡壘一樣的工具畫。器械有 `Rigidbody` 的時候不算地面。

調整：速度在 `SiegeEngine`，撞幾下破門在 `CastleGate.Strength`，撞的節奏在 `Ram`。

## 城牆上的梯子

- 立好的雲梯就是一座 `Ladder`，`Plan.Walk` 表示它靠在胸牆上，爬到頂要翻過去，見 [climbing.md](climbing.md)。
- 路線靠 `NavGround.AddClimb` 接到牆上，單向，重算地面後會自己接回去。小隊的路線自然會走上去，不用替攻城另寫找路。隊伍的點沒有手，走到梯腳就直接算在牆上（`Squad.March`），隊員各自爬上去跟著它；照地面走，它會卡在牆腳，看不到敵人的隊員就站在梯子下面。link 的 `costModifier` 是倍數，不是公尺。
- 人走到附近才決定爬哪一把（`DuelistBrain.Walls.cs`）：近的、排隊人少的優先，一把最多五個人等，其他人在橋外等。爬到頂上不去，等一陣子就退下來。
- 對手高出或低了 2.4 m 以上算在另一層（`DuelistBrain.OnAnotherFloor`）：就算在正下方也要走樓梯或爬梯子過去。還沒有路上去就不理他，回小隊等。
- 守方每個缺口有一隊步兵站在牆上，離開位置不超過 7 m。敵人從牆邊露頭就打。沒有人再來、院子裡已經有敵人的時候才下去。

## 弓手

守方弓手集中在兩個城門（正門與東門）的城門樓、兩側角樓瞭望塔以及兩座城門所在的城牆城垛（`Fortress.GateTowerArcherPosts`、`Fortress.CrenelPosts`），居高臨下射擊攻方；人太多站滿時才往相鄰城牆溢出，主樓屋頂不站弓手，雲梯會架上來的地方留給步兵。攻方弓手站在木樁外。兩邊一開始都用 `Station.Rooted`：站在原地，看得到誰就射誰。最近的射不到就往更遠的找，一次看 8 個，直到範圍內每個敵人都看過（`DuelistBrain.LookBelow`，塔上的弓手也一樣）。

預設是進攻，不會一直釘在原地：攻方弓手在自己那一處有路進去時，馬上跟小隊一起進去，邊走邊射；城門前的弓手不等槌車，別處有路進去 20 秒後就從那裡進去（`Siege.SendTheArchersIn`）。守方弓手 7 秒沒有人可射、院子裡又有敵人時，就下牆去找（`Siege.CallTheGuardsDown`）。

逛街時的駐軍不變，主樓屋頂仍有弓手。

聲音：`scripts/gen-siege-sounds.py`。測試：`BattleTests`。
