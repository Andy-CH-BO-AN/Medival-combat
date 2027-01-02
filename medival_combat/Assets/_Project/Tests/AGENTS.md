# 測試規範

新增、修改、刪除或 review 這個資料夾裡的測試前先讀。專案共用規則在 repo 根目錄的 `AGENTS.md`。舊測試有不合的地方，改到那個測試時再順手改，不用一次改完。

目標：測試紅了，代表玩家會遇到的事壞了；跑起來要快到大家願意每次改完都跑。

## 1. 先決定要不要寫

- 先找誰負責這個行為（見第 7 節），在那個 suite 裡找有沒有測過，再決定要不要加。
- 修 bug：加一個修之前會紅、修之後會綠的測試。
- 新功能：0 到 2 個 case。0 個也可以。超過 2 個時，在 PR 說明每個各自保護什麼。
- 一條規則只在負責它的 suite 完整測一次。用到它的地方只測「有接上」。

**值得測**：命中、格擋、死亡和復活、控制權有沒有還給玩家、選擇有沒有記住並帶進對戰、AI 會不會卡住、低 fps 時攻擊會不會穿過目標、場景接線有沒有斷。

**不要新增**：

| 種類 | 例子 | 改成 |
| --- | --- | --- |
| 抄數值表 | 巨斧的 `cutDamage` 等於某個數字 | 測依賴它的行為：巨斧打中會擊倒 |
| 畫面和聲音好不好看 | 太陽角度、貼圖、霧、後處理 | 截圖用眼睛看，見 skill `unity-scene-realism` |
| 同一個流程每個變體各跑一次 | 九種坐騎、每把武器 | 只留會走到不同程式分支的，通常一到兩個 |
| 別的 suite 已經測過 | 兩個 AI 打完整場，只為了看會不會攻擊 | 釘住 profile，只測一個決定 |
| 開發工具的細節 | 動畫檢視室裡每個動作的細節 | 只測角色、裝備和動作都能載入、能播放 |

**手和手腕是例外**：握持、手腕這類動作問題用眼睛容易漏，照 skill `fix-hand-animation` 用全部角色檢查。武器只選有代表性的，所有角色並排同時測。玩家的第一人稱手也是，每把武器都要看。

## 2. 用最小的一種

由上往下選，能用上面的就不要用下面的：

1. **純規則**：`[Test]`，不等任何一幀。例：`CombatRulesTests`。能不開 Unity 就跑的，加進 `rules-tests/`（見下面）。
2. **空地上的一兩個戰士**：`[UnityTest]`，戰士用程式組出來。例：`MeleeDefenseTests`。
3. **真的 prefab**：要測 AI、骨架、ragdoll 或輸入時才用。例：`DuelistBrainTests`；騎乘用 `MountTestWorld`，它自己會開關 `TestClock`。
4. **載入場景**：只測場景接線和流程。每次載入都很貴，同一個場景能一次看完的接線放在同一個 case。很多 case 要用同一個大場景時，整個 suite 只載入一次，每個 case 重建自己會改到的部分，最後在 `[OneTimeTearDown]` 先關掉場景裡的物件再卸載，因為那裡不能等卸載完。例：`ArenaLobbyTests`、`MedievalTownTests`；把場景改到回不去的 case 自己標記，結束後才重新載入，排在 suite 最後，例：`VikingTownTests`、`ColosseumTests`。開場設定相同的 case 也合成一個，前半段改到的東西不能影響後半段，例：`InvasionTests`。

`[UnityTest]` 只在需要跨幀時用。全部測試都在 `PlayMode` 這個組件，純規則也放這裡。

### 純規則不用開 Unity

```bash
dotnet test rules-tests   # 幾秒跑完，要有 .NET SDK 8 以上
```

`rules-tests/RulesTests.csproj` 直接編譯遊戲和 `PlayMode/` 裡的同一份檔案，不是複本，所以同一個測試在 Unity 裡也會跑。改這些規則時先跑它，每個 PR 也會在 GitHub Actions 跑。

