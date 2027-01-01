# 弓箭

弓也是一份 `WeaponDefinition`（`isBow`）。拉弓狀態在 `MeleeCombatant.Bow.cs`，弓的外觀在 `Bow`、`BowView`。箭是 `Arrow`。

- 按住拉、放開射。拉不到 `minimumDraw`（預設不到一半）只是把弓放下。
- 拉滿時間、箭速範圍、軀幹傷害寫在武器資產。普通弓、獵弓、重型戰弓各一份（`W_Bow`、`W_HuntingBow`、`W_HeavyBow`）。重型戰弓的模型由 `scripts/gen-heavy-bow.py` 算出來，改外形就改腳本再跑一次。
- 拉弓時視野縮小、遠方不再被景深弄糊、走路變慢、不能衝刺、不能格擋、不能拿盾。
- 別人看到的弓手側身射：站著時腰腿和肩膀一起轉（走動時腿照走的方向），臉和弓、箭一樣朝瞄準的方向（`SoldierBody.LookAlongArrow`）。
- 拉滿超過 `steadyTime` 手會抖、準心晃、持續扣耐力，耐力用完自動放下。測試裡把 `SwayScale` 設 0。
- 箭有重力。命中後插在身體、盾、木樁、牆或地上；人倒下箭跟著骨頭走。
- 只有盾擋得住箭。武器格擋和 parry 都無效。
- 打頭仍依頭部規則（沒盔就死）。板甲可以把箭彈開。

## 力量

`MeleeCombatant.DrawEase` = 力量 ÷ 弓的 `drawStrength`，限制在 0.6 到 1.25。拉弓時間、手抖、撐弓的耐力都除以它；箭的傷害和速度只看弓。所以平民拉重型戰弓又慢又抖，菁英和英雄才順手。

## 兩種箭

`ArrowKind`：一般箭和錐頭箭。錐頭箭基本傷害 ×0.8（`ArrowRules`），對盔甲的倍率比較高（`ArmourRules.Factor`，見 [hits.md](hits.md)），只有板甲彈得開。外形由 `ArrowModel` 算出來，錐頭箭在執行時換上。

- 每個人的箭在 `MeleeCombatant.Arrows`（`Quiver`）：每種幾枝，`Quiver.Endless` 是用不完。沒人給的話是用不完的一般箭。沒有箭就拉不開弓。
- 玩家按 F（手把 LB）換箭，`TryNock`，花的時間跟搭下一支箭差不多，拉著弓時不能換。選的那種射完會自動換另一種。
- 玩家的箭由 `PlayerKit.Arm` 給：競技場和新兵訓練兩種都用不完；任務中是自己買的，見 [career.md](career.md)。
- NPC 第一次思考時自己帶上（`Quiver.Of`）：一般 24 枝一般箭；菁英和英雄 16 枝一般箭加 8 枝錐頭箭，拉弓前看對手軀幹的盔甲挑比較痛的那種（`ArrowRules.BestAgainst`）。
- 腰上的箭袋（`Quiver.prefab`）袋子和箭是同一個網格（`WeaponsBuilder.QuiverMesh`），看起來永遠是滿的。不要拆成一枝一枝：每枝箭每種材質都要多畫一次，幾百個弓手就是幾千次。

## NPC 射多遠

- 地面 100 公尺（`DuelistBrain.BowSight`），射比自己低 3 公尺以上的人 150 公尺（`BowSightDown`）。所有模式、兩邊的弓手都一樣；單挑時照舊走到 15 公尺內，城鎮守衛（`TownVillagerBrain`）和騎馬時另外算。
- 遠的用 `Arrow.AimFor` 瞄：算進空氣阻力和仰角。`Arrow.Drop` 沒算，獵弓射 100 公尺會低 5 公尺，150 公尺低約 20 公尺。獵弓最遠大概就是 150 多公尺，要再遠得先加快箭速。
- 準度是角度（`DuelistProfile.aimSpread`），所以越遠越常射偏。

## NPC 的副武器

弓的 `sideArm`（現在都是單手劍）。`DuelistBrain.SideArm.cs` 和 `TownVillagerBrain.Archery.cs` 用同一套規則：

- 同一層的步行敵人到 3.8 m 內就換劍；弓快拉滿時先把那一箭射完。騎兵經過不換，自己騎著馬也不為了這個換。
- 8 m 內（守在固定位置的人是 5 m）沒有敵人超過 1.2 秒，就把弓拿回來。等的時候站在原地，不追上去：跑得快的人會又追進 8 m 內，就一直拿不到弓。
- 箭射完就一直用劍。守在塔上或固定位置的、騎著馬只在外圍射箭的小隊會自動補箭，不然他們就沒事做了。城裡的守衛平靜下來時補滿，復活也補滿。
- 弓背著時 `HasBow` 是 `false`、`IsArcher` 還是 `true`。問「他手上是不是弓」用前者；問「他是不是弓手」（分隊、下令、派位置）用後者。

## 拉近看遠方

拉弓時按住 Shift（手把是按下左搖桿），畫面拉近到平常的 2.5 倍，轉視角跟著變慢。放開 Shift、放下弓、被打斷、換武器或倒下都會還原。箭飛出去和搭下一支箭時還按著，就繼續拉近，看得到箭落在哪。

- **按鍵**：`PlayerCombatInput.LooksFar`。拉著弓的時候按下才算；拉弓前就按著的話，站著或用走的算，衝刺中和騎馬不算。按鍵被拿來拉近時 `SprintBusy` 是 true，人和馬都不會衝刺，所以騎馬時先按著 Shift 再拉弓是全速，拉弓後再按是拉近。
- **畫面**：`BowView` 管視野和靈敏度，0.22 秒內拉近或還原。它是唯一會開關 `FarSight` 的人，暫停和 `OnDisable` 時立刻還原。用畫面範圍判斷「看不看得到」的地方（`RomanCityView` 的隧道、`TownRaids.OutOfSight`）照平常的寬度算，因為視野馬上會再打開。
- **變清楚**：`FarSight`（`App/`）。
  - 景深和動態模糊淡掉（`EffectSettings.LookFar`），玩家的開關不變。
  - 解析度從 pipeline asset 的 0.75 變成 1，在拉近到一半時換，看不出那一格。平常每格就超過 1/45 秒時不換。放開後寫回原本的值。
  - 樹、草、道具用 `LODGroup`，看的是畫面上的大小，視野一窄就自己變細。
  - 自己用距離決定粗細的系統，距離一律問 `FarSight.Seems(...)`：在拉近的畫面裡的東西算近 2.5 倍，旁邊和背後的不變。現在有 `Thrift`、`RomanCityView`、`RomanStreetFolk`、`ColosseumNearPublic`、`RomanMob`、`SeenFromNear`、`Wounds`、`BodyLanguage`。故意不改的有敵我光（`AllegianceLight`，30 公尺是規則不是省效能；它的亮度會跟著拉近變淡，那是 shader 自己算的）和呼吸的白氣（`Breath`）。**新增依距離省略細節的東西時，也要問它**，不然拉近只會看到放大的粗糙版。

準心晃動照角度換算，拉近後一樣指著箭的方向。沒有另外減少手抖。

NPC 射箭見 `DuelistBrain.Archery.cs`：保持距離、算提前量、難度影響準度和放箭速度。

測試：`BowTests`；按鍵、拉近和還原在 `PlayerCombatInputTests`；羅馬城和觀眾拉近後變細在 `ColosseumTests`。
