# 維京城鎮

`VikingTown`（`.Ground` `.Houses` `.Harbour` `.Props` `.Woods`）依 `Town/TownLayout` 產生雪地港鎮：大會堂、房屋、市集、鐵匠鋪、木柵與瞭望塔、長船和漁船、雪杉林。網格工具在 `TownMesh`。

單挑在市集的繩圈裡（`Duel_VikingTown`）。有人騎馬時不圍繩圈。逛街是 `Explore_VikingTown`：可以走進會堂、上碼頭、走到城門外。

村民與守衛：`TownFolk`、`Villager`。逛街時打人，附近的人會圍上來，人數沒有上限；村民空手，守衛拿自己的武器和盾。玩家倒下後散去。單挑時圍觀者不加入。強盜來襲見 [raids.md](raids.md)。

晚上火盆和爐火會亮；下雪時會堂裡不飄雪。塔見 [climbing.md](climbing.md)。

貼圖：`Assets/_Project/Textures/VikingTown/ATTRIBUTION.md`。雲杉枝葉：`scripts/gen-spruce-branch.py`。

編輯器：`VikingTownBuilder`。測試：`VikingTownTests`。