- 新的規則寫成不碰場景、`PlayerPrefs` 和 `Time` 的程式，自己一個檔，再把規則和測試的檔案都加進 csproj。類別裡有一部分要用 Unity 時，用 `partial` 拆成兩個檔，例：`MenuInput.cs` 和 `MenuInput.Devices.cs`。
- 列進去的測試檔只能有 `[Test]`。要生出物件的 case 放到別的 suite。
- `rules-tests/UnityMath.cs` 是照 Unity 文件寫的 `Vector3`、`Mathf` 等等，只有用得到的部分。缺什麼就補什麼，但不能確定跟 Unity 算出來一樣的不要補，例如 `Mathf.PerlinNoise`：用到它的規則只在 Unity 裡測。
- 它通過不代表 Unity 裡也通過。`MenuInput`、`HitReactionRules` 這些改完，發 PR 前還是要在 Unity 跑負責的 suite。

### 邏輯和 e2e 分開

第 1 到 3 種是小測試，測邏輯；第 4 種是 e2e，測接線。不要混在同一個 case，也不要拿 e2e 驗證邏輯。

- **邏輯**（挑目標、判斷、計算、什麼時候放棄）：拆出來，在空地上只放剛好夠的人和障礙物，幾秒內跑完。
- **e2e**：只測一定要有場景才看得到的事，例如誰站在哪裡、東西有沒有接上。邏輯的各種情況不在這裡重測。
- 邏輯埋在 AI 或場景裡、很難單獨測時，先想怎麼用小場面重現，不要直接拿現成的場景測試來驗。
- e2e 要多檢查一件事時，先接在已經會等到那個時間點的 case 後面，不要為它再載入一次場景。

例：弓手射不到最近的敵人，要改射更遠的。

| 做法 | 時間 | 結果 |
| --- | --- | --- |
| 載入堡壘打一場攻城，看有沒有人射箭 | 約 30 到 50 秒 | 通過了也看不出是不是挑對人 |
| `SquadTests`：一個弓手、一面牆、牆後十個敵人、遠處一個射得到的 | 0.2 秒 | 抓到「找到遠的目標後又丟掉，永遠射不出去」 |

## 3. 時間

- 需要等遊戲時間的 suite，`SetUp` 呼叫 `TestClock.Fast()`，`TearDown` 呼叫 `TestClock.Restore()`。每一幀固定是遊戲裡的 1/60 秒，電腦算多快就跑多快。
- 測低 fps 用 `TestClock.Fast(15)`，不要用 `Application.targetFrameRate`。
- 不要為了快去改 `Time.timeScale` 或 `Time.fixedDeltaTime`，那會改變物理和戰鬥結果。
- 這些照真實時間走，`TestClock` 不會加速：`Time.unscaledTime`、`WaitForSecondsRealtime`、聲音播放。例如 `HitStop`、`CombatAudio`、`PlayerCombatInput` 的輸入緩衝和 `CombatHud`。只等真實時間時用 `WaitForSecondsRealtime`，等到剛好夠就好。如果結果取決於遊戲時間和真實時間誰先到，就不要用 `TestClock.Fast()`：改在 `SetUp` 設 `Application.targetFrameRate = 60`、`TearDown` 還原，並寫一行註解說明。例：`CombatAudioTests`。
- 等「事情發生」，不要等固定秒數。迴圈一定要有遊戲時間上限，超過就失敗，並說明在等什麼。遊戲暫停時 `Time.time` 不會走，上限改用 `Time.unscaledTime`：

```csharp
float end = Time.time + 1.5f;
while (_contacts.Count == 0)
{
    Assert.That(Time.time, Is.LessThan(end), "no contact happened");
    yield return null;
}
```

- 慢的過程看到開始有效就好，剩下的由測試補完。例：攻城槌撞到第二下，其餘的由測試直接打壞城門（`BattleTests`、`InvasionTests`）。
- 要證明「某件事沒有發生」時才等固定秒數，等到剛好夠就好。
- 新的 case 以 5 遊戲秒內為目標。超過 10 秒，在測試上註解為什麼需要這麼久。
- 多個角色或坐騎做同一件事時，隔開站好、同時測，不要輪流。訊息要寫出是哪一個失敗。

