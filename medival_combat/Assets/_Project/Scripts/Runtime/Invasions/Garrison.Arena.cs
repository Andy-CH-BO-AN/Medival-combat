using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// Those who hold the arena, where the last of the senators are: a wall of shields in each way that leads to the sand,
    /// squads on the sand behind them, archers on the terrace over it, and men at both stairs of the Imperial box. They
    /// leave the city to the others: only who comes into the arena is their affair.
    /// </summary>
    public sealed partial class Garrison
    {
        private const int InAWay = 8, OnTheSand = 10, InTheStands = 10, AtTheBoxStairs = 10;
        /// <summary>In a tunnel they stand so many abreast, with room to get past them, so far from the sand (m).</summary>
        private const int AbreastInAWay = 3;
        private const float DeepInAWay = 24f, BeforeAGate = 3f;
        /// <summary>The squads on the sand.</summary>
        private static readonly Vector3[] Reserves = { new Vector3(-11f, 0f, 0f), new Vector3(0f, 0f, -5f), new Vector3(11f, 0f, 0f) };
        /// <summary>The middle of each ten archers on the terrace (degrees), so far behind the edge of it and so far apart (m).</summary>
        private static readonly float[] Stands = { 205f, 250f, 290f, 335f };
        private const float FromTheEdge = 0.95f, ArchersApart = 1.4f;
        /// <summary>Those at the stairs of the box stand before their feet (degrees), in the middle of the terrace (m).</summary>
        private static readonly float[] BoxStairs = { 68f, 112f };
        private const float OnTheTerrace = 1.7f;

        private IEnumerator HoldTheArena(List<Vector3> taken)
        {
            foreach (float degrees in L.ExitTunnelDegrees)
            {
                yield return HoldAWay(degrees * Mathf.Deg2Rad);
            }

            // The other gates of the sand lead nowhere: those who are to hold them stand before them.
            foreach ((Vector3 at, Vector3 inward) in Colosseum.Passages())
            {
                Vector3 before = at + inward * BeforeAGate;
                yield return StandOnTheSand(new Vector3(before.x, 0f, before.z), inward, InAWay, taken);
            }

            foreach (Vector3 place in Reserves)
            {
                yield return StandOnTheSand(place, Vector3.forward, OnTheSand, taken);
            }

            foreach (float degrees in Stands)
            {
                yield return StandOverTheSand(degrees * Mathf.Deg2Rad);
            }

            foreach (float degrees in BoxStairs)
            {
                float theta = degrees * Mathf.Deg2Rad;
                Held held = Take("皇帝包廂", L.Point(theta, OnTheTerrace, L.PodiumHeight), L.Tangent(theta) * Mathf.Sign(degrees - 90f));
                held.InTheArena = true;
                Squad squad = _levy.Host.Raise(Sides.First);
                held.Squads.Add(squad);
                Set(held);
                yield return Fill(squad, _levy.Places(held.Place, held.Facing, AtTheBoxStairs, 1.2f, taken), held.Facing, GuardsLeash);
                held.Quota = squad.Members.Count;
            }
        }

        private IEnumerator HoldAWay(float theta)
        {
            Vector3 outward = L.Normal(theta), place = L.Point(theta, DeepInAWay);
            Held held = Take("競技場", place, outward);
            (held.InTheArena, held.Rally, held.Abreast) = (true, L.Point(theta, -BeforeAGate), AbreastInAWay);
            Squad wall = _levy.Host.Raise(Sides.First);
            held.Squads.Add(wall);
            yield return Fill(wall, _levy.Places(place - outward, outward, InAWay, 1.05f), outward, 0f);
            Set(held);
            held.Quota = wall.Members.Count;
        }

        private IEnumerator StandOnTheSand(Vector3 place, Vector3 facing, int count, List<Vector3> taken)
        {
            Squad squad = _levy.Host.Raise(Sides.First);
            yield return Fill(squad, _levy.Places(place, facing, count, 1.6f, taken), facing, 0f);
            GoForInTheArena(squad, IsOnTheSand);
            squad.Waits = place;
        }

        private IEnumerator StandOverTheSand(float middle)
        {
            Squad squad = _levy.Host.Raise(Sides.First);
            for (int i = 0; i < InTheStands; i++)
            {
                float theta = C.Step(middle, (i - (InTheStands - 1) * 0.5f) * ArchersApart, 0f);
                Vector3 facing = -L.Normal(theta);
                if (_levy.Ground.TryPlace(L.Point(theta, FromTheEdge, L.PodiumHeight), false, out Vector3 stand, 0.6f) && stand.y > L.PodiumHeight * 0.5f)
                {
                    Post(squad, new Station { Place = stand, Facing = facing, Leash = GuardsLeash, Rooted = true, Only = IsInTheArena }, () => Romans.Archer(_levy.Random));
                }
            }

            (squad.WayTo, squad.Waits, squad.Formed) = (_ => null, L.Point(middle, FromTheEdge, L.PodiumHeight), Forming.Loose);
            yield return null;
        }

        /// <summary>He is in the arena, in a way that leads to the sand or further in.</summary>
        private static bool IsInTheArena(Vector3 at)
        {
            // Mostly this much is enough to tell.
            float x = at.x / (L.ArenaA + L.OuterD + 3f), z = at.z / (L.ArenaB + L.OuterD + 3f);
            if (x * x + z * z > 1f)
            {
                return false;
            }

            C.Locate(at.x, at.z, out _, out float d);
            return d < L.OuterD;
        }

        /// <summary>He is past those who hold the ways: on the sand, or up in the stands.</summary>
        private static bool IsOnTheSand(Vector3 at)
        {
            const float upThere = 2f, edge = 2f;
            if (at.y > upThere)
            {
                return IsInTheArena(at);
            }

            float x = at.x / (L.ArenaA + edge), z = at.z / (L.ArenaB + edge);
            return x * x + z * z < 1f;
        }

        /// <summary>From now on they go for one enemy after the other, as long as he is where they are to look.</summary>
        private static void GoFor(Squad squad, System.Func<Vector3, bool> where)
        {
            (squad.Formed, squad.Abreast) = (Forming.AsItSees, 0);
            squad.OpenUp(rush: true);
            squad.Release();
            squad.Restless = true;
            squad.Ignores = at => !where(at);
            squad.WayTo = enemy => where(enemy.Centre) ? enemy.Centre : (Vector3?)null;
        }

        /// <summary>The same in the arena: they also go for those of a squad who have come there before the others.</summary>
        private static void GoForInTheArena(Squad squad, System.Func<Vector3, bool> where)
        {
            GoFor(squad, where);
            squad.WayTo = enemy =>
            {
                DuelistBrain one = enemy.Members.FirstOrDefault(m => m != null && !m.Self.IsDead && where(m.transform.position));
                return one != null ? one.transform.position : (Vector3?)null;
            };
        }
    }
}
