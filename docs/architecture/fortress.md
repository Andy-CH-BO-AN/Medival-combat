# 中古堡壘

`Fortress`（`.Land` `.Walls` `.Towers` `.Yard` `.Keep` `.Barracks` `.Furniture` `.Garrison`）依 `FortressLayout` 產生森林裡的石造堡壘：壕溝、尖木樁、木橋、城牆走道、瞭望塔、中庭、可進入的城堡（兩層加屋頂）和兵營。造牆、屋頂、樹木走 `MedievalPlace`，和中世紀城鎮共用。

逛街從正門木橋開始（`Explore_Fortress`）。單挑在中庭（`Duel_Fortress`）。會戰時守在裡面，攻方從壕溝外經木橋走正門和東門；原本的守衛和僕役不在場。

馬廄和圍場裡有無主的馬，走近長按 E 可騎。塔從城牆走道的門進去，旋梯上到頂。室內不進雨雪。

貼圖與中世紀城鎮共用。雲杉：`scripts/gen-spruce-branch.py --bare`。

編輯器：`FortressBuilder`。測試：`FortressTests`。