## 4. 每次結果都一樣

- 測試可以用任何順序跑，也可以單獨跑。
- `TearDown` 還原所有動過的東西，測試中途失敗也要還原：生出來的物件、`event` 訂閱、`TestClock`、`GamePause.Reset()`、載入的場景，以及任何會寫進 `PlayerPrefs` 的設定，例如 `DuelSettings`、`EffectSettings`、`WeatherSettings`、`SoundSettings`、`CueSettings`、`FirstTimeHints` 和 `PlayerInputReader` 的滑鼠靈敏度。
- 用到 `PlayerCareer` 的測試把 `PlayerCareer.Current` 換成暫存資料夾裡的檔案，`TearDown` 設回 `null`，並把 `OnDuty` 設回 `false`。不可以動到玩家自己的存檔。在城裡打人也會存技能，所以 `OwnCareerIsSafe` 讓整輪測試的「玩家自己的存檔」都改到暫存資料夾。
- 坐騎的設定由 `EverybodyOnFoot` 在開始前統一設成步行。要有坐騎的測試自己選，並在 `TearDown` 還原。
- 隨機要固定：`DuelistBrain.Seed` 給固定值，弓的晃動用 `SwayScale = 0f` 關掉。
- 用 `transform` 搬動碰撞體後，馬上要打射線的話先呼叫 `Physics.SyncTransforms()`。
- 時好時壞的測試要找出原因再修。不可以用重跑、`[Ignore]`、`[Retry]` 或放寬門檻蓋過去。（現有的 `Assert.Ignore` 只用在不是 editor、讀不到資產的時候。）

## 5. 斷言

- 測玩家或別的系統看得到的結果，不測內部怎麼做到。只重構、不改行為時，測試不應該變紅。
- 不要把資料檔裡的數字抄進測試，直接讀它，例如劍擋下劍之後，體力是 `b.Stamina.Max - b.BlockStaminaCost`。也不要把實作的算法重寫一遍當預期值，那樣兩邊會一起錯。
- 門檻留合理的空間，並寫出它代表什麼。剛好卡在邊緣的門檻，換一台電腦就會紅。
- 確認事情真的發生過。迴圈可能一次都沒進去、攻擊可能根本沒開始，所以先斷言 `TryStartAttack(...)` 是 `True`。
- 一個 case 一個行為，名稱寫出情境和結果，例如 `LetGoTooEarly_ShootsNothing_AndTheBowIsReadyAgain`。
- 新測試不要用反射讀私有成員。

## 6. 刪除和搬移

- 可以列為候選：第 1 節「不要新增」的種類、已經移除的功能、同一個失敗已經有別的測試會抓到。符合種類不代表一定要刪，留下來的可能是刻意留的。
- 使用者同意才刪。先把候選、理由和風險列給使用者，不要在別的工作裡順手刪。
- 刪之前讀過接手的那個測試，確認它真的會紅。不要只看名稱。
- PR 寫出刪掉後哪些錯不會被發現。最近才修好的 bug，它的測試不要為了省時間刪掉，除非使用者決定。
- 刪完一併清掉沒人用的 helper、欄位、參數和 `using`。

## 7. 誰負責什麼

新增 suite 時補一列。

