using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Arena;
using MedievalCombat.Environment;
using MedievalCombat.Feedback;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// Verifies the weather system across all seven presets (Clear, Cloudy, Rain, Snow, Dusk,
    /// Dawn, Night): settings persistence, lighting/sky/fog, precipitation/stars, colosseum
    /// braziers and dust, scene wiring, and weather ambient audio.
    /// </summary>
    public class WeatherTests
    {
        private const string DuelPath = "Assets/_Project/Scenes/Duel_Colosseum.unity";
        private const string MenuPath = "Assets/_Project/Scenes/MainMenu.unity";
        private const string ArenaPath = "Assets/_Project/Scenes/M0_Arena.unity";

        private WeatherKind _savedWeather;
        private bool _savedRandom;
        private string _loadedScene;

        [SetUp]
        public void SetUp()
        {
            _savedWeather = WeatherSettings.Selected;
            _savedRandom = WeatherSettings.Random;
            WeatherSettings.Selected = WeatherKind.Clear;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            WeatherSettings.Selected = _savedWeather;
            WeatherSettings.Random = _savedRandom;
            if (_loadedScene != null)
            {
                Scene scene = SceneManager.GetSceneByPath(_loadedScene);
                if (scene.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(scene);
                }

                _loadedScene = null;
            }
        }

        [Test]
        public void WeatherSettings_PersistsSelection_AndResolvesRandom()
        {
            foreach (WeatherKind kind in WeatherSettings.All)
            {
                WeatherSettings.Selected = kind;
                Assert.That(WeatherSettings.Selected, Is.EqualTo(kind));
                Assert.That(WeatherSettings.Random, Is.False);
                Assert.That(WeatherSettings.Resolve(), Is.EqualTo(kind));
                Assert.That(WeatherSettings.Label(kind), Is.Not.Empty);
            }

            WeatherSettings.Random = true;
            Assert.That(WeatherSettings.Random, Is.True);
            var seen = new HashSet<WeatherKind>();
            var rng = new System.Random(42);
            for (int i = 0; i < 64; i++)
            {
                seen.Add(WeatherSettings.Resolve(rng));
            }

            Assert.That(seen.Count, Is.EqualTo(WeatherSettings.All.Length), "random covers every weather");
        }

        [Test]
        public void SkyRotationForYaw_MatchesColosseumAfternoonBaseline()
        {
            Assert.That(WeatherPreset.SkyRotationForYaw(-30f), Is.EqualTo(336f).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator Duel_SwitchesThroughAllSevenWeathers_UpdatingLightingParticlesAndBraziers()
        {
            yield return LoadActive(DuelPath);
            WeatherController weather = Object.FindAnyObjectByType<WeatherController>();
            Assert.That(weather, Is.Not.Null, "Duel_Colosseum has a WeatherController");

            Colosseum colosseum = Object.FindAnyObjectByType<Colosseum>();
            Assert.That(colosseum, Is.Not.Null);
            Light sun = Object.FindObjectsByType<Light>().First(l => l.type == LightType.Directional);
            Light brazier = colosseum.BrazierLights[0];
            float clearBrazierRange = brazier.range;

            foreach (WeatherKind kind in WeatherSettings.All)
            {
                weather.Apply(kind);
                yield return null;

                WeatherPreset preset = WeatherPreset.For(kind);
                Assert.That(weather.Current, Is.EqualTo(kind));
                Assert.That(sun.intensity, Is.EqualTo(preset.SunIntensity).Within(0.01f), $"{kind} sun intensity");
                Assert.That(sun.shadowStrength, Is.EqualTo(preset.ShadowStrength).Within(0.01f), $"{kind} shadow strength");
                Assert.That(RenderSettings.fog, Is.True, $"{kind} fog enabled");
                Assert.That(RenderSettings.fogDensity, Is.EqualTo(preset.FogDensity).Within(1e-4f), $"{kind} fog density");
                Assert.That(RenderSettings.ambientIntensity, Is.EqualTo(preset.AmbientIntensity).Within(0.01f), $"{kind} ambient");

                Assert.That(weather.RainSystem.gameObject.activeSelf, Is.EqualTo(preset.HasRain), $"{kind} rain");
                Assert.That(weather.SplashSystem.gameObject.activeSelf, Is.EqualTo(preset.HasRain), $"{kind} splashes");
                Assert.That(weather.SnowSystem.gameObject.activeSelf, Is.EqualTo(preset.HasSnow), $"{kind} snow");
                Assert.That(weather.StarSystem.gameObject.activeSelf, Is.EqualTo(preset.HasStars), $"{kind} stars");

                Assert.That(brazier.range, Is.EqualTo(clearBrazierRange * preset.BrazierRangeScale).Within(0.05f), $"{kind} brazier range");
                if (brazier.TryGetComponent(out FireFlicker flicker))
                {
                    Assert.That(flicker.IntensityScale, Is.EqualTo(preset.BrazierIntensityScale).Within(0.01f), $"{kind} brazier scale");
                }
            }

            // Returning to Clear restores dust and baseline brazier scale.
            weather.Apply(WeatherKind.Clear);
            yield return null;
            ParticleSystem dust = colosseum.GetComponentsInChildren<ParticleSystem>().First(p => p.name == "Dust");
            Assert.That(dust.isPlaying, Is.True, "dust resumes on Clear");
            Assert.That(brazier.range, Is.EqualTo(clearBrazierRange).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator MainMenu_LivePreviewsSelectedWeather()
        {
            yield return LoadActive(MenuPath);
            WeatherController weather = Object.FindAnyObjectByType<WeatherController>();
            Assert.That(weather, Is.Not.Null, "MainMenu has a WeatherController");
            Assert.That(weather.Current, Is.EqualTo(WeatherKind.Clear));

            WeatherSettings.Selected = WeatherKind.Snow;
            yield return null;
            Assert.That(weather.Current, Is.EqualTo(WeatherKind.Snow));
            Assert.That(weather.SnowSystem.gameObject.activeSelf, Is.True);

            WeatherSettings.Selected = WeatherKind.Night;
            yield return null;
            Assert.That(weather.Current, Is.EqualTo(WeatherKind.Night));
            Assert.That(weather.SnowSystem.gameObject.activeSelf, Is.False);
            Assert.That(weather.StarSystem.gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator TrainingArena_AppliesSavedWeatherOnLoad()
        {
            WeatherSettings.Selected = WeatherKind.Rain;
            yield return LoadActive(ArenaPath);
            WeatherController weather = Object.FindAnyObjectByType<WeatherController>();
            Assert.That(weather, Is.Not.Null, "M0_Arena has a WeatherController");
            Assert.That(weather.Current, Is.EqualTo(WeatherKind.Rain));
            Assert.That(weather.RainSystem.gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator CombatAudio_PlaysWeatherLoopsForRainSnowAndNight()
        {
            yield return LoadActive(DuelPath);
            WeatherController weather = Object.FindAnyObjectByType<WeatherController>();
            CombatAudio audio = Object.FindAnyObjectByType<CombatAudio>();
            Assert.That(audio, Is.Not.Null);

            var played = new List<SoundId>();
            audio.Played += (id, _) => played.Add(id);

            weather.Apply(WeatherKind.Rain);
            yield return null;
            Assert.That(played, Has.Member(SoundId.WeatherRain));

            weather.Apply(WeatherKind.Snow);
            yield return null;
            Assert.That(played, Has.Member(SoundId.WeatherSnow));

            weather.Apply(WeatherKind.Night);
            yield return null;
            Assert.That(played, Has.Member(SoundId.WeatherNight));

            played.Clear();
            weather.Apply(WeatherKind.Clear);
            yield return null;
            Assert.That(played, Has.No.Member(SoundId.WeatherRain));
            Assert.That(played, Has.No.Member(SoundId.WeatherSnow));
            Assert.That(played, Has.No.Member(SoundId.WeatherNight));
        }

        private IEnumerator LoadActive(string path)
        {
#if UNITY_EDITOR
            _loadedScene = path;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path,
                new LoadSceneParameters(LoadSceneMode.Additive));
            Scene scene = SceneManager.GetSceneByPath(path);
            SceneManager.SetActiveScene(scene);
            yield return null;
#else
            Assert.Ignore("needs the editor to load scenes by path");
            yield break;
#endif
        }
    }
}
