# 打擊感、音效、傷口與 HUD

程式只報告發生了什麼、在哪裡；播哪個聲音、噴哪種粒子由資料決定。缺資產就安靜或跳過，不讓遊戲報錯。

## 打擊感

- `CombatFeedback`：hit stop 和鏡頭震動，事件越重停越久。
- `HitStop`：凍結時間。
- `ImpactEffects` / `ImpactEffectLibrary`：依材質噴血、草屑、木屑、火花、塵土。70 m 外不噴；同一種最多 32 個同時在噴，再多就拿最早的那個來用。馬蹄的塵土每 0.25 秒最多 8 下（離鏡頭 6 m 內的不限），整隊騎兵衝過去也一樣。
- `SandMarks`：競技場沙地上的血跡和腳印。腳印只留離鏡頭 30 m 內的人的。
- `Wounds`：打在哪裡留下傷口；依剩餘血量在固定部位加傷。關血跡或金屬擋住時改成擦傷刮痕。9 m 外不畫。門檻在 `CueTuning`，材質 `Resources/M_Wounds.mat`。
- `BodyLanguage`：喘息、垂手等看得見的疲態。
- `FightSignals`：會戰號角（一方倒了一半、只剩兩成）。

## 音效

`CombatAudio` 讀 `SoundLibrary`：揮砍、格擋、招架、拚刀、依材質的命中、痛叫、倒地、依地面的腳步、蹄聲、觀眾、勝負、拔劍、人群的怒吼。同一類有同時播放上限；玩家自己的格擋、招架、破防、腳步、揮砍和叫聲優先，人再多也聽得到。45 m 外聽不到的碰撞、揮砍、叫聲、腳步和蹄聲，連地面是什麼都不查。觀眾聲（看台的環境聲、看台和 `Onlookers` 的歡呼）隨玩家離得越遠越小：看台離開競技場 160 m、路邊的人群 120 m 就完全聽不到，也只為看得到的事歡呼。暫停時靜音。`SoundSettings` 可關全部聲音。做法見 skill `unity-game-audio`。來源見 `Assets/_Project/Audio/ATTRIBUTION.md`。

## 畫面提示

`CueSettings` 三種：沉浸（預設，靠刀的姿勢、傷口、聲音）、圖示（`CombatSigns`）、文字（`CombatHud` 的血條、部位、傷害）。`FirstTimeHints` 只在第一次用到某個操作時提示。選單是 IMGUI 大字（`MenuList`、`MenuStyle`），用系統宋體。

`EffectSettings`：血跡、動態模糊、景深。動態模糊和景深的強度在 `Assets/Settings/SampleSceneProfile.asset`；那兩項在資產裡保持不勾選，開局會複製一份來開關。拉弓時兩者會淡掉（`EffectSettings.LookFar`），見 [archery.md](archery.md)。

測試：`CombatAudioTests`、`SandMarksTests`、`WoundsTests`。打擊停頓也在 `MeleeDefenseTests`。
