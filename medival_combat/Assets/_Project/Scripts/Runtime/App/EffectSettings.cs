using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DepthOfFieldEffect = UnityEngine.Rendering.Universal.DepthOfField;
using MotionBlurEffect = UnityEngine.Rendering.Universal.MotionBlur;

namespace MedievalCombat.App
{
    /// <summary>
    /// The player's switches for blood, motion blur and depth of field, remembered between runs and
    /// all on until switched off.
    ///
    /// The strength of the two camera effects is set in the render pipeline asset's volume profile
    /// (SampleSceneProfile), where both are inactive, so the scene view and the comparison shots
    /// stay sharp. As the game starts, copies of them go into a global volume of the game's own,
    /// and the switches act on the copies: the profile asset is never written to. They have to stay
    /// in the profile, because a build leaves out the shaders of effects no profile asset sets up.
    /// </summary>
    public static class EffectSettings
    {
        /// <summary>The game object that holds the switched camera effects.</summary>
        public const string VolumeName = "Switched Camera Effects";

        private const string BloodKey = "settings.blood";
        private const string MotionBlurKey = "settings.motionBlur";
        private const string DepthOfFieldKey = "settings.depthOfField";

        private static Volume _volume;

        /// <summary>Raised when the blood switch is set, with its new state.</summary>
        public static event Action<bool> BloodChanged;

        /// <summary>Blood spraying from a cut, and the marks it leaves on the sand.</summary>
        public static bool Blood
        {
            get => Read(BloodKey);
            set
            {
                Write(BloodKey, value);
                BloodChanged?.Invoke(value);
            }
        }

        public static bool MotionBlur
        {
            get => Read(MotionBlurKey);
            set
            {
                Write(MotionBlurKey, value);
                Apply();
            }
        }

        public static bool DepthOfField
        {
            get => Read(DepthOfFieldKey);
            set
            {
                Write(DepthOfFieldKey, value);
                Apply();
            }
        }

        // What the switches read in the menus.
        public static string BloodLabel => Blood ? "血跡：開" : "血跡：關";
        public static string MotionBlurLabel => MotionBlur ? "動態模糊：開" : "動態模糊：關";
        public static string DepthOfFieldLabel => DepthOfField ? "景深：開" : "景深：關";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => BloodChanged = null; // statics survive when domain reload is off

        /// <summary>Puts the camera effects in the state of their switches; also before the first scene loads.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Apply()
        {
            if (_volume == null)
            {
                _volume = CreateVolume();
            }

            Switch<MotionBlurEffect>(MotionBlur);
            Switch<DepthOfFieldEffect>(DepthOfField);
        }

        private static Volume CreateVolume()
        {
            var go = new GameObject(VolumeName);
            UnityEngine.Object.DontDestroyOnLoad(go);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            UniversalRenderPipelineAsset pipeline = UniversalRenderPipeline.asset;
            VolumeProfile source = pipeline != null ? pipeline.volumeProfile : null;
            Copy<MotionBlurEffect>(source, volume.sharedProfile);
            Copy<DepthOfFieldEffect>(source, volume.sharedProfile);
            return volume;
        }

        private static void Copy<T>(VolumeProfile from, VolumeProfile to) where T : VolumeComponent
        {
            if (from != null && from.TryGet(out T effect))
            {
                to.components.Add(UnityEngine.Object.Instantiate(effect));
            }
            else
            {
                Debug.LogWarning($"[EffectSettings] the render pipeline asset's volume profile has no {typeof(T).Name}: its switch does nothing");
            }
        }

        private static void Switch<T>(bool on) where T : VolumeComponent
        {
            if (_volume.sharedProfile.TryGet(out T effect))
            {
                effect.active = on;
            }
        }

        private static bool Read(string key) => PlayerPrefs.GetInt(key, 1) != 0;

        private static void Write(string key, bool on)
        {
            PlayerPrefs.SetInt(key, on ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
