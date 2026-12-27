# 場地產生（共用）

多數場地在元件 `OnEnable` 時用程式長出來，場景檔裡幾乎不存網格。改外觀改產生器，不要只在 Scene 視窗裡手擺，否則 **Build All Scenes** 會蓋掉。

## 共用工具

| 程式 | 用途 |
| --- | --- |
| `MeshBuilder` | 組網格 |
| `PlantMesh`、`TownGrassMesh`、`TownTreeMesh` | 植物 |
| `MedievalPlace`（`.Ground` `.Houses` `.Masonry` `.Props` `.Trees` `.Life`） | 中世紀城鎮、堡壘和草地練武場共用的地面、房屋、石作、道具、樹 |
| `InvisibleWall` | 擋人、不擋箭的邊界 |
| `IWeatherScenery` | 場地怎麼回應天氣（濕地、積雪） |
| `FireFlicker`、`Flames` | 火 |
| `RidingLimits` | 坐騎禁區 |

產生的物件標 `HideFlags.DontSave`，才不會存進場景檔。`FindObjectsByType` 找不到標過的物件，所以播放時的活人（村民、守衛）不要標；要找場地的其他東西，用 `Generated` 底下的子物件或自己的清單（例如 `Spot.All`）。

人擠得進去的地方要小心碰撞體：

- 屋簷下要嘛容得下一個人（2 m 以上），要嘛完全擋住。屋簷底剛好在頭頂時，被擠進去的人會卡在屋簷和地面之間。
- 進不去的房子用實心的凸碰撞體，人被壓進去會被推出來；薄牆會讓人留在裡面。

各場地入口：

- 競技場 `Colosseum` + `ColosseumLayout` → [colosseum.md](colosseum.md)，外面的城 `RomanCityLayout` → [roman-city.md](roman-city.md)
- 草地 `Grassland` + `GrasslandLayout` → [grassland.md](grassland.md)
- 中世紀城鎮 `MedievalTown` + `MedievalTownLayout` → [medieval-town.md](medieval-town.md)
- 維京城鎮 `VikingTown` + `TownLayout` → [viking-town.md](viking-town.md)
- 堡壘 `Fortress` + `FortressLayout` → [fortress.md](fortress.md)

訓練場 `M0_Arena` 由 `M0ArenaBuilder` 產生，裡面有木樁 `TrainingDummy`、陪練 `SparringPartner`、對決 NPC。

貼圖產生腳本在 repo 根目錄 `scripts/gen-*.py`。畫面問題見 skill `unity-scene-realism`。

測試：`MeshBuilderTests`、`ArenaSmokeTests`，以及各場地自己的 suite。
