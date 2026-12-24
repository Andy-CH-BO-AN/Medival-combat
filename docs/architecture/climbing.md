# 梯子與箭塔

`Scripts/Runtime/Climbing/`。`Ladder` 描述一座有護欄平台的梯子；塔只提供怎麼蓋（`Plan`），爬、站、射都走同一套。`Climber` 是正在爬的人。`MeleeCombatant.Climbing.cs` 在爬的時候收起武器。`SoldierBody.Ladder.cs` 擺爬梯姿勢。

規則：

- 一座梯子一次一人。
- 爬的時候武器在背上，不能攻擊或格擋。
- 挨了夠重的打或被踢會掉下去。
- 護欄到腰，擋下半身。站在梯口可以把爬上來的人踢下去。
- 從 3 m 以上掉下會受傷，越高越痛。
- 騎馬要先下馬。

中世紀城鎮、維京城鎮、堡壘的塔在各自的場地程式裡建立，再掛上 `Ladder`。會戰裡附近沒敵人的弓手會去佔空塔（`DuelistBrain.Towers.cs`）。

測試：`LadderTests`。輸入也經過 `PlayerCombatInput`，移動相關在 `FirstPersonMotorTests`。
