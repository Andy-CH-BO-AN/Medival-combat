# 應用層：暫停、設定、檢視室

`Scripts/Runtime/App/` 和 `UI/`。

| 程式 | 做什麼 |
| --- | --- |
| `GameScenes` | 場景名與切換 |
| `GamePause` | 暫停；切場景時 Reset |
| `PauseMenu` | Esc：繼續、換天氣、設定、回開場或離開（離開有代價時先說，再問一次） |
| `SettingsPage` | 音效、血跡、動態模糊、景深、靈敏度、按鍵說明、戰鬥提示 |
| `QuickList` | 開場和戰鬥外的快速清單 |
| `MenuInput` / `MenuList` / `MenuStyle` | 大字選單：方向鍵、Enter、Esc，手把，滑鼠。`MenuInput.cs` 和 `MenuList.cs` 是不用 Unity 的規則，讀按鍵在 `MenuInput.Devices.cs`，畫清單和滑鼠在 `MenuList.Draw.cs` |
| `MenuPage` | 有人說話的整頁：名字、他說的話、回答；字在底色裡自動換行，太長就從高一點的地方開始 |
| `DisplayHotkeys` | 建置版 F11 或 Cmd+Enter 全螢幕 |
| `RenderQuality` | 品質與後製開關 |
| `Blink` | 換身體或回開場時眨眼 |
| `AnimationStudio` / `StudioCamera` | 動畫檢視室：換角色裝備時動作和鏡頭不變 |
| `SoldierCard` | 選角時顯示盔甲和能力值 |
| `CueSettings` / `CueTuning` | 戰鬥提示種類與傷口門檻 |

設定都進 `PlayerPrefs`。測試改過就要在 TearDown 還原，清單見 Tests `AGENTS.md` 第 4 節。

動畫檢視室從開場設定頁最下面進去。測載入和播放即可，不要測每個動作的細節（`AnimationStudioTests`）。
