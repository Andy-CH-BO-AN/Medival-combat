using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// For whoever of the garrison falls another comes out of the arena, through the gates in the wall round the sand.
    /// Those who are wanted at the same place go there together and fight their way through; once there each takes
    /// over from the man he comes for. For a place that is lost they gather on the sand instead, until its men go out
    /// to take it back (<see cref="Garrison"/>).
    /// </summary>
    public sealed class Reinforcements : MonoBehaviour
    {
        /// <summary>So long after a man has fallen another is ready, and the player on his feet again (s); every so often some come out, no more than so many at once.</summary>
        public const float ReadyAfter = 15f;
        private const float WaveEvery = 6f;
        private const int Wave = 12;
        /// <summary>So many go together at most, and nobody sets out with fewer than that, unless he has waited for so long (s).</summary>
        private const int ColumnMost = 10, ColumnLeast = 4;
        private const float WaitsAtMost = 10f;
        /// <summary>They are where they were sent this near to it (m), or in the middle of a fight this near, and on the same floor.</summary>
        private const float There = 12f, ThereInAFight = 6f, SameFloor = 2.5f;
        /// <summary>They do not come out of a gate with an enemy this near to it, nor where the player would see them appear: so near to him, or so far to either side of where he looks (m, degrees).</summary>
        private const float ClearOf = 10f, NearHim = 6f, InSight = 55f;
        /// <summary>On their way they go for enemies this near (m).</summary>
        private const float GoesFor = 40f;
        private const float Apart = 1.1f, LooksEvery = 1f;

        /// <summary>One man's part in the garrison; when he falls, it is somebody else's.</summary>
        internal sealed class Part
        {
            public Squad Home;
            /// <summary>Which place he helps to hold; null: he goes with his squad.</summary>
            public Garrison.Held Held;
            /// <summary>His own place there; null: he stands in the ranks.</summary>
            public Station Station;
            /// <summary>Makes somebody for it, there, looking that way, in this squad; null when he cannot be made.</summary>
            public Func<Vector3, Vector3, Squad, DuelistBrain> Stand;
            public DuelistBrain Man;
            /// <summary>From then on another may take it.</summary>
            public float Due = float.PositiveInfinity;

            /// <summary>His place is on the wall, not with those who take the place back.</summary>
            public bool IsOnTheWall => Held != null && Home != Held.Men;
            public bool IsLost => Held != null && Held.Lost;
            /// <summary>He has no place of his own to stand at: it is lost, or those who had it have gone to fight.</summary>
            public bool IsFree => Held != null && (Held.Lost || (Held.Out && !IsOnTheWall));
            /// <summary>Nobody is left of his squad, and it need not be told first that its place is lost: whoever comes is the squad, wherever he is.</summary>
            public bool StartsAnew => Home.Standing == 0 && !IsOnTheWall && (Held == null || Held.Lost || Held.IsLastLine);
        }

        /// <summary>Some who are on their way.</summary>
        private sealed class Column
        {
            public Squad Squad;
            public List<Part> Parts;
        }

        private readonly List<Part> _parts = new List<Part>();
        private readonly List<Column> _columns = new List<Column>();
        private Levy _levy;
        private Horde _horde;
        private Action<MeleeCombatant> _joined;
        private float _nextLook, _nextWave = float.PositiveInfinity;
        private int _passage;
        private bool _coming;

        /// <param name="joined">Has to know of each who comes.</param>
        internal Reinforcements Take(Levy levy, Horde horde, Action<MeleeCombatant> joined)
        {
            (_levy, _horde, _joined) = (levy, horde, joined);
            return this;
        }

        /// <summary>This man has it from now on.</summary>
        internal void Give(Part part, DuelistBrain man)
        {
            if (!_parts.Contains(part))
            {
                _parts.Add(part);
            }

            (part.Man, part.Due) = (man, float.PositiveInfinity);
            man.Self.Health.Died += (_, _) => part.Due = Time.time + ReadyAfter;
        }

        public void Begin() => _nextWave = Time.time + WaveEvery;

        /// <summary>Nobody comes any more.</summary>
        public void End()
        {
            StopAllCoroutines();
            _nextWave = float.PositiveInfinity;
        }

        /// <summary>The place is theirs again: each who is with the squad goes to his own spot.</summary>
        internal void Settle(Garrison.Held held)
        {
            foreach (Part part in _parts)
            {
                if (part.Home == held.Men && part.Man != null && !part.Man.Self.IsDead && part.Man.Squad == part.Home)
                {
                    part.Man.Hold(part.Station);
                }
            }
        }

        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Squads);
            if (Time.time < _nextLook)
            {
                return;
            }

            _nextLook = Time.time + LooksEvery;
            for (int i = _columns.Count - 1; i >= 0; i--)
            {
                if (Lead(_columns[i]))
                {
                    _levy.Host.Dismiss(_columns[i].Squad);
                    _columns.RemoveAt(i);
                }
            }

            if (!_coming && Time.time >= _nextWave)
            {
                _nextWave = Time.time + WaveEvery;
                StartCoroutine(Send());
            }
        }

        // ------------------------------------------------------------------ out of the arena

        private IEnumerator Send()
        {
            _coming = true;
            int left = Wave;
            // Those who have been missed the longest first.
            foreach (IGrouping<Squad, Part> wanted in _parts.Where(p => Time.time >= p.Due).OrderBy(p => p.Due).GroupBy(p => p.Home).ToList())
            {
                List<Part> parts = wanted.Take(Mathf.Min(left, ColumnMost)).ToList();
                if (parts.Count == 0 || (parts.Count < ColumnLeast && Time.time < parts[0].Due + WaitsAtMost))
                {
                    continue;
                }

                if (!FindPassage(out Vector3 at, out Vector3 inward))
                {
                    break; // the enemy is at all of them, or he sees them
                }

                left -= parts.Count;
                yield return ComeOut(parts, at, inward);
            }

            _coming = false;
        }

        private IEnumerator ComeOut(List<Part> parts, Vector3 at, Vector3 inward)
        {
            Squad home = parts[0].Home;
            Garrison.Held held = parts[0].Held;
            // They are the squad at once where nobody is left of it.
            bool straight = parts[0].StartsAnew;
            Squad squad = straight ? home : _levy.Host.Raise(Sides.First);
            if (!straight)
            {
                (squad.WayTo, squad.Waits, squad.Restless) = (_ => null, at, true); // until all of them are there
                squad.Ignores = there => !Garrison.IsWithin(there);
            }

            var came = new List<Part>();
            List<Vector3> places = _levy.Places(at, inward, parts.Count, Apart);
            for (int i = 0; i < places.Count; i++)
            {
                DuelistBrain man = parts[i].Stand(places[i], inward, squad);
                if (man == null)
                {
                    parts[i].Due = float.PositiveInfinity; // there is nothing to make him of
                    continue;
                }

                man.enabled = true;
                Give(parts[i], man);
                came.Add(parts[i]);
                _joined(man.Self);
                if (straight)
                {
                    TakesOver(parts[i]);
                }

                yield return null;
            }

            if (!straight)
            {
                _columns.Add(new Column { Squad = squad, Parts = came });
            }
        }

        /// <summary>One gate after the other, where no enemy stands before it and the player does not look.</summary>
        private bool FindPassage(out Vector3 at, out Vector3 inward)
        {
            (Vector3 at, Vector3 inward)[] all = Colosseum.Passages().ToArray();
            for (int i = 0; i < all.Length; i++)
            {
                (at, inward) = all[_passage++ % all.Length];
                if (_horde.Near(at, ClearOf) == 0 && !IsSeen(at) && _levy.Ground.TryPlace(at, false, out _, 1f))
                {
                    return true;
                }
            }

            (at, inward) = all[0];
            return false;
        }

        /// <summary>By him, or through the view he has of somebody else while he lies there.</summary>
        private static bool IsSeen(Vector3 at)
        {
            Camera view = Camera.main;
            if (view == null)
            {
                return false;
            }

            Transform eye = view.transform;
            RomanCityLayout.Locate(eye.position.x, eye.position.z, out _, out float d);
            Vector3 off = Flat(at - eye.position);
            return d < L.OuterD && (off.magnitude < NearHim || Vector3.Angle(Flat(eye.forward), off) < InSight);
        }

        // ------------------------------------------------------------------ on the way

        /// <returns>True: there is no such column any more.</returns>
        private bool Lead(Column column)
        {
            column.Parts.RemoveAll(p => p.Man == null || p.Man.Self.IsDead || p.Man.Squad != column.Squad);
            if (column.Parts.Count == 0)
            {
                return true;
            }

            Part first = column.Parts[0];
            Vector3 to = Where(first), off = to - column.Squad.Centre;
            column.Squad.Waits = to;
            float sees = first.IsLost ? float.PositiveInfinity : GoesFor; // with no place to go to they go for whomever there is
            column.Squad.WayTo = enemy => (enemy.Centre - column.Squad.Centre).sqrMagnitude < sees * sees && Garrison.IsWithin(enemy.Centre) ? enemy.Centre : (Vector3?)null;
            bool there = Flat(off).magnitude < (column.Squad.Engaged ? ThereInAFight : There) && Mathf.Abs(off.y) < SameFloor;
            if (first.IsOnTheWall ? !there || first.IsLost : !there && !first.StartsAnew)
            {
                return false;
            }

            foreach (Part part in column.Parts)
            {
                column.Squad.Remove(part.Man);
                part.Home.Add(part.Man);
                TakesOver(part);
            }

            return true;
        }

        /// <summary>Those of the wall go to its foot; everybody else to where his squad is.</summary>
        private static Vector3 Where(Part part) =>
            part.IsOnTheWall ? part.Held.Rally : part.Home.Standing > 0 ? part.Home.Centre : part.Held?.Rally ?? part.Home.Centre;

        private static void TakesOver(Part part) => part.Man.Hold(part.IsFree ? null : part.Station);

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
