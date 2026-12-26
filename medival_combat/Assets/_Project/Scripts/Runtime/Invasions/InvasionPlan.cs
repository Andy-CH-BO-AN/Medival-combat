using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Invasions
{
    /// <summary>An invasion of the Roman city as it is to be, with everything needed to put it there.</summary>
    public sealed class InvasionPlan
    {
        public Post Post;
        public FighterPick Player;
        /// <summary>Riders about at any time: whoever falls is made up for from outside. A third of them come by the road to the player's post.</summary>
        public int Riders = 300;
        /// <summary>Others hold the city with him; false: he is alone in it.</summary>
        public bool Defended = true;
        /// <summary>From the horn until they come (s).</summary>
        public float Warning = 45f;
        public DuelDifficulty Difficulty = DuelDifficulty.Normal;
        public GameObject FighterPrefab;
        public SoldierRoster Soldiers;
        public WeaponCatalog Weapons;
        public MountRoster Mounts;
        /// <summary>The same number gives the same riders; 0: others every time.</summary>
        public int Seed;

        /// <summary>The arena's scene: the city round it is opened for the invasion as it loads.</summary>
        public static string Scene => GameScenes.Duel;
    }
}
