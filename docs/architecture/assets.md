# 資產與授權

Repo 是公開的：放進來的檔案等於再散布。匯入前先查授權，流程見 skill `import-glb-assets`。Unity 吃 FBX／OBJ + PNG，不直接用 GLB。

每個來源資料夾應有 `ATTRIBUTION.md`。改模型或動畫時一起改那份紀錄。

## 角色

- 士兵：`Models/Characters/Soldiers/`，來自 SagaBurst（Meshy）。部分 CC BY 4.0，其餘作者提供。見該資料夾 `ATTRIBUTION.md`。
- 城鎮和堡壘的居民：`Models/Characters/Townsfolk/`，十五種，用 `scripts/townsfolk/` 做，身體和頭改自下一行和士兵的模型。手上的工具：`Models/Props/TownTools/`，自製。
- 競技場的村民：`Models/Characters/Villagers/`，Leonardo Carvalho，CC BY 4.0。
- 動畫：KayKit Character Animations（Kay Lousberg，CC0），`Animations/KayKit/License.txt`。大斧／長劍全身揮砍：`Animations/Meshy/ATTRIBUTION.md`。

## 武器與盾

`Models/Weapons/` 底下各武器、各盾一份 `ATTRIBUTION.md`。單手劍與聖騎士盾經 SagaBurst 取用（Efarys，分別為 CC BY-SA 4.0 與 CC BY 4.0）。長劍來自 DJMaesen（CC BY 4.0）。羅馬短劍和鞘、重型戰弓是自製，由 `scripts/gen-*.py` 算出來。其餘多為作者提供給 SagaBurst 的 Meshy 模型。

## 坐騎、雕像、場景

- 坐騎：`Models/Mounts/ATTRIBUTION.md`。貓科和柯基的步態取自 Animal Animator 的西伯利亞虎動畫（CC BY 4.0）。
- 牲畜：`Models/Livestock/ATTRIBUTION.md`（牛：Rukh3D，羊：kenchoo，皆為 CC BY 4.0）。
- 競技場雕像：`Models/Statues/ATTRIBUTION.md`（改自 SagaBurst 羅馬角色）。
- 貼圖：Poly Haven CC0，見 `Textures/Colosseum/`、`Sky/`、`Field/`、`MedievalTown/`、`VikingTown/` 的 `ATTRIBUTION.md`。
- 音效：OpenGameArt CC0，以及程式合成的弓、蹄、掌、天氣聲。見 `Audio/ATTRIBUTION.md`。

付費或 Asset Store 資產在公開 repo 裡不能提交。有疑問先問再匯入。
