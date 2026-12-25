# 編輯器、建置與開發環境

## 環境

- Unity 6.7 LTS（6000.7.1f1），URP。用 Unity Hub 開 `medival_combat/`。
- clone 後 `git lfs install`。模型、貼圖、音效走 LFS（`.gitattributes`）。
- 提交資產要連 `.meta`。不要提交 `Library/`、`Temp/`、`Builds/`。

## 新的 git worktree

`Library/` 是 Unity 匯入資產後的快取，不進 git，所以新的 worktree 沒有它，第一次開啟、建置或測試會從頭匯入全部資產。先從主要的 worktree 複製一份，在新的 worktree 裡執行：

```bash
MAIN="$(git worktree list --porcelain | sed -n '1s/^worktree //p')/medival_combat"  # 第一個一定是主要的 worktree
HERE="$(git rev-parse --show-toplevel)/medival_combat"
if [ -d "$HERE/Library" ]; then echo "已經有 Library，不用複製"
elif lsof "$MAIN/Temp/UnityLockfile" >/dev/null 2>&1; then echo "主要 worktree 的 Unity 還開著，請使用者先關掉"
else cp -Rc "$MAIN/Library" "$HERE/Library"
fi
```

- `cp -Rc` 在 APFS 上只做 clone，很快，也幾乎不佔空間。複製到一半中斷的話，刪掉新 worktree 的 `Library/` 再跑一次。
- 只複製 `Library/`。`Temp/`（有編輯器的鎖定檔）、`Logs/`、`Builds/`、`UserSettings/` 都不用。
- 用複製，不要用 symlink：兩個 Unity 不能共用同一份 `Library/`。
- 兩邊有差的檔案，Unity 會自己重新匯入，所以分支不同也能用。Unity 版本不同時，可能還是要重新匯入很多。
- 兩個 worktree 要同時跑 `muted_unity.py` 時，各自加 `--work <資料夾>`。預設的工作資料夾是大家共用的，同時跑會互相蓋掉。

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

靜音跑測試，只跑跟改動相關的 suite：

```bash
python3 .ai/skills/fix-hand-animation/scripts/muted_unity.py test BowTests ShieldTests
```

哪個 suite 負責什麼、什麼時候才跑全部，見 `medival_combat/Assets/_Project/Tests/AGENTS.md`。
