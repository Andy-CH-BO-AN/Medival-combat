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

### 建 Mac 版

先關掉 Unity 編輯器，然後在 repo 根目錄執行：

```bash
scripts/build-macos.sh --smoke
```

產出 `medival_combat/Builds/macOS/MedievalCombat.app`（不進 git），用 Finder 雙擊開啟。因為沒有簽章，第一次開可能要按右鍵 > 打開。`--smoke` 會在無畫面模式跑 8 秒，log 有錯誤或例外就判定失敗；不加就只建置。建置 log 在 `medival_combat/Logs/build-macos.log`。

## 怎麼玩（目前進度：M2a）

開 `Assets/_Project/Scenes/M0_Arena.unity` 按 Play（或 Play Maximized）。場景可以用選單 **Medieval Combat > Build M0 Arena** 重新產生。

| 操作 | 按鍵 |
| --- | --- |
| 移動／衝刺／跳 | WASD／Shift／Space |
| 視角 | 滑鼠（`-`／`=` 調靈敏度） |
| 揮劍 | 左鍵；揮砍方向＝按下前一瞬間滑鼠甩動的方向（8 向，例如往下甩是劈砍，由右往左甩是橫斬），沒甩就沿用上一次的方向。準心旁的箭頭會顯示目前的方向 |
| 格擋 | 按住右鍵：擋住準心前方約 60° 內來的攻擊，每擋一下扣耐力，耐力不夠就破防（僵直 1 秒） |
| Parry | 對方刀快砍到時才按右鍵（0.25 秒內）：不扣耐力，對方僵直，你的下一刀蓄力時間減半 |
| 佯攻 | 蓄力時按右鍵，把攻擊收回改成格擋（扣一點耐力） |
| 放開／鎖回滑鼠 | Esc／點一下畫面 |
| 全螢幕（建置版） | F11 或 Cmd+Enter |

木樁有頭、軀幹、手臂、腿四個部位：打頭一擊必殺，木樁會往刀勢的方向倒下，3 秒後站回來；打其他部位依部位扣血（軀幹 > 腿 > 手臂），刀速越快傷害越高。

出生點右前方穿紅衣的是**陪練木樁**：你靠近到一步半內，它會轉向你，每 1.4–2.6 秒隨機從 5 個方向砍一刀（不會防守），用來練格擋和 parry。它也有頭部判定，你被砍頭一樣當場死亡，3 秒後在出生點重生。

兩把刀在半空相撞會彈開（互撞），刀砍到牆或地面也會彈開。命中時會短暫定格（hit stop）並震動鏡頭，依材質噴出血、草屑、木屑、火花或塵土。左下角是血量和耐力條。
