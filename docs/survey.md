# 中古第一人稱冷兵器戰鬥：業界 Survey

> 日期：2026-12-19　｜　範圍：需求 1–10 的業界做法、引擎選擇、可用的 Claude Code skill/MCP、MVP 里程碑

---

## 0. TL;DR

| 需求 | 業界主流做法 | 代表作 |
|---|---|---|
| 滑鼠揮砍 | 用滑鼠方向選攻擊方向，攻擊動作由動畫驅動，再加上「拖曳（drag）」修正。純物理驅動要到 Half Sword 這類遊戲才有 | Bannerlord、Mordhau、Chivalry 2 |
| 兵器格擋 | 攻擊分「蓄力 → 出手 → 收招」三段；格擋要嘛比方向（Bannerlord、For Honor），要嘛比時機（Mordhau parry、KCD 完美格擋） | 同上、KCD |
| 盾 | 盾本身就是大型碰撞體，順著鏡頭方向擋；盾擊打斷對手蓄力、造成踉蹌 | Bannerlord、Mordhau |
| 空手 | 拳頭當成「極短武器」，打擊判定掛在手骨上；另加踢擊破防 | Mordhau |
| 部位判定 | 每根骨頭一個 capsule，和 ragdoll 共用碰撞體；武器刃上排一列 swept sphere，逐格（加 substep）掃描 | 幾乎所有作品 |
| 打擊感 | hit stop、鏡頭震動、依材質產生粒子（金屬→火花、肉→血、地面→塵土）、分層受擊反應、active ragdoll | B&S、Saints & Sinners |
| 弓 | 按住拉弓、放開射出；箭是有重力和阻力的拋射物，命中後黏在被打中的骨頭上 | KCD、Bannerlord |
| NPC | 和玩家共用同一個戰鬥元件；讀取玩家狀態 → 加上反應延遲和失誤率 → 用 Utility AI 或行為樹決策 | Bannerlord、For Honor |
| 騎馬 | 馬是獨立的移動控制器（有慣性和轉彎半徑），騎手接在鞍座 socket 上；傷害用相對速度加成；有平舉騎槍 | Bannerlord |

**引擎建議：Unity 6**（理由在 §3）。Unreal 是這類型遊戲的業界標準，但對「Claude 主寫 + Mac M1 Pro」這個組合比較不友善。

---

## 1. 逐項業界做法

### 1.1 單手／雙手武器 × 滑鼠操作

兩派做法：

1. **方向式、動畫驅動**（Bannerlord、Mordhau、Chivalry 2）
   - 按左鍵時讀滑鼠移動方向，決定攻擊方向（4 到 8 向）。Bannerlord 是按住左鍵往揮砍方向拖。
   - Chivalry 2 的設計師把 **drag** 視為核心：揮砍過程中轉動鏡頭，可以加速或延遲武器命中的時機，這是它和「罐頭動畫系統」的分界。
   - Mordhau 在方向攻擊上再疊 **feint**（蓄力時取消）和 **morph**（蓄力時換招）。
2. **物理驅動**（Half Sword、Exanima、VR 的 Blade & Sorcery）
   - 滑鼠映射到手的 IK 目標，武器是剛體，用關節推動。打起來很有機，但很難操作，AI 也很難寫。

**建議做混合式**：動畫驅動的 8 向攻擊（2D blend 或各方向一組動畫）＋程序式 IK 微調＋drag 修正。
- 單手：右手握武器，左手可以拿盾或空著。
- 雙手：換一套動畫，左手用 IK 抓住武器上的 `grip_secondary` socket。
- 武器全部資料化（ScriptableObject 或 JSON）：長度、重量、蓄力／出手／收招的時間、耐力消耗、傷害類型（cut／blunt／pierce）、刃上的取樣點。

### 1.2 用兵器格擋

