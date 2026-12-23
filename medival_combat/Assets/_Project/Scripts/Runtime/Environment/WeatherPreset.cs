using MedievalCombat.Feedback;
using UnityEngine;

namespace MedievalCombat.Environment
{
    /// <summary>
    /// Visual and audio parameters for one <see cref="WeatherKind"/>. Values for <see cref="WeatherKind.Clear"/>
    /// match <c>ColosseumBuilder.ApplyAtmosphere</c> exactly so the existing visual baseline is unchanged.
    /// </summary>
    public readonly struct WeatherPreset
    {
        public readonly WeatherKind Kind;

        // Directional sun / moon
        public readonly Vector3 SunEuler;
        public readonly Color SunColor;
        public readonly float SunIntensity;
        public readonly float ShadowStrength;

        // Skybox/Panoramic runtime instance (_Tint neutral is 0.5, 0.5, 0.5)
        public readonly Color SkyTint;
        public readonly float SkyExposure;
        public readonly float SkyRotation;

        // Ambient & exponential fog
        public readonly bool UseTrilightAmbient;
        public readonly float AmbientIntensity;
        public readonly Color AmbientSky;
        public readonly Color AmbientEquator;
        public readonly Color AmbientGround;
        public readonly Color FogColor;
        public readonly float FogDensity;

        // Global post-processing override (weight 0 on Clear leaves SampleSceneProfile untouched)
        public readonly bool OverridePostProcess;
        public readonly float PostExposure;
        public readonly float Contrast;
        public readonly float Saturation;
        public readonly float Temperature;
        public readonly float Tint;
        public readonly float BloomIntensity;
        public readonly float VignetteIntensity;
        public readonly Color SplitShadows;
        public readonly Color SplitHighlights;

        // Arena atmosphere & precipitation
        public readonly float BrazierIntensityScale;
        public readonly float BrazierRangeScale;
        public readonly bool SuppressDust;
        public readonly Color DustTint;
        public readonly bool HasRain;
        public readonly bool HasSnow;
        public readonly bool HasStars;
        public readonly Color GroundTint;
        public readonly float GroundSmoothnessBoost;

        // Ambient audio loop (null when silent beyond the colosseum crowd)
        public readonly SoundId? AmbientSound;

        public WeatherPreset(
            WeatherKind kind,
            Vector3 sunEuler,
            Color sunColor,
            float sunIntensity,
            float shadowStrength,
            Color skyTint,
            float skyExposure,
            float ambientIntensity,
            Color fogColor,
            float fogDensity,
            bool overridePostProcess,
            float postExposure,
            float contrast,
            float saturation,
            float temperature,
            float tint,
            float bloomIntensity,
            float vignetteIntensity,
            Color splitShadows,
            Color splitHighlights,
            float brazierIntensityScale,
            float brazierRangeScale,
            bool suppressDust,
            Color dustTint,
            bool hasRain,
            bool hasSnow,
            bool hasStars,
            Color groundTint,
            float groundSmoothnessBoost,
            SoundId? ambientSound,
            bool useTrilightAmbient = false,
            Color ambientSky = default,
            Color ambientEquator = default,
            Color ambientGround = default)
        {
            Kind = kind;
            SunEuler = sunEuler;
            SunColor = sunColor;
            SunIntensity = sunIntensity;
            ShadowStrength = shadowStrength;
            SkyTint = skyTint;
            SkyExposure = skyExposure;
            SkyRotation = SkyRotationForYaw(sunEuler.y);
            UseTrilightAmbient = useTrilightAmbient;
            AmbientIntensity = ambientIntensity;
            AmbientSky = ambientSky;
            AmbientEquator = ambientEquator;
            AmbientGround = ambientGround;
            FogColor = fogColor;
            FogDensity = fogDensity;
            OverridePostProcess = overridePostProcess;
            PostExposure = postExposure;
            Contrast = contrast;
            Saturation = saturation;
            Temperature = temperature;
            Tint = tint;
            BloomIntensity = bloomIntensity;
            VignetteIntensity = vignetteIntensity;
            SplitShadows = splitShadows;
            SplitHighlights = splitHighlights;
            BrazierIntensityScale = brazierIntensityScale;
            BrazierRangeScale = brazierRangeScale;
            SuppressDust = suppressDust;
            DustTint = dustTint;
            HasRain = hasRain;
            HasSnow = hasSnow;
            HasStars = hasStars;
            GroundTint = groundTint;
            GroundSmoothnessBoost = groundSmoothnessBoost;
            AmbientSound = ambientSound;
        }

        /// <summary>
        /// Aligns the HDRI sky's bright disc (longitude -36° in HDRI_Kloofendal38d) with the
        /// azimuth of a directional light rotated to <paramref name="yawDegrees"/>.
        /// For yaw -30° this yields 336°, matching ColosseumBuilder.
        /// </summary>
        public static float SkyRotationForYaw(float yawDegrees)
        {
            float rad = yawDegrees * Mathf.Deg2Rad;
            float sunLon = Mathf.Atan2(-Mathf.Cos(rad), -Mathf.Sin(rad)) * Mathf.Rad2Deg;
            return Mathf.Repeat(sunLon + 36f, 360f);
        }

        public static WeatherPreset For(WeatherKind kind) => kind switch
        {
            WeatherKind.Cloudy => Cloudy,
            WeatherKind.Rain => Rain,
            WeatherKind.Snow => Snow,
            WeatherKind.Dusk => Dusk,
            WeatherKind.Dawn => Dawn,
            WeatherKind.Night => Night,
            _ => Clear,
        };

        // Late-afternoon baseline: exact match with ColosseumBuilder.ApplyAtmosphere.
        private static readonly WeatherPreset Clear = new WeatherPreset(
            kind: WeatherKind.Clear,
            sunEuler: new Vector3(28f, -30f, 0f),
            sunColor: new Color(1f, 0.9f, 0.78f),
            sunIntensity: 1.7f,
            shadowStrength: 1f,
            skyTint: new Color(0.5f, 0.5f, 0.5f, 0.5f),
            skyExposure: 1f,
            ambientIntensity: 0.7f,
            fogColor: new Color(0.66f, 0.682f, 0.699f),
            fogDensity: 0.0022f,
            overridePostProcess: false,
            postExposure: 0.35f,
            contrast: 12f,
            saturation: 5f,
            temperature: 8f,
            tint: 0f,
            bloomIntensity: 0.3f,
            vignetteIntensity: 0.2f,
            splitShadows: new Color(0.46f, 0.5f, 0.56f),
            splitHighlights: new Color(0.54f, 0.5f, 0.46f),
            brazierIntensityScale: 1f,
            brazierRangeScale: 1f,
            suppressDust: false,
            dustTint: Color.white,
            hasRain: false,
            hasSnow: false,
            hasStars: false,
            groundTint: Color.white,
            groundSmoothnessBoost: 0f,
            ambientSound: null);

        // Overcast grey afternoon: diffused low-contrast light, soft shadows, pale silver-grey sky and mist.
        private static readonly WeatherPreset Cloudy = new WeatherPreset(
            kind: WeatherKind.Cloudy,
            sunEuler: new Vector3(44f, -30f, 0f),
            sunColor: new Color(0.90f, 0.92f, 0.96f),
            sunIntensity: 0.78f,
            shadowStrength: 0.45f,
            skyTint: new Color(0.64f, 0.62f, 0.58f, 0.5f),
            skyExposure: 1.12f,
            ambientIntensity: 0.92f,
            fogColor: new Color(0.68f, 0.70f, 0.73f),
            fogDensity: 0.0085f,
            overridePostProcess: true,
            postExposure: 0.34f,
            contrast: 3f,
            saturation: -28f,
            temperature: -10f,
            tint: 0f,
            bloomIntensity: 0.22f,
            vignetteIntensity: 0.20f,
            splitShadows: new Color(0.47f, 0.50f, 0.54f),
            splitHighlights: new Color(0.51f, 0.51f, 0.52f),
            brazierIntensityScale: 1.4f,
            brazierRangeScale: 1.2f,
            suppressDust: false,
            dustTint: new Color(0.8f, 0.84f, 0.88f, 0.4f),
            hasRain: false,
            hasSnow: false,
            hasStars: false,
            groundTint: new Color(0.94f, 0.95f, 0.97f),
            groundSmoothnessBoost: 0f,
            ambientSound: null);

        // Stormy rain: moody slate-grey overcast sky, readable storm light, heavy haze, wet sheen, rain streaks + splashes.
        private static readonly WeatherPreset Rain = new WeatherPreset(
            kind: WeatherKind.Rain,
            sunEuler: new Vector3(42f, -24f, 0f),
            sunColor: new Color(0.76f, 0.82f, 0.90f),
            sunIntensity: 0.68f,
            shadowStrength: 0.38f,
            skyTint: new Color(0.44f, 0.46f, 0.49f, 0.5f),
            skyExposure: 0.88f,
            ambientIntensity: 0.96f,
            fogColor: new Color(0.46f, 0.51f, 0.56f),
            fogDensity: 0.0125f,
            overridePostProcess: true,
            postExposure: 0.36f,
            contrast: 8f,
            saturation: -32f,
            temperature: -16f,
            tint: 2f,
            bloomIntensity: 0.34f,
            vignetteIntensity: 0.26f,
            splitShadows: new Color(0.44f, 0.49f, 0.56f),
            splitHighlights: new Color(0.50f, 0.52f, 0.55f),
            brazierIntensityScale: 2.6f,
            brazierRangeScale: 1.7f,
            suppressDust: true,
            dustTint: Color.clear,
            hasRain: true,
            hasSnow: false,
            hasStars: false,
            groundTint: new Color(0.78f, 0.81f, 0.85f),
            groundSmoothnessBoost: 0.38f,
            ambientSound: SoundId.WeatherRain);

        // Wintry snowfall: pale snowy overcast sky, bright chilly mist, frost-dusted sand, dense drifting flakes.
        private static readonly WeatherPreset Snow = new WeatherPreset(
            kind: WeatherKind.Snow,
            sunEuler: new Vector3(36f, -38f, 0f),
            sunColor: new Color(0.88f, 0.93f, 1f),
            sunIntensity: 0.82f,
            shadowStrength: 0.50f,
            skyTint: new Color(0.66f, 0.64f, 0.61f, 0.5f),
            skyExposure: 1.18f,
            ambientIntensity: 0.96f,
            fogColor: new Color(0.77f, 0.81f, 0.86f),
            fogDensity: 0.0135f,
            overridePostProcess: true,
            postExposure: 0.32f,
            contrast: 6f,
            saturation: -28f,
            temperature: -18f,
            tint: 2f,
            bloomIntensity: 0.34f,
            vignetteIntensity: 0.20f,
            splitShadows: new Color(0.45f, 0.50f, 0.58f),
            splitHighlights: new Color(0.52f, 0.54f, 0.57f),
            brazierIntensityScale: 2.0f,
            brazierRangeScale: 1.4f,
            suppressDust: true,
            dustTint: Color.clear,
            hasRain: false,
            hasSnow: true,
            hasStars: false,
            groundTint: new Color(1.18f, 1.25f, 1.38f),
            groundSmoothnessBoost: 0.08f,
            ambientSound: SoundId.WeatherSnow);

        // Golden-amber dusk: low sunset clearing the arena rim to spill long golden light across the sand and fighters.
        private static readonly WeatherPreset Dusk = new WeatherPreset(
            kind: WeatherKind.Dusk,
            sunEuler: new Vector3(18f, -58f, 0f),
            sunColor: new Color(1f, 0.68f, 0.38f),
            sunIntensity: 1.85f,
            shadowStrength: 0.92f,
            skyTint: new Color(0.74f, 0.52f, 0.40f, 0.5f),
            skyExposure: 0.95f,
            ambientIntensity: 0.82f,
            fogColor: new Color(0.74f, 0.53f, 0.40f),
            fogDensity: 0.0048f,
            overridePostProcess: true,
            postExposure: 0.36f,
            contrast: 12f,
            saturation: 6f,
            temperature: 16f,
            tint: 5f,
            bloomIntensity: 0.42f,
            vignetteIntensity: 0.24f,
            splitShadows: new Color(0.45f, 0.45f, 0.55f),
            splitHighlights: new Color(0.59f, 0.50f, 0.42f),
            brazierIntensityScale: 2.4f,
            brazierRangeScale: 1.6f,
            suppressDust: false,
            dustTint: new Color(1f, 0.78f, 0.50f, 0.85f),
            hasRain: false,
            hasSnow: false,
            hasStars: false,
            groundTint: Color.white,
            groundSmoothnessBoost: 0f,
            ambientSound: null);

        // Misty rose-peach dawn: early morning low sun from the opposite horizon spilling over the rim into morning mist.
        private static readonly WeatherPreset Dawn = new WeatherPreset(
            kind: WeatherKind.Dawn,
            sunEuler: new Vector3(19f, 142f, 0f),
            sunColor: new Color(1f, 0.80f, 0.64f),
            sunIntensity: 1.48f,
            shadowStrength: 0.82f,
            skyTint: new Color(0.68f, 0.58f, 0.63f, 0.5f),
            skyExposure: 0.96f,
            ambientIntensity: 0.88f,
            fogColor: new Color(0.74f, 0.66f, 0.72f),
            fogDensity: 0.0068f,
            overridePostProcess: true,
            postExposure: 0.38f,
            contrast: 9f,
            saturation: 0f,
            temperature: 4f,
            tint: 12f,
            bloomIntensity: 0.36f,
            vignetteIntensity: 0.21f,
            splitShadows: new Color(0.45f, 0.48f, 0.58f),
            splitHighlights: new Color(0.58f, 0.51f, 0.49f),
            brazierIntensityScale: 1.9f,
            brazierRangeScale: 1.4f,
            suppressDust: false,
            dustTint: new Color(1f, 0.90f, 0.92f, 0.75f),
            hasRain: false,
            hasSnow: false,
            hasStars: false,
            groundTint: Color.white,
            groundSmoothnessBoost: 0f,
            ambientSound: null);

        // Moonlit night: dark starry sky with aligned moon glow, trilight moonlit fill so fighters stay readable, bright braziers.
        private static readonly WeatherPreset Night = new WeatherPreset(
            kind: WeatherKind.Night,
            sunEuler: new Vector3(38f, 155f, 0f),
            sunColor: new Color(0.64f, 0.78f, 1f),
            sunIntensity: 0.72f,
            shadowStrength: 0.72f,
            skyTint: new Color(0.11f, 0.16f, 0.30f, 0.5f),
            skyExposure: 0.38f,
            ambientIntensity: 0.52f,
            fogColor: new Color(0.08f, 0.12f, 0.22f),
            fogDensity: 0.0065f,
            overridePostProcess: true,
            postExposure: 0.42f,
            contrast: 10f,
            saturation: -10f,
            temperature: -20f,
            tint: 4f,
            bloomIntensity: 0.56f,
            vignetteIntensity: 0.28f,
            splitShadows: new Color(0.39f, 0.45f, 0.58f),
            splitHighlights: new Color(0.58f, 0.51f, 0.44f),
            brazierIntensityScale: 5.5f,
            brazierRangeScale: 3.2f,
            suppressDust: true,
            dustTint: Color.clear,
            hasRain: false,
            hasSnow: false,
            hasStars: true,
            groundTint: new Color(0.92f, 0.95f, 1.0f),
            groundSmoothnessBoost: 0f,
            ambientSound: SoundId.WeatherNight,
            useTrilightAmbient: true,
            ambientSky: new Color(0.18f, 0.25f, 0.42f),
            ambientEquator: new Color(0.13f, 0.17f, 0.28f),
            ambientGround: new Color(0.11f, 0.10f, 0.13f));
    }
}
