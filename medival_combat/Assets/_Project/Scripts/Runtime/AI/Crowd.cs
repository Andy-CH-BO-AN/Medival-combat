using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// Who stands near a place. The living are sorted into squares once a frame, the first time somebody
    /// asks, so nobody has to go through all the others. It also counts who is fighting whom, so that not
    /// everybody runs at the same man.
    /// </summary>
    public static class Crowd
    {
        private const float Cell = 4f;

        private static readonly Dictionary<Vector2Int, List<MeleeCombatant>> Cells = new Dictionary<Vector2Int, List<MeleeCombatant>>();
        private static readonly Dictionary<MeleeCombatant, int> Besiegers = new Dictionary<MeleeCombatant, int>();
        private static readonly List<List<MeleeCombatant>> Used = new List<List<MeleeCombatant>>();
        private static int _sortedAt = -1;

        private static Vector2Int CellOf(Vector3 at) => new Vector2Int(Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.z / Cell));

        private static void Sort()
        {
            if (_sortedAt == Time.frameCount)
            {
                return;
            }

            _sortedAt = Time.frameCount;
            foreach (List<MeleeCombatant> cell in Used)
            {
                cell.Clear();
            }

            Used.Clear();
            IReadOnlyList<MeleeCombatant> all = MeleeCombatant.All;
            for (int i = 0; i < all.Count; i++)
            {
                MeleeCombatant one = all[i];
                if (one.IsDead)
                {
                    continue;
                }

                Vector2Int key = CellOf(one.transform.position);
                if (!Cells.TryGetValue(key, out List<MeleeCombatant> cell))
                {
                    Cells[key] = cell = new List<MeleeCombatant>();
                }

                if (cell.Count == 0)
                {
                    Used.Add(cell);
                }

                cell.Add(one);
            }
        }

        /// <summary>Everyone alive within <paramref name="radius"/> of a place, on the ground plan.</summary>
        public static void Near(Vector3 at, float radius, List<MeleeCombatant> into)
        {
            Sort();
            into.Clear();
            Vector2Int from = CellOf(at - new Vector3(radius, 0f, radius)), to = CellOf(at + new Vector3(radius, 0f, radius));
            float most = radius * radius;
            for (int x = from.x; x <= to.x; x++)
            {
                for (int z = from.y; z <= to.y; z++)
                {
                    if (!Cells.TryGetValue(new Vector2Int(x, z), out List<MeleeCombatant> cell))
                    {
                        continue;
                    }

                    foreach (MeleeCombatant one in cell)
                    {
                        if (one == null)
                        {
                            continue; // destroyed since
                        }

                        Vector3 to1 = one.transform.position - at;
                        if (to1.x * to1.x + to1.z * to1.z <= most)
                        {
                            into.Add(one);
                        }
                    }
                }
            }
        }

        /// <summary>How many are at him hand to hand.</summary>
        public static int BesiegersOf(MeleeCombatant target) => Besiegers.TryGetValue(target, out int n) ? n : 0;

        internal static void Besiege(MeleeCombatant target, int change)
        {
            int n = BesiegersOf(target) + change;
            if (n > 0)
            {
                Besiegers[target] = n;
            }
            else
            {
                Besiegers.Remove(target);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad()
        {
            Cells.Clear();
            Used.Clear();
            Besiegers.Clear();
            _sortedAt = -1;
        }
    }
}