- **攻擊三段式狀態機**：`Windup → Release（只有這段會判定命中）→ Recovery`。這是所有格擋規則的基礎。
- **格擋規則**（擇一或混用）：
  - 方向格擋：擋的方向要和攻擊方向一致（Bannerlord、For Honor 的三向 guard）。
  - 時機格擋（parry）：按下後約 0.2–0.3 秒內有效。成功會給攻擊方 stun，並開放 riposte 視窗（Mordhau）。
  - 完美格擋 → 反擊：在極短的時間窗內格擋會自動反擊（KCD 的 master strike）。
- **兵器互撞（clash）**：雙方武器的判定掃描打到對方的刃，就彈開。Chivalry 2 把這當成一個功能在宣傳。
- 格擋會扣耐力，耐力歸零就破防。
- **實際做法（重量級差與穿防）**：
  - 業界對重武器／長槍打單手劍有三派：Mordhau／Chivalry 2 靠耐力經濟與反擊（Counter）、Bannerlord 原生與寫實 Mod 靠 **Crush-through（壓穿）**、For Honor／魂系靠削血（chip damage）並區分死擋與 parry。
  - 本專案採「寫實＋技術回饋」折衷：**死擋（held block）**用單手兵器接不住大斧揮砍（`crushesOneHandBlock`）與長槍／矛／軍旗槍刺擊（`piercesOneHandBlock`），會被壓穿／刺穿破防並吃減半（預設 50%、不致命）的穿透傷害；**精準 parry（抓時機撥開）**、**雙手武器**或**舉盾**仍可擋下。
  - 平舉騎槍（couched lance）不可被任何無盾兵器格擋或 parry，只能閃避或靠盾牌承受。
- ⚠️ KCD 玩家最常抱怨「AI 什麼角度都完美格擋」→ 見 §1.9。

### 1.3 盾

- 盾就是一個物理碰撞體。舉盾時，跟著鏡頭方向擋住大範圍；武器的判定掃描先打到盾，就算被擋。
- 盾可以有耐久度，箭會插在盾上。
- **盾擊／衝撞**：短距離推擠判定，會打斷對手的蓄力並讓對手踉蹌；衝刺中盾擊可以把人撞倒。
- 被盾擊中的人要接 §1.6 的受擊反應。

### 1.4 空手

- 拳頭當成極短武器：在手骨上放一個 sphere 當判定。左右拳各一個方向，傷害低、速度快。
- **實際做法（格擋限制）**：比照 Mordhau，空手（`bareHanded`）**不能格擋或 parry 冷兵器，也不會與冷兵器 clash**，只能格擋同樣空手的拳擊；AI 空手面對冷兵器時會後撤閃避而非舉手硬擋。
- 加一招**踢擊**，用來破對方的格擋或舉盾（Mordhau 的設計）。
- 抱摔（grapple）留到後期。

### 1.5 頭／軀幹／四肢判定

- **受擊體**：每根骨頭一個 capsule（頭、頸、上胸、下腹、上臂、前臂、大腿、小腿），**和 ragdoll 共用同一組碰撞體**，省一份資料。
- **武器判定（業界共識）**：
  - 從刃根到刃尖排 N 個 sphere，從上一格位置掃到這一格位置（swept sphere）。
  - 武器轉很快時，依兩格之間的旋轉角度切 substep，否則高速揮砍會穿過去。
  - 只在 Release 段開啟判定；每一刀維護一份「已命中清單」，避免同一個目標被判兩次。
  - 傷害乘上命中點的速度（刃尖比刃根快）；刺擊只掃刃尖。
