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

        /// <summary>From here on the picture does not blur what is far, or what he turns past, at all.</summary>
        private const float AllClear = 0.97f;

        private static Volume _volume;
        // As the profile has them.
        private static float _smears, _blursFrom, _blursTo;
        private static float _clear;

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
        private static void ResetOnDomainLoad() => (BloodChanged, _clear) = (null, 0f); // statics survive when domain reload is off

        /// <summary>Puts the camera effects in the state of their switches; also before the first scene loads.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Apply()
        {
            if (_volume == null)
            {
                _volume = CreateVolume();
            }

            Show();
        }

        /// <summary>
        /// The player aims at something far off and his eyes settle on it: what is far comes out of the blur, and
        /// turning smears it less. The switches keep what they are set to.
        /// </summary>
        /// <param name="share">0: as switched. 1: all of it is clear.</param>
        public static void LookFar(float share)
        {
            share = Mathf.Clamp01(share);
            if (_volume != null && !Mathf.Approximately(share, _clear))
            {
                _clear = share;
                Show();
            }
        }

        private static void Show()
        {
            float left = 1f - _clear;
            bool any = _clear < AllClear;
            if (_volume.sharedProfile.TryGet(out MotionBlurEffect smear))
            {
                smear.active = any && MotionBlur;
                smear.intensity.value = _smears * left;
            }

            if (_volume.sharedProfile.TryGet(out DepthOfFieldEffect blur))
            {
                blur.active = any && DepthOfField;
                blur.gaussianStart.value = _blursFrom / Mathf.Max(left, 0.01f); // it draws back into the distance
                blur.gaussianEnd.value = _blursTo / Mathf.Max(left, 0.01f);
            }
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
            if (volume.sharedProfile.TryGet(out MotionBlurEffect smear))
            {
                _smears = smear.intensity.value;
            }

            if (volume.sharedProfile.TryGet(out DepthOfFieldEffect blur))
            {
                (_blursFrom, _blursTo) = (blur.gaussianStart.value, blur.gaussianEnd.value);
            }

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

        private static bool Read(string key) => PlayerPrefs.GetInt(key, 1) != 0;

        private static void Write(string key, bool on)
        {
            PlayerPrefs.SetInt(key, on ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
