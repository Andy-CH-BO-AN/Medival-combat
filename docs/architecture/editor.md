# 編輯器、建置與開發環境

## 環境

- Unity 6.7 LTS（6000.7.1f1），URP。用 Unity Hub 開 `medival_combat/`。
- clone 後 `git lfs install`。模型、貼圖、音效走 LFS（`.gitattributes`）。
- 提交資產要連 `.meta`。不要提交 `Library/`、`Temp/`、`Builds/`。

## 新的 git worktree

`Library/` 是 Unity 匯入資產後的快取，不進 git，所以新的 worktree 沒有它：開編輯器或建置會從頭匯入全部資產，`muted_unity.py` 第一次建立測試副本時會直接失敗。先從主要的 worktree 複製一份，在新的 worktree 裡執行：

```bash
MAIN="$(git worktree list --porcelain | sed -n '1s/^worktree //p')/medival_combat"
HERE="$(git rev-parse --show-toplevel)/medival_combat"
PART="$HERE/Library.$$.tmp"
if [ -d "$HERE/Library" ]; then echo "已經有 Library，不用複製"
elif lsof "$MAIN/Temp/UnityLockfile" >/dev/null 2>&1; then echo "主要 worktree 的 Unity 還開著，請使用者先關掉"
else cp -Rc "$MAIN/Library" "$PART" && mv "$PART" "$HERE/Library"
fi
```

- `git worktree list` 的第一個一定是主要的 worktree。
- `cp -Rc` 在 APFS 上只做 clone，很快，也幾乎不佔空間。複製完整才改名，所以中斷不會留下半份 `Library/`，再跑一次就好；留下的 `Library.*.tmp` 可以刪。
- 編輯器開著時，`Library/` 可能正在寫入，所以先不複製。如果只是要跑測試，而且預設的工作資料夾已經有副本，就不用等：`muted_unity.py` 會沿用那些副本。
- 只複製 `Library/`。`Temp/`（有編輯器的鎖定檔）、`Logs/`、`Builds/`、`UserSettings/` 都不用。
- 用複製，不要用 symlink：兩個 Unity 不能共用同一份 `Library/`。
- 兩邊有差的檔案，Unity 會自己重新匯入，所以分支不同也能用。Unity 版本不同時，可能還是要重新匯入很多。
- worktree 的檔案可能帶有 macOS 的 `hidden` 標記（用 `ls -lO` 看），Unity 會當作沒有這些檔案。`scripts/build-macos.sh` 會自己清掉；直接開編輯器或跑測試前，在 repo 根目錄執行 `chflags -R nohidden medival_combat`。
- 兩個 worktree 要同時跑 `muted_unity.py` 時，各自加 `--copies 1 --work <repo 外的絕對路徑>`。預設的工作資料夾是大家共用的，同時跑會互相蓋掉；16 GB 的電腦總共最多開兩個 Unity。

## 選單（Medieval Combat）

| 選單 | 程式 |
| --- | --- |
| Build All Scenes | `GameScenesBuilder.BuildAll`（也會先跑坐騎等 builder） |
| Add New Weapons | `WeaponsBuilder.AddNew`：只建 `WeaponCatalog` 裡還沒有的武器和盾，加進清單（武器也加進玩家的 prefab），不重寫其他檔案 |
| Add New Soldiers | `SoldiersBuilder.AddNew`：只建 `Roster` 裡還沒有 prefab 的角色，加進名冊和四個戰鬥角色的外觀清單，不重寫其他檔案 |
| Add New Mounts | `MountsBuilder.AddNew`：只建 `MountRoster` 裡還沒有的坐騎，加在清單最後，不重寫其他檔案 |
| Capture Comparison Shots | `ComparisonShots`：五個固定視角 1600×900 PNG，存到 `medival_combat/Screenshots/<日期時間>/`（不進 git）。只在編輯模式。截圖用 SMAA，遊戲是 TAA；不含動態模糊和景深 |
| Lighting > Bake APV | `ApvBake`，見 [../apv.md](../apv.md) |

其他 builder：`M0ArenaBuilder`、`ColosseumBuilder`、`GrasslandBuilder`、`MedievalTownBuilder`、`VikingTownBuilder`、`FortressBuilder`、`TownsfolkBuilder`（居民和他們的工具，上面三個城鎮與堡壘的 builder 會呼叫）、`SoldiersBuilder`、`SoldierAnimationBuilder`、`WeaponsBuilder`、`MountsBuilder`、`LivestockBuilder`、`ImpactEffectsBuilder`、`SoundLibraryBuilder`。城鎮另有 `TownComparisonShots`。

場景設定寫在 builder 裡，不要只改 Inspector。

## Mac 建置

關掉 Unity 後在 repo 根目錄：

```bash
scripts/build-macos.sh --smoke
```

產出 `medival_combat/Builds/macOS/MedievalCombat.app`（不進 git）。`--smoke` 無畫面跑 8 秒，log 有錯就失敗。細節見 skill `build-macos-app`。

打包版用 IL2CPP（`ProjectSettings` 的 Standalone scripting backend），不用 Mono：人多時最花時間的是腳本，IL2CPP 跑得快很多。所以建置的電腦要裝 Unity 的「Mac Build Support (IL2CPP)」模組和 Apple 的 Command Line Tools，不用完整的 Xcode；缺了腳本會停下來說怎麼裝。編輯器裡還是 Mono，不裝也能玩和跑測試。要量效能，以打包版為準。IL2CPP 會去掉沒人用到的程式，用反射（reflection）找型別或方法的寫法可能在打包版裡找不到。

## 測試

靜音跑測試，只跑跟改動相關的 suite：

```bash
python3 .ai/skills/fix-hand-animation/scripts/muted_unity.py test BowTests ShieldTests
```

純規則（揮砍方向、傷害、受擊反應、視線、選單、平面圖）不用開 Unity，幾秒跑完：

```bash
dotnet test rules-tests
```

哪個 suite 負責什麼、什麼時候才跑全部，見 `medival_combat/Assets/_Project/Tests/AGENTS.md`。
