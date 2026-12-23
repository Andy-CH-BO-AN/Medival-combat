---
name: unity-scene-realism
description: 在 Unity URP 裡把場景做得真實好看時使用：打光、天空、貼圖材質、反射、霧、後處理、STP、APV、程式生成的網格、觀眾和血跡這類細節。畫面出問題要修時也用，例如粉紅色、太暗、閃爍、貼圖拉伸、反射不對、陰影糊掉。
---

# Unity URP 場景做法與除錯

適用 Unity 6 加 URP。數值是中型戶外場景（約 100 m）的起點，不是標準答案，套用後看圖再調。

已經有問題要修，直接看「症狀對照表」。要從頭做，照下面的順序。

## 做的順序

先做影響整個畫面的，再做細節。每一步都截固定視角的圖，和前一步比較。

1. 固定視角截圖工具
2. 後處理、太陽、陰影、霧
3. 天空和環境光
4. 貼圖和材質
5. 反射探針
6. 讓場景活起來的細節
7. 效能（STP）
8. 烘焙間接光（APV），場景形狀定案後才做

場景設定寫在編輯器腳本裡，一個選單就能重建。不要只在 Inspector 手動調，否則重建就不見，也很難和別人合併。

## 1. 固定視角截圖

一個編輯器選單，從 4 到 5 個固定位置各存一張 PNG：玩家視角、主角近照、遠景、俯瞰。同一版跑兩次應該長得一樣，所以截圖前要：

- 關掉會閃的東西（火光），固定亮度。
- 切到要比較的品質等級，截完還原。
- 關掉縮放和 STP（`m_RenderScale` 1，6.7 再加 `m_ScalingMode` 0），相機用 SMAA。TAA 和 STP 需要前幾張畫面，單張會糊或殘留上一個視角。
- 呼叫 `DynamicGI.UpdateEnvironment()`，再 `RenderProbe()`，等 `IsFinishedRendering` 才截。
- 等待期間使用者可能進 play mode 或換場景，截之前再檢查一次。用 `try/finally` 還原所有設定。

## 2. 畫面基底

| 項目 | 起點 | 作用 |
| --- | --- | --- |
| Tonemapping | ACES，Color Grading 用 HDR | 亮部不死白 |
| 曝光、對比、飽和 | +0.35、+12、+5 | ACES 會偏暗，補回來 |
| 白平衡 | +8 | 偏暖的下午光 |
| Bloom | 強度 0.3、門檻 1、scatter 0.65 | 只讓真的亮的地方發光 |
| SSAO | 強度 0.8、半徑 0.45、downsample | 接觸處有陰影 |
| 太陽 | 仰角 28°、強度 1.7、色 (1, 0.9, 0.78)、soft shadow | 低角度長影子，最有立體感 |
| 陰影距離 | 蓋到場景最遠處，例如 110 m | 遠處才有影子 |
| Cascade | 0.05 / 0.16 / 0.42 | 第一段維持約 5 m，近處影子才清楚 |
| 霧 | Exponential，密度 0.0022 | 80 m 處約 16% |
| 抗鋸齒 | TAA，品質 High | 細條紋不閃 |

- 相機的 `renderPostProcessing` 要打開，否則 Volume 全部沒作用。
- 霧的濃度算法：`1 - exp(-密度 × 距離)`。霧的顏色取天空地平線的顏色，遠景才會融進天空。
- 動態模糊和景深先不要開，動作遊戲容易看不清。

## 3. 天空和環境光

1. 用 HDRI（例如 Poly Haven 的 puresky，2K 就夠），shader 用 `Skybox/Panoramic`，`_Mapping` 1、`_ImageType` 0。
2. 匯入設定：不勾 sRGB、關 mipmap（避免接縫線）、V 方向 clamp。
3. 把 HDRI 的太陽壓低，例如平均天空亮度的 40 倍以內。方向光已經是太陽，不壓會算兩次。
4. 轉 `_Rotation`，讓天空的太陽和方向光同方位。檢查方法：影子要指向太陽的反方向。
5. `ambientMode = Skybox`，`ambientIntensity` 從 0.7 試起。
6. 沒有烘焙資料的場景，載入後要呼叫 `DynamicGI.UpdateEnvironment()`，否則環境光是舊的。

## 4. 貼圖和材質

