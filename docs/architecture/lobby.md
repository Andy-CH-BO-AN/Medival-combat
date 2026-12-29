# 開場競技場

`MainMenu` 沒有傳統主選單。玩家一進場就站在競技場裡，手上是上次的武器。邏輯在 `Scripts/Runtime/Lobby/`。

## 誰負責什麼

| 元件 | 做什麼 |
| --- | --- |
| `ArenaLobby` | 生出玩家、接視線、處理 E／F、敲鑼、閘門 |
| `Gaze` | 準星看著什麼；名字只在看著時出現 |
| `WeaponSlot` / `ShieldSlot` / `Armoury` | 武器架、盾牌架；E 自己拿，F 給對手 |
| `CoveredCrate` | 對手每場隨機抽武器 |
| `MountStall` | 馬廄；E 自己騎，F 給對手 |
| `LineUpMan` / `Opponents` / `Challenger` | 對面一排角色；揮刀或 F 選對手，E 換成他的樣子 |
| `Torches` | 難度（一支簡單、兩支普通、三支困難） |
| `Sundial` | 天氣 |
| `Gong` | 砍鑼或看著按 E：單挑；看著按 F：會戰 |
| `Gate` | 走進閘門跳出會戰／單挑／接活／逛街（草地沒有後兩項） |
| `Messenger` | 傳令兵；第一次跑來找玩家，之後站在中古城鎮閘門旁，E 去接活；做完隊長第一個任務後再跑來一次，E 帶路去找元老，見 [career.md](career.md) |
| `QuickList` | Tab 快速清單。第一頁只有「開打」「換裝備和對手」「會戰」「找路」「直接出發」，其他都在後面的頁；在羅馬城裡「找路」排第一 |
| `CityReadout` | F3 看每格時間，F4 開關城的省效能做比較，見 [roman-city.md](roman-city.md) |
| `Picks` / `FighterPick` | 所有選法匯到同一處，檢查能不能這樣配，再寫進 `DuelSettings` |

玩家在開場由程式生成，才能眨眼換身體。滾輪換武器、F 換握也算一次選擇。

閘門後面的場地：右門草地、左門訓練場、背後大門離開；大門兩側是中世紀城鎮和維京城鎮；維京城鎮和草地之間是堡壘。

大門兩側斜前方的兩條隧道通到競技場外的羅馬城，見 [roman-city.md](roman-city.md)。看台下的走廊、樓梯、座位和城外的路都可以逛，跟入侵時一樣；閘門後面三公尺內才算走進閘門，再過去是走廊。人在城裡時，沙地上的東西不畫。

測試：`ArenaLobbyTests`、`GazeTests`、`MenuListTests`。
