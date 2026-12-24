using System;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Raids
{
    /// <summary>
    /// Everything about the raids on the towns that is a matter of taste, in one place: when they come, how
    /// many, with what, and when they have had enough. Both towns share it (Data/Raid.asset).
    /// </summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Raid", fileName = "Raid")]
    public sealed class RaidSettings : ScriptableObject
    {
        [Serializable]
        public struct Arms
        {
            public WeaponDefinition weapon;
            public ShieldDefinition shield;
        }

        [Header("When (s, random in range)")]
        [Tooltip("From the start of the walk about town to the first raid.")]
        public Vector2 firstAfter = new Vector2(60f, 150f);
        [Tooltip("From the end of a raid to the next.")]
        public Vector2 nextAfter = new Vector2(240f, 480f);
        [Tooltip("From the first stroke of the bell until a band comes in sight; each band on its own.")]
        public Vector2 bandAfterBell = new Vector2(6f, 26f);

        [Header("How many")]
        [Tooltip("Raiders for each guard who stands when the bell rings.")]
        [Min(0f)] public float raidersPerGuard = 2f;
        [Tooltip("This share of them ride, where they can ride in.")]
        [Range(0f, 1f)] public float ridingShare = 0.2f;
        [Tooltip("This share of those on foot have a bow.")]
        [Range(0f, 1f)] public float bowShare = 0.12f;

        [Header("When it is over")]
        [Tooltip("When only this share of them stands, those run.")]
        [Range(0f, 1f)] public float runsAt = 0.25f;
        [Tooltip("They run after this long in any case (s).")]
        [Min(30f)] public float longest = 360f;
        [Tooltip("With every guard down they stay this long (s), and go.")]
        [Min(0f)] public float plundersFor = 40f;
        [Tooltip("The next man takes the place of a guard or a townsman who fell, this long after the raid and out of the player's sight (s).")]
        [Min(0f)] public float replacedAfter = 45f;

        [Header("The bell")]
        [Min(1)] public int strokes = 14;
        [Min(0.2f)] public float strokeEvery = 0.85f;

        [Header("Who they are")]
        public GameObject[] looks = Array.Empty<GameObject>();
        public Arms[] arms = Array.Empty<Arms>();
        public WeaponDefinition[] bows = Array.Empty<WeaponDefinition>();
        public Arms[] ridingArms = Array.Empty<Arms>();
        public GameObject horse;

        public bool IsReady => looks.Length > 0 && arms.Length > 0;
    }
}