- **部位效果**：
  - 頭 → 直接死（照需求）
  - 手臂 → 傷害降低，有機率掉武器
  - 腿 → 移動變慢
  - 軀幹 → 正常傷害
  - M7 加了盔甲：每個部位一種材質，傷害看「材質 × 攻擊方式」（`ArmourRules`）。頭盔把必死改成傷害加倍再乘材質，露臉的頭盔被刺或射中臉仍然必死。各角色穿什麼寫在 `SoldiersBuilder` 的 `Wears`，存在士兵 prefab 的 `SoldierArmour`。
  - M7 加了能力值：血量、耐力、速度、力量，寫在 `SoldiersBuilder` 的 `Strengths`，存在士兵 prefab 的 `SoldierStats`。踉蹌和擊倒看加力量之前的傷害（`HitInfo.Force`），不然力量大的人每一刀都會把人砍倒。
  - M7 加了陣營和小隊（給會戰用，1 對 1 不受影響）：
    - 敵我只在 `Sides` 判斷，近戰、箭、坐騎衝撞、AI 選目標都問它。自己人的武器和箭會直接穿過，坐騎會把自己人推到旁邊。村民自成一邊，兩軍不會主動找他們打。
    - `DuelistBrain` 有了 `Squad` 就自己找附近的敵人（`Crowd` 用 4 m 格子找，不逐一比對全部人），越多人在打的人越少人去找，但不限人數，搆得到就打（原本最多三個人圍，名額會被擠不過來的人佔住，後來拿掉）。選定以後照 1 對 1 的打法。
    - 約十人一隊，一隊只算一條路，每個人站在隊形裡自己的位置；窄的地方變成一路縱隊。離隊太遠的人才自己找路，每幀最多算四條。
    - 路用 Unity 內建的 NavMesh（`NavGround`），載入後照實際的碰撞體建，步行和騎乘各一份。走路仍由 `FirstPersonMotor`、`MountMotor` 做。沒有加 `com.unity.ai.navigation` 套件：它只是多了場景元件，執行時建路用內建的 `NavMeshBuilder` 就夠。
    - 會戰（`Battles/`）沒有自己的場景：`BattleMatch.Prepare` 之後載入決鬥、逛鎮或逛堡壘的場景，把原本的流程、村民和守衛關掉，換它接手。編隊（`Army`）和佈陣（`BattleGround`）跟流程分開。
    - 人擠人會把人壓進薄牆。維京鎮進不去的房子改成實心的凸碰撞體，人會被推出來；還是卡住的，`Strays` 在 4 秒後放回他最後站得住的地方。
    - 走路的人只被別人的膠囊擋住，不被別人的手腳擋住（圖層 `Limbs`）。手腳每幀直接擺到新位置，會插進旁邊的人，控制器為了脫離就把人往下壓穿地面。倒地的人不在這個圖層，照樣擋腳。
    - 屋簷下要嘛容得下一個人（2 m 以上），要嘛完全擋住。屋簷底剛好在頭頂時（維京鎮 2.1 m 的牆），被擠進去的人會卡在屋簷和地面之間。
    - 敵我光（`AllegianceLight`）照 SagaBurst 的 PR 684：身體上多疊一層邊緣光材質，26–30 公尺淡出，30 公尺外不畫。顏色會蓋過底色，不然在雪地和白衣上看不見。
    - 倒下 5 秒後關掉那個人的元件和碰撞（`Fallen`），最多留 80 具。
    - `DuelistBrain.ThinkEvery` 可以調低思考頻率，視線照樣每幀跟著敵人。
    - 人多時最花時間的是主執行緒上的腳本，不是畫面。加新功能時注意（數字是 100 對 100 每幀）：
      - 握持、武器避開身體、盾牌避開身體的計算都在 `PoseMath`，用 Burst 編譯。那裡只放純計算，不碰場景物件。
      - 手指繞著握柄的角度只在握柄在手裡的方向變了才重算（`Arm.Wrap`）。
      - 揮砍開始前先挑出碰得到的人（`FindNearBlades`），對方武器的位置每次揮砍只算一次。不要在每一小步裡問全部的人。
      - `Physics.SyncTransforms` 在 200 人時一次約 1.5 ms。箭每幀共用一次，坐騎只在前面有人時才做。
      - 圖層 `Limbs` 彼此不碰撞。刀、箭、視線的射線不受影響。
  - M7 加了箭塔：
    - 兩個小鎮共用 `Climbing/Ladder`：塔只給平台高度、護欄和梯腳的位置（`Ladder.Plan`），梯子的橫木、手扶的柱子和碰撞體（`Ladder.Solids`）都從這裡算。要加新的塔，畫好外觀後呼叫 `Ladder.Raise`。
    - 沒有現成授權能放進公開 repo 的爬梯動畫，所以手腳用程式對準：身體掛在梯子前，每隻手腳輪流移到下一根橫木（`SoldierBody.Ladder`），第一人稱看到的是同一雙手。
    - 爬的人由 `Climber` 帶著走（跟 `Rider` 一樣關掉 CharacterController），比退縮更重的受擊反應都會讓他放手。梯子的碰撞體從地面到平台是一整片，不然摔下來的人會卡在它的上緣。
    - 平台在 NavMesh 上是孤島，沒有連結：`DuelistBrain.Towers` 自己走到梯腳、爬上去。平台上看不看得到敵人用射線判斷，不用 NavMesh。
    - 平台上的人被護欄擋住，15 公尺內的地面幾乎射不到他，所以地面的弓手會退到約 19 公尺、看得見他的地方。
    - 在塔上的人不算進小隊的中心和隊形，不然整隊會停下來等他。
  - M8 前段加了強盜來襲（`Raids/`，逛街時）：
    - 守衛平常用 `TownVillagerBrain`，來襲時才換成會戰的 `DuelistBrain`。它會找路、圍攻、爬塔，不用在村民的腦裡再寫一次；打完換回來。
    - 逛街時 NavMesh 在背景算（`UpdateNavMeshDataAsync`）。一次算完一個鎮要一秒以上，玩家已經在走路，會明顯卡住。
    - 倒下的守衛用 `Health.Revive` 在看不到的地方站回崗位，不重新產生，所以兩個城鎮用同一套程式。
    - 強盜一幀放一個，一次放完會卡。
    - 荒道劫匪原本也是中世紀城鎮的居民之一，改掉了，不然分不出誰是強盜。
  - M8 接著做了攻城戰（`Sieges/`，細節在 `docs/architecture/siege.md`）：
    - 器械沿固定的直線走，只有推的人要找路。橋板鋪好、門打開以後才在背景重算 NavMesh。
    - 雲梯靠單向的 NavMesh link 接到牆上，小隊的路線自然會走上去，不用替攻城另寫一套找路。link 的 `costModifier` 是倍數，不是公尺。
    - 平民就是一間房一隊的 `DuelistBrain`，攻方找他們和找守軍用同一套邏輯，所以最後一個也找得到。
    - 遠處、看不到、附近沒敵人的人少算（`Battles/Thrift`）。被關掉的 `Animator` 在要擺姿勢的那一格打開，用 `speed` 補回時間；自己呼叫 `Animator.Update` 會變成單執行緒。
  - M8 最後做了陣形（`AI/Testudo`、`AI/Wedge`，細節在 `docs/architecture/battles.md` 的「陣形」）：
    - 擋箭靠盾碰到箭，不另外減傷，所以隊友之間要站得比兩個身體還近，陣裡的人互相不碰撞。
    - 原本單匹馬撞不開盾牆，三匹重的一起撞才行；後來拿掉了，龜甲陣照一般步兵被撞倒。
    - 錐形陣衝進人堆後不能停下來一對一打，會被圍住。改成一路騎到另一邊，集合時轉身面向敵人，再衝一次。
    - 自動對戰（拿掉擋馬之前測的，龜甲陣那兩列已不準），草地，20 個步兵對騎兵錐形陣，普通難度，每組 10 場（每場有運氣，差一兩人不算差別）：

      | 步兵 | 騎兵 | 30 秒後還站著（步兵／騎兵） | 步兵贏 | 結束時剩下（步兵／騎兵） |
      | --- | --- | --- | --- | --- |
      | 劍盾，散開 | 20 | 15.3／14.8 | 0 | 0／8.7 |
      | 龜甲陣 | 20 | 18.6／18.8 | 0 | 0／12.1 |
      | 長矛 | 20 | 13.2／16.7 | 1 | 1／13.2 |
      | 弓手 | 20 | 9.3／16.0 | 0 | 0／14.8 |
      | 劍盾，散開 | 6 | 18.7／2.7 | 9（另一場 120 秒沒打完） | 17.2／0.2 |
      | 龜甲陣 | 6 | 19.1／5.5 | 10 | 16.7／0 |

    - 人數相同時騎兵贏步兵是刻意的。拿掉擋馬之前，龜甲陣的用處是撐比較久：前 30 秒少死約三個人，但自己也打不太到騎兵，久守一樣會輸，要靠別的隊來救。
  - 自動對戰的勝率（各 50 場，普通難度，雙方都用單手劍，對手是軍團新刃）：平民 20–36%、士兵 38–54%、老兵 62–82%、菁英 70–90%、英雄 72–88%。每場結果有運氣，差 10% 以內不算差別。
  - 跑步動作的腳速約每秒 5 公尺，跑得更快時步伐跟著加快（`SoldierAnimation.StrideFor`），腳才不會滑。

