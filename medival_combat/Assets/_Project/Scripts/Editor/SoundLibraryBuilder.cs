using System;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Feedback;
using UnityEditor;
using UnityEngine;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Fills Audio/SoundLibrary.asset from the clips in Audio/Clips/&lt;SoundId&gt;/ (see
    /// Audio/ATTRIBUTION.md): every clip in a sound's folder becomes one of its takes. A sound with an
    /// empty or missing folder stays silent.
    /// </summary>
    public static class SoundLibraryBuilder
    {
        public const string LibraryPath = "Assets/_Project/Audio/SoundLibrary.asset";
        private const string ClipsFolder = "Assets/_Project/Audio/Clips";

        /// <summary>Playback level of each sound (clips are normalised to a -1 dBFS peak) before distance.</summary>
        private static readonly Dictionary<SoundId, float> Volume = new Dictionary<SoundId, float>
        {
            { SoundId.HitFlesh, 0.6f }, { SoundId.HitMetal, 0.55f }, { SoundId.HitWood, 0.6f }, { SoundId.HitStraw, 0.5f },
            { SoundId.Block, 0.7f }, { SoundId.Parry, 0.65f }, { SoundId.HitStone, 0.5f }, { SoundId.Whoosh, 0.35f },
            { SoundId.Thud, 0.55f }, { SoundId.Pain, 0.5f }, { SoundId.Death, 0.55f }, { SoundId.StepSand, 0.22f },
            { SoundId.StepStone, 0.22f }, { SoundId.CrowdLoop, 0.3f }, { SoundId.CrowdCheer, 0.5f },
            { SoundId.Victory, 0.6f }, { SoundId.Defeat, 0.6f },
            { SoundId.BowDraw, 0.3f }, { SoundId.BowRelease, 0.55f }, { SoundId.ArrowHit, 0.6f },
            { SoundId.WeatherRain, 0.28f }, { SoundId.WeatherSnow, 0.22f }, { SoundId.WeatherNight, 0.20f },
            { SoundId.HoofDirt, 0.42f }, { SoundId.HoofStone, 0.36f }, { SoundId.PawStep, 0.3f },
            { SoundId.Snort, 0.45f }, { SoundId.Hiss, 0.4f }, { SoundId.MountFall, 0.65f },
            { SoundId.GuardBreak, 0.75f }, { SoundId.Breath, 0.28f }, { SoundId.Gong, 0.7f }, { SoundId.Horn, 0.6f }, { SoundId.AlarmBell, 0.7f },
            { SoundId.RamBlow, 0.85f }, { SoundId.WoodCrash, 0.75f }, { SoundId.CartCreak, 0.32f },
            { SoundId.Shout, 0.5f }, { SoundId.SwordDraw, 0.4f }, { SoundId.MobRoar, 0.5f },
        };

        [MenuItem("Medieval Combat/Build Sound Library")]
        public static void BuildMenu()
        {
            Build();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Loads the library, building it first if it is missing.</summary>
        public static SoundLibrary Load()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            return library != null ? library : Build();
        }

        public static SoundLibrary Build()
        {
            var library = AssetDatabase.LoadAssetAtPath<SoundLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<SoundLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            var entries = new List<SoundLibrary.Entry>();
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                string folder = $"{ClipsFolder}/{id}";
                AudioClip[] clips = AssetDatabase.IsValidFolder(folder)
                    ? AssetDatabase.FindAssets("t:AudioClip", new[] { folder })
                        .Select(AssetDatabase.GUIDToAssetPath)
                        .OrderBy(path => path, StringComparer.Ordinal)
                        .Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
                        .Where(clip => clip != null)
                        .ToArray()
                    : Array.Empty<AudioClip>();
                bool steady = id == SoundId.CrowdLoop || id == SoundId.CrowdCheer || id == SoundId.Victory || id == SoundId.Defeat
                    || id == SoundId.WeatherRain || id == SoundId.WeatherSnow || id == SoundId.WeatherNight
                    || id == SoundId.Gong || id == SoundId.Horn || id == SoundId.AlarmBell || id == SoundId.MobRoar;
                bool step = id == SoundId.StepSand || id == SoundId.StepStone
                    || id == SoundId.HoofDirt || id == SoundId.HoofStone || id == SoundId.PawStep;
                entries.Add(new SoundLibrary.Entry
                {
                    id = id,
                    clips = clips,
                    volume = Volume.TryGetValue(id, out float volume) ? volume : 0.5f,
                    pitchSpread = steady ? 0f : step ? 0.1f : id == SoundId.Breath ? 0.05f : 0.06f,
                });
            }

            library.SetEntries(entries.ToArray());
            EditorUtility.SetDirty(library);
            return library;
        }
    }
}
