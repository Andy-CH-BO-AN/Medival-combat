# 場景與流程

場景名稱在 `GameScenes`（`Scripts/Runtime/App/GameScenes.cs`）。建置順序由 `GameScenesBuilder` 寫進 Editor Build Settings，第一個是 `MainMenu`。

| 建置順序 | 場景 | 用途 |
| --- | --- | --- |
| 0 | `MainMenu` | 開場：人在競技場裡，走著選裝備 |
| 1 | `Duel_Colosseum` | 競技場單挑 |
| 2 | `Duel_Grassland` | 草地單挑 |
| 3 | `M0_Arena` | 舊的訓練場，測試用 |
| 4 | `AnimationStudio` | 動畫檢視室 |
| 5 | `Training_Grassland` | 草地練武場：靶場、馬廄、繩圈和教官 |
| 6 | `Duel_MedievalTown` | 中世紀城鎮單挑 |
| 7 | `MedievalTown` | 中世紀城鎮逛街 |
| 8 | `Duel_VikingTown` | 維京城鎮單挑 |
| 9 | `Explore_VikingTown` | 維京城鎮逛街 |
| 10 | `Duel_Fortress` | 堡壘單挑 |
| 11 | `Explore_Fortress` | 堡壘逛街 |

會戰不另開場景：進場前 `BattleMatch.Prepare`，載入既有的單挑或逛街場景，由會戰接管。

## 模式

- **單挑** `DuelMatch`：倒數 → 打到一方倒下 → 勝利／敗北。不重生。
- **會戰** `BattleMatch`：見 [battles.md](battles.md)。
- **訓練／逛街** `MenuLoadout`：把開場選好的角色、武器、盾、坐騎套到玩家身上。
- **開場** `ArenaLobby`：見 [lobby.md](lobby.md)。

玩家帶什麼進場一律問 `PlayerKit`，不要直接讀 `DuelSettings.Player…`，見 [career.md](career.md)。

選擇記在 `DuelSettings`、`Picks`、`BattleSettings`（`PlayerPrefs`）。測試結束要還原，見 Tests 的 `AGENTS.md`。

切場景走 `GameScenes.Load`（會 `GamePause.Reset`）。回開場用 `GameScenes.ToMainMenu`（眨眼過場 `Blink`）。

重建全部場景：編輯器選單 **Medieval Combat > Build All Scenes**，或在終端機跑 `scripts/build-macos.sh --scenes`（batchmode `GameScenesBuilder.BuildAll`，重建後接著打包）。細節見 [editor.md](editor.md)。
