# 玩家移動與輸入

## 移動

`FirstPersonMotor`（`Scripts/Runtime/Characters/`）用 `CharacterController`。它不讀裝置：玩家的 `PlayerInputReader` 和 NPC 的 `DuelistBrain` 都呼叫 `SetMoveInput`、`AddLook`、`RequestJump`。人多時，站著不動的 NPC 暫時不用它，見 [battles.md](battles.md) 的「人多時省著算」。

Yaw 轉全身，pitch 只轉眼睛上的鏡頭錨點。預設走路 4 m/s、衝刺 6.5 m/s，跳躍高度 1.1 m。盔甲和 `SoldierStats` 的速度倍率乘在步行速度上；騎馬時速度看坐騎。

## 輸入

`PlayerInputReader` 讀 Input System。滑鼠靈敏度存在 PlayerPrefs。

`PlayerCombatInput`（`Scripts/Runtime/Combat/`）：

- 左鍵：用按下前一小段時間的滑鼠（或右搖桿）位移，收成 8 向揮砍；沒動就沿用上一次方向。
- Q 或中鍵：刺向準心。騎得夠快且拿長兵器時，按住 Q 是平舉騎槍。
- 右鍵：格擋。剛按下的一小段是 parry 窗。蓄力中按右鍵是佯攻。
- 拿弓時：按住左鍵或 Q 拉弓，放開射出；右鍵把弓放下；拉著弓按住 Shift 拉近看遠方，見 [archery.md](archery.md)。
- R 盾擊、V 踢、F 換握、滾輪換武器。格擋按住時和剛放開的 0.3 秒內忽略滾輪。
- 長按 E 上下馬、爬梯子。

被擊倒時 `PlayerVitals` 拿走操作，視角倒向受力方向，爬起來再還。

鏡頭用 Cinemachine，跟著眼睛。第一人稱身體見 [body.md](body.md)。

測試：`FirstPersonMotorTests`、`PlayerCombatInputTests`、`FirstPersonBodyTests`。
