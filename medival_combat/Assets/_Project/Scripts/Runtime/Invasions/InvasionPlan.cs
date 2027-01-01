using MedievalCombat.App;
using MedievalCombat.Arena;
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
        /// <summary>
        /// So many of them come, as many to each gate. Men on foot:
        /// with ladders, with the ram and behind it, and archers who first keep the wall under their arrows. And riders,
        /// of whom there are none at present; they wait until the gate is broken.
        /// </summary>
        public int Climbers = 500, Stormers = 250, Bowmen = 250, Riders = 0;
        public int All => Climbers + Stormers + Bowmen + Riders;
        /// <summary>Of the riders: those in armour on armoured horses, who are the first through a broken gate, and those with bows.</summary>
        public int Heavies => Riders / 15;
        public int HorseArchers => Riders / 6;
        /// <summary>So many gates are attacked, the first of <see cref="Posts"/>; the others stay shut.</summary>
        public int Gates = InvasionRoads.Gates;
        /// <summary>
        /// Whoever falls is made up for, on both sides, and the player comes back too: then there is no end but the last senator's death.
        /// False: who has fallen has fallen, and with the last of the Germans the city is held.
        /// </summary>
        public bool MadeUp = false;
        /// <summary>Others hold the city with him; false: he is alone in it.</summary>
        public bool Defended = true;
        /// <summary>From the horn until they come (s).</summary>
        public float Warning = 45f;
        /// <summary>When a chief of theirs has fallen, the defenders have the upper hand for so long (s).</summary>
        public float Heartened = 60f;
        /// <summary>Whom the player has hired: a squad of their own that goes with him. Null: nobody. And who is told, by number, when one of them stands there.</summary>
        public Jobs.Foe[] Hired;
        public System.Action<int, MeleeCombatant> HiredCame;
        public DuelDifficulty Difficulty = DuelDifficulty.Normal;
        public GameObject FighterPrefab;
        public SoldierRoster Soldiers;
        public WeaponCatalog Weapons;
        public MountRoster Mounts;
        /// <summary>The same number gives the same men; 0: others every time.</summary>
        public int Seed;

        /// <summary>The arena's scene: the city round it is opened for the invasion as it loads.</summary>
        public static string Scene => GameScenes.Duel;
    }
}
