# 傭兵

`Scripts/Runtime/Career/`。玩家用自己的角色和裝備接任務賺錢。**目前只有地基**：存檔、擁有的東西、進場時從哪裡讀裝備。遊戲裡還沒有地方會用到，`PlayerCareer.OnDuty` 永遠是 `false`。

## 兩套規則

| | 競技場 | 任務中 |
| --- | --- | --- |
| `PlayerCareer.OnDuty` | `false` | `true` |
| 裝備從哪來 | `DuelSettings`，全部免費 | `PlayerCareer`，只有買過的 |
| 滾輪換武器 | 場景給的全部武器 | 身上帶的兩把 |

- `PlayerKit`（`Modes/`）決定用哪一邊。`DuelMatch`、`MenuLoadout` 都問它；會戰的裝備在 `BattlePlan.Player`，由準備計畫的人用 `PlayerKit.Pick` 填，上場時用 `PlayerKit.Arm`。
- `ArenaLobby` 一開始就把 `OnDuty` 設回 `false`，所以從競技場出去的每一場都是競技場的規則。
- 兩邊的選擇分開存，互不影響。

## 擁有和攜帶

`PlayerCareer`：`Earn` 賺錢、`TryBuy` 買、`Owns` 有沒有、`TryTake` 換上（只能用有的）、`Pick` 現在帶什麼。每次改變都馬上存檔。角色的盔甲和能力值跟著角色走，見 [hits.md](hits.md)。

## 存檔

`CareerFile` 存成 `persistentDataPath/career.json`，內容是 `CareerData`。

- **用資產的名字記東西**，例如 `W_ArmingSword`、`Soldier_NordicWarrior`，不用清單裡的編號，所以清單可以重排。武器、盾、坐騎 prefab、士兵 prefab **不能改名**，改了玩家就會失去那樣東西。
- 同一把矛的兩種握法是同一樣東西：買賣用 `WeaponCatalog.ItemId`，記得怎麼握用 `Id`。
- 先寫到 `.new` 再換掉舊檔，前一份留成 `.bak`。讀不出來的檔案移到 `.unreadable`，改用備份。
- 加新欄位不用動 `CareerData.Latest`，舊檔讀進來就是預設值。改變舊欄位的意思時才加一，並在 `CareerFile` 轉換。

測試：`CareerTests`。
