# 梯子與箭塔

`Scripts/Runtime/Climbing/`。`Ladder` 描述一座有護欄平台的梯子；塔只提供怎麼蓋（`Plan`），爬、站、射都走同一套。`Climber` 是正在爬的人。`MeleeCombatant.Climbing.cs` 在爬的時候收起武器。`SoldierBody.Ladder.cs` 擺爬梯姿勢。

規則：

- 一座梯子可以同時爬好幾個人，腳跟腳至少隔 1.8 m（`Ladder.Apart`），前一個沒上去，後面的就等。
- 爬的時候武器在背上，不能攻擊或格擋。有盾的人可以按住格擋鍵把盾舉到頭上，單手爬、慢一點。
- 舉在頭上的盾擋箭，也擋得住上面踢下來的一腳，但那一腳很耗體力；體力不夠照樣掉下去。
- 挨了夠重的打，或沒有盾擋著被踢，會掉下去。
- 護欄到腰，擋下半身。站在梯口可以把爬上來的人踢下去。
- 從 3 m 以上掉下會受傷，越高越痛。
- 騎馬要先下馬。

中世紀城鎮、維京城鎮、堡壘的塔在各自的場地程式裡建立，再掛上 `Ladder`。平台不一定以梯子為中心：中世紀城鎮的門樓用 `Plan.Left`／`Right` 說平台往兩邊伸多遠，`Passage` 表示下面還要讓人馬通過。`Walk` 表示梯子靠在城牆的胸牆上：沒有平台，爬到頂翻過胸牆，落在牆後的走道；上去以後就是一般地面，沒有佔塔的規則。

舉盾護頭的姿勢在 `MeleeCombatant.Overhead.cs` 和 `SoldierBody.Overhead.cs`，跟站在地上時同一個姿勢，見 [combat.md](combat.md) 的「舉著盾不放」。NPC 往敵人那裡爬時會自己舉盾。寬的平台最多三個弓手同時佔，塔一個。

會戰裡附近沒敵人的弓手會去佔空塔（`DuelistBrain.Towers.cs`）。

測試：`LadderTests`。輸入也經過 `PlayerCombatInput`，移動相關在 `FirstPersonMotorTests`。
