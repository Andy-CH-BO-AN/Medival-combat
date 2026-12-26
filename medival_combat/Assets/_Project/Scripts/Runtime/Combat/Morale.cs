using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// For a while everybody of one side takes heart: he moves faster and strikes harder, on foot and in the saddle,
    /// whoever joins them meanwhile too. It is asked for wherever speed or damage is worked out, so nothing has to be
    /// put back when it is over.
    /// </summary>
    public static class Morale
    {
        /// <summary>So much faster and harder.</summary>
        public const float High = 1.1f;

        private static int _side = Sides.None;
        private static float _until;

        /// <summary>From now on for so long (s); if it is high already, that long begins anew.</summary>
        public static void Raise(int side, float seconds) => (_side, _until) = (side, Time.time + seconds);

        public static bool IsHigh(int side) => side != Sides.None && side == _side && Time.time < _until;

        /// <summary>What their speed and their damage are multiplied by.</summary>
        public static float Of(int side) => IsHigh(side) ? High : 1f;
        public static float Of(MeleeCombatant man) => man != null ? Of(man.Side) : 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset() => (_side, _until) = (Sides.None, 0f);
    }
}
