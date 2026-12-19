# Medival-combat

第一人稱中古冷兵器戰鬥遊戲（Unity 6）。

- 單手／雙手兵器、兵器格擋、舉盾與盾擊、空手
- 頭／軀幹／四肢部位判定（爆頭即死）
- 火花、血、塵土粒子；方向踉蹌、重擊倒地、依受力方向的死亡 ragdoll
- 第一人稱弓箭、騎馬
- NPC 讀取玩家動作做攻防反應，先從 1 vs 1 開始

設計調查與里程碑：[docs/survey.md](docs/survey.md)

## 開發環境

- Unity 6.7 LTS（6000.7.1f1，Apple Silicon），URP
- Unity 專案位於 [`medival_combat/`](medival_combat)：用 Unity Hub「Add project from disk」開這個資料夾
- Git LFS：clone 後執行 `git lfs install`，模型、貼圖、音效走 LFS（見 `.gitattributes`）

## 怎麼玩（目前進度：M1）

開 `Assets/_Project/Scenes/M0_Arena.unity` 按 Play（或 Play Maximized）。場景可以用選單 **Medieval Combat > Build M0 Arena** 重新產生。

| 操作 | 按鍵 |
| --- | --- |
| 移動／衝刺／跳 | WASD／Shift／Space |
| 視角 | 滑鼠（`-`／`=` 調靈敏度） |
| 揮劍 | 左鍵；揮砍方向＝按下前一瞬間滑鼠甩動的方向（8 向，例如往下甩是劈砍，由右往左甩是橫斬），沒甩就沿用上一次的方向。準心旁的箭頭會顯示目前的方向 |
| 放開／鎖回滑鼠 | Esc／點一下畫面 |
| 全螢幕（建置版） | F11 或 Cmd+Enter |

木樁有頭、軀幹、手臂、腿四個部位：打頭一擊必殺，木樁會往刀勢的方向倒下，3 秒後站回來；打其他部位依部位扣血（軀幹 > 腿 > 手臂），刀速越快傷害越高。
