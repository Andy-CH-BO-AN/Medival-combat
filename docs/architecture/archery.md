# 弓箭

弓也是一份 `WeaponDefinition`（`isBow`）。拉弓狀態在 `MeleeCombatant.Bow.cs`，弓的外觀在 `Bow`、`BowView`。箭是 `Arrow`。

- 按住拉、放開射。拉不到 `minimumDraw`（預設不到一半）只是把弓放下。
- 拉滿時間、箭速範圍、軀幹傷害寫在武器資產。普通弓和獵弓各一份（`W_Bow`、`W_HuntingBow`）。
- 拉弓時視野縮小、遠方不再被景深弄糊、走路變慢、不能衝刺、不能格擋、不能拿盾。
- 別人看到的弓手側身射：站著時腰腿和肩膀一起轉（走動時腿照走的方向），臉和弓、箭一樣朝瞄準的方向（`SoldierBody.LookAlongArrow`）。
- 拉滿超過 `steadyTime` 手會抖、準心晃、持續扣耐力，耐力用完自動放下。測試裡把 `SwayScale` 設 0。
- 箭有重力。命中後插在身體、盾、木樁、牆或地上；人倒下箭跟著骨頭走。
- 只有盾擋得住箭。武器格擋和 parry 都無效。
- 打頭仍依頭部規則（沒盔就死）。板甲可以把箭彈開。

## 拉近看遠方

拉弓時按住 Shift（手把是按下左搖桿），畫面拉近到平常的 2.5 倍，轉視角跟著變慢。放開 Shift、放下弓、被打斷、換武器或倒下都會還原。箭飛出去和搭下一支箭時還按著，就繼續拉近，看得到箭落在哪。

- **按鍵**：`PlayerCombatInput.LooksFar`。拉著弓的時候按下才算；拉弓前就按著的話，站著或用走的算，衝刺中和騎馬不算。按鍵被拿來拉近時 `SprintBusy` 是 true，人和馬都不會衝刺，所以騎馬時先按著 Shift 再拉弓是全速，拉弓後再按是拉近。
- **畫面**：`BowView` 管視野和靈敏度，0.22 秒內拉近或還原。它是唯一會開關 `FarSight` 的人，暫停和 `OnDisable` 時立刻還原。用畫面範圍判斷「看不看得到」的地方（`RomanCityView` 的隧道、`TownRaids.OutOfSight`）照平常的寬度算，因為視野馬上會再打開。
- **變清楚**：`FarSight`（`App/`）。
  - 景深和動態模糊淡掉（`EffectSettings.LookFar`），玩家的開關不變。
  - 解析度從 pipeline asset 的 0.75 變成 1，在拉近到一半時換，看不出那一格。平常每格就超過 1/45 秒時不換。放開後寫回原本的值。
  - 樹、草、道具用 `LODGroup`，看的是畫面上的大小，視野一窄就自己變細。
  - 自己用距離決定粗細的系統，距離一律問 `FarSight.Seems(...)`：在拉近的畫面裡的東西算近 2.5 倍，旁邊和背後的不變。現在有 `Thrift`、`RomanCityView`、`RomanStreetFolk`、`ColosseumNearPublic`、`RomanMob`、`SeenFromNear`、`Wounds`、`BodyLanguage`。故意不改的有敵我光（`AllegianceLight`，30 公尺是規則不是省效能）和呼吸的白氣（`Breath`）。**新增依距離省略細節的東西時，也要問它**，不然拉近只會看到放大的粗糙版。

準心晃動照角度換算，拉近後一樣指著箭的方向。沒有另外減少手抖。

NPC 射箭見 `DuelistBrain.Archery.cs`：保持距離、算提前量、難度影響準度和放箭速度。

測試：`BowTests`；按鍵、拉近和還原在 `PlayerCombatInputTests`；羅馬城和觀眾拉近後變細在 `ColosseumTests`。
