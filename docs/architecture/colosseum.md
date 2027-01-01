# 羅馬競技場

`Colosseum` 在啟用時依 `ColosseumLayout` 產生，全部標成不存檔，場景裡主要是這個元件、材質、兩座雕像網格和人群資料。一種材質一個網格，把 draw call 壓在幾十次。沙地、牆、看台有碰撞。

| 檔案 | 內容 |
| --- | --- |
| `Colosseum.cs` | 沙地、矮牆、雕像、火盆、飄塵、反射探針（只看 `Arena` 層） |
| `.Gates` `.Tunnels` | 閘門和鐵柵；兩條走得出去的隧道，寬 6 公尺、高 4.3 公尺。看台最前面只有 2.6 公尺高，所以隧道口是一座橫過走道和前六排的石砌門樓（`TunnelPortal`，尺寸在 `ColosseumLayout` 的 `Portal…`），屋頂從第七排走得上去；那裡沒有座位、欄杆和火盆（`ColosseumLayout.IsAtAPortal`） |
| `.Duel` | 單挑：`BarTheTunnels` 在隧道裡三公尺放看不見的牆，`HasLeftTheSand` 看人是不是走進閘門或看台底下。`DuelMatch` 用它判走進去的人輸，雙方一樣（`PlayerLeft`、`OpponentLeft`） |
| `.Corridors` `.Stairways` | 開場、單挑和日耳曼人入侵時（`roadsOpen`）：外牆拱門全開，看台下兩圈走廊、樓梯上看台。開場只有兩條隧道通沙地，沙地的閘門要去別的場地，門關著；入侵時八條路都通，見 [invasion.md](invasion.md) |
| `.Cavea` `.Stairs` | 三層看台、走道、最上面的迴廊。迴廊的窗開在外牆上，看得到城 |
| `.Facade` `.Pulvinar` `.Cloth` | 拱廊外牆和主門柱廊、皇帝包廂、遮陽篷和旗 |
| `.Spectators` `ColosseumCrowd` `ColosseumSpectatorPool` | 約 4000 個坐著不動的觀眾（合成網格），前排和包廂約 50 個會動的 |
| `ColosseumNearPublic` | 玩家走近時，把 15 公尺內的觀眾從合成網格拿出來，換成有臉、會動的人（`RomanStreetFolk`） |
| `.City*` `RomanCity*` `RomanStreetFolk` | 外面的城，見 [roman-city.md](roman-city.md) |

`SandMarks` 在沙地上留血跡和腳印，舊痕跡會重用。

單挑出生點在 `GameScenesBuilder.DuelPlayerSpawn` / `DuelOpponentSpawn`。開場 `MainMenu` 也用這座競技場，另外擺武器架、馬廄、閘門，見 [lobby.md](lobby.md)。執行時 `gatesOpen` 和 `roadsOpen` 都會打開，開場和單挑是同一座；只有會戰關著（`BattleMatch.Prepare` 寫好 `Colosseum.StaysShutIn`）。

看台下走廊和隧道的火把也會發光，所以單挑的 `BrazierLights` 比會戰多很多，這是預期的：燈不投影子，用 Forward+ 算。2026-12-30 在 M1 Pro 上用 1080p 從沙地中央量四個方向，這些燈每格多花約 0.1 到 0.25 毫秒。

貼圖與 HDRI 來源見 `Assets/_Project/Textures/Colosseum/ATTRIBUTION.md`、`Textures/Sky/ATTRIBUTION.md`、`Models/Statues/ATTRIBUTION.md`、`Models/Spectators/ATTRIBUTION.md`。

改競技場形狀之後，若已烘焙 APV，要重烘，見 [../apv.md](../apv.md)。截圖比較見 [editor.md](editor.md)。

測試：`ColosseumTests`，平面圖在 `LayoutTests`。
