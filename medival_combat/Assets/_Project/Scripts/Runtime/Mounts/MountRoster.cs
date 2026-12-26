using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.Mounts
{
    /// <summary>Every mount there is to pick, with the names shown in menus. Number 0 is going on foot.</summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Mount Roster", fileName = "MountRoster")]
    public sealed class MountRoster : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string displayName;
            public Mount prefab;
        }

        [SerializeField] private Entry[] entries = new Entry[0];

        public int Count => entries.Length;
        public void SetEntries(Entry[] list) => entries = list ?? new Entry[0];

        /// <summary>The name of the mount with this number, counted from 1.</summary>
        public string Name(int number) => number >= 1 && number <= entries.Length ? entries[number - 1].displayName : string.Empty;

        /// <summary>The prefab with this number, counted from 1; null for 0 (on foot) or one not in the list.</summary>
        public Mount Prefab(int number) => number >= 1 && number <= entries.Length ? entries[number - 1].prefab : null;

        /// <summary>What saved games call the mount with this number: its prefab's name. Empty for 0 (on foot).</summary>
        public string Id(int number)
        {
            Mount prefab = Prefab(number);
            return prefab != null ? prefab.name : string.Empty;
        }

        /// <summary>The number of the mount with this <see cref="Id"/>, or 0.</summary>
        public int Find(string id) => string.IsNullOrEmpty(id) ? 0 : Array.FindIndex(entries, entry => entry.prefab != null && entry.prefab.name == id) + 1;

        /// <summary>
        /// Puts this fighter in the saddle of a new mount, where he stands and facing the way he
        /// does. Null when the number says on foot.
        /// </summary>
        public Mount GiveMount(Combat.MeleeCombatant fighter, int number)
        {
            Mount prefab = Prefab(number);
            if (prefab == null || fighter == null)
            {
                return null;
            }

            Transform t = fighter.transform;
            Mount mount = Instantiate(prefab, t.position, Quaternion.Euler(0f, t.eulerAngles.y, 0f), t.parent);
            if (t.parent == null)
            {
                SceneManager.MoveGameObjectToScene(mount.gameObject, fighter.gameObject.scene); // it goes when he goes
            }

            mount.name = prefab.name;
            Rider.Of(fighter).Mount(mount, atOnce: true);
            return mount;
        }
    }
}
