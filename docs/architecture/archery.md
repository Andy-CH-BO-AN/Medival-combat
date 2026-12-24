# 弓箭

弓也是一份 `WeaponDefinition`（`isBow`）。拉弓狀態在 `MeleeCombatant.Bow.cs`，弓的外觀在 `Bow`、`BowView`。箭是 `Arrow`。

- 按住拉、放開射。拉不到 `minimumDraw`（預設不到一半）只是把弓放下。
- 拉滿時間、箭速範圍、軀幹傷害寫在武器資產。普通弓和獵弓各一份（`W_Bow`、`W_HuntingBow`）。
- 拉弓時視野縮小、走路變慢、不能衝刺、不能格擋、不能拿盾。
- 拉滿超過 `steadyTime` 手會抖、準心晃、持續扣耐力，耐力用完自動放下。測試裡把 `SwayScale` 設 0。
- 箭有重力。命中後插在身體、盾、木樁、牆或地上；人倒下箭跟著骨頭走。
- 只有盾擋得住箭。武器格擋和 parry 都無效。
- 打頭仍依頭部規則（沒盔就死）。板甲可以把箭彈開。

NPC 射箭見 `DuelistBrain.Archery.cs`：保持距離、算提前量、難度影響準度和放箭速度。

測試：`BowTests`。
