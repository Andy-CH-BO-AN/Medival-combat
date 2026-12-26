# 中世紀城鎮

`MedievalTown`（`.Buildings` `.Church` `.Rooms` `.Ground` `.Countryside` `.Life`）依 `MedievalTownLayout` 在載入時產生河邊小鎮：房屋、教堂、墓園、市集、水車、石橋、木柵、三座瞭望塔、四座門樓，外面是草地、麥田、牲畜和樹林。共用造法在 `MedievalPlace`。

單挑在市集廣場（`Duel_MedievalTown`）。逛街是 `MedievalTown` 場景。會戰時守方在鎮裡，攻方從城門進來。

## 可以進去的房子

六棟：教堂（`.Church`，從西邊塔樓下的門進去）、酒館、商人屋（兩層）、農舍（人和牲口隔一道板牆）、穀倉、水車磨坊（都在 `.Rooms`）。其他房子還是實心的。

- **蓋法**在 `MedievalPlace.Rooms`：`OpenHouse` 做有門窗洞的牆、地板、屋頂和門，家具在 `MedievalPlace.Furniture`，和堡壘共用。牆有厚度，洞裡外都看得到，窗玻璃從外面看是暗的、從裡面看是亮的（`Glaze`）。室內用 `Indoors` 調暗。
- **碰撞和畫的分開**：看得到又擋得住人的家具，用 `Solid` 另外放碰撞體。門寬 1.4 公尺、高 2.25 公尺，騎馬的人由 `KeepRidersOut` 擋在外面。
- **只畫附近的**：每間房的家具和火光是一個 `SeenFromNear`，攝影機離遠了就關掉。牆和屋頂併在全鎮的 mesh 裡，一直都在。
- **亂數**：全鎮共用一串亂數，擺樹、擺石頭都從它來。改房子時用 `OnItsOwn` 包起來，房子用自己的亂數，並照原本的次數（`DrawnFor…`）空抽，別的東西才不會跟著搬家。
- **屋裡的人**：蓋房間時用 `Somebody` 登記，逛街時才放。一個人要站得到、走得出去，`MedievalTownTests` 會檢查。

## 人

村民在 `BuildVillagers`：街上 16 個、屋裡 11 個，共八種人，顧攤、逛攤、聊天、掃地、提籃或扛袋，動作見 [ai.md](ai.md) 的居民。逛街時打了其中一個，全鎮從此敵視玩家：走到哪，30 公尺內的人都空手圍上來，在屋裡的也會從門走出來，沒有人數上限；玩家倒下後他們走回原位。規則見 [ai.md](ai.md) 的「記仇」。單挑時圍觀的人不加入。強盜來襲見 [raids.md](raids.md)。

守衛在 `BuildGuards`。巡邏路線在 `MedievalTownLayout`（`FootRound`、`RidingRound`、`SouthernRound`）：巡邏的人在點和點之間走直線，不會自己繞路，所以搬房子或加障礙後要跑 `MedievalTownTests`，它會用 `NavGround` 檢查每一段和每個守衛走不走得到門。

塔和門樓的梯子見 [climbing.md](climbing.md)；門樓的梯子在牆內，靠哪一邊由 `GateSpec.LadderSide` 決定。坐騎限制見 [mounts.md](mounts.md)。天氣見 [weather.md](weather.md)。

貼圖：`Assets/_Project/Textures/MedievalTown/ATTRIBUTION.md`。村民模型：`Models/Characters/Townsfolk/ATTRIBUTION.md`。牲畜模型：`Models/Livestock/ATTRIBUTION.md`。

編輯器：`MedievalTownBuilder`，村民由 `TownsfolkBuilder` 做。測試：`MedievalTownTests`。

## 強盜營地

離最近的城門 180 公尺以上的樹林裡有一座強盜營地，兩個城鎮用同一份配置，轉向、材質、雪、頭子的帳篷和毛皮的多寡不同。

- `CampSite`：位置、整平的地、通往營地的路、旁邊的小溪、強盜站的地方。踩過的地是 `TrackGap`（營火周圍一片不規則的空地，加上往各帳篷和溪邊的小徑），踩爛的泥是 `Mire`。`Shape` 把營地和溪床壓進城鎮原本的地形，超過 118 m 不影響。都是純函式，可以在別的執行緒算。
- `CampBuilder`：畫營火、篷車、練武場、武器架、尖木樁、倒木和瞭望台；`CampBuilder.Tents` 畫頭子的帳篷、七個小帳篷（`Pitch` 是每頂的大小、歪斜、補丁和煙燻，其中一頂半塌，另一個是擋風棚）、毛皮和贓物。東西都是搶來、補過、用舊的，不要乾淨、對稱或重複：布用 `Worn`（污漬、泥、煙燻寫在頂點色），毛皮用 `Pelt`（染深的茅草貼圖）。它只透過 `CampTools` 跟城鎮要材質、碰撞、火和梯子，改這裡兩邊一起變。
- **可以走的範圍**：中古城鎮是 `MedievalTownLayout.WorldMiddle` 周圍 227 m 的圓（`Walkable`），維京是城鎮四周加上西北山區 `TownLayout.Woods`。改範圍時，`RaidPlan.Ground`（導航）、`GroundLines`（地面格線）、`MeadowMiddle`（草）和維京的 `BuildBounds` 要一起看。遠處的樹在 `BuildFarWoods`，出城的路在 `FarRoads`。
- **路牌**：`CampSign` 在通往營地的城門外立一塊畫骷髏的木牌，箭頭指向營地；位置是 `CampSite.Sign`。
- 營地用自己的亂數，**不能動到城鎮共用的 `_random`**，否則整座城鎮的樹和雜物都會換位置。
- 逛街和接活閒逛時，`CampDwellers`（`TownRaids` 放的）讓 8 到 10 個強盜散在營地裡：玩家走到 100 m 內才放出來，離開 130 m 就收掉；打倒過人的話，離開 60 m 且 20 秒沒人受傷就換一批新的。各管各的站位（12 m），被打中才追遠一點。玩家平常不屬於任何一邊，沒人會打他，所以靠近時暫時算城裡的人。
- 任務時改由 `CampRun` 放強盜，見 [career.md](career.md)。
