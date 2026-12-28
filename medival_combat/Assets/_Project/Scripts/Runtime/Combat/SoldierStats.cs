using System;
using UnityEngine;

namespace MedievalCombat.Combat
{
    public enum SoldierTier
    {
        Civilian,
        Soldier,
        Veteran,
        Elite,
        Hero,
    }

    /// <summary>How strong a body is. The common soldier is the measure: 100, 100, 1 and 1.</summary>
    [Serializable]
    public struct BodyStats
    {
        public SoldierTier tier;
        [Min(1f)] public float health;
        [Min(1f)] public float stamina;
        [Tooltip("Times the speed on foot. A rider goes as fast as his mount.")]
        [Min(0.1f)] public float speed;
        [Tooltip("Times the damage of his blows by hand. With a bow it does not make the arrow worse, but how fast he draws, how steady he aims and how long he holds it. Not of a couched lance, and it throws nobody down any easier.")]
        [Min(0.1f)] public float strength;

        public static BodyStats Common => new BodyStats { tier = SoldierTier.Soldier, health = 100f, stamina = 100f, speed = 1f, strength = 1f };

        /// <summary>For the menus.</summary>
        public string TierName => tier switch
        {
            SoldierTier.Civilian => "平民",
            SoldierTier.Veteran => "老兵",
            SoldierTier.Elite => "菁英",
            SoldierTier.Hero => "英雄",
            _ => "士兵",
        };
    }

    /// <summary>
    /// On a soldier's prefab: how strong he is. <see cref="SoldierBody"/> gives it to whoever wears that
    /// soldier. How clever he is is another matter: that is the difficulty.
    /// </summary>
    public sealed class SoldierStats : MonoBehaviour
    {
        [SerializeField] private BodyStats body = BodyStats.Common;

        public BodyStats Body
        {
            get => body;
            set => body = value;
        }
    }
}
