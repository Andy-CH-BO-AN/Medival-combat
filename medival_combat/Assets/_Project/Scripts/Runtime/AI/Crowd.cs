using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// Who stands near a place. The living are sorted into squares once a frame, the first time somebody
    /// asks, so nobody has to go through all the others; and whoever looks for an enemy (<see cref="Foes"/>)
    /// passes over the ground where only his own are, which in a battle is most of it. It also counts who is
    /// fighting whom, so that not everybody runs at the same man.
    /// </summary>
    public static class Crowd
    {
        private const float Cell = 4f;
        /// <summary>So many squares to a side make a quarter, of which it is known who has men there.</summary>
        private const int Wide = 4;
        /// <summary>Nobody moves faster (m/s): so far from where he was sorted in somebody may be by now, and a little more (m).</summary>
        private const float Fastest = 14f, AtLeast = 0.5f;

        private struct One
        {
            public MeleeCombatant Who;
            /// <summary>Where he was when he was sorted in.</summary>
            public Vector3 At;
        }

        private sealed class Square
        {
            public readonly List<One> Men = new List<One>();
            /// <summary>The sides that have men here, one bit each.</summary>
            public int Sides;
        }

        private static readonly Dictionary<Vector2Int, Square> Cells = new Dictionary<Vector2Int, Square>();
        private static readonly Dictionary<Vector2Int, int> Quarters = new Dictionary<Vector2Int, int>();
        private static readonly Dictionary<MeleeCombatant, int> Besiegers = new Dictionary<MeleeCombatant, int>();
        private static readonly List<Square> Used = new List<Square>();
        private static int _sortedAt = -1;
        private static float _moved; // at most, since they were sorted in (m)

        private static Vector2Int CellOf(Vector3 at) => new Vector2Int(Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.z / Cell));

        private static int QuarterOf(int cell) => cell >= 0 ? cell / Wide : (cell + 1) / Wide - 1;

        private static int Bit(int side) => 1 << (side & 31);

        private static void Sort()
        {
            if (_sortedAt == Time.frameCount)
            {
                return;
            }

            _sortedAt = Time.frameCount;
            _moved = AtLeast + Fastest * Time.deltaTime;
            foreach (Square cell in Used)
            {
                cell.Men.Clear();
                cell.Sides = 0;
            }

            Used.Clear();
            Quarters.Clear();
            IReadOnlyList<MeleeCombatant> all = MeleeCombatant.All;
            for (int i = 0; i < all.Count; i++)
            {
                MeleeCombatant one = all[i];
                if (one.IsDead)
                {
                    continue;
                }

                Vector3 at = one.transform.position;
                Vector2Int key = CellOf(at);
                if (!Cells.TryGetValue(key, out Square cell))
                {
                    Cells[key] = cell = new Square();
                }

                if (cell.Men.Count == 0)
                {
                    Used.Add(cell);
                }

                cell.Men.Add(new One { Who = one, At = at });
                int bit = Bit(one.Side);
                if ((cell.Sides & bit) == 0)
                {
                    cell.Sides |= bit;
                    var quarter = new Vector2Int(QuarterOf(key.x), QuarterOf(key.y));
                    Quarters.TryGetValue(quarter, out int there);
                    Quarters[quarter] = there | bit;
                }
            }
        }

        /// <summary>Everyone alive within <paramref name="radius"/> of a place, on the ground plan.</summary>
        public static void Near(Vector3 at, float radius, List<MeleeCombatant> into)
        {
            Sort();
            into.Clear();
            Vector2Int from = CellOf(at - new Vector3(radius, 0f, radius)), to = CellOf(at + new Vector3(radius, 0f, radius));
            float most = radius * radius, mayBe = (radius + _moved) * (radius + _moved);
            for (int x = from.x; x <= to.x; x++)
            {
                for (int z = from.y; z <= to.y; z++)
                {
                    if (!Cells.TryGetValue(new Vector2Int(x, z), out Square cell))
                    {
                        continue;
                    }

                    foreach (One one in cell.Men)
                    {
                        if (Apart(one.At, at) > mayBe || one.Who == null)
                        {
                            continue; // too far off then to be here now, or destroyed since
                        }

                        if (Apart(one.Who.transform.position, at) <= most)
                        {
                            into.Add(one.Who);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// The living enemies of this man within <paramref name="radius"/> of a place, on the ground plan and
        /// by where they stood when somebody first asked this frame.
        /// </summary>
        public static void Foes(MeleeCombatant of, Vector3 at, float radius, List<MeleeCombatant> into)
        {
            Sort();
            into.Clear();
            int enemies = 0;
            for (int side = 0; side < Sides.Count; side++)
            {
                enemies |= Sides.AreEnemies(of.Side, side) ? Bit(side) : 0;
            }

            if (enemies == 0)
            {
                return;
            }

            Vector2Int from = CellOf(at - new Vector3(radius, 0f, radius)), to = CellOf(at + new Vector3(radius, 0f, radius));
            float most = radius * radius;
            for (int qx = QuarterOf(from.x); qx <= QuarterOf(to.x); qx++)
            {
                for (int qz = QuarterOf(from.y); qz <= QuarterOf(to.y); qz++)
                {
                    if (!Quarters.TryGetValue(new Vector2Int(qx, qz), out int there) || (there & enemies) == 0)
                    {
                        continue;
                    }

                    for (int x = Mathf.Max(from.x, qx * Wide); x <= Mathf.Min(to.x, qx * Wide + Wide - 1); x++)
                    {
                        for (int z = Mathf.Max(from.y, qz * Wide); z <= Mathf.Min(to.y, qz * Wide + Wide - 1); z++)
                        {
                            if (!Cells.TryGetValue(new Vector2Int(x, z), out Square cell) || (cell.Sides & enemies) == 0)
                            {
                                continue;
                            }

                            foreach (One one in cell.Men)
                            {
                                if (Apart(one.At, at) <= most && one.Who != null && !one.Who.IsDead && Sides.AreEnemies(of, one.Who))
                                {
                                    into.Add(one.Who);
                                }
                            }
                        }
                    }
                }
            }
        }

        /// <summary>How far these two are apart on the ground plan, squared (m²).</summary>
        private static float Apart(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z;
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
            Quarters.Clear();
            Used.Clear();
            Besiegers.Clear();
            _sortedAt = -1;
        }
    }
}