1. 一組 PBR 貼圖要有底色、OpenGL normal（`nor_gl`）、粗糙度。大面積 2K，小面積 1K。
2. 網格的 UV 用公尺，材質 tiling 就是 `1 / 貼圖實際寬度（公尺）`。每個物件的紋理大小會一致。
3. URP Lit 沒有粗糙度欄位，要轉成 metallic/smoothness 圖：RGB 是 metallic，A 是 `1 - 粗糙度`。
4. 想保留原本的配色，就用 tint 補回平均色。下面的腳本同時做 3 和 4。

```python
# python3 tex.py 底色圖 粗糙度圖 輸出.png 目標R G B 目標smoothness [grey]   需要 numpy、Pillow
import sys, numpy as np
from PIL import Image
lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
base, rough, out = sys.argv[1:4]; r, g, b, s = map(float, sys.argv[4:8])
img = Image.open(base).convert("RGB")
if "grey" in sys.argv:                       # 灰階底色，顏色全交給 tint
    img = img.convert("L").convert("RGB"); img.save(base.rsplit(".", 1)[0] + "_grey.png")
avg = lin(np.asarray(img) / 255.).reshape(-1, 3).mean(0)
print("_BaseColor", srgb(lin(np.array([r, g, b])) / avg).round(3))
sm = 255 - np.asarray(Image.open(rough).convert("L")); zero = np.zeros_like(sm)
Image.fromarray(np.dstack([zero, zero, zero, sm]).astype("uint8")).save(out)
print("_Smoothness", round(min(1, s / max(sm.mean() / 255, 1e-3)), 3))
```

- 目標顏色填原本純色材質的 sRGB 值。tint 大於 1 是正常的，代表貼圖比原色暗。
- 三個 tint 差很多，代表貼圖本身有顏色，改用 `grey`。布料、大理石常需要。
- 用程式設貼圖時要一起開 keyword：`_NORMALMAP`、`_METALLICSPECGLOSSMAP`。只設貼圖不會生效。
- smoothness 圖的 `.meta` 不能勾 sRGB，normal map 的類型要選 Normal map。
- 要改共用材質先另開一份，免得別的場景跟著變。
- 有接縫的貼圖（石板）不要放在雕像或人身上。找不到合適的就維持純色。
- 金屬質感主要來自反射，先把反射探針做好再找貼圖。

## 5. 反射探針

- 場景是執行時生成的，就用 Realtime 加 `ViaScripting`，生成完呼叫一次 `RenderProbe()`，不用每幀更新。
- Quality 設定要打開 Realtime Reflection Probes。
- 靜態場景放同一個 layer，探針的 `cullingMask` 只看那個 layer。不然角色會永遠留在反射裡。
- 室內或有牆的場地開 `boxProjection`，框要包住牆面。
- 順序固定：先更新環境光，再算探針。play mode 載入後隔兩幀再算一次。

## 6. 讓場景活起來

| 效果 | 便宜的做法 |
| --- | --- |
| 大量觀眾 | 一張圖集（例如 8 × 2 種人），每人一片 quad，全部合成一個網格，alpha clip |
| 空氣灰塵 | 一個粒子系統，600 顆以內，大小 0.02 到 0.06，加 noise 和淡入淡出，不投影 |
| 血跡、腳印 | 貼地的 cut-out quad，離地 0.004 到 0.008 m，固定數量，用完回收最舊的 |
| 火光 | 點光源隨機變亮度，停用時還原原本亮度 |

- 亂數用固定 seed，每次載入才會一樣，截圖也才能比較。
- 圖集的 UV 往內縮半個 texel，邊緣才不會露出隔壁的圖。
- 腳印的方向用角色面向，不用移動方向，否則倒退時腳印會反過來。
- 每個 quad 都合成一個網格時，頂點超過 65,535 要用 `IndexFormat.UInt32`。

## 7. 效能：STP

在 pipeline asset 把 `m_RenderScale` 設成 0.75，再選 STP。選 STP 的欄位每個版本不同：

| Unity 版本 | 欄位 |
| --- | --- |
| 6.0 到 6.6 | `m_UpscalingFilter: 4`（STP） |
| 6.7 | `m_ScalingMode: 1`，且 `m_UpscalerPriority` 第一個是 `unity.stp`；`m_UpscalingFilter` 已經不讀了 |

- 6.3 到 6.6 如果開了 `ENABLE_UPSCALER_FRAMEWORK`，欄位又不一樣。不確定時在 Inspector 選一次 STP，看 asset 的 diff 改了哪一欄。
- 開了 STP 會強制 TAA。
- 設定完看 Inspector 有沒有顯示 STP。

