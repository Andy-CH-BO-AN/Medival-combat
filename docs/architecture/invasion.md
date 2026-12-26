# 日耳曼人入侵羅馬城

元老的任務「日耳曼人來了」（`JobKind.Invasion`）。玩家選一個守點，300 名騎兵從五條路衝進城，倒一個補一個，沒有終點，比的是撐多久。計畫在 issue #147。

場景用競技場的 `Duel_Colosseum`，不用另外建：`Invasion.Prepare(plan)` 之後載入它，競技場醒來時就把城外的路打開（`Colosseum.OpensRoadsIn`），`Invasion` 取代單挑。街上沒有路人，也沒有 `RomanMob`。

## 誰負責什麼

| 檔案 | 內容 |
| --- | --- |
| `Invasion` | 一場的流程：蓋城和排隊（黑畫面）→ 號角 45 秒 → 衝鋒 → 玩家倒下就結束，時間停在那一刻 |
| `InvasionPlan` | 一場的設定：守點、玩家的裝備、人數、難度 |
| `Post` `Posts` | 十個守點，位置從 `RomanCityLayout` 算。`Id` 之後會寫進存檔，不能改 |
| `Horde` | 騎兵：十人一隊排在城外，同時衝，各隊去不同的地方；補人；收走多的空馬 |
| `Germans` | 騎兵的樣子和武器 |
| `InvasionHud` | 打的時候沒有字，按住 Tab 看時間 |

選守點那兩頁在 `Giver`，錢和結算在 `JobRun`、`Payslip`。

## 騎兵怎麼走

- 玩家守點那個方向的門來三分之一，其他四座門平分。同一條路上每隔一隊直接去玩家的守點，其他隊隨機去神廟、會堂、浴場、廣場或沙地，待 8 秒沒事做就換地方。
- 每隊是一個 `Squad`：`Waits` 是目的地，`Gallops` 是全速跑。看到敵人就各自去打，跟會戰一樣。
- 一條路上少了 6 人，或少人超過 12 秒，就從那條路的盡頭補上來。玩家站在那附近時改從別條路。
- 屋子裡騎不進去（`RidingLimits`）。

## 量效能

開打後按 F3（Mac 上是 Fn+F3），F4 切換省效能，跟會戰同一個工具，寫進同一個 `frame-times.csv`，場地那欄是 `Invasion`。

測試：`InvasionTests`；城外的路在 `ColosseumTests`。