### 1.6 打擊感：粒子、受擊反應、倒地、死亡

**回饋層（juice）**
- **hit stop**：命中時攻防雙方一起凍結 50–120 ms，重擊凍得更久。只凍受擊者，看起來會像卡頓。
- 鏡頭：小幅 shake 和 FOV punch，強度隨攻擊力度變化。要克制，留給重擊和死亡用。
- **依材質決定特效**（一張查表搞定）：
  - 金屬對金屬 → 火花＋金屬聲
  - 對肉 → 血噴＋血跡 decal＋刀上留血
  - 木頭 → 木屑
  - 地面 → 塵土
  - 倒地或踏步也揚塵
- 音效對打擊感的影響不比特效小，要預留音效分層（揮空聲、命中聲、悶哼）。

**受擊反應分四層**
1. **輕擊**：在被打中的骨頭上施加一個衝量（physical animation／active ragdoll 會自動拉回原本的動畫姿勢），疊在原動畫上。
2. **中擊**：依受擊方向播 8 向踉蹌動畫。把打擊方向換算到受擊者的區域座標，再選對應的動畫。
3. **重擊**：倒地。切成 ragdoll，等速度降下來，再依「臉朝上或朝下」做姿勢比對，blend 到對應的起身動畫。
4. **死亡**：直接切 ragdoll，在命中點沿受力方向施加衝量，所以會往被打的方向倒。

