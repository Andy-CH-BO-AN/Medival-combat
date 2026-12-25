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
