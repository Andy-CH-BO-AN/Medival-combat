using System;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Every body a fighter can wear, in the order of the bodies' own lists
    /// (<see cref="SoldierBody"/>), with the names shown in menus.
    /// </summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Soldier Roster", fileName = "SoldierRoster")]
    public sealed class SoldierRoster : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string displayName;
            public GameObject prefab;
        }

        [SerializeField] private Entry[] entries = new Entry[0];
        [Tooltip("Drawn over a body in a battle, to tell friend from foe.")]
        [SerializeField] private Material allegianceLight;

        public int Count => entries.Length;
        public Material AllegianceLight { get => allegianceLight; set => allegianceLight = value; }
        public string Name(int index) => index >= 0 && index < entries.Length ? entries[index].displayName : string.Empty;
        /// <summary>The body with this name, or the first when there is none.</summary>
        public int IndexOf(string displayName) => Mathf.Max(0, Array.FindIndex(entries, entry => entry.displayName == displayName));
        /// <summary>What saved games call this one: its prefab's name, wherever it stands in the list. Empty for a number that is not in it.</summary>
        public string Id(int index) => index >= 0 && index < entries.Length && entries[index].prefab != null ? entries[index].prefab.name : string.Empty;
        /// <summary>The body with this <see cref="Id"/>, or -1.</summary>
        public int Find(string id) => string.IsNullOrEmpty(id) ? -1 : Array.FindIndex(entries, entry => entry.prefab != null && entry.prefab.name == id);
        /// <summary>What this one wears; plain clothes for a number that is not in the list.</summary>
        public ArmourSet Armour(int index) =>
            index >= 0 && index < entries.Length && entries[index].prefab != null && entries[index].prefab.TryGetComponent(out SoldierArmour armour)
                ? armour.Worn
                : default;
        /// <summary>How strong this one is; a common soldier for a number that is not in the list.</summary>
        public BodyStats Stats(int index) =>
            index >= 0 && index < entries.Length && entries[index].prefab != null && entries[index].prefab.TryGetComponent(out SoldierStats stats)
                ? stats.Body
                : BodyStats.Common;
        public GameObject[] Prefabs => Array.ConvertAll(entries, e => e.prefab);
        public void SetEntries(Entry[] list) => entries = list ?? new Entry[0];

        /// <summary>Dresses a fighter as one of the roster, before its first frame. Out of range: it keeps its own look.</summary>
        public void Dress(Component fighter, int index)
        {
            if (index >= 0 && index < entries.Length && fighter != null && fighter.TryGetComponent(out SoldierBody body))
            {
                body.Wear(Prefabs, index);
            }
        }
    }
}
