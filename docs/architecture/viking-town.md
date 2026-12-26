# 維京城鎮

`VikingTown`（`.Ground` `.Houses` `.Harbour` `.Props` `.Work` `.Woods`）依 `Town/TownLayout` 產生雪地港鎮：大會堂、房屋、市集、鐵匠鋪、木柵與瞭望塔、長船和漁船、雪杉林。網格工具在 `TownMesh`。

單挑在市集的繩圈裡（`Duel_VikingTown`）。有人騎馬時不圍繩圈。逛街是 `Explore_VikingTown`：可以走進會堂、上碼頭、走到城門外。

村民與守衛：`TownFolk`、`Villager`。逛街時打了其中一個，走到哪，30 公尺內的人都會圍上來，人數沒有上限，規則見 [ai.md](ai.md) 的「記仇」；村民空手，守衛拿自己的武器和盾。玩家倒下後散去。單挑時圍觀者不加入。強盜來襲見 [raids.md](raids.md)。

居民有七種，穿皮草、披風和長褲。做事的地方在 `VikingTown.Work`（`Workplaces`：劈柴、補網、曬魚、烤火、打鐵），`TownFolk` 照著放人；其他人顧攤、聊天，或提著東西走路。攝影機 14 公尺內的人看得到呼出的白氣，全鎮共用一個粒子系統（`Breath`）。動作見 [ai.md](ai.md) 的居民。

晚上火盆和爐火會亮；下雪時會堂裡不飄雪。塔見 [climbing.md](climbing.md)。

貼圖：`Assets/_Project/Textures/VikingTown/ATTRIBUTION.md`。雲杉枝葉：`scripts/gen-spruce-branch.py`。

居民模型：`Models/Characters/Townsfolk/ATTRIBUTION.md`。

編輯器：`VikingTownBuilder`，居民由 `TownsfolkBuilder` 做。測試：`VikingTownTests`。

## 強盜營地

在西北邊的山裡，離城門 200 公尺以上，小溪結冰。`VikingTown.Camp` 給它維京的材質、布的兩面和雪，`Northern` 讓頭子住交叉木板的尖頂大帳、到處鋪毛皮；配置跟中古城鎮共用，見 [medieval-town.md](medieval-town.md) 的「強盜營地」。`BuildWoods` 和 `BuildRocks` 會避開營地，但**照樣抽掉那些亂數**，其他樹才不會移位。
