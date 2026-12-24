using MedievalCombat.Feedback;
using UnityEngine;

namespace MedievalCombat.Sieges
{
    /// <summary>Lets what happens at a siege be heard.</summary>
    internal static class SiegeSounds
    {
        private static CombatAudio _audio;

        public static void Play(SoundId id, Vector3 at, float volume, float pitch, bool matters = false)
        {
            if (_audio == null)
            {
                _audio = Object.FindAnyObjectByType<CombatAudio>();
            }

            if (_audio != null)
            {
                _audio.Play(id, at, volume, pitch, matters);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => _audio = null;
    }
}
