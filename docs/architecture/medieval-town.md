# 中世紀城鎮

`MedievalTown`（`.Buildings` `.Ground` `.Countryside` `.Life`）依 `MedievalTownLayout` 在載入時產生河邊小鎮：房屋、教堂、墓園、市集、水車、石橋、木柵、三座瞭望塔、四座門樓，外面是草地、麥田、牲畜和樹林。共用造法在 `MedievalPlace`。

單挑在市集廣場（`Duel_MedievalTown`）。逛街是 `MedievalTown` 場景。會戰時守方在鎮裡，攻方從城門進來。

村民在 `BuildVillagers`：八種人，顧攤、逛攤、聊天、掃地、提籃或扛袋，動作見 [ai.md](ai.md) 的居民。逛街時打了其中一個，全鎮會空手圍上來；玩家倒下後他們走回原位。單挑時圍觀的人不加入。強盜來襲見 [raids.md](raids.md)。

守衛在 `BuildGuards`。巡邏路線在 `MedievalTownLayout`（`FootRound`、`RidingRound`、`SouthernRound`）：巡邏的人在點和點之間走直線，不會自己繞路，所以搬房子或加障礙後要跑 `MedievalTownTests`，它會用 `NavGround` 檢查每一段和每個守衛走不走得到門。

塔和門樓的梯子見 [climbing.md](climbing.md)；門樓的梯子在牆內，靠哪一邊由 `GateSpec.LadderSide` 決定。坐騎限制見 [mounts.md](mounts.md)。天氣見 [weather.md](weather.md)。

貼圖：`Assets/_Project/Textures/MedievalTown/ATTRIBUTION.md`。村民模型：`Models/Characters/Townsfolk/ATTRIBUTION.md`。牲畜模型：`Models/Livestock/ATTRIBUTION.md`。

編輯器：`MedievalTownBuilder`，村民由 `TownsfolkBuilder` 做。測試：`MedievalTownTests`。