| 行為 | suite |
| --- | --- |
| 揮砍方向、傷害倍率 | `CombatRulesTests`；血量、死亡和復活在 `MeleeAttackTests` |
| 命中部位、攻擊階段、收在鞘裡的武器要先拔 | `MeleeAttackTests` |
| 格擋、招架、拚刀、破防、擊中停頓 | `MeleeDefenseTests` |
| 盾牌（含一直舉著不放）、踢擊、弓、各種武器的特性 | `ShieldTests`、`UnarmedKickTests`、`BowTests`、`AxeTests`、`SpearTests`、`LongswordTests` |
| 武器和盾牌的模型與數值對得上 | `ArmoryTests` |
| 盔甲擋下多少、頭盔和露臉、重量、AI 看盔甲出手 | `ArmourTests` |
| 角色能力值：血量、力量、跑步的腳步 | `SoldierStatsTests` |
| 陣營（打不到自己人）、敵我光給誰什麼顏色、小隊找路、隔著房子也會找到敵人、聽令守住和停火、不站在別人頭上、擠成一團不會被壓到地下、窄路上互相錯身、圍攻不限人數 | `SquadTests` |
| 爬梯子、箭塔上的攻守、摔落受傷、弓手佔塔、小隊沿著路線爬上牆 | `LadderTests` |
| 陣形：龜甲陣擋箭、補位、散陣、被馬撞、斧頭在陣中揮砍；錐形陣衝鋒、集合、衝龜甲陣 | `FormationTests` |
| 會戰：編隊、從整隊到分出勝負、倒下後旁觀、敵我光和鐵血模式；攻城：器械、城門、雲梯、平民 | `BattleTests`；選單那一頁在 `ArenaLobbyTests` |
| 日耳曼人入侵羅馬城：城門和雲梯、進城、計時、守軍和你的小隊、放棄、元老 | `InvasionTests`；城外的路和開放的鄉間在 `ColosseumTests` |
| 切磋和拳賽：面對面開打，倒下的人只是出局，打完都站起來 | `FriendlyBoutTests` |
| 從廣場出發到城外的任務：比賽的檢查點都到得了、路上沒有路人、其他人會跑、名次和獎金 | `VentureTests` |
| 比賽時封起來的路：士兵站哪裡、哪裡不能有人 | `RaceLaneTests` |
| 帶騎兵掃蕩：城外的小隊、逃去報信、全倒下就贏 | `SweepTests` |
| 護送商隊：貨車走的路線、有人擋路就停、搶走的貨打倒小偷就拿得回來、到了才付錢 | `CartWayTests`（路線）、`EscortTests` |
| 弓箭：對決越過繩子算輸、打倒一個換下一個；比靶的分數和名次 | `BowDuelTests`、`ButtsTests` |
| 騎槍比武：誰得幾分、第二次刺到馬就輸、沒人受傷 | `JoustTests` |
| 羅馬掃蕩斥候：三種騎兵、自己出城列陣、到營地前集合才衝、全打倒後要回到城門才算贏 | `MarchTests` |
| 羅馬騎兵出征：競技場裡誓師、四列出城列陣、到敵軍面前集合才衝、全打倒後要回城才算贏 | `CampaignTests` |
| 大亂鬥：每個人都是每個人的敵人，站到最後才贏 | `FreeForAllTests` |
| 雇來的同伴參加守城：在玩家那一隊，每個人都記到 | `HiredInSiegeTests` |
| 進城的步兵跟著一個人跑：什麼時候全隊開打、互相幫忙、換人帶頭、窄門和樓梯 | `PackTests` |
| 小鎮居民記仇：打了一個，走到哪 30 公尺內都加入 | `MedievalTownTests` |
| 強盜來襲：敲鐘、守軍就位、打完恢復原狀 | `TownRaidTests` |
| 踉蹌、擊倒、死亡、ragdoll、起身 | `HitReactionTests`；哪一種反應、往哪推的規則在 `HitReactionRulesTests` |
| 步行 AI 的每個決定 | `DuelistBrainTests`；弓手和面對弓手在 `BowTests`，閃避騎兵在 `CavalryBrainTests` |
| 騎乘的移動、戰鬥、長槍、AI、腳步聲；草地練武場（`MountTests`） | `MountTests`、`MountedCombatTests`、`LanceTests`、`CavalryBrainTests`、`MountFeedbackTests` |
| 玩家移動、輸入（含爬梯子的按鍵）、第一人稱身體 | `FirstPersonMotorTests`、`PlayerCombatInputTests`、`FirstPersonBodyTests` |
| 士兵的骨架、動畫、動作 | `SoldierBodyTests`、`SoldierAnimationTests`、`SoldierMotionTests` |
| 聲音、沙地痕跡、身上的傷口和疲態 | `CombatAudioTests`、`SandMarksTests`、`WoundsTests` |
| 對戰流程、對戰設定和戰鬥提示的記憶、暫停 | `DuelModeTests` |
| 傭兵：練滿後的血量、存檔、擁有和攜帶的東西、不影響競技場的選擇；報酬、任務和商店的資料；問路的腳印會繞過牆；強盜營地的位置和坡度；拳賽的賭注；雇來的人倒下就沒了 | `CareerTests`、`JobTests` |
| 開場的競技場、第一次的提示、視線選取、清單；打了羅馬城的路人、從沙地問路到元老（`ArenaLobbyTests`） | `ArenaLobbyTests`、`GazeTests`、`MenuListTests` |
| 食物和酒的效果、喝醉；背包放到地上、吃喝、被打中斷 | `NourishmentTests`、`BackpackTests` |
| 各場地的配置和接線、天氣 | `LayoutTests`（競技場和中世紀小鎮的平面圖）、`ArenaSmokeTests`、`ColosseumTests`、`GrasslandTests`、`MedievalTownTests`、`VikingTownTests`、`FortressTests`、`WeatherTests` |
| 程式產生的網格、動畫檢視室 | `MeshBuilderTests`、`AnimationStudioTests` |

