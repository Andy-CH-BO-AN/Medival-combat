using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// The game's sound switch, remembered between runs. It sets the listener's volume, so every
    /// sound is covered, also one that starts later; the pause menu's silence is separate
    /// (<see cref="AudioListener.pause"/>).
    /// </summary>
    public static class SoundSettings
    {
        private const string PrefsKey = "settings.sound";

        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(PrefsKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Apply();
            }
        }

        /// <summary>Before the first scene loads, so a silenced game never makes a sound.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Apply() => AudioListener.volume = Enabled && !IsHeadless ? 1f : 0f;

        /// <summary>The built game run without a window, as the build script's smoke check does: nobody is playing.</summary>
        private static bool IsHeadless => Application.isBatchMode && !Application.isEditor;
    }
}
