# NPC

## 單挑腦

`DuelistBrain` 驅動和玩家相同的移動與出手。每幀：面向對手、讀對方蓄力、保持距離並繞圈、依節奏攻擊。看到新的蓄力會在反應延遲後決定格擋、抓時機 parry、後退，或誤判挨打。被 parry 或對方收招時可以馬上反擊；會換方向、偶爾佯攻。

距離跟雙方武器長度走：長兵器拉開，短兵器貼近，對方比較長時會衝進去。帶盾會盾擊；沒盾會走近踢開格擋。手斧看到舉盾會砍上去勾盾。

Partial：

- `DuelistBrain.Archery.cs` 弓
- `DuelistBrain.SideArm.cs` 弓手的箭和副武器，見 [archery.md](archery.md)
- `DuelistBrain.Armour.cs` 看對方盔甲，板甲多刺、砍沒護到的腿
- `DuelistBrain.Mounted.cs` 騎乘與對付騎兵
- `DuelistBrain.Battle.cs` 會戰裡自己找對手。優先找較少人在打的，但不限幾個人圍一個
- `DuelistBrain.Passing.cs` 在樓梯和門口被迎面的自己人、站著不動的自己人或沒人騎的坐騎擋住 1.2 秒，就側身擠過去
- `DuelistBrain.Towers.cs` 箭塔
- `DuelistBrain.Walls.cs` 靠在城牆上的雲梯
- `DuelistBrain.Station.cs` 守在指定的位置，見 [raids.md](raids.md)
- `DuelistBrain.Orders.cs` 小隊有命令時留在隊伍附近，見 [battles.md](battles.md)
- `DuelistBrain.Ranks.cs`、`DuelistBrain.Wedge.cs` 在龜甲陣和錐形陣裡，見 [battles.md](battles.md) 的「陣形」
- `DuelistBrain.Siege.cs` 攻城：推器械、站在牆上或陣前射箭，見 [siege.md](siege.md)

難度是 `DuelistProfile` 的 Easy／Normal／Hard：反應時間、防禦率、parry、佯攻、弓的準度、`armourSense` 等。能力值不跟難度走。

測試裡給 `DuelistBrain.Seed` 固定值。

## 其他腦

- `SparringPartner`：訓練場陪練，只攻不守。
- `TownVillagerBrain` / `TownFighter` / `Host`：逛街時村民和守衛；被打會圍上來，玩家倒下後散去，見「記仇」。有 `NavGround` 時會繞過牆、從門進出（`.Ways`），沒有時走直線。
- `Crowd`：誰在附近、附近有哪些敵人（`Foes`）、誰正在圍攻誰。每格排一次，找人都問它，不要自己掃 `MeleeCombatant.All`。
- `Pack`：入侵時進了城的步兵，跟著一個人跑、一起打，見 [invasion.md](invasion.md)。人的部分在 `DuelistBrain.Pack.cs`。
- `Squad`：會戰小隊走路，龜甲陣 `Testudo` 和錐形陣 `Wedge` 掛在它上面，見 [battles.md](battles.md)。
- `NavGround`：場上能不能走。用 Unity 內建的 NavMesh，載入後照實際的碰撞體建，步行和騎乘各一份。它只給路線，走路仍由 `FirstPersonMotor`、`MountMotor` 做。沒有裝 `com.unity.ai.navigation`：執行時建路用內建的 `NavMeshBuilder` 就夠。
- `Refuge`：強盜來襲時帶平民去躲，再帶回原位。
- `RestingArms`：沒事的居民垂手，有事的做事；見下一節。

## 記仇

`TownVillagerBrain.Grudge`：沒有陣營的人（玩家）打了某個鎮的人，整個鎮就記住他。鎮上每個人每 0.25 秒看一次，他在 30 公尺（`JoinsWithin`）內就加入；加入後一直追，沒有人數上限。跑到鎮的另一頭，那邊的人照樣加入。他倒下就全部忘掉，走回原位。

- 每個鎮各記各的，`Configure` 給的同一個父物件算一個鎮。
- 有陣營的人（強盜、軍隊）打人不算記仇：45 公尺內聽到的人當場反應一次。
- 鎮上還在記仇時，強盜不會來（`TownRaids`）。
- 武器有鞘的人，被惹到先拔、平靜後收，見 [weapons.md](weapons.md)。
- 羅馬城的人用同一個腦打，但什麼時候加入由 `RomanMob` 決定，見 [roman-city.md](roman-city.md)。

## 居民

城鎮和堡壘裡沒武器的人：

- **樣子**：每種人一個模型、一個材質。貼圖是沒染色的，`FolkLit` 用遮罩把頭髮和兩種布各染一色。`Townsperson` 放在 prefab 上，存著 2 到 3 套染好的材質；`Townsperson.Dress(人, 編號)` 換一套，執行時不產生新材質。要加人或改顏色，改 `TownsfolkBuilder` 的表。
- **做事**：`Chore` 是在做什麼，`Chores.At` 是那件事在某一秒的姿勢（手臂方向、彎腰、轉頭、工具朝向），`RestingArms.Do` 叫一個人去做。腿還是 `Animator` 在動。提籃和扛袋走路時也做，其他的站著才做。
- **打架和躲避優先**：`TownVillagerBrain` 被惹到、或 `Refuge` 帶他去躲時，`RestingArms` 在四分之一秒內放手，工具收起來。平靜後回到原位再接著做。
- **工具**：`ToolSet` 記每件事拿什麼。握的地方在工具的原點，工具朝 +Y。居民的 prefab 還沒有工具時（場景比程式舊），需要工具的事不做，改成站著，並在 log 提醒重建場景。

測試：`DuelistBrainTests`；弓在 `BowTests`；騎兵在 `CavalryBrainTests`；小隊在 `SquadTests`；跟隊在 `PackTests`。