**實作工具**
- Unity：`ConfigurableJoint` 自己做 active ragdoll，或用 RootMotion 的 **PuppetMaster**（付費，業界常用）。
- Unreal：Physical Animation Component 或 Physics Control（Saints & Sinners 就是在上半身掛這套來處理小衝擊）。
- Blade & Sorcery 的經驗：關節角度限制要調得比真人還小，pose 才會可信。

### 1.7 第一人稱弓箭

- 按住拉弓：有最短拉弓時間和最大蓄力。拉滿時 FOV 稍微縮小；拉太久手會抖，也會消耗耐力。
- 箭是拋射物，每一格自己算重力和阻力並做 sweep，不能用 raycast 瞬間命中。命中後把箭 attach 到被打中的骨頭上，爆頭一樣直接死。
- 可以參考 KCD，不放準心，提高手感門檻。
- **建議做「真第一人稱」（true first person）**：鏡頭直接掛在全身模型的頭上，而不是另外做一雙浮空手臂。這樣低頭看得到盾、馬、自己的身體，騎馬也比較自然。代價是要處理鏡頭穩定（平滑跟隨頭骨）和近距離穿模。

### 1.8 先做 1 vs 1

一個競技場加上兩個角色。所有系統都要按「N 個角色」設計，但只測 1v1。

### 1.9 NPC（刀、斧、盾的攻擊和防禦）

- **鐵則**：NPC 和玩家用**同一個 CombatComponent**，規則完全一樣，差別只在輸入來源。
- **感知**：讀玩家的戰鬥狀態，例如蓄力中、攻擊方向、武器、距離、耐力、是否舉盾。
- **人味參數**：
  - 反應延遲：約 200–400 ms，依難度調整。
  - 判斷正確率：例如 70% 會擋對方向。
  - 被 feint 騙到的機率。
  - 這些參數就是難度設定，用來避免 KCD 那種「AI 什麼都完美格擋」的挫折感。
