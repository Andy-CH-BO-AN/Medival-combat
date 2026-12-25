using System;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>Every sound the game can play. Append new ids at the end: the library stores them by number.</summary>
    public enum SoundId
    {
        /// <summary>A blade cutting a body.</summary>
        HitFlesh,
        /// <summary>A blade striking armour or a metal shield boss.</summary>
        HitMetal,
        /// <summary>A blade striking a wooden shield, post or prop.</summary>
        HitWood,
        /// <summary>A blade striking the straw of a training dummy.</summary>
        HitStraw,
        /// <summary>Steel on steel: a block or two blades clashing.</summary>
        Block,
        /// <summary>A parry: a brighter ring than a block.</summary>
        Parry,
        /// <summary>A blade glancing off stone or the ground.</summary>
        HitStone,
        /// <summary>A swing or thrust cutting the air.</summary>
        Whoosh,
        /// <summary>A kick or shield bash landing.</summary>
        Thud,
        /// <summary>A fighter hurt.</summary>
        Pain,
        /// <summary>A fighter killed.</summary>
        Death,
        /// <summary>A footstep on sand or earth.</summary>
        StepSand,
        /// <summary>A footstep on stone or anything else.</summary>
        StepStone,
        /// <summary>The crowd murmuring, looped while a colosseum is in the scene.</summary>
        CrowdLoop,
        /// <summary>The crowd roaring at a kill or the end of a duel.</summary>
        CrowdCheer,
        /// <summary>The player won the duel.</summary>
        Victory,
        /// <summary>The player lost the duel.</summary>
        Defeat,
        /// <summary>A bow creaking as it is drawn.</summary>
        BowDraw,
        /// <summary>A bowstring let go.</summary>
        BowRelease,
        /// <summary>An arrow burying itself in wood, straw or sand.</summary>
        ArrowHit,
        /// <summary>Steady rainfall, looped during rain weather.</summary>
        WeatherRain,
        /// <summary>Cold winter wind, looped during snow weather.</summary>
        WeatherSnow,
        /// <summary>Quiet night wind and distant crickets, looped at night.</summary>
        WeatherNight,
        /// <summary>A hoof coming down on earth or grass.</summary>
        HoofDirt,
        /// <summary>A hoof coming down on stone.</summary>
        HoofStone,
        /// <summary>A big cat's or dog's paw coming down.</summary>
        PawStep,
        /// <summary>A hurt horse blowing through its nose.</summary>
        Snort,
        /// <summary>A hurt cat.</summary>
        Hiss,
        /// <summary>A mount's body hitting the ground.</summary>
        MountFall,
        /// <summary>A guard beaten down or run out of strength.</summary>
        GuardBreak,
        /// <summary>One heavy breath, out and in again.</summary>
        Breath,
        /// <summary>The gong that starts a fight.</summary>
        Gong,
        /// <summary>A side's war horn.</summary>
        Horn,
        /// <summary>One stroke of a town's alarm bell.</summary>
        AlarmBell,
        /// <summary>A ram's iron head on a gate.</summary>
        RamBlow,
        /// <summary>Heavy timber that breaks, or drops into its place.</summary>
        WoodCrash,
        /// <summary>A loaded cart or engine of war rolling on.</summary>
        CartCreak,
        /// <summary>One angry man shouting.</summary>
        Shout,
        /// <summary>A sword leaving its scabbard.</summary>
        SwordDraw,
        /// <summary>A mob roaring for a few seconds: it swells and dies away, for another to take over.</summary>
        MobRoar,
    }

    /// <summary>
    /// The game's sound clips and how loud each plays. An id with no clip is simply silent, so the game
    /// runs with any subset of sounds; see Assets/_Project/Audio/ATTRIBUTION.md for where clips come from.
    /// Built by Medieval Combat > Build Sound Library from Audio/Clips/&lt;SoundId&gt;/.
    /// </summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Sound Library", fileName = "SoundLibrary")]
    public sealed class SoundLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public SoundId id;
            [Tooltip("Takes of the same sound; one is picked at random each time.")]
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume;
            [Tooltip("Random pitch change, ± this fraction, so a repeated sound never plays the same take twice.")]
            [Range(0f, 0.3f)] public float pitchSpread;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();

        /// <summary>A random take of <paramref name="id"/> and its volume, or false when it has no clip.</summary>
        public bool TryPick(SoundId id, out AudioClip clip, out float volume, out float pitchSpread)
        {
            foreach (Entry entry in entries)
            {
                if (entry.id != id || entry.clips == null || entry.clips.Length == 0)
                {
                    continue;
                }

                clip = entry.clips[UnityEngine.Random.Range(0, entry.clips.Length)];
                if (clip == null)
                {
                    break;
                }

                volume = entry.volume;
                pitchSpread = entry.pitchSpread;
                return true;
            }

            clip = null;
            volume = 0f;
            pitchSpread = 0f;
            return false;
        }

        /// <summary>Replaces the entries (editor tools and tests).</summary>
        public void SetEntries(Entry[] newEntries) => entries = newEntries ?? Array.Empty<Entry>();
    }
}
