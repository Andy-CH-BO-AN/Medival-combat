# 強盜來襲

`Scripts/Runtime/Raids/`。逛中世紀城鎮和維京城鎮時，強盜會隨機從遠方步行和騎馬攻進每一個入口。沒有任務系統，也沒有螢幕文字。

數值都在 `Data/Raid.asset`（`RaidSettings`），兩個城鎮共用：第一次多久後來、之後隔多久、每個守衛對幾個強盜（預設 2，所以中世紀 60 對 30、維京 100 對 50）、騎馬和弓手的比例、剩多少人就逃、鐘敲幾下、強盜拿什麼。

## 流程

`TownRaids` 掛在逛街場景的城鎮物件上（`MedievalTownBuilder`、`VikingTownBuilder` 會加；單挑和會戰時不動作）：

1. 開場後在背景算好路（`NavGround.Prepare`，不會卡住畫面），等到時間到。鎮民正在追打玩家，或玩家倒下時，先不來。
2. 敲鐘（`SoundId.AlarmBell`）。守衛的 `TownVillagerBrain` 換成 `DuelistBrain`，各拿到一個 `Station`；平民由 `Refuge` 帶去躲（中世紀在教堂南牆下，維京在大會堂裡）。
3. 強盜一批批從 `RaidPlan` 的位置出現，跟會戰一樣用 `Squad` 和 `Host` 走進來。騎不進去的入口就全部步行。
4. 剩下四分之一、拖太久、或守衛全倒了一陣子，強盜就逃回來的地方，玩家看不到時移除。
5. 守衛走回原位、換回原本的腦；倒下的守衛和平民過一陣子在玩家看不到的地方補上。

來襲時玩家算鎮上的人（`Sides.Townsfolk`），打不到守衛和平民，強盜會打他。結束後恢復成 `Sides.None`。

## 守軍怎麼站

`TownRaids.Defence.cs`：

- 塔和門樓上的弓手留在原地；地面的弓手爬上最近、人最少的平台。
- 步兵平均分給各門，離得近的先分，在門內排開擋路（`Entrance.Inside`；中世紀西北門正後方是房子，所以集合點在旁邊的空地）。騎兵在門外迎擊。
- 走不到門的人（例如碼頭上的）守在原地。

`Station`（`DuelistBrain.Station.cs`）說站哪裡、面向哪裡、追多遠。追擊範圍是 0 時就是逃跑：只打擋路的人。

## 測試

`TownRaidTests`。編輯器播放時，在城鎮物件的 `TownRaids` 元件選單按 **Raid now** 可以馬上來一次。
