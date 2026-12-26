using System;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using MedievalCombat.Sieges;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The ladders with which their men on foot come over the wall on both flanks of one gate. They lie along the
    /// outside of the wall, out of a bow's shot, and are carried round to it: so nobody gets in the way of the riders on
    /// the road. Once one stands it stays there; whether ways lead up it depends on whether anybody holds the wall.
    /// </summary>
    public sealed class Escalade : MonoBehaviour, IScaledWall
    {
        public const int Flanks = 2;
        /// <summary>The gaps in the battlements where they are set, counted from the gate's tower.</summary>
        public static readonly float[] Gaps = { 2f, 4f, 6f };
        /// <summary>The first of them is carried so far, and the next lies so far behind it (m).</summary>
        private const float From = 126f, Apart = 12f;
        /// <summary>Four men carry one at a trot (m/s).</summary>
        private const float Pace = 3f;
        /// <summary>They come along the wall so far from it, and turn towards it between these (m, on their way from its outer face).</summary>
        private const float Lane = 13.4f, Straight = 11f, Turned = 17f;
        /// <summary>The men stand between that lane and the wall (as far out as the city's plan counts), the first band this far from the gate's tower and the next so far behind it (m).</summary>
        private const float MensLane = 162.5f, FirstBand = 122f, BandsApart = 12f;
        /// <summary>From here others come for the fallen, and there they wait while they have been called back (m).</summary>
        private const float ComeFrom = 165f, CalledBack = 45f;
        /// <summary>Whoever has no hand at a ladder stays so far behind the last (m).</summary>
        private const float KeepsBehind = 14f;

        private readonly List<AssaultLadder>[] _ladders = { new List<AssaultLadder>(), new List<AssaultLadder>() };
        private Material _wood;
        private int _gate;

        /// <summary>All of them, on both flanks.</summary>
        public IEnumerable<AssaultLadder> Ladders
        {
            get
            {
                foreach (List<AssaultLadder> flank in _ladders)
                {
                    foreach (AssaultLadder ladder in flank)
                    {
                        yield return ladder;
                    }
                }
            }
        }

        public static Escalade Build(Transform parent, int gate, PropMaterials materials)
        {
            var escalade = new GameObject("Escalade " + gate).AddComponent<Escalade>();
            escalade.transform.SetParent(parent, false);
            (escalade._gate, escalade._wood) = (gate, materials.Wood);
            for (int flank = 0; flank < Flanks; flank++)
            {
                for (int i = 0; i < Gaps.Length; i++)
                {
                    (Func<float, Vector3> way, Vector3 forward) = escalade.WayTo(flank, Gaps[i]);
                    AssaultLadder ladder = AssaultLadder.Build(escalade, way, forward, From + i * Apart, Pace);
                    ladder.LeadsUp = false;
                    escalade._ladders[flank].Add(ladder);
                }
            }

            return escalade;
        }

        // ------------------------------------------------------------------ where

        private static float Onwards(int flank) => flank == 0 ? 1f : -1f;

        /// <summary>Along the wall and then straight at it: the place so far from its outer face.</summary>
        private (Func<float, Vector3> way, Vector3 forward) WayTo(int flank, float gap)
        {
            (Vector3 at, Vector3 facing) there = Colosseum.BesideGate(_gate, flank, gap);
            Vector3 foot = Colosseum.FootOfTheWall(there);
            C.Locate(foot.x, foot.z, out float theta, out _);
            const float d = C.WallD + C.WallHalf + Lane;
            Vector3 Along(float metres) => L.Point(C.Step(theta, Onwards(flank) * metres, d), d);
            Vector3 a = foot + there.facing * Straight, b = foot + there.facing * Lane, c = Along(Turned - Lane);
            Vector3 Way(float outwards)
            {
                if (outwards <= Straight)
                {
                    return foot + there.facing * outwards;
                }

                float t = (outwards - Straight) / (Turned - Straight);
                return t >= 1f ? Along(outwards - Lane) : Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);
            }

            return (Way, -there.facing);
        }

        /// <summary>A place along the outside of the wall, so far from the gate's tower on that flank (m), and the way to the gate from there.</summary>
        private (Vector3 at, Vector3 onwards) Beside(int flank, float metres)
        {
            Vector3 tower = Colosseum.BesideGate(_gate, flank, 0f).at;
            C.Locate(tower.x, tower.z, out float theta, out _);
            theta = C.Step(theta, Onwards(flank) * metres, MensLane);
            return (L.Point(theta, MensLane), L.Tangent(theta) * -Onwards(flank));
        }

        /// <summary>Where a band is drawn up, the first on that flank, the second and so on.</summary>
        public (Vector3 at, Vector3 onwards) Muster(int flank, int number) => Beside(flank, FirstBand + number * BandsApart);

        /// <summary>Where others come from later.</summary>
        public (Vector3 at, Vector3 onwards) Arrival(int flank) => Beside(flank, ComeFrom);

        /// <summary>Where they go when they are called back.</summary>
        public Vector3 Rest(int flank) => Beside(flank, CalledBack).at;

        /// <summary>
        /// The mounted archers' round beside the ladders, along the wall within a bow's shot of whoever holds it: so far
        /// along it from the near end (m), and so far out from the middle of the round.
        /// </summary>
        public Vector3 ArchersRound(int flank, float along, float outwards)
        {
            Vector3 tower = Colosseum.BesideGate(_gate, flank, 0f).at;
            C.Locate(tower.x, tower.z, out float theta, out _);
            return L.Point(C.Step(theta, Onwards(flank) * (RoundFrom + along), RoundOut), RoundOut + outwards);
        }

        /// <summary>That round begins so far from the gate's tower (m), its middle lies so far out as the city's plan counts, it is so long and half as broad.</summary>
        private const float RoundFrom = 31f, RoundOut = 166.5f;
        public const float RoundLong = 36f, RoundHalf = 5.5f;

        /// <summary>For horses that are in the way: close under the wall, away from the ladders' lane.</summary>
        public static Vector3 UnderTheWall(int gate, int flank)
        {
            Vector3 tower = Colosseum.BesideGate(gate, flank, 0f).at;
            C.Locate(tower.x, tower.z, out float theta, out _);
            const float d = C.WallD + 4.5f, off = 70f;
            return L.Point(C.Step(theta, Onwards(flank) * off, d), d);
        }

        /// <summary>One of the ladders on that flank stands.</summary>
        public bool IsUp(int flank) => _ladders[flank].Exists(l => l.Stands != null);

        /// <summary>On the walk where the first of them that stands comes up; before that behind those that are still carried.</summary>
        public Vector3 Rally(int flank)
        {
            AssaultLadder last = _ladders[flank][0];
            foreach (AssaultLadder ladder in _ladders[flank])
            {
                if (ladder.Stands != null)
                {
                    return ladder.Stands.Mouth;
                }

                last = ladder.Out > last.Out ? ladder : last;
            }

            return last.Place(last.Out + KeepsBehind);
        }

        // ------------------------------------------------------------------ who carries them

        /// <summary>The wall is to be climbed, or not any more. One that is just being swung up goes on; whoever is on one too.</summary>
        /// <param name="men">Those of that flank who may lend a hand; the nearest who have nothing better to do are taken.</param>
        public void Climb(bool climbs, Func<int, IEnumerable<DuelistBrain>> men)
        {
            for (int flank = 0; flank < Flanks; flank++)
            {
                foreach (AssaultLadder ladder in _ladders[flank])
                {
                    (ladder.Goes, ladder.LeadsUp) = (climbs, climbs);
                    if (!climbs && !ladder.Rises)
                    {
                        ladder.DismissCrew();
                    }

                    while (ladder.NeedsCrew && ladder.Crew < ladder.Places)
                    {
                        DuelistBrain next = Nearest(ladder.transform.position, men(flank));
                        if (next == null)
                        {
                            break;
                        }

                        ladder.TakeOn(next);
                    }
                }
            }
        }

        /// <summary>The nearest of them who could lend a hand here: outside the wall, on the ground and with nothing better to do; null: nobody.</summary>
        internal static DuelistBrain Nearest(Vector3 there, IEnumerable<DuelistBrain> men, float within = float.PositiveInfinity)
        {
            DuelistBrain best = null;
            float least = within * within;
            foreach (DuelistBrain man in men)
            {
                if (man == null || man.Self.IsDead || !man.enabled || man.Station != null || man.Self.OnLadder != null || IsFighting(man))
                {
                    continue;
                }

                Vector3 at = man.transform.position;
                float far = (at - there).sqrMagnitude;
                if (far >= least)
                {
                    continue;
                }

                C.Locate(at.x, at.z, out _, out float d);
                if (d > C.WallD + C.WallHalf)
                {
                    (least, best) = (far, man);
                }
            }

            return best;
        }

        private static bool IsFighting(DuelistBrain man) =>
            man.Opponent != null && (man.Opponent.transform.position - man.transform.position).sqrMagnitude < 6f * 6f;

        // ------------------------------------------------------------------ what they are made of

        public Ladder.Plan LadderPlan => Colosseum.WallLadder;

        public Transform MakeLadder(out Transform body)
        {
            var root = new GameObject("Ladder to be carried");
            root.transform.SetParent(transform, false);
            root.AddComponent<Rigidbody>().isKinematic = true;
            Ladder.Plan plan = LadderPlan;
            Vector3 foot = plan.On(0f), up = (plan.On(1f) - foot).normalized;
            float Along(Vector3 at) => Vector3.Dot(at - foot, up);
            var wood = new MeshBuilder { Vary = new System.Random(5), GrainAlong = true, Tint = new Color(0.52f, 0.41f, 0.29f) };
            foreach (float x in new[] { -Ladder.HalfWidth, Ladder.HalfWidth })
            {
                wood.Cylinder(new Vector3(x, -0.1f, 0f), Vector3.up, 0.05f, 0.04f, Along(plan.On(plan.Top + 0.1f)) + 0.1f, 8);
            }

            for (int i = 0; i < plan.Rungs; i++)
            {
                wood.Cylinder(new Vector3(-Ladder.HalfWidth - 0.03f, Along(plan.Rung(i)), 0f), Vector3.right, Ladder.RungRadius, Ladder.RungRadius, Ladder.HalfWidth * 2f + 0.06f, 6);
            }

            body = Props.Piece(root.transform, "Ladder", wood, _wood).transform;
            return root.transform;
        }

        public Ladder RaiseLadder(Vector3 at, Quaternion facing)
        {
            Ladder.Plan plan = LadderPlan;
            Ladder ladder = Ladder.Raise(transform, at, facing, plan);
            foreach (Ladder.Piece piece in Ladder.Solids(plan))
            {
                var solid = new GameObject("Solid");
                solid.transform.SetParent(ladder.transform, false);
                solid.transform.SetLocalPositionAndRotation(piece.Middle, piece.Turned);
                Props.Solid(solid, Vector3.zero, piece.Size, SurfaceKind.Wood);
            }

            return ladder;
        }
    }
}
