# 會戰

`Scripts/Runtime/Battles/`。玩家是其中一邊的一員，一邊全滅就結束。堡壘是攻城，勝負看平民，見 [siege.md](siege.md)。

## 流程

`BattleMatch.Prepare` 在載入場景前寫好計畫（`BattlePlan`、`BattleSettings`）。場景裡 `BattleMatch` 取代原本的單挑或逛街：列隊 → 倒數 → 開打 → 分出勝負。倒下的人不再起來。玩家倒下後由 `Spectator` 看還活著的隊友，換人、轉視角。

人數可選 5、10、25、50、100。兵種是劍盾、長矛、弓、騎兵。超過 25 對 25 選單會提醒可能很卡。

## 編隊與陣營

`Army` 生出兩邊的人。`Squad` 約十人一隊，有一個帶隊的點沿路線走，隊員站在自己的位置；碰上敵人就打，打完歸隊。`Sides` 讓自己人打不到自己人。

`AllegianceLight`：30 m 內自己人邊緣藍光、敵人橘光。鐵血模式關掉光，準心指到敵人仍會變紅。`BattleHud` 顯示剩餘人數（沉浸模式要按住 Tab）。號角提示見 [feedback.md](feedback.md)。

`BattleGround` 處理各場地怎麼擺陣：草地拉開距離、競技場騎兵上限、城鎮由城門攻入。堡壘是攻城，見 [siege.md](siege.md)。`Strays`、`Fallen` 處理走散和倒下的人。`Crowd` 避免疊在一起。

弓手佔塔見 [climbing.md](climbing.md)。騎兵 AI 見 [ai.md](ai.md)、[mounts.md](mounts.md)。

測試：`BattleTests`、`SquadTests`；會戰選單在 `ArenaLobbyTests`。
