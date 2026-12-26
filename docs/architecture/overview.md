# 總覽

Unity 專案在 `medival_combat/`。遊戲程式在 `Assets/_Project/`。

## 資料夾

| 路徑 | 內容 |
| --- | --- |
| `Scripts/Runtime/` | 執行期 C#，依系統分子資料夾 |
| `Scripts/Editor/` | 建場景、建角色／武器／坐騎、截圖、APV |
| `Data/` | `WeaponCatalog`、`SoldierRoster`、`MountRoster` 和各武器／盾／坐騎的 ScriptableObject |
| `Scenes/` | 建置用場景；多數幾何在載入時由元件產生，不存網格 |
| `Models/`、`Textures/`、`Audio/`、`Animations/` | 資產；各資料夾常有 `ATTRIBUTION.md` |
| `Tests/PlayMode/` | 全部測試（含純規則） |
| `Prefabs/`、`Resources/`、`Materials/`、`Shaders/` | 預製、執行期材質、著色器 |

Repo 根目錄：`scripts/` 建 Mac 版和產生貼圖／音效；`.ai/` 是 AI 共用設定。

## 命名空間

`MedievalCombat.` 後面接資料夾名：`Combat`、`Characters`、`AI`、`Mounts`、`Battles`、`Arena`、`Lobby`、`Modes`、`Career`、`Jobs`、`App`、`Feedback`、`UI`、`Environment`、`Climbing`、`EditorTools`。

## 一場戰鬥怎麼接起來

玩家和 NPC 共用同一套戰鬥：

- 移動：`FirstPersonMotor`（`SetMoveInput` / `AddLook` / `RequestJump`）
- 出手：`MeleeCombatant`（`TryStartAttack`、`TryStartThrust`、`TryStartBlock`、`EndBlock`）
- 玩家：`PlayerInputReader` → `PlayerCombatInput` 呼叫上面那些
- NPC：`DuelistBrain` 呼叫同一組，所以蓄力、耐力、格擋角、parry 窗都一樣

身體是底下的關節人偶 `Mannequin`（判定、ragdoll），外面套 `SoldierBody`（模型、動畫、手 IK）。

## 執行順序（數字小的先跑）

- `PlayerInputReader` −100
- `ArenaLobby` −95
- `PlayerCombatInput` −90
- `BattleMatch` −30
- `MountMotor` 之後才是 `Mount`（25）、`Rider`（30）
- `MeleeCombatant` 100 擺武器
- `Mannequin` 110 擺骨頭
- `SoldierBody` 120 套模型、握手
- `Wounds` 210

改姿勢或判定時不要打亂這個順序。

## 資料從哪來

武器、盾、坐騎、角色外觀都是資產，選單和戰鬥讀同一份 catalog／roster。改平衡先改 `Data/` 裡的資產，不要把數字抄進測試。

相關：[scenes.md](scenes.md)、[combat.md](combat.md)、[editor.md](editor.md)。
