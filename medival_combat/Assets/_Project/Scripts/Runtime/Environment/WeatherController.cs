using System;
using System.Collections;
using System.Collections.Generic;
using MedievalCombat.Arena;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MedievalCombat.Environment
{
    /// <summary>
    /// Applies a <see cref="WeatherPreset"/> to the scene: directional sun/moon light, a runtime
    /// copy of the panoramic skybox, skybox ambient light, exponential fog, a global URP
    /// post-processing override volume, brazier boost and dust control, subtle ground
    /// wet/frost tinting via <see cref="MaterialPropertyBlock"/>, and precipitation/star particles.
    ///
    /// Built to work cleanly in both PlayMode and EditMode (for screenshot captures): every
    /// generated child object and material instance uses <see cref="HideFlags.DontSave"/> so saved
    /// scene and material assets are never dirtied.
    /// </summary>
    public sealed class WeatherController : MonoBehaviour
    {
        [Tooltip("Directional light acting as sun or moon. Auto-discovered if left empty.")]
        [SerializeField] private Light sun;
        [Tooltip("Panoramic skybox material cloned at runtime for tint, exposure and rotation.")]
        [SerializeField] private Material skyMaterial;
        [Tooltip("Soft alpha particle material used for rain streaks, splashes and snow.")]
        [SerializeField] private Material particleMaterial;
        [Tooltip("Additive particle material (fog-exempt) used for the night starfield.")]
        [SerializeField] private Material starMaterial;
        [Tooltip("Read WeatherSettings on Start and listen to WeatherSettings.Changed.")]
        [SerializeField] private bool followSettings = true;
        [Tooltip("An open field instead of the arena: clear weather is the light the scene was built with, the haze is thinner over the long views, and there is more light from the sky.")]
        [SerializeField] private bool openField;

        /// <summary>The presets' haze is made for the arena, 80 m across; the far woods stand 200 m away.</summary>
        private const float OpenFieldFog = 0.45f;
        /// <summary>No stands around that keep the sky's light out.</summary>
        private const float OpenFieldAmbient = 1.4f;
        /// <summary>No fire bowls either: at night the moon and the sky have to show the opponent.</summary>
        private const float OpenFieldNight = 2.4f;

        private const string WeatherRootName = "~Weather";
        private const uint WeatherSeed = 73u;

        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly int RotationId = Shader.PropertyToID("_Rotation");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private static readonly string[] TintedArenaObjects = { "Ground", "DuelRing" };

        private bool _hasBuiltLight;
        private Quaternion _builtSunTurn;
        private Color _builtSunColor;
        private float _builtSunIntensity, _builtShadowStrength, _builtAmbient, _builtFog;
        private Terrain _terrain;
        private Material _originalSkybox;
        private bool _capturedOriginalSkybox;
        private Material _skyInstance;

        private Transform _root;
        private Transform _precipFollow;
        private Transform _starsFollow;
        private ParticleSystem _rain;
        private ParticleSystem _splashes;
        private ParticleSystem _snow;
        private ParticleSystem _stars;

        private Volume _volume;
        private VolumeProfile _profile;
        private ColorAdjustments _colorAdjustments;
        private WhiteBalance _whiteBalance;
        private Bloom _bloom;
        private Vignette _vignette;
        private SplitToning _splitToning;

        private readonly Dictionary<Light, float> _brazierBaseRanges = new Dictionary<Light, float>();
        private readonly List<MeshRenderer> _tintedRenderers = new List<MeshRenderer>();
        private MaterialPropertyBlock _propertyBlock;
        private Coroutine _probeRefresh;
        private IWeatherScenery _scenery;

        /// <summary>The controller in the currently active scene (or most recently enabled).</summary>
        public static WeatherController Active { get; private set; }

        /// <summary>Raised whenever any controller finishes applying a weather preset.</summary>
        public static event Action<WeatherKind> AnyWeatherApplied;

        public WeatherKind Current { get; private set; } = WeatherKind.Clear;
        public WeatherPreset CurrentPreset => WeatherPreset.For(Current);
        public ParticleSystem RainSystem => _rain;
        public ParticleSystem SplashSystem => _splashes;
        public ParticleSystem SnowSystem => _snow;
        public ParticleSystem StarSystem => _stars;

        public void Configure(Light directionalLight, Material sky, Material particles, Material stars, bool follow = true)
        {
            sun = directionalLight;
            skyMaterial = sky;
            particleMaterial = particles;
            starMaterial = stars;
            followSettings = follow;
        }

        public void SetOpenField(bool open) => openField = open;

        private void OnEnable()
        {
            Active = this;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            if (followSettings)
            {
                WeatherSettings.Changed -= OnSettingsChanged;
                WeatherSettings.Changed += OnSettingsChanged;
            }
        }

        private void Start()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            Current = followSettings ? WeatherSettings.Resolve() : Current;
            if (gameObject.scene == SceneManager.GetActiveScene())
            {
                Apply(Current);
            }
            else
            {
                // Loaded additively in a test: still configure scene-local visuals/particles,
                // while waiting for activeSceneChanged before writing global RenderSettings.
                ApplyLocalOnly(Current);
            }
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            WeatherSettings.Changed -= OnSettingsChanged;
            if (Active == this)
            {
                Active = null;
            }

            if (_probeRefresh != null)
            {
                StopCoroutine(_probeRefresh);
                _probeRefresh = null;
            }
        }

        private void OnDestroy()
        {
            ClearGroundTints();
            RestoreBraziers();
            if (_capturedOriginalSkybox && gameObject.scene == SceneManager.GetActiveScene())
            {
                RenderSettings.skybox = _originalSkybox;
            }

            DestroyRuntime(_skyInstance);
            DestroyRuntime(_profile);
            if (_root != null)
            {
                DestroyRuntime(_root.gameObject);
                _root = null;
            }
        }

        private void LateUpdate()
        {
            if (_root == null)
            {
                return;
            }

            Camera cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            Vector3 pos = cam.transform.position;
            FollowWithPrecipitation(pos);

            if (_starsFollow != null)
            {
                _starsFollow.position = pos;
            }
        }

        private void OnActiveSceneChanged(Scene previous, Scene next)
        {
            if (next == gameObject.scene && isActiveAndEnabled)
            {
                Apply(Current);
            }
        }

        private void OnSettingsChanged(WeatherKind weather)
        {
            if (isActiveAndEnabled)
            {
                Apply(weather);
            }
        }

        /// <summary>Applies <paramref name="weather"/> to lighting, sky, fog, post-processing, arena and particles.</summary>
        public void Apply(WeatherKind weather, bool simulateParticles = false)
        {
            Current = weather;
            WeatherPreset preset = WeatherPreset.For(weather);

            ApplySun(preset);
            ApplySkyAndFog(preset);
            ApplyPostProcessing(preset);
            ApplySceneryDetails(preset);
            ApplyGroundTint(preset);
            ApplyParticles(preset, simulateParticles || !Application.isPlaying || Time.timeScale == 0f);
            RefreshLightingAndProbe();

            AnyWeatherApplied?.Invoke(weather);
        }

        private void ApplyLocalOnly(WeatherKind weather)
        {
            WeatherPreset preset = WeatherPreset.For(weather);
            ApplySun(preset);
            ApplyPostProcessing(preset);
            ApplySceneryDetails(preset);
            ApplyGroundTint(preset);
            ApplyParticles(preset, simulateNow: false);
            AnyWeatherApplied?.Invoke(weather);
        }

        // ------------------------------------------------------------------ sun, sky, fog

        private void ApplySun(WeatherPreset preset)
        {
            if (sun == null)
            {
                sun = FindDirectionalLight();
            }

            if (sun == null)
            {
                return;
            }

            if (!_hasBuiltLight)
            {
                _hasBuiltLight = true;
                _builtSunTurn = sun.transform.rotation;
                _builtSunColor = sun.color;
                _builtSunIntensity = sun.intensity;
                _builtShadowStrength = sun.shadowStrength;
            }

            if (openField && preset.Kind == WeatherKind.Clear)
            {
                sun.transform.rotation = _builtSunTurn;
                sun.color = _builtSunColor;
                sun.intensity = _builtSunIntensity;
                sun.shadowStrength = _builtShadowStrength;
                return;
            }

            sun.transform.rotation = Quaternion.Euler(preset.SunEuler);
            sun.color = preset.SunColor;
            sun.intensity = preset.SunIntensity * (openField && preset.Kind == WeatherKind.Night ? OpenFieldNight : 1f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = preset.ShadowStrength;
        }

        private void ApplySkyAndFog(WeatherPreset preset)
        {
            if (!_capturedOriginalSkybox)
            {
                _originalSkybox = RenderSettings.skybox;
                _builtAmbient = RenderSettings.ambientIntensity;
                _builtFog = RenderSettings.fogDensity;
                _capturedOriginalSkybox = true;
            }

            Material sourceSky = skyMaterial != null ? skyMaterial : _originalSkybox;
            if (sourceSky != null)
            {
                if (_skyInstance == null)
                {
                    _skyInstance = new Material(sourceSky)
                    {
                        name = sourceSky.name + " (Weather)",
                        hideFlags = HideFlags.DontSave,
                    };
                }

                if (_skyInstance.HasProperty(TintId))
                {
                    _skyInstance.SetColor(TintId, preset.SkyTint);
                }

                if (_skyInstance.HasProperty(ExposureId))
                {
                    _skyInstance.SetFloat(ExposureId, preset.SkyExposure);
                }

                if (_skyInstance.HasProperty(RotationId))
                {
                    _skyInstance.SetFloat(RotationId, preset.SkyRotation);
                }

                RenderSettings.skybox = _skyInstance;
            }

            float ambient = Ambient(preset.AmbientIntensity, Scenery?.AmbientScale ?? 1f);
            if (preset.UseTrilightAmbient)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = preset.AmbientSky;
                RenderSettings.ambientEquatorColor = preset.AmbientEquator;
                RenderSettings.ambientGroundColor = preset.AmbientGround;
                RenderSettings.ambientIntensity = ambient;
            }
            else
            {
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.ambientIntensity = ambient;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = preset.FogColor;
            RenderSettings.fogDensity = preset.FogDensity;
            if (openField)
            {
                bool clear = preset.Kind == WeatherKind.Clear;
                RenderSettings.fogDensity = clear ? _builtFog : preset.FogDensity * OpenFieldFog;
                RenderSettings.ambientIntensity = clear ? _builtAmbient : preset.AmbientIntensity * OpenFieldAmbient;
                if (preset.UseTrilightAmbient)
                {
                    RenderSettings.ambientSkyColor = preset.AmbientSky * OpenFieldNight;
                    RenderSettings.ambientEquatorColor = preset.AmbientEquator * OpenFieldNight;
                    RenderSettings.ambientGroundColor = preset.AmbientGround * OpenFieldNight;
                }
            }
        }

        /// <summary>Snow lifts deep shade; under an overcast sky, where the shade is bright already, hardly.</summary>
        private static float Ambient(float intensity, float scale) =>
            Mathf.Min(intensity * scale, intensity + (scale - 1f) * 2.3f * Mathf.Max(0f, 1f - intensity));

        /// <summary>The surroundings look different now: renders what metal and marble mirror once more.</summary>
        public void MirrorAgain() => RefreshLightingAndProbe();

        private void RefreshLightingAndProbe()
        {
            DynamicGI.UpdateEnvironment();

            IWeatherScenery scenery = Scenery;
            if (scenery == null || scenery.ReflectionProbe == null)
            {
                return;
            }

            if (!Application.isPlaying)
            {
                scenery.ReflectionProbe.RenderProbe();
                return;
            }

            if (_probeRefresh != null)
            {
                StopCoroutine(_probeRefresh);
            }

            _probeRefresh = StartCoroutine(RenderProbeNextFrames(scenery.ReflectionProbe));
        }

        private IEnumerator RenderProbeNextFrames(ReflectionProbe probe)
        {
            yield return null;
            yield return null;
            if (probe != null)
            {
                probe.RenderProbe();
            }

            _probeRefresh = null;
        }

        // ------------------------------------------------------------------ post-processing

        private void EnsureRoot()
        {
            if (_root != null)
            {
                return;
            }

            Transform existing = transform.Find(WeatherRootName);
            if (existing != null)
            {
                DestroyRuntime(existing.gameObject);
            }

            var go = new GameObject(WeatherRootName) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            _root = go.transform;
        }

        private void EnsureVolume()
        {
            if (_volume != null && _profile != null)
            {
                return;
            }

            EnsureRoot();
            var go = new GameObject("WeatherVolume") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_root, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 10f;

            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.hideFlags = HideFlags.DontSave;
            _colorAdjustments = _profile.Add<ColorAdjustments>(true);
            _whiteBalance = _profile.Add<WhiteBalance>(true);
            _bloom = _profile.Add<Bloom>(true);
            _vignette = _profile.Add<Vignette>(true);
            _splitToning = _profile.Add<SplitToning>(true);
            _volume.sharedProfile = _profile;
        }

        private void ApplyPostProcessing(WeatherPreset preset)
        {
            EnsureVolume();
            if (!preset.OverridePostProcess)
            {
                _volume.weight = 0f;
                return;
            }

            _volume.weight = 1f;

            _colorAdjustments.postExposure.Override(preset.PostExposure);
            _colorAdjustments.contrast.Override(preset.Contrast);
            _colorAdjustments.saturation.Override(preset.Saturation);

            _whiteBalance.temperature.Override(preset.Temperature);
            _whiteBalance.tint.Override(preset.Tint);

            _bloom.intensity.Override(preset.BloomIntensity);
            _vignette.intensity.Override(preset.VignetteIntensity);

            _splitToning.shadows.Override(preset.SplitShadows);
            _splitToning.highlights.Override(preset.SplitHighlights);
        }

        // ------------------------------------------------------------------ fires, dust, ground

        private void ApplySceneryDetails(WeatherPreset preset)
        {
            IWeatherScenery scenery = Scenery;
            if (scenery == null)
            {
                return;
            }

            foreach (Light brazier in scenery.BrazierLights)
            {
                if (brazier == null)
                {
                    continue;
                }

                if (!_brazierBaseRanges.TryGetValue(brazier, out float baseRange))
                {
                    baseRange = brazier.range;
                    _brazierBaseRanges[brazier] = baseRange;
                }

                brazier.range = baseRange * preset.BrazierRangeScale;
                if (brazier.TryGetComponent(out FireFlicker flicker))
                {
                    flicker.IntensityScale = preset.BrazierIntensityScale;
                }
            }

            Transform dustTransform = scenery.Generated != null ? scenery.Generated.Find("Dust") : null;
            if (dustTransform != null && dustTransform.TryGetComponent(out ParticleSystem dust))
            {
                if (preset.SuppressDust)
                {
                    dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                else
                {
                    ParticleSystem.MainModule main = dust.main;
                    Color baseA = new Color(1f, 0.93f, 0.8f, 0.35f) * preset.DustTint;
                    Color baseB = new Color(0.9f, 0.82f, 0.68f, 0.2f) * preset.DustTint;
                    main.startColor = new ParticleSystem.MinMaxGradient(baseA, baseB);
                    if (Application.isPlaying && !dust.isPlaying)
                    {
                        dust.Play();
                    }
                }
            }
        }

        private void RestoreBraziers()
        {
            foreach (KeyValuePair<Light, float> pair in _brazierBaseRanges)
            {
                if (pair.Key == null)
                {
                    continue;
                }

                pair.Key.range = pair.Value;
                if (pair.Key.TryGetComponent(out FireFlicker flicker))
                {
                    flicker.IntensityScale = 1f;
                }
            }

            _brazierBaseRanges.Clear();
        }

        /// <summary>More ground has been laid since the weather was applied (the city, in a duel): wet that too.</summary>
        public void WetTheGround() => ApplyGroundTint(CurrentPreset);

        private void ApplyGroundTint(WeatherPreset preset)
        {
            ClearGroundTints();
            bool needsTint = preset.GroundTint != Color.white || preset.GroundSmoothnessBoost > 0.001f;
            if (!needsTint)
            {
                return;
            }

            _propertyBlock ??= new MaterialPropertyBlock();

            IWeatherScenery scenery = Scenery;
            if (scenery != null && scenery.Generated != null)
            {
                foreach (string partName in scenery.GroundParts)
                {
                    Transform child = scenery.Generated.Find(partName);
                    if (child != null && child.TryGetComponent(out MeshRenderer renderer))
                    {
                        TintRenderer(renderer, preset.GroundTint, preset.GroundSmoothnessBoost);
                    }
                }
            }
            else
            {
                foreach (GameObject rootObj in gameObject.scene.GetRootGameObjects())
                {
                    foreach (MeshRenderer renderer in rootObj.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (Array.IndexOf(TintedArenaObjects, renderer.gameObject.name) >= 0)
                        {
                            TintRenderer(renderer, preset.GroundTint, preset.GroundSmoothnessBoost);
                        }
                    }
                }
            }
        }

        private void TintRenderer(MeshRenderer renderer, Color tintMultiplier, float smoothnessBoost)
        {
            Material mat = renderer.sharedMaterial;
            if (mat == null)
            {
                return;
            }

            _propertyBlock.Clear();
            if (mat.HasProperty(BaseColorId))
            {
                Color orig = mat.GetColor(BaseColorId);
                _propertyBlock.SetColor(BaseColorId, new Color(orig.r * tintMultiplier.r, orig.g * tintMultiplier.g, orig.b * tintMultiplier.b, orig.a));
            }

            if (smoothnessBoost > 0.001f && mat.HasProperty(SmoothnessId))
            {
                float origSmooth = mat.GetFloat(SmoothnessId);
                _propertyBlock.SetFloat(SmoothnessId, Mathf.Clamp01(origSmooth + smoothnessBoost));
            }

            renderer.SetPropertyBlock(_propertyBlock);
            _tintedRenderers.Add(renderer);
        }

        private void ClearGroundTints()
        {
            foreach (MeshRenderer renderer in _tintedRenderers)
            {
                if (renderer != null)
                {
                    renderer.SetPropertyBlock(null);
                }
            }

            _tintedRenderers.Clear();
        }

        // ------------------------------------------------------------------ particles (rain, snow, stars)

        private void ApplyParticles(WeatherPreset preset, bool simulateNow)
        {
            EnsureParticles();
            SyncFollowPosition();

            SetParticleActive(_rain, preset.HasRain, simulateNow, 2f);
            SetParticleActive(_splashes, preset.HasRain, simulateNow, 1f);
            SetParticleActive(_snow, preset.HasSnow, simulateNow, 6f);
            SetStarsActive(preset.HasStars);
        }

        private void SyncFollowPosition()
        {
            Camera cam = Camera.main;
            Vector3 pos = cam != null ? cam.transform.position : Vector3.zero;
            FollowWithPrecipitation(pos);

            if (_starsFollow != null)
            {
                _starsFollow.position = pos;
            }
        }

        /// <summary>Rain and snow fall round the camera, from the ground there up; not indoors.</summary>
        private void FollowWithPrecipitation(Vector3 camera)
        {
            if (_precipFollow == null)
            {
                return;
            }

            // Every frame: only the scenery found when the weather was applied. Where there is none, a search
            // goes through every bone of every soldier.
            IWeatherScenery scenery = _scenery is UnityEngine.Object known && known != null ? _scenery : null;
            bool outdoors = scenery == null || !scenery.Sheltered(camera);
            if (_precipFollow.gameObject.activeSelf != outdoors)
            {
                _precipFollow.gameObject.SetActive(outdoors);
            }

            _precipFollow.position = new Vector3(camera.x, scenery != null ? scenery.GroundHeight(camera) : GroundHeight(camera), camera.z);
        }

        private static void SetParticleActive(ParticleSystem system, bool active, bool simulateNow, float simulateSeconds)
        {
            if (system == null)
            {
                return;
            }

            system.gameObject.SetActive(active);
            if (!active)
            {
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }

            if (simulateNow)
            {
                system.Clear(true);
                system.Simulate(simulateSeconds, true, true);
                if (Application.isPlaying)
                {
                    system.Play(true);
                }
            }
            else if (Application.isPlaying && !system.isPlaying)
            {
                system.Play(true);
            }
        }

        private void SetStarsActive(bool active)
        {
            if (_stars == null)
            {
                return;
            }

            _stars.gameObject.SetActive(active);
            if (!active)
            {
                _stars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }

            _stars.Clear(true);
            _stars.Simulate(0.1f, true, true);
            if (Application.isPlaying)
            {
                _stars.Play(true);
            }
        }

        private void EnsureParticles()
        {
            if (_precipFollow != null)
            {
                return;
            }

            EnsureRoot();

            var precip = new GameObject("Precipitation") { hideFlags = HideFlags.DontSave };
            precip.transform.SetParent(_root, false);
            _precipFollow = precip.transform;

            var starsHolder = new GameObject("StarsHolder") { hideFlags = HideFlags.DontSave };
            starsHolder.transform.SetParent(_root, false);
            _starsFollow = starsHolder.transform;

            if (particleMaterial != null)
            {
                _rain = BuildRain(_precipFollow, particleMaterial);
                _splashes = BuildSplashes(_precipFollow, particleMaterial);
                _snow = BuildSnow(_precipFollow, particleMaterial);
            }

            Material starMat = starMaterial != null ? starMaterial : particleMaterial;
            if (starMat != null)
            {
                _stars = BuildStars(_starsFollow, starMat);
            }
        }

        private static ParticleSystem BuildRain(Transform parent, Material material)
        {
            var go = new GameObject("Rain") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 14f, 0f);
            go.SetActive(false);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = WeatherSeed;

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.prewarm = true;
            main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.68f, 0.85f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.025f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.78f, 0.86f, 0.95f, 0.28f),
                new Color(0.88f, 0.94f, 1f, 0.46f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 2600;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 2400f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(19f, 1.5f, 19f);

            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-2.4f, -1.8f);
            velocity.y = new ParticleSystem.MinMaxCurve(-21f, -18f);
            velocity.z = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);

            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.032f;
            renderer.lengthScale = 1.2f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private static ParticleSystem BuildSplashes(Transform parent, Material material)
        {
            var go = new GameObject("RainSplashes") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            go.SetActive(false);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = WeatherSeed + 1u;

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.prewarm = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.83f, 0.90f, 0.28f),
                new Color(0.88f, 0.93f, 0.98f, 0.42f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 240;
            main.gravityModifier = 1.1f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 220f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 18f, 0.04f);

            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private static ParticleSystem BuildSnow(Transform parent, Material material)
        {
            var go = new GameObject("Snow") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 12.5f, 0f);
            go.SetActive(false);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = WeatherSeed + 2u;

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.prewarm = true;
            main.duration = 6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.2f, 8.2f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.048f, 0.11f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.94f, 0.97f, 1f, 0.72f),
                new Color(1f, 1f, 1f, 0.94f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4800;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 680f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 3f, 22f);

            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-1.0f, -0.35f);
            velocity.y = new ParticleSystem.MinMaxCurve(-2.4f, -1.5f);
            velocity.z = new ParticleSystem.MinMaxCurve(0.15f, 0.65f);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.65f;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.25f;

            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(1f, 0.82f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private static ParticleSystem BuildStars(Transform parent, Material material)
        {
            var go = new GameObject("Stars") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            // Hemisphere emits along +Z; rotate -90 around X so the star dome arches overhead (+Y).
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            go.SetActive(false);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = WeatherSeed + 3u;

            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = 99999f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.8f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.84f, 0.92f, 1f, 0.85f),
                new Color(1f, 0.97f, 0.88f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 420;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 400) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 230f;
            shape.radiusThickness = 0.06f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        // ------------------------------------------------------------------ scene lookups

        /// <summary>Rain falls to the ground under the camera: the field has slopes, the arena is flat.</summary>
        private float GroundHeight(Vector3 at)
        {
            if (!openField)
            {
                return 0f;
            }

            if (_terrain == null)
            {
                foreach (Terrain terrain in Terrain.activeTerrains)
                {
                    if (terrain.gameObject.scene == gameObject.scene)
                    {
                        _terrain = terrain;
                    }
                }
            }

            return _terrain != null ? _terrain.transform.position.y + _terrain.SampleHeight(at) : 0f;
        }

        private Light FindDirectionalLight()
        {
            foreach (GameObject rootObj in gameObject.scene.GetRootGameObjects())
            {
                foreach (Light light in rootObj.GetComponentsInChildren<Light>(true))
                {
                    if (light.type == LightType.Directional)
                    {
                        return light;
                    }
                }
            }

            return null;
        }

        /// <summary>The generated place this weather falls on, if the scene has one.</summary>
        private IWeatherScenery Scenery
        {
            get
            {
                if (_scenery is UnityEngine.Object known && known != null)
                {
                    return _scenery;
                }

                _scenery = null;
                foreach (GameObject rootObj in gameObject.scene.GetRootGameObjects())
                {
                    _scenery = rootObj.GetComponentInChildren<IWeatherScenery>(true);
                    if (_scenery != null)
                    {
                        break;
                    }
                }

                return _scenery;
            }
        }

        private static void DestroyRuntime(UnityEngine.Object obj)
        {
            if (obj == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