## 8. 烘焙間接光：APV

用在拱門內側、屋簷下這種太黑的地方。這段的工具寫過，但還沒有實際烘焙驗證，第一次做要多留意。

1. pipeline asset 的 Light Probe System 改成 Adaptive Probe Volumes。
2. 太陽改 Mixed，Lighting Settings 開 Baked GI，Mixed 模式選 Baked Indirect。
3. 加一個 Global 的 Probe Volume。
4. 執行時才生成的網格，烘焙時要放暫時的 static 複本（`ContributeGI`，`receiveGI = LightProbes`），烘完刪掉，不要存進場景。
5. 切換 APV 後，等管線畫過一幀再烘。
6. 重建場景或改形狀後要重烘。

## 程式生成的網格

- 要呼叫 `RecalculateTangents()`，normal map 才有效。只當碰撞用的網格不用。
- 平面 UV 只依法線決定軸向，同一平面的三角形才接得起來。
- 沿著曲線掃出來的牆，U 用累加長度，不要用「第幾段 × 這段長度」。
- 圓柱的 U 用平均圓周長，細柱和粗柱的紋理才一樣大。

## 症狀對照表

| 看到什麼 | 可能原因 | 怎麼修 |
| --- | --- | --- |
| 材質粉紅色 | shader 遺失或 ID 錯 | 用 `Shader.Find` 重新指定，找不到就停下報錯 |
| 後處理沒效果 | 相機沒開 post-processing | `renderPostProcessing = true` |
| 影子和太陽對不上 | 天空沒轉對 | 調 `_Rotation`，反了就試 360 減掉現在的值 |
| 暗面太黑或偏冷 | 環境光太低，或少了地面反光 | 調 `ambientIntensity`，再考慮 APV |
| 整體太亮、影子很淡 | HDRI 的太陽和方向光重複 | 壓低 HDRI 的太陽 |
| 編輯器和遊戲裡亮度不同 | 編輯器開場景不會觸發 `sceneLoaded` | 編輯器工具自己呼叫 `UpdateEnvironment()` |
| normal map 沒作用 | 沒有 tangent，或沒開 `_NORMALMAP` | 補 tangent、開 keyword |
| 表面太亮像塑膠 | smoothness 圖沒生效，或被當成 sRGB | 開 keyword、取消 sRGB |
| 貼圖拉伸、大小不一 | UV 是 0 到 1，不是公尺 | 改公尺 UV |
| 2K 貼圖看起來糊 | `.meta` 的 `maxTextureSize` 是 1024 | 改 2048，每個平台區塊都看 |
| 換貼圖後顏色跑掉 | tint 沒補償 | 用上面的腳本算 |
| 整個場景泛白、材質不對 | Git LFS 沒拉下來 | `git lfs pull`，建置腳本遇到缺檔要停 |
| 反射裡有角色殘影 | 探針拍到角色 | 用 layer 排除 |
| 反射顏色是舊的 | 探針比環境光早算 | 更新環境光後再算一次 |
| 近處影子變糊 | 陰影距離拉長，cascade 沒調 | 縮小第一段比例 |
| 遠處影子突然消失 | 超過陰影距離 | 拉長距離或加霧 |
| 細條紋閃爍 | 沒有 TAA | 開 TAA 或 STP |
| 開了 STP 還是糊 | 設到這個版本不讀的欄位，實際是 bilinear | 照 STP 那節的版本表設 |
| 截圖有殘影 | TAA 或 STP 用到前一個視角 | 單張截圖關縮放，用 SMAA |
| 貼地 quad 閃爍 | 和地面同高 | 抬高幾公釐，兩種貼地物用不同高度 |
| APV 烘完沒有探針 | 切換後馬上烘，或品質等級用別的 asset | 等一幀，確認目前品質等級 |
| 重建後光照不見 | 重建清掉烘焙設定 | 重建後重烘 |

## 完成前確認

- 編譯沒有錯誤，PlayMode 測試在編輯器和批次模式都跑過。
- 測試讀 `RenderSettings` 前，先把目標場景設成 active。
- 每個新檔案都有 `.meta`。`LightingData.asset` 是二進位檔，要走 LFS。
- 素材的授權允許放進這個 repo，來源記在 `ATTRIBUTION.md`。
- 沒有 Unity 編輯器時，明講哪些還沒編譯、沒看過畫面，不要說完成。
