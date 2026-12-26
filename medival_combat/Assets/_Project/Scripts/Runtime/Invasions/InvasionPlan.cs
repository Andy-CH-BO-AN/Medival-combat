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
        /// <summary>Riders about at any time, and men on foot with ladders: whoever falls is made up for from outside. Half of each go for either gate.</summary>
        public int Riders = 300, Climbers = 100;
        /// <summary>Of the riders: those in armour on armoured horses, who are the first through a broken gate, and those with bows.</summary>
        public int Heavies => Riders / 15;
        public int HorseArchers => Riders / 6;
        /// <summary>Others hold the city with him; false: he is alone in it.</summary>
        public bool Defended = true;
        /// <summary>From the horn until they come (s).</summary>
        public float Warning = 45f;
        /// <summary>When a chief of theirs has fallen, the defenders have the upper hand for so long (s).</summary>
        public float Heartened = 60f;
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
