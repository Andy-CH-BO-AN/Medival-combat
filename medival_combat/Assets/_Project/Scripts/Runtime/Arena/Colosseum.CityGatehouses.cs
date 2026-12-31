using System.Collections.Generic;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The flat roof over the chamber of each city gate, with battlements to the country and to the town, and the two
    /// flights of stairs that lead up to it: from the guard room in either tower a door goes out on to a landing over the
    /// lane, and from there steps run along the back of the tower to the roof.
    /// </summary>
    public sealed partial class Colosseum
    {
        private const float GateBack = 2.1f, GateRoof = WalkY + 3.9f;
        /// <summary>Of the stairs: half their breadth, how far from the middle of the tower they begin and its door is (away from the gate), how far in over the roof they end, and how long the landings are below and above (m).</summary>
        private const float RoofStairHalf = 0.75f, RoofStairFrom = 1.4f, RoofDoorAside = 1.95f, RoofStairIn = 0.8f, LowerLanding = 1.55f, UpperLanding = 1.72f;
        /// <summary>The battlements of the roof: one merlon to so many metres, and how thick they are (m).</summary>
        private const float RoofMerlonEvery = 1.75f, RoofWallThick = 0.46f;
        /// <summary>An archer stands so far behind a window or a battlement; and nearer to the middle of the chamber than this the windlass is in his way (m).</summary>
        private const float BehindIt = 0.45f, WindlassHalf = 2.4f;

        private static float GateWide(int gate) => C.MainStreets[gate].Width * 0.5f + 0.4f;

        private static int RoofMerlons(float metres) => Mathf.Max(1, Mathf.RoundToInt(metres / RoofMerlonEvery));

        /// <summary>The battlement to the town reaches so far to either side: beyond it the stairs come up.</summary>
        private static float RoofBackHalf(float half) => half - RoofStairIn - UpperLanding;

        /// <summary>A place for an archer in a gatehouse, looking to the country; and one near it from where he looks into the town, if there is any.</summary>
        public readonly struct Lookout
        {
            public readonly (Vector3 at, Vector3 facing) Country;
            public readonly (Vector3 at, Vector3 facing)? Town;

            public Lookout((Vector3 at, Vector3 facing) country, (Vector3 at, Vector3 facing)? town) => (Country, Town) = (country, town);
        }

        /// <summary>At the windows of the chamber over a gate, but for those behind the windlass.</summary>
        public static List<Lookout> InTheGatehouse(int gate)
        {
            const float wall = 0.6f;
            Bay bay = AtWall(C.MainStreets[gate].Theta);
            var all = new List<Lookout>();
            foreach (Hole window in Windows(GateWide(gate), true))
            {
                if (Mathf.Abs(window.X) > WindlassHalf)
                {
                    all.Add(new Lookout((bay.At(window.X, WalkY, GateFront + wall + BehindIt), -bay.Out), (bay.At(window.X, WalkY, GateBack - wall - BehindIt), bay.Out)));
                }
            }

            return all;
        }

        /// <summary>At the gaps in the battlements on the roof of a gate, from the middle outwards.</summary>
        public static List<Lookout> OnTheGatehouse(int gate)
        {
            float half = GateWide(gate);
            Bay bay = AtWall(C.MainStreets[gate].Theta);
            List<float> country = RoofGaps(half), town = RoofGaps(RoofBackHalf(half));
            var all = new List<Lookout>();
            for (int i = 0; i < country.Count; i++)
            {
                all.Add(new Lookout((bay.At(country[i], GateRoof, GateFront + RoofWallThick + BehindIt), -bay.Out),
                    i < town.Count ? (bay.At(town[i], GateRoof, GateBack - RoofWallThick - BehindIt), bay.Out) : ((Vector3, Vector3)?)null));
            }

            return all;
        }

        /// <summary>Between the merlons of a battlement that reaches so far to either side (m), from the middle outwards.</summary>
        private static List<float> RoofGaps(float half)
        {
            var gaps = new List<float>();
            int count = RoofMerlons(half * 2f);
            for (int i = 1; i < count; i++)
            {
                gaps.Add(Mathf.Lerp(-half, half, i / (float)count));
            }

            gaps.Sort((a, b) => Mathf.Abs(a).CompareTo(Mathf.Abs(b)));
            return gaps;
        }

        /// <summary>He is in the gatehouse, its towers or on its roof, not on the open walk; whatever his height.</summary>
        public static bool IsAtTheGatehouse(int gate, Vector3 at)
        {
            Bay bay = AtWall(C.MainStreets[gate].Theta);
            return Mathf.Abs(Vector3.Dot(at - bay.Foot, bay.Along)) < GateHalf(gate);
        }

        /// <summary>The stairs to the roof of a gate: where they begin, on the landing outside the guard room, and end.</summary>
        /// <param name="side">1 or -1: which of the two.</param>
        public static (Vector3 foot, Vector3 top) StairsToTheRoof(int gate, float side)
        {
            float half = GateWide(gate);
            Bay bay = AtWall(C.MainStreets[gate].Theta);
            return (bay.At(side * (half + TowerHalf + RoofStairFrom + 0.6f), WalkY, GateBack + RoofStairHalf), bay.At(side * (half - RoofStairIn - UpperLanding * 0.5f), GateRoof, GateBack + RoofStairHalf));
        }

        private void GateRoofTop(Bay bay, float half)
        {
            float back = RoofBackHalf(half), front = GateFront + RoofWallThick * 0.5f, behind = GateBack - RoofWallThick * 0.5f;
            RoofWall(bay, -half, half, front, merlons: true);
            RoofWall(bay, -back, back, behind, merlons: true);
            foreach (float s in new[] { -1f, 1f })
            {
                RoofWall(bay, Mathf.Min(s * half, s * (half - RoofStairIn)), Mathf.Max(s * half, s * (half - RoofStairIn)), behind, merlons: false); // beside the last steps
                RoofStairs(bay, half, s);
            }

            _lot.OnFoot.Add(new RomanCityView.Box(bay.At(0f, GateRoof + 1f, (GateFront + GateBack) * 0.5f), bay.FacingOut, new Vector3(half * 2f, 2.4f, GateBack - GateFront)));
        }

        /// <summary>One sees and shoots over it and between its merlons, but nobody climbs out there.</summary>
        private void RoofWall(Bay bay, float x0, float x1, float depth, bool merlons)
        {
            const float low = 0.64f, high = 0.75f;
            MeshBuilder stone = Mesh(Part.Facade);
            stone.Tint = Tufa;
            Solid(Part.Facade, bay.At((x0 + x1) * 0.5f, GateRoof + low * 0.5f, depth), new Vector3(x1 - x0, low, RoofWallThick), bay.FacingOut);
            _unseen.Box(bay.At((x0 + x1) * 0.5f, GateRoof + 0.9f, depth), new Vector3(x1 - x0, 1.8f, RoofWallThick), bay.FacingOut);
            int count = merlons ? RoofMerlons(x1 - x0) : 0;
            for (int i = 0; i < count; i++)
            {
                Solid(Part.Facade, bay.At(Mathf.Lerp(x0, x1, (i + 0.5f) / count), GateRoof + low + high * 0.5f - 0.01f, depth), new Vector3(0.95f, high, RoofWallThick), bay.FacingOut);
            }

            stone.Tint = Color.white;
        }

        /// <summary>From the door in the back of the tower on this side of the gate up to its roof.</summary>
        /// <param name="s">On which side: 1 or -1.</param>
        private void RoofStairs(Bay bay, float half, float s)
        {
            const float foot = WalkY + 0.03f, slab = 0.25f; // a hair higher than the cornice of the tower
            Vector3 way = bay.Along * -s;
            float from = half + TowerHalf + RoofStairFrom, climb = from - (half - RoofStairIn), rise = GateRoof - foot;
            var up = new Bay(bay.At(s * from, 0f, GateBack + RoofStairHalf), Vector3.Cross(Vector3.up, way), way);
            Mesh(Part.Walkway).Tint = new Color(0.82f, 0.77f, 0.70f);
            Flight(Part.Walkway, up, RoofStairHalf, foot, GateRoof, climb, 19, open: true);
            Mesh(Part.Walkway).Tint = Color.white;

            MeshBuilder stone = Mesh(Part.Facade);
            stone.Tint = Tufa;
            Solid(Part.Facade, up.At(0f, foot - slab * 0.5f, 0.35f - (LowerLanding + 0.35f) * 0.5f), new Vector3(RoofStairHalf * 2f, slab, LowerLanding + 0.35f), up.FacingOut);
            Solid(Part.Facade, up.At(0f, GateRoof - slab * 0.5f, climb + UpperLanding * 0.5f), new Vector3(RoofStairHalf * 2f, slab, UpperLanding), up.FacingOut);
            // Brackets out of the wall bear it all.
            foreach (float t in new[] { -1.35f, -0.1f, climb * 0.3f, climb * 0.6f, climb * 0.88f, climb + 1.5f })
            {
                float under = foot + rise * Mathf.Clamp01(t / climb) - slab - 0.02f;
                stone.Box(up.At(0f, under - 0.18f, t) - bay.Out * 0.2f, new Vector3(RoofStairHalf * 2f - 0.4f, 0.36f, 0.3f), up.FacingOut);
            }

            stone.Tint = Color.white;
            Banister(up, bay.Out, RoofStairHalf, foot, GateRoof, climb);
            Vector3 aside = bay.Out * (RoofStairHalf - 0.07f);
            MeshBuilder trim = Mesh(Part.Trim);
            trim.Tint = Tufa;
            Solid(Part.Trim, up.At(0f, foot + 0.4f, 0.2f - (LowerLanding + 0.2f) * 0.5f) + aside, new Vector3(0.18f, 1.26f, LowerLanding + 0.2f), up.FacingOut);
            Solid(Part.Trim, up.At(0f, foot + 0.4f, 0.09f - LowerLanding), new Vector3(RoofStairHalf * 2f, 1.26f, 0.18f), up.FacingOut);
            trim.Tint = Color.white;
            _lot.OnFoot.Add(new RomanCityView.Box(up.At(0f, (foot + GateRoof) * 0.5f + 0.9f, climb * 0.5f), up.FacingOut, new Vector3(RoofStairHalf * 2f, rise + 2.2f, climb + 3.4f)));
        }
    }
}
