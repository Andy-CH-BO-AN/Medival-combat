# 烘焙間接光（APV）

Issue #17 的第 6 項。目標是讓沙地反彈的暖光照進拱門內側、看台底下和角色身上。

APV（Adaptive Probe Volumes）把間接光存在空間中的探針裡，執行時再照亮站在那裡的任何東西，所以生成的競技場不用存成資產。工具會在烘焙時建立一份暫時的 static 網格複本，烘焙完就刪掉。

這一步需要 Unity 編輯器和 GPU，只能在 Mac 上跑。`ApvBake.cs` 是在沒有 Unity 的環境寫的，**沒有編譯或執行過**。

## 在 Mac 上要做的事

1. 拉下 `feat/17-visual-realism`（這個工具併入後才會在那裡；之前請用 `feat/17-apv-helper`），用 Unity 6000.7.1f1 開專案，等編譯完成，Console 沒有錯誤。
   - 品質等級要是 PC（**Edit > Project Settings > Quality**），否則工具會報錯並停下。
   - 保持 Scene 或 Game 視窗開著：切換到 APV 後，管線要先畫一幀才會準備好 APV，工具會等它（最多 30 秒）再開始烘焙。
2. 選單 **Medieval Combat > Lighting > Bake APV (Duel Colosseum)**，在對話框按 **Bake**。它會：
   - 把 `Assets/Settings/PC_RPAsset.asset` 的 Light Probe System 改成 Adaptive Probe Volumes（只改 PC，Mobile 不動）。
   - 給 `Duel_Colosseum` 一個 lighting settings 資產 `Assets/_Project/Scenes/Duel_Colosseum_Lighting.lighting`：開 Baked GI、關 Realtime GI、Mixed Lighting 用 Baked Indirect、GPU lightmapper。
   - 把太陽改成 Mixed 光（直射光和陰影仍是即時的，只多烘焙它的反彈光）。
   - 加一個 Global 模式的 Probe Volume，然後開始烘焙。
3. 等烘焙跑完。進度在編輯器右下角，或 **Window > Rendering > Lighting**。完成後 Console 會出現 `[ApvBake] bake finished`，場景會自動存檔。**烘焙中請不要存檔或切換場景**（工具會盡量把暫時的網格排除在存檔外，但存檔可能讓烘焙重新開始或失敗）。若烘焙被取消或失敗，Console 會出現警告，場景不會自動存檔；這時 PC_RPAsset 已經切到 APV、lighting settings 資產也已存檔，不想保留就用 git 還原。
4. 檢查結果：
   - **Window > Rendering > Lighting > Adaptive Probe Volumes** 有烘焙資料。
   - 開 **Window > Analysis > Rendering Debugger**，在 Probe Volume 分頁打開 Display Probes，探針應該布滿沙地和看台。同一分頁的探針有效性（validity）顯示，牆裡面的探針應標成無效。
   - 跑 **Medieval Combat > Capture Comparison Shots**，和 `main` 的截圖比較拱門內側和看台底下。
   - 跑 PlayMode 測試。
5. 提交這些檔案（每個都要連同 `.meta`）：
   - `Assets/Settings/PC_RPAsset.asset`
   - `Assets/_Project/Scenes/Duel_Colosseum.unity`
   - `Assets/_Project/Scenes/Duel_Colosseum_Lighting.lighting`
   - Unity 建立的 Probe Volume Baking Set 資產，和場景旁邊的 `Duel_Colosseum/` 烘焙資料夾，包括 `LightingData.asset`。
   - **提交前先改 `.gitattributes`**，加入下面兩行：
     ```
     *.bytes filter=lfs diff=lfs merge=lfs -text
     **/LightingData.asset filter=lfs diff=lfs merge=lfs -text
     ```
     `.bytes` 可能有數 MB。`LightingData.asset` 是二進位檔，但現在的規則把所有 `.asset` 當文字處理，不加這行會被換行轉換弄壞。

## 要注意的事

- **Build All Scenes 會重建 Duel_Colosseum**，Probe Volume、lighting settings 和太陽的 Mixed 設定都會不見。重建場景後要再跑一次烘焙。
- **改了競技場的形狀**（`Colosseum` 或 `ColosseumLayout`）**也要重新烘焙**，舊探針會和新牆面對不上。
- 開場的 `MainMenu`（站在競技場裡挑裝備的地方）沒有烘焙，畫面維持現在的天空環境光。烘焙過的單挑場景跟它的陰影會有一點差別。
- 若烘焙後畫面變暗或變亮太多，可以在 Probe Volume Baking Set 調整，或在 Volume 加 **Probe Volumes Options** 覆寫。
- 不想要 APV 時，把 PC_RPAsset 的 Light Probe System 改回 Light Probe Groups。太陽會維持 Mixed、Baked GI 也還開著，所以畫面接近現在，但不保證完全一樣；要完全回去就再跑一次 Build All Scenes。