## 8. 跑測試和回報

```bash
M=.ai/skills/fix-hand-animation/scripts/muted_unity.py
python3 $M test BowTests ShieldTests   # 平常：只跑相關的 suite
python3 $M test SquadTests.AnArcherAtHisPost_WhoCannotHitTheNearest_ShootsAtOneFurtherOff  # 邊改邊跑：只跑這一個
python3 $M test                        # 全部：只在下面說的兩種情況
```

- 在本機只跑相關的 suite，發 PR 前也一樣：新增或改到的測試，加上第 7 節裡負責這次改動的 suite。`docs/architecture/` 的子檔也有寫各系統的測試。只改文件就不用跑。
- 邊改邊跑時，只跑剛改的邏輯的小測試，用 `Suite.測試名稱` 指定。載入場景的 suite 等邏輯通過後再跑，不要每改一次就跑一輪。
- 只有兩種情況跑全部：使用者要求，或改到很多系統共用的程式，用第 7 節縮不出範圍。
- 新的 git worktree 先複製 `Library/` 再跑，見 `docs/architecture/editor.md` 的「新的 git worktree」。
- 跑完會列出最慢的 15 個。新加的 case 如果在裡面，先縮小它。
- PR 的 Validation 寫跑了哪些 suite、通過幾個、總共幾個、花多少秒。沒有在 Unity 跑過就直接寫沒跑過，不可以用型別檢查代替。

## 9. 機器會檢查的

`python3 scripts/lint-tests.py` 不用開 Unity，一秒內跑完。`muted_unity.py test` 會先跑它，有問題就不開 Unity；每個 PR 也會在 GitHub Actions 跑。它擋：

- 跳過或重跑測試（`[Ignore]`、`[Retry]`、`[Explicit]`）、反射、改 `fixedDeltaTime`、把 `timeScale` 設成 1 以外。
- 留下 `Debug.Log`。真的需要時，在同一行寫 `// lint-ok: 理由`。
- `WaitForSeconds` 直接寫 2 秒以上，而且同一行沒有註解說明為什麼。
- suite 不在第 7 節的表裡，或表裡的 suite 已經不存在。
- suite 載入場景的次數變多。現在的次數記在腳本的 `LOADS`，只能往下改；不在裡面的 suite 最多一次。整個 suite 共用的那一次不算。

不要為了通過而調高 `LOADS`，除非使用者同意。該不該寫這個測試、邏輯有沒有混進 e2e，它看不出來，還是要照下面問。

## Review 時問

1. 遊戲怎麼壞掉，這個測試才會紅？說不出來就不要加。
2. 只重構，它會紅嗎？只調平衡，它會紅嗎？會的話就改寫。
3. 別的 suite 是不是已經會抓到同一個錯？
4. 邏輯有沒有混進 e2e？能不能用更小的一種？能不能少載入一次場景？
5. 它在等真實時間嗎？
6. 中途失敗時，東西都還原了嗎？
