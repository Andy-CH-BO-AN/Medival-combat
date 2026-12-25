# 競技場外的羅馬城

開場時從兩條隧道走出去，是一座有城牆的羅馬城：廣場和市集、32 個街區、北邊的論壇、五座城門。城外的河、高架水道、農田只是風景，走出城門幾步就到界線。騎馬可以逛街，進不了屋裡、城牆走道和樓梯（`RidingLimits`）。單挑時出不去，走到看台最上面往窗外看，城才會蓋起來。

配置全在 `RomanCityLayout`，用競技場的座標：角度，加上離沙地圍牆幾公尺（`ColosseumLayout.Point`）。街道從競技場往外放射，環路繞著它。

## 誰負責什麼

| 檔案 | 內容 |
| --- | --- |
| `Colosseum.City` | 一塊一塊（lot）蓋：先放地面，其他由另一條執行緒算點，主執行緒每格最多花 4 ms 做成網格。網格留著給下次載入用 |
| `.CityStreets` `.CityHouses` `.CityMasonry` | 地面、廣場、攤位、房屋、牆和開口 |
| `.CityForum` | 凱旋門、大神廟、小神廟、會堂、柱廊 |
| `.CityWalls` | 城牆、走道、塔、城門、絞盤室 |
| `.CityRooms` | 進得去的六棟：中庭住宅、酒館（有二樓）、角鬥士學校、浴場、大神廟、會堂 |
| `.CityCountry` | 地形、樹、河、水道、農莊 |
| `.CityPeople` `RomanStreetFolk` | 誰站哪、誰走哪條路。遠處的人是錄好的頂點，沒有 Animator |
| `RomanCloseUp` `RomanFigures` | 最近的 12 人換成完整模型和骨架；`RomanFigures` 讀錄好的檔案 |
| `RomanCityView` | 決定什麼要畫、什麼要動 |

畫 lot 的程式在另一條執行緒跑：只能碰 `MeshBuilder` 和數字，不能建 `Mesh`、`GameObject` 或讀場景。隨機一律用 `Next`、`Chance`、`Any`，結果才會每次一樣。

## 效能

- **只動一邊**：在沙地上不畫也不動城，除非看向打開的隧道；在城裡，觀眾、火盆、沙地上的人和武器架都停，座位不畫但照樣投影子。看台最上面兩邊都看得到。換邊的界線在隧道中段，兩個方向的位置不同，站在線上不會閃。
- **四種細節**（`Detail`）：`Always` 一直畫，`Near` 46 公尺內，`Far` 是遠處的替身，近處只拿來投影子，`Inside` 的家具要到門口才有。
- **行人**：約 450 人。10 公尺內最近的 12 個是完整模型（每個約 1 萬到 2 萬 6 千面，GPU skinning，貼圖和法線是原模型的），換上時接著同一個姿勢；其他三種面數。遠的隔幾格才走一步，背後的不換姿勢，超過 150 公尺不畫。擋得住玩家的只有最近 12 個。
- **看台上的觀眾**：遠看是合成的大網格，15 公尺內（最多 150 個）換成同一批行人，同樣的衣服、同樣的姿勢，最近的 12 個也是完整模型，見 [colosseum.md](colosseum.md)。
- **陰影**：小東西和 70 公尺外的人不投影子。

`RomanCityView.Sparing` 把這些全部關掉做比較。開場按 F3（Mac 上通常是 Fn+F3）顯示每格時間和現在畫了多少，F4 切換，收起來會自動開回去；GPU 那格量的是第一個指令到最後一個指令，在 Mac 上會含排隊，比每格時間長時以每格為準；每一段寫一行到 log（`City frame times:`）。會戰裡的 F3 是另一個，見 [battles.md](battles.md)。

## 加東西

- 新的房子或攤位：在負責的檔案裡加，用 `For(Detail.Near, ...)` 包小東西，碰撞畫進 `_collision`。
- 石頭、灰泥、木頭都只畫正面，從背面看是洞。玩家走得近、或看得到上面、背面、底下的東西要畫滿：矮牆畫頂和兩端，屋頂用 `Roof(...)`（含底和邊），有厚度的用 `Box`。畫的牆留了口，碰撞也要留，反過來也是。
- 新的室內：`Room(...)` 加 `_lot.Rooms.Add(範圍)`，家具放 `Detail.Inside`，人用 `Someone(...)`。室內顏色已經乘上 `Indoors`，因為天空光會照進屋裡。
- 石雕：神廟山牆上的神是城裡的人換成大理石，`RomanFigures.Cut(...)` 取一個姿勢，`MeshBuilder.Shape(...)` 畫進大理石網格，不多一個物件。
- 新的動作或角色：改 `scripts/gen-street-folk.py`，重產 `Models/Spectators/` 裡的 `StreetFolk.bytes`、貼圖和看台用的 `Spectators.txt`。
- 要讓他們拿武器、還手：`RomanCloseUp` 的骨架名稱和階層跟專案的士兵一樣，武器可以掛在 `hand_r`。目前只播錄好的動作，沒有 Animator，也沒有 `MeleeCombatant`。

材質在 `ColosseumBuilder`。貼圖 `Stucco`、`Basalt` 由 `scripts/gen-roman-stone.py` 產生。

測試：`ColosseumTests`。
