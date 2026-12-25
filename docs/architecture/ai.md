# NPC

## 單挑腦

`DuelistBrain` 驅動和玩家相同的移動與出手。每幀：面向對手、讀對方蓄力、保持距離並繞圈、依節奏攻擊。看到新的蓄力會在反應延遲後決定格擋、抓時機 parry、後退，或誤判挨打。被 parry 或對方收招時可以馬上反擊；會換方向、偶爾佯攻。

距離跟雙方武器長度走：長兵器拉開，短兵器貼近，對方比較長時會衝進去。帶盾會盾擊；沒盾會走近踢開格擋。手斧看到舉盾會砍上去勾盾。

Partial：

- `DuelistBrain.Archery.cs` 弓
- `DuelistBrain.Armour.cs` 看對方盔甲，板甲多刺、砍沒護到的腿
- `DuelistBrain.Mounted.cs` 騎乘與對付騎兵
- `DuelistBrain.Battle.cs` 會戰裡自己找對手。優先找較少人在打的，但不限幾個人圍一個
- `DuelistBrain.Passing.cs` 在樓梯和門口被迎面的自己人、站著不動的自己人或沒人騎的坐騎擋住 1.2 秒，就側身擠過去
- `DuelistBrain.Towers.cs` 箭塔
- `DuelistBrain.Walls.cs` 靠在城牆上的雲梯
- `DuelistBrain.Station.cs` 守在指定的位置，見 [raids.md](raids.md)
- `DuelistBrain.Orders.cs` 小隊有命令時留在隊伍附近，見 [battles.md](battles.md)
- `DuelistBrain.Siege.cs` 攻城：推器械、站在牆上或陣前射箭，見 [siege.md](siege.md)

難度是 `DuelistProfile` 的 Easy／Normal／Hard：反應時間、防禦率、parry、佯攻、弓的準度、`armourSense` 等。能力值不跟難度走。

測試裡給 `DuelistBrain.Seed` 固定值。

## 其他腦

- `SparringPartner`：訓練場陪練，只攻不守。
- `TownVillagerBrain` / `TownFighter` / `Host`：逛街時村民和守衛；被打會圍上來，玩家倒下後散去。
- `Crowd`：避免擠成一團、不要站在別人頭上。
- `Squad`：會戰小隊走路，見 [battles.md](battles.md)。
- `NavGround`：場上能不能走。
- `Refuge`：強盜來襲時帶平民去躲，再帶回原位。
- `RestingArms`：沒力或重傷時垂手、駝背。

測試：`DuelistBrainTests`；弓在 `BowTests`；騎兵在 `CavalryBrainTests`；小隊在 `SquadTests`。