- **決策**：用 Utility AI（每個動作打分數）或行為樹。
  - 移動：維持各武器的最佳距離，繞圈走位（footsies）。
  - 進攻：玩家揮空時懲罰、偶爾 feint、玩家一直龜盾就盾擊或踢擊。
  - 防守：依讀到的攻擊方向格擋、舉盾或後退。
- 盾兵、刀兵、斧兵用不同的參數檔區分性格，例如斧兵重擊多、盾兵比較龜。

### 1.10 騎馬

- 馬是獨立的 character controller，有加速度、最高速、轉彎半徑和慣性。騎手接在鞍座 socket 上，下半身鎖住，上半身動畫照常疊上去。
- 馬上攻擊方向受限：左右兩側和前刺；騎槍平舉（couch）只能在衝鋒時用。
- **傷害 ×（攻擊者速度 − 目標速度）在打擊方向上的投影**，這是騎兵手感的關鍵。
- 馬也有部位判定，馬被殺時騎手 ragdoll 摔落；馬高速撞到步兵會把人撞倒。
- Warband 玩家普遍認為第一人稱騎乘時，騎槍最好瞄準，所以第一人稱騎戰是可行的，但鏡頭要加阻尼，否則會暈。

---

**實際做法（M6）**：
- 坐騎和騎手是兩個獨立的物件，騎手每一格跟著鞍座走，不掛在坐騎底下。這樣部位判定和「不打到自己」才不會把人和馬的血量混在一起。
- 騎手的根節點仍然朝著視線方向，只有骨盆和腿轉回坐騎的方向。武器、手和 AI 都假設「身體正面＝視線方向」，所以不用重做。
- 速度加成只加在騎馬的情況：把雙方坐騎的相對速度投影到打擊方向。
- 坐騎的「頭部即死」改成頭部兩倍傷害，否則一箭就能讓騎兵下馬。
- 騎兵 AI 最難的不是衝鋒，而是兩匹馬互相咬尾巴繞圈，永遠打不完；要限時放棄追尾、跑遠再回頭。
- 小場地的騎兵 AI：每秒量一次對手四周八個方向能跑多遠，取平均，衝出去的距離（8～20 公尺）和弓騎兵繞圈的半徑（9～20 公尺）跟著變；平均不到 24 公尺時，只有衝鋒才全速，回頭用中速。
- 馬不能去的地方（深水、碼頭、室內）集中寫在 `RidingLimits`：`MountMotor` 把它當牆，會自己停；騎乘的路網把它挖掉。所以玩家和 NPC 的規則一樣，步行不受影響。
- 人和坐騎身上有盔甲的部位可以擋傷害（M7，見 §1.5）。

## 2. 建議的系統架構

```
Character
├─ LocomotionController      (步行 / 騎乘 兩種模式)
├─ CombatComponent           (狀態機：Idle/Windup/Release/Recovery/Block/Parry/Stagger/Down/Dead)
│   ├─ WeaponInstance        ← WeaponDef (資料)：sword_1h / axe_1h / greatsword_2h / shield / fists / bow
│   └─ HitDetector           (swept spheres + substep + per-swing hit list)
├─ HealthComponent           (部位傷害表、耐力)
├─ HitReactionComponent      (四層反應、ragdoll 切換、起身)
├─ ImpactFX                  (材質 × 武器類型 → VFX / SFX / decal / hitstop 查表)
└─ Brain                     (PlayerInput 或 AIBrain，輸出相同的 CombatIntent)
```

---

## 3. 引擎比較（針對「Mac M1 Pro + 主要由 Claude 寫程式」）

