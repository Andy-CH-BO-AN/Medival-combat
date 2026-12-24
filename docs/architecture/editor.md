# 編輯器、建置與開發環境

## 環境

- Unity 6.7 LTS（6000.7.1f1），URP。用 Unity Hub 開 `medival_combat/`。
- clone 後 `git lfs install`。模型、貼圖、音效走 LFS（`.gitattributes`）。
- 提交資產要連 `.meta`。不要提交 `Library/`、`Temp/`、`Builds/`。

## 選單（Medieval Combat）

| 選單 | 程式 |
| --- | --- |
| Build All Scenes | `GameScenesBuilder.BuildAll`（也會先跑坐騎等 builder） |
| Capture Comparison Shots | `ComparisonShots`：五個固定視角 1600×900 PNG，存到 `medival_combat/Screenshots/<日期時間>/`（不進 git）。只在編輯模式。截圖用 SMAA，遊戲是 TAA；不含動態模糊和景深 |
| Lighting > Bake APV | `ApvBake`，見 [../apv.md](../apv.md) |

其他 builder：`M0ArenaBuilder`、`ColosseumBuilder`、`GrasslandBuilder`、`MedievalTownBuilder`、`VikingTownBuilder`、`FortressBuilder`、`SoldiersBuilder`、`SoldierAnimationBuilder`、`WeaponsBuilder`、`MountsBuilder`、`LivestockBuilder`、`ImpactEffectsBuilder`、`SoundLibraryBuilder`。城鎮另有 `TownComparisonShots`。

場景設定寫在 builder 裡，不要只改 Inspector。

## Mac 建置

關掉 Unity 後在 repo 根目錄：

```bash
scripts/build-macos.sh --smoke
```

產出 `medival_combat/Builds/macOS/MedievalCombat.app`（不進 git）。`--smoke` 無畫面跑 8 秒，log 有錯就失敗。細節見 skill `build-macos-app`。

## 測試

靜音跑測試：

```bash
python3 .ai/skills/fix-hand-animation/scripts/muted_unity.py test
```

規範見 `medival_combat/Assets/_Project/Tests/AGENTS.md`。
