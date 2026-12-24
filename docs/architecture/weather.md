# 天氣

`Scripts/Runtime/Environment/`。種類在 `WeatherKind`：晴朗、多雲、下雨、下雪、黃昏、黎明、晚上，以及隨機。選擇記在 `WeatherSettings`。

`WeatherController` 把 `WeatherPreset` 套到場景：太陽／月亮、執行期複製的全景天空、環境光、霧、後製、火盆亮度、地面濕／霜（`MaterialPropertyBlock`）、雨雪和星星粒子。產生的子物件和材質用 `HideFlags.DontSave`，避免弄髒場景資產。Play 模式和 Edit 模式截圖都能用。

場地若實作 `IWeatherScenery`，會自己處理濕地、積雪、室內不飄雨雪。開場用日晷換天氣；暫停選單也能換。

天空 HDRI 見 `Assets/_Project/Textures/Sky/ATTRIBUTION.md`。天氣音效可由 `scripts/gen-weather-sounds.py` 產生。

測試：`WeatherTests`。