| | Unity 6 | Unreal 5 | Godot 4 |
|---|---|---|---|
| 同類型作品 | 很多獨立作品 | **Mordhau、Chivalry 2、Half Sword**（業界標準） | 少 |
| Claude 可讀寫程度 | C# 純文字 ✅；scene 和 prefab 是 YAML，可以讀，但最好透過 MCP 操作 | Blueprint 是二進位 ❌，必須走 C++ | GDScript／C#，`.tscn` 純文字 ✅✅ |
| 官方 Claude Code 整合 | ✅ **官方 plugin**（skills＋CLI＋MCP，要求 Unity 6.0 以上） | ❌ 只有社群版 MCP（chongdashu/unreal-mcp 等） | ❌ 只有社群版 MCP（Coding-Solo/godot-mcp 等） |
| Active ragdoll | ConfigurableJoint；PuppetMaster 成熟 | Physical Animation、Physics Control 內建 ✅ | PhysicalBone3D，比較陽春 |
| 動畫和 IK | Animation Rigging、Final IK | Control Rig、Motion Matching ✅✅ | 基本 |
| VFX | VFX Graph、Shuriken | Niagara ✅✅ | GPUParticles，夠用 |
| 素材市場 | Asset Store：有中古戰鬥動畫包，例如 Kubold 系列 | Fab | 少 |
| M1 Pro 效能 | 順 | 能跑，但編輯器和 C++ 編譯都重 | 最輕 |

**結論：Unity 6。** 它是唯一有官方 Claude Code 整合的引擎，C# 全文字好維護，active ragdoll 和 IK 有成熟的套件，M1 Pro 跑得動。
如果你想要畫面上限和內建物理動畫、能接受大量自己在編輯器裡操作，選 Unreal；如果想零成本、全文字，接受自己補 ragdoll 和動畫工具，選 Godot。

---

## 4. 可用的 Skill／Plugin／MCP

| 名稱 | 來源 | 用途 | 狀態 |
|---|---|---|---|
| **Unity**（`unity@unity-agent-plugin`） | Unity Technologies 官方，Anthropic Directory 的 partner 等級 | Unity skills、Unity CLI、編輯器 MCP | 選 Unity 就裝 |
| Coding-Solo/godot-mcp | 社群 | 啟動編輯器和專案、抓 debug 輸出 | 選 Godot 才考慮，安裝前要先審 |
| chongdashu/unreal-mcp | 社群（C++ plugin＋Python server） | 透過 MCP 操作 UE 編輯器 | 選 Unreal 才考慮，安裝前要先審 |
| blender-mcp | 社群 | 用 Claude 操作 Blender 做素材（本機已有 Blender） | 中後期再說，安裝前要先審 |
| Mojulo 3D Studio | Anthropic Directory 的 community 等級 | 快速產出 3D 物件和原型，可匯出給 Unity、Godot | 非核心，可以不裝 |
| 內建 `run`、`code-review`、`simplify` | Claude Code | 執行專案、review | 已經可以用 |

社群版 MCP 會在本機執行第三方程式碼，所以只列出來，不自動安裝。

---

## 5. MVP 里程碑

