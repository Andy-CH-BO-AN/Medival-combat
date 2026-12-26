using System.Collections.Generic;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The country made solid where riders come at the city (<see cref="InvasionRoads"/>): the drawn land itself
    /// bears them, the roads and the bridge too, and unseen walls keep everybody on it.
    /// </summary>
    public sealed partial class Colosseum
    {
        /// <summary>The scene whose arena opens the roads as it wakes, or null: building it once is enough.</summary>
        public static string OpensRoadsIn { get; set; }

        /// <summary>Lets riders in from the country, by two of its gates, and builds it anew with the others shut.</summary>
        public void OpenTheRoads()
        {
            (gatesOpen, roadsOpen) = (true, true);
            Rebuild();
        }

        /// <summary>The land drawn between these four corners bears whoever comes over it, if it is near a road.</summary>
        private void BearRiders(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            const float beside = 10f; // no corner of a large piece need lie on the road
            Vector3 middle = (a + b + c + d) * 0.25f;
            if (!OnTheRoads(middle, beside) && !OnTheRoads(a, beside) && !OnTheRoads(b, beside) && !OnTheRoads(c, beside) && !OnTheRoads(d, beside))
            {
                return;
            }

            _collision.Triangle(a, b, c, Vector3.up);
            _collision.Triangle(a, c, d, Vector3.up);
        }

        private bool OnTheRoads(Vector3 p, float beside) => roadsOpen && InvasionRoads.Holds(new Vector2(p.x, p.z), beside);

        /// <summary>
        /// The ring where the way out is barred, open where a road goes through, and a wall along both sides of
        /// each road and across its far end.
        /// </summary>
        private void FenceTheRoads()
        {
            const float low = -8f, high = 45f;
            void Wall(Vector3 a, Vector3 b, Vector3 inward) => _unseen.Quad(new Vector3(a.x, low, a.z), new Vector3(b.x, low, b.z), new Vector3(b.x, high, b.z), new Vector3(a.x, high, a.z), inward);
            const int pieces = 1440; // about a metre each: so far the ring may reach into a road
            for (int i = 0; i < pieces; i++)
            {
                float t0 = i * Mathf.PI * 2f / pieces, t1 = (i + 1) * Mathf.PI * 2f / pieces;
                Vector3 a = L.Point(t0, C.WalkD), b = L.Point(t1, C.WalkD);
                if (!OnTheRoads(a, 0f) || !OnTheRoads(b, 0f))
                {
                    Wall(a, b, -L.Normal(t0));
                }
            }

            foreach (InvasionRoads.Stage[] road in InvasionRoads.All)
            {
                Vector3 On(Vector2 p) => new Vector3(p.x, 0f, p.y);
                for (int i = 0; i < road.Length - 1; i++)
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector3 a = On(road[i].Edge(side)), b = On(road[i + 1].Edge(side));
                        C.Locate(b.x, b.z, out _, out float d);
                        if (d > C.WalkD) // up to there one may walk along the wall
                        {
                            Wall(a, b, On(road[i].At) - a);
                        }
                    }
                }

                InvasionRoads.Stage last = road[road.Length - 1];
                Wall(On(last.Edge(-1f)), On(last.Edge(1f)), -On(last.Outward));
            }
        }
    }
}
