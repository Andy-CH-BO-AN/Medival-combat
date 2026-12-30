# 坐騎

`Scripts/Runtime/Mounts/`。十種定義在 `Data/Mounts/`，清單 `MountRoster.asset`。

| 元件 | 做什麼 |
| --- | --- |
| `Mount` | 坐騎本體：自己的血、部位、鞍座。騎手不是它的子物件 |
| `MountMotor` | 移動：慣性、轉彎半徑、速度。定義在 `MountDefinition` |
| `MountBody` | 模型與步態 |
| `MountGround` | 腳下地面 |
| `MountSteps` | 蹄／掌落地，給音效和塵土 |
| `Mount.Trample` | 小跑以上撞步兵 |
| `Rider` | 上下馬、跟著鞍座、落馬 |
| `RiderPose` | 騎姿；頭上低的地方趴到馬脖子上（別人看得到，第一人稱不趴） |
| `RidingLimits` | 坐騎不去的地方：深水、壕溝、碼頭、城牆、室內 |

騎手不掛在坐騎底下，部位判定才不會把人和馬的血量混在一起，也不會打到自己。騎手根節點跟著鞍座，仍面向自己看的方向，只有骨盆和腿轉回坐騎的方向，所以馬上揮砍規則、武器、手和 AI 都和步戰相同。視線左右最多離馬頭 150°。上馬要在 2.4 m 內；下馬要慢於 2.5 m/s。

馬上：相對速度加進近戰傷害；往正前方砍會偏到脖子旁。不能踢、不能盾擊。長矛／長槍／軍旗槍／聖騎槍在速度超過約 6 m/s 時按住 Q 平舉騎槍，命中把騎手打下馬、把步兵撞倒。盾擋得住，但很傷耐力和盾，見 [combat.md](combat.md)。

撞人看動量：`MountDefinition.Weight`（連人帶裝備，公斤）× 速度。傷害跟動量成正比；撞到人後剩多少速度是 `Weight / (Weight + 190)`。聖騎戰馬 900、重裝馬 800、雪豹 700、馬 500，貓和柯基 350–440。要調撞擊，先調體重和速度，不要每隻另外寫倍率。

龜甲陣擋不住馬，照一般步兵撞倒。

坐騎不能去的地方只寫在 `RidingLimits`：`MountMotor` 把它當牆，騎乘的路網把它挖掉，所以玩家和 NPC 規則一樣，步行不受影響。

騎兵 AI（`DuelistBrain.Mounted.cs`）：

- 最難的是兩匹馬互相咬尾巴繞圈，永遠打不完。所以追尾有時限（`TailSeconds`），到了就放棄、跑遠再回頭。
- 場地大小靠量的：每秒量對手四周八個方向能跑多遠，取平均，衝出去的距離和弓騎兵繞圈的半徑跟著變。平均不到 `OpenField`（24 m）時，只有衝鋒才全速。

落馬：坐騎死、騎手被擊倒、或被騎槍打中。落馬扣一點血（`Rider.FallDamage`），勝負只看人。沒人騎的坐騎誰都能騎。

坐騎都是 100 血，只有聖騎戰馬 150。重裝馬頭頸身體有鱗甲、腿沒有。聖騎戰馬同樣的地方是板甲，腿也沒有甲。雪豹頭頸身體有板甲；每條腿只有一個判定區，小腿又是裸的，所以整條腿算沒有甲，留一個打得倒牠的地方。

編輯器：`MountsBuilder`；只加清單裡還沒有的用 **Medieval Combat > Add New Mounts**。模型見 [assets.md](assets.md)。測試：`MountTests`、`MountedCombatTests`、`LanceTests`、`CavalryBrainTests`、`MountFeedbackTests`。坐騎測試用 `MountTestWorld`；其他測試由 `EverybodyOnFoot` 先改成步行。