| 階段 | 內容 | 驗收 |
|---|---|---|
| M0 | 專案骨架、true first person 角色、移動、鏡頭 | 能走、能跳，低頭看得到自己的身體 |
| M1 | 單手劍 8 向攻擊、HitDetector、部位判定、木樁 | 砍頭直接死，四肢和軀幹扣不同的血 |
| M2 | 格擋、parry、clash、hit stop、材質 VFX、四層受擊反應、ragdoll 死亡 | 打擊感 demo |
| M3 | NPC 1v1 AI（刀） | 能和 AI 打一場有來有往的對決 |
| M4 | 盾（格擋＋盾擊）、斧、雙手武器、空手＋踢 | AI 支援刀、斧、盾 |
| M5 | 弓箭 | 拋物線、箭黏在身上、爆頭 |
| M6 | 騎馬（移動、馬上攻擊、速度加成、平舉騎槍、落馬；九種坐騎，400 × 400 公尺草地） | 騎馬對步兵、騎馬對騎馬 |
| M7 | 盔甲、角色能力值、會戰、全場景騎兵、箭塔、效能（規劃和進度在 [#70](https://github.com/Andy-CH-BO-AN/Medival-combat/issues/70)） | 10 對 10 順暢、100 對 100 打得完 |
| M8 | 小鎮來襲、攻城戰、小隊指令、龜甲陣、騎兵錐形陣、步兵對騎兵（規劃和進度在 [#114](https://github.com/Andy-CH-BO-AN/Medival-combat/issues/114)） | 攻城打得完；龜甲陣擋得住正面的箭（擋單匹馬後來拿掉）；騎兵衝過去能集合再衝 |

---

## Sources

- [PC Gamer — Chivalry 2's medieval combat](https://www.pcgamer.com/chivalry-2s-medieval-combat-is-nuanced-gory-and-spectacularly-fun)
- [Unreal Engine — Chivalry 2 developer interview](https://www.unrealengine.com/en-US/developer-interviews/chivalry-2-is-designed-to-make-you-feel-like-you-re-in-a-medieval-war)
- [ModDB — Feature overview: weapon clashing](https://www.moddb.com/news/feature-overview-weapon-clashing)
- [Wikipedia — Mordhau](https://wikipedia.com/wiki/Mordhau_(video_game))
- [PC Gamer — Mordhau tips](https://pcgamer.com/mordhau-tips)
- [PC Gamer — Bannerlord combat hands-on](https://pcgamer.com/hands-on-with-mount-blade-2-bannerlords-thrilling-large-scale-combat)
- [Gamepressure — Bannerlord how to fight](https://www.gamepressure.com/mount-blade-ii-bannerlord/how-to-fight-tips/zcd2a5)
- [Gamepressure — Bannerlord couch lance](https://www.gamepressure.com/mount-blade-ii-bannerlord/how-to-couch-lance/z0d354)
- [Steam — Warband lance control discussion](https://steamcommunity.com/app/48700/discussions/0/3093383255727373850)
- [Unreal Engine tech blog — Saints & Sinners VR melee & physical animation](https://www.unrealengine.com/tech-blog/skydance-interactive-shows-how-it-injected-vr-physicality-and-melee-combat-in-the-walking-dead-saints-sinners)
- [Epic Docs — Physics-driven animation](https://dev.epicgames.com/documentation/unreal-engine/physics-driven-animation-in-unreal-engine?lang=en-US)
- [Nexus Mods — Blade & Sorcery ragdoll mod notes](https://www.nexusmods.com/bladeandsorcery/mods/1545?tab=logs)
- [Game Developer — The role of animations in hit effects](https://gamedeveloper.com/programming/the-role-of-animations-in-hit-effects)
- [Unreal Fest 2024 — Melee Hit Detection with No Compromises](https://forums.unrealengine.com/t/talks-and-demos-melee-hit-detection-with-no-compromises-unreal-fest-gold-coast-2024/2109804)
- [UE Forums — Trace-based melee hit detection](https://forums.unrealengine.com/t/a-trace-based-approach-to-melee-hit-detection-suggestions/25727)
- [UE Forums — Fast melee collision detection](https://forums.unrealengine.com/t/how-to-make-collision-detection-for-fast-melee-combat/23531)
- [Fextralife — KCD Combat](https://kingdomcomedeliverance.wiki.fextralife.com/Combat)
- [Steam — KCD2 AI blocking discussion](https://steamcommunity.com/app/1771300/discussions/0/601894733441172098/?ctp=2)
- [Easton Dev — Where does game feel come from](https://eastondev.com/blog/en/posts/dev/20260521-game-feedback-feel/)
- [Unity Blog — Official Unity Plugin for Claude Code](https://unity.com/blog/unity-plugin-for-claude-code)
- [Unity Docs — Unity's plugin for Claude Code](https://docs.unity.com/en-us/ai/unity-plugin/claude-code)
- [Unity Blog — MCP servers in game development](https://unity.com/blog/mcp-servers-game-development)
- [mcp.directory — Godot vs Unity vs Blender MCP (2026)](https://mcp.directory/blog/godot-vs-unity-vs-blender-mcp-skills-2026)
- [ChatForest — Game engine MCP servers](https://chatforest.com/reviews/game-engine-3d-development-mcp-servers/)
- [Claude Directory — Coding-Solo godot-mcp](https://claudedirectory.org/mcp-servers/coding-solo-godot-mcp)
