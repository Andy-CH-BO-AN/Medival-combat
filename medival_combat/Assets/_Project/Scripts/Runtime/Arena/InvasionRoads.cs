using System;
using System.Collections.Generic;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The country outside the five gates that they come over when the Roman city is invaded: a broad strip
    /// along each gate road, as wide as a column of ten, narrow only where the western road crosses the river.
    /// In the south the gates lie too near to each other for men with ladders to come along the wall between them: before
    /// each of those there is a field, and they come straight over it.
    /// </summary>
    public static class InvasionRoads
    {
        /// <summary>One before each gate, in the order of <see cref="RomanCityLayout.MainStreets"/>: north-east, north-west, south-west, south, south-east.</summary>
        public const int Gates = 5;
        /// <summary>From this gate on there is a field before each, so far to either side of its road along the wall, and out to so far from the middle of the wall (m).</summary>
        private const int FirstField = 2;
        private const float FieldHalf = 52f, FieldDeep = 125f;
        /// <summary>So far from the gate it goes (m), and half as wide it is.</summary>
        public const float Length = 200f, Half = 22f;
        /// <summary>Half the way over the bridge, between its parapets.</summary>
        private const float BridgeHalf = C.BridgeHalf - 0.5f;
        private const float Pace = 4f;

        /// <summary>A place on the road: the way from the gate out into the country, and half the width of the strip.</summary>
        public readonly struct Stage
        {
            public readonly Vector2 At, Outward;
            public readonly float Half;

            public Stage(Vector2 at, Vector2 outward, float half) => (At, Outward, Half) = (at, outward, half);

            /// <summary>Its edge on the right hand of whoever rides out, or on the left (-1).</summary>
            public Vector2 Edge(float side) => At + new Vector2(Outward.y, -Outward.x) * (Half * side);
        }

        private static List<Stage[]> _all;
        /// <summary>One for each gate, a stage every four metres, the first at the gate.</summary>
        public static IReadOnlyList<Stage[]> All => _all ??= Survey();

        private static List<Stage[]> Survey()
        {
            var all = new List<Stage[]>();
            for (int gate = 0; gate < Gates; gate++)
            {
                Vector2[] road = C.Roads[gate];
                var stages = new List<Stage>();
                const float fine = 0.004f;
                float along = 0f;
                Vector2 at = road[0];
                for (float t = 0f; stages.Count * Pace <= Length; t += fine)
                {
                    Vector2 next = C.Bend(road, t + fine);
                    if (along >= stages.Count * Pace)
                    {
                        stages.Add(Survey(gate, at, (next - at).normalized));
                    }

                    along += (next - at).magnitude;
                    at = next;
                }

                all.Add(stages.ToArray());
            }

            return all;
        }

        /// <summary>On the western road the strip closes in on the bridge, and lies in its line.</summary>
        private static Stage Survey(int gate, Vector2 at, Vector2 outward)
        {
            if (gate != 1)
            {
                return new Stage(at, outward, Half);
            }

            (Vector2 middle, Vector2 way) = C.Crossing;
            float from = Vector2.Dot(at - middle, way);
            float open = Mathf.SmoothStep(0f, 1f, (Mathf.Abs(from) - C.BridgeLength * 0.5f - 7f) / 20f);
            return new Stage(Vector2.Lerp(middle + way * from, at, open), Vector2.Lerp(way, outward, open).normalized, Mathf.Lerp(BridgeHalf, Half, open));
        }

        /// <summary>Before this gate there is a field to come straight at the wall over.</summary>
        public static bool HasField(int gate) => gate >= FirstField;

        /// <summary>The edge of the field before this gate, from the ring round the wall out, across and back, a point every metre; with each the way into the field.</summary>
        public static List<(Vector3 at, Vector3 inward)> FieldEdge(int gate)
        {
            const float step = 1f;
            float theta = C.MainStreets[gate].Theta, from = C.Step(theta, -FieldHalf, C.WallD), to = C.Step(theta, FieldHalf, C.WallD);
            var edge = new List<(Vector3 at, Vector3 inward)>();
            for (float d = C.WalkD; d < C.WallD + FieldDeep; d += step)
            {
                edge.Add((ColosseumLayout.Point(from, d), ColosseumLayout.Tangent(from)));
            }

            int across = Mathf.CeilToInt(C.Arc(from, to, C.WallD + FieldDeep) / step);
            for (int i = 0; i <= across; i++)
            {
                float at = Mathf.Lerp(from, to, i / (float)across);
                edge.Add((ColosseumLayout.Point(at, C.WallD + FieldDeep), -ColosseumLayout.Normal(at)));
            }

            for (float d = C.WallD + FieldDeep - step; d >= C.WalkD; d -= step)
            {
                edge.Add((ColosseumLayout.Point(to, d), -ColosseumLayout.Tangent(to)));
            }

            return edge;
        }

        /// <summary>This place lies on one of the strips or fields, or no farther beside it than this.</summary>
        public static bool Holds(Vector2 p, float beside = 0f) => IsOnAStrip(p, beside) || IsInAField(p, beside);

        /// <summary>The same for the fields alone.</summary>
        public static bool IsInAField(Vector2 p, float beside = 0f)
        {
            for (int gate = FirstField; gate < Gates; gate++)
            {
                float theta = C.MainStreets[gate].Theta, far = FieldDeep + 2f * FieldHalf + beside;
                Vector3 middle = ColosseumLayout.Point(theta, C.WallD);
                if ((p - new Vector2(middle.x, middle.z)).sqrMagnitude > far * far)
                {
                    continue;
                }

                C.Locate(p.x, p.y, out float at, out float d);
                if (d < C.WallD - beside || d > C.WallD + FieldDeep + beside)
                {
                    continue;
                }

                // It widens outwards, and what is beside it is measured where it is asked for.
                at = theta + Mathf.DeltaAngle(theta * Mathf.Rad2Deg, at * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                if (C.Arc(theta, at, d) < C.Arc(theta, C.Step(theta, at < theta ? -FieldHalf : FieldHalf, C.WallD), d) + beside)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The same for the strips along the roads alone.</summary>
        public static bool IsOnAStrip(Vector2 p, float beside = 0f)
        {
            foreach (Stage[] road in All)
            {
                for (int i = 0; i < road.Length - 1; i++)
                {
                    Vector2 way = road[i + 1].At - road[i].At, off = p - road[i].At;
                    float far = Half + beside + Pace;
                    if (off.sqrMagnitude > far * far)
                    {
                        continue;
                    }

                    float t = Mathf.Clamp01(Vector2.Dot(off, way) / way.sqrMagnitude);
                    float half = Mathf.Lerp(road[i].Half, road[i + 1].Half, t) + beside;
                    if (half > 0f && (off - way * t).sqrMagnitude < half * half)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>The stage so far from the gate (m).</summary>
        public static Stage At(int gate, float metres) => All[gate][Mathf.Clamp(Mathf.RoundToInt(metres / Pace), 0, All[gate].Length - 1)];

        /// <summary>Narrower than this to either side it is no road for a column of ten (m).</summary>
        private const float Broad = 10f;

        public static bool IsNarrow(int gate, float metres) => At(gate, metres).Half < Broad;

        /// <summary>Between these it is narrow (m from the gate): the bridge and its ends; both 0: nowhere.</summary>
        public static (float from, float to) NarrowOf(int gate)
        {
            Stage[] road = All[gate];
            int first = Array.FindIndex(road, s => s.Half < Broad), last = Array.FindLastIndex(road, s => s.Half < Broad);
            return first < 0 ? (0f, 0f) : (first * Pace, last * Pace);
        }

        /// <summary>How far from the gate along the road the stage is that is nearest to this place (m).</summary>
        public static float Along(int gate, Vector3 at)
        {
            Stage[] road = All[gate];
            int best = 0;
            float least = float.PositiveInfinity;
            for (int i = 0; i < road.Length; i++)
            {
                float far = (road[i].At - new Vector2(at.x, at.z)).sqrMagnitude;
                if (far < least)
                {
                    (least, best) = (far, i);
                }
            }

            return best * Pace;
        }

        /// <summary>The same without steps, and on past the gate: less than 0 behind where the road begins.</summary>
        public static float MetresFrom(int gate, Vector3 at)
        {
            float stage = Along(gate, at);
            Stage one = At(gate, stage);
            return stage + Vector2.Dot(new Vector2(at.x, at.z) - one.At, one.Outward);
        }

        /// <summary>How far this place lies to the right of the middle of the road, for whoever rides in (m).</summary>
        public static float AsideOf(int gate, Vector3 at)
        {
            Stage one = At(gate, Along(gate, at));
            return Vector2.Dot(new Vector2(at.x, at.z) - one.At, new Vector2(-one.Outward.y, one.Outward.x));
        }

        /// <summary>The place so far from the gate (m), on the land, and the way towards the city from there.</summary>
        public static (Vector3 at, Vector3 inward) From(int gate, float metres)
        {
            Stage stage = At(gate, metres);
            return (new Vector3(stage.At.x, C.Height(stage.At.x, stage.At.y), stage.At.y), new Vector3(-stage.Outward.x, 0f, -stage.Outward.y));
        }

        /// <summary>The middle of the road so far from the gate (m), without steps; its height is not told.</summary>
        public static Vector3 Middle(int gate, float metres)
        {
            Stage[] road = All[gate];
            float at = Mathf.Clamp(metres / Pace, 0f, road.Length - 1f);
            int i = Mathf.Min((int)at, road.Length - 2);
            Vector2 p = Vector2.Lerp(road[i].At, road[i + 1].At, at - i);
            return new Vector3(p.x, 0f, p.y);
        }

        /// <summary>The city with these strips: all the ground of an invasion.</summary>
        public static Bounds Ground
        {
            get
            {
                float reach = C.WalkD + 3f;
                var bounds = new Bounds(Vector3.zero, new Vector3(2f * (ColosseumLayout.ArenaA + reach), 0f, 2f * (ColosseumLayout.ArenaB + reach)));
                foreach (Stage[] road in All)
                {
                    foreach (Stage stage in road)
                    {
                        bounds.Encapsulate(new Vector3(stage.At.x - Half, 0f, stage.At.y - Half));
                        bounds.Encapsulate(new Vector3(stage.At.x + Half, 0f, stage.At.y + Half));
                    }
                }

                for (int gate = FirstField; gate < Gates; gate++)
                {
                    foreach ((Vector3 at, _) in FieldEdge(gate))
                    {
                        bounds.Encapsulate(new Vector3(at.x, 0f, at.z));
                    }
                }

                bounds.center = new Vector3(bounds.center.x, 9f, bounds.center.z);
                bounds.size = new Vector3(bounds.size.x, 46f, bounds.size.z);
                return bounds;
            }
        }
    }
}
