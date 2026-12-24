using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// What a fight announces to everybody's ears: a light stroke on the gong for each second before it
    /// starts and a full one as it does, and in a battle the horn of a side that is half down, twice when it
    /// is nearly done for.
    /// </summary>
    public sealed class FightSignals
    {
        private readonly int[] _blown = new int[2];
        private CombatAudio _audio;
        private int _counted = int.MaxValue;
        private readonly float[] _again = { float.PositiveInfinity, float.PositiveInfinity }; // the second call, of each side
        private readonly Vector3[] _againAt = new Vector3[2];

        /// <summary>The countdown is also written: by choice, or because nothing can be heard.</summary>
        public static bool WritesCountdown => CueSettings.Style != CueStyle.Body || !SoundSettings.Enabled;

        /// <summary>Call every frame of the countdown, and with 0 when it is over.</summary>
        public void CountDown(float remaining, Vector3 at)
        {
            int left = Mathf.CeilToInt(remaining);
            if (left >= _counted)
            {
                return;
            }

            _counted = left;
            if (left > 0)
            {
                Sound(SoundId.Gong, at, CueTuning.GongLight, CueTuning.GongLightPitch);
            }
            else
            {
                Sound(SoundId.Gong, at, 1f, 1f);
            }
        }

        /// <summary>A side has fewer men now. Blows its horn at half, and twice at its last.</summary>
        public void Standing(bool mine, int standing, int ofAll, Vector3 at)
        {
            int side = mine ? 0 : 1;
            int now = standing <= 0 || ofAll < CueTuning.HornFrom ? 0
                : standing <= Mathf.Max(1, Mathf.FloorToInt(ofAll * CueTuning.HornLast)) ? 2
                : standing * 2 <= ofAll ? 1 : 0;
            if (now <= _blown[side])
            {
                return;
            }

            _blown[side] = now;
            Horn(mine, at);
            if (now == 2)
            {
                (_again[side], _againAt[side]) = (Time.time + CueTuning.HornAgain, at);
            }
        }

        /// <summary>Call every frame of a battle: the second call of a horn.</summary>
        public void Tick()
        {
            for (int side = 0; side < 2; side++)
            {
                if (Time.time >= _again[side])
                {
                    _again[side] = float.PositiveInfinity;
                    Horn(side == 0, _againAt[side]);
                }
            }
        }

        private void Horn(bool mine, Vector3 at) => Sound(SoundId.Horn, at, 1f, mine ? 1f : CueTuning.HornOfTheirs);

        private void Sound(SoundId id, Vector3 at, float volume, float pitch)
        {
            if (_audio == null)
            {
                _audio = Object.FindAnyObjectByType<CombatAudio>();
            }

            if (_audio != null)
            {
                _audio.Play(id, at, volume, pitch, true);
            }
        }
    }
}
