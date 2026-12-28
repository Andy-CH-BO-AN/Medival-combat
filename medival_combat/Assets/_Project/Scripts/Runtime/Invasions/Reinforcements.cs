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
    /// For whoever of the garrison falls another comes out of the arena, through the gates in the wall round the sand,
    /// a few at a time. They take nobody's place: they go for the nearest enemy, and from him to the next
    /// (<see cref="Garrison"/>). Only the player's own go to where his squad is.
    /// </summary>
    public sealed class Reinforcements : MonoBehaviour
    {
        /// <summary>So long after a man has fallen another is ready, and the player on his feet again (s); every so often some come out, no more than so many at once.</summary>
        public const float ReadyAfter = 15f;
        private const float WaveEvery = 5f;
        private const int Wave = 14;
        /// <summary>So many go together at most, and nobody sets out with fewer than that, unless he has waited for so long (s).</summary>
        private const int GroupMost = 8, GroupLeast = 4;
        private const float WaitsAtMost = 5f;
        /// <summary>His own are with his squad this near to it (m).</summary>
        private const float There = 12f;
        /// <summary>They do not come out of a gate with an enemy this near to it, nor where the player would see them appear: so near to him, or so far to either side of where he looks (m, degrees).</summary>
        private const float ClearOf = 10f, NearHim = 6f, InSight = 55f;
        private const float Apart = 1.1f, LooksEvery = 1f;

        /// <summary>One man of the garrison; when he falls there is to be another like him.</summary>
        internal sealed class Part
        {
            /// <summary>He is one of the player's own.</summary>
            public bool IsHis;
            /// <summary>Makes somebody like him, there, looking that way, in this squad; null when he cannot be made.</summary>
            public Func<Vector3, Vector3, Squad, DuelistBrain> Stand;
            /// <summary>From then on another may come for him.</summary>
            public float Due = float.PositiveInfinity;
        }

        private readonly List<Part> _parts = new List<Part>();
        /// <summary>His own who are on their way to him.</summary>
        private readonly List<Squad> _toHim = new List<Squad>();
        private Levy _levy;
        private Horde _horde;
        private Squad _his;
        private Action<MeleeCombatant> _joined;
        private Action<Squad> _hunt;
        private float _nextLook, _nextWave = float.PositiveInfinity;
        private int _passage;
        private bool _coming;

        /// <param name="joined">Has to know of each who comes.</param>
        /// <param name="hunt">Sends a squad for the enemies in the city.</param>
        internal Reinforcements Take(Levy levy, Horde horde, Action<MeleeCombatant> joined, Action<Squad> hunt)
        {
            (_levy, _horde, _joined, _hunt) = (levy, horde, joined, hunt);
            return this;
        }

        /// <summary>The player's own squad.</summary>
        internal void TakeHis(Squad his) => _his = his;

        /// <summary>This man has it from now on.</summary>
        internal void Give(Part part, DuelistBrain man)
        {
            if (!_parts.Contains(part))
            {
                _parts.Add(part);
            }

            part.Due = float.PositiveInfinity;
            man.Self.Health.Died += (_, _) => part.Due = Time.time + ReadyAfter;
        }

        public void Begin() => _nextWave = Time.time + WaveEvery;

        /// <summary>Nobody comes any more.</summary>
        public void End()
        {
            StopAllCoroutines();
            _nextWave = float.PositiveInfinity;
        }

        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Squads);
            if (Time.time < _nextLook)
            {
                return;
            }

            _nextLook = Time.time + LooksEvery;
            for (int i = _toHim.Count - 1; i >= 0; i--)
            {
                if (IsWithHim(_toHim[i]))
                {
                    _levy.Host.Dismiss(_toHim[i]);
                    _toHim.RemoveAt(i);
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
            // Those who have been missed the longest first.
            List<Part> due = _parts.Where(p => Time.time >= p.Due).OrderBy(p => p.Due).Take(Wave).ToList();
            foreach (List<Part> group in Groups(due.Where(p => p.IsHis)).Concat(Groups(due.Where(p => !p.IsHis))).ToList())
            {
                if (group.Count < GroupLeast && Time.time < group[0].Due + WaitsAtMost)
                {
                    continue;
                }

                if (!FindPassage(out Vector3 at, out Vector3 inward))
                {
                    break; // the enemy is at all of them, or he sees them
                }

                yield return ComeOut(group, at, inward);
            }

            _coming = false;
        }

        private static IEnumerable<List<Part>> Groups(IEnumerable<Part> parts)
        {
            List<Part> all = parts.ToList();
            for (int i = 0; i < all.Count; i += GroupMost)
            {
                yield return all.GetRange(i, Mathf.Min(GroupMost, all.Count - i));
            }
        }

        private IEnumerator ComeOut(List<Part> group, Vector3 at, Vector3 inward)
        {
            Squad squad = _levy.Host.Raise(Sides.First);
            squad.WayTo = _ => null;
            squad.Waits = at; // until all of them are there
            List<Vector3> places = _levy.Places(at, inward, group.Count, Apart);
            for (int i = 0; i < places.Count; i++)
            {
                DuelistBrain man = group[i].Stand(places[i], inward, squad);
                if (man == null)
                {
                    group[i].Due = float.PositiveInfinity; // there is nothing to make him of
                    continue;
                }

                man.enabled = true;
                Give(group[i], man);
                _joined(man.Self);
                yield return null;
            }

            if (group[0].IsHis)
            {
                squad.Ignores = there => !Garrison.IsWithin(there);
                _toHim.Add(squad);
            }
            else
            {
                _hunt(squad);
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

        // ------------------------------------------------------------------ to the player

        /// <returns>True: they are with his squad now, or none of them is left.</returns>
        private bool IsWithHim(Squad squad)
        {
            Vector3 to = _his.Standing > 0 ? _his.Centre : _his.Order != SquadOrder.None ? _his.Post : _his.Waits ?? _his.Post;
            squad.Waits = to;
            if (squad.Standing > 0 && _his.Standing > 0 && Flat(to - squad.Centre).sqrMagnitude > There * There)
            {
                return false;
            }

            foreach (DuelistBrain man in squad.Members.Where(m => m != null && !m.Self.IsDead).ToList())
            {
                squad.Remove(man);
                _his.Add(man);
            }

            return true;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
