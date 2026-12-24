# 攻城

`Scripts/Runtime/Sieges/`。在堡壘打會戰就是攻城。`BattleMatch` 建好場地後加上 `Siege`，由它管城門、器械和兩邊的人去哪裡。

## 流程

1. `Fortress.MakeReadyForSiege`：吊橋升起、閘門放下、門關上，壕溝不能走（`RidingLimits.DitchBarsAll`）。
2. 攻方在 53 m 外列隊（`SiegeLayout`）。`Squad.WayTo` 說能不能去打某一隊敵人：沒有路進去以前，小隊留在 `Squad.Waits`。
3. `BridgeCart` 推到壕溝邊，把橋板伸過去放下。放好以後它就是地面，`NavGround.Refresh` 在背景重算路線。
4. `Ram` 過橋，依序撞壞吊橋、閘門、門（`CastleGate.Strike`），再推進中庭讓出門口。
5. 門開了，小隊去找最近的敵人。20 秒後，別處還沒打通的小隊也從這裡進去。

攻方人數決定打幾個門（`SiegeLayout.Of`）。

## 器械

`SiegeEngine`：有人把手放上去才會動，人越多越快。推的人用 `Station.Work`（`Handhold`）跟著走，武器背在背上；敵人到面前就放手打。推的人倒下，`Siege` 找最近有空的人補上。器械打不壞，擋它只能射推它的人。

模型在 `Fortress.Engines.cs`，用和堡壘一樣的工具畫。器械有 `Rigidbody` 的時候不算地面。

調整：速度在 `SiegeEngine`，撞幾下破門在 `CastleGate.Strength`，撞的節奏在 `Ram`。

## 弓手

守方弓手先站離攻擊點最近的塔和城牆（`Fortress.ArcherPosts`），攻方弓手站在木樁外。兩邊都用 `Station.Rooted`：站在原地，看得到誰就射誰。

聲音：`scripts/gen-siege-sounds.py`。測試：`BattleTests`。
