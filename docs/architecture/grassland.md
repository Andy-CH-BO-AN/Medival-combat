# 草地

`Grassland` 依 `GrasslandLayout` 在載入時產生 400 × 400 m 地形（含碰撞）、草、樹、灌木，以及擋在林丘前面的隱形牆。箭可以飛過隱形牆。

草、樹、灌木各有三級 LOD，切換時淡入淡出。近處是草葉，中距離簡化，遠處交叉面片，再遠融進地面顏色。

單挑雙方起點相距 60 m；會戰相距 100 m。騎馬訓練場 `Training_Grassland` 也用這片地形，上面放木樁和假人。

葉子、草叢、樹皮貼圖由 `scripts/gen-field-textures.py` 畫出。來源見 `Assets/_Project/Textures/Field/ATTRIBUTION.md`。

編輯器：`GrasslandBuilder`。測試：`GrasslandTests`。
