# Medival-combat

第一人稱中古冷兵器戰鬥遊戲（Unity 6）。

- 單手／雙手兵器、兵器格擋、舉盾與盾擊、空手
- 頭／軀幹／四肢部位判定（爆頭即死）
- 火花、血、塵土粒子；方向踉蹌、重擊倒地、依受力方向的死亡 ragdoll
- 第一人稱弓箭、騎馬
- NPC 讀取玩家動作做攻防反應，先從 1 vs 1 開始

設計調查與里程碑：[docs/survey.md](docs/survey.md)

## 開發環境

- Unity 6（Apple Silicon）
- Git LFS：clone 後執行 `git lfs install`，模型、貼圖、音效走 LFS（見 `.gitattributes`）
