# 草地

`Grassland` 依 `GrasslandLayout` 在載入時產生 400 × 400 m 地形（含碰撞）、草、樹、灌木，以及擋在林丘前面的隱形牆。箭可以飛過隱形牆。

草、樹、灌木各有三級 LOD，切換時淡入淡出。近處是草葉，中距離簡化，遠處交叉面片，再遠融進地面顏色。

單挑雙方起點相距 60 m；會戰相距 100 m。練武場 `Training_Grassland` 也用這片地形，中間壓平、踩成泥土（`TrainingLayout.Flatten`、`Worn`）。

## 練武場

| 程式 | 用途 |
| --- | --- |
| `TrainingLayout` | 靶場、架子、馬廄、繩圈、教官和騎馬路線的位置 |
| `TrainingGround`（`MedievalPlace`） | 柵欄、石碑、步數石、馬廄、繩圈、帳篷，用中世紀城鎮的材質；遊玩時替木樁換上稻草人和圓靶的外觀，碰撞不變 |
| `TrainingLessons` | 五種練習的進度和教官說的話；依玩家手上的武器和坐騎決定下一句 |
| `DrillMaster` | 示範的教官：砍木樁、射靶、騎槍衝鋒、馬上射箭；玩家擋路就停 |
| `TrainingDuel`、`TrainingInstructor` | 繩圈單挑 |

場上不放文字。要教什麼，讓教官做給玩家看，再說一句帶按鍵的話。

葉子、草叢、樹皮貼圖由 `scripts/gen-field-textures.py` 畫出。來源見 `Assets/_Project/Textures/Field/ATTRIBUTION.md`。

編輯器：`GrasslandBuilder`；練武場是 `GameScenesBuilder.BuildFieldTraining`（選單 **Medieval Combat > Build Field Training Scene**）。測試：`GrasslandTests`，練武場在 `MountTests`。
