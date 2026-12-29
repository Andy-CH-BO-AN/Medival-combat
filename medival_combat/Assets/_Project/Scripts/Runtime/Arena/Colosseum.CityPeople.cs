using System.Collections.Generic;
using UnityEngine;
using Act = MedievalCombat.Arena.RomanStreetFolk.Act;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Who is about in the city, and why: people queue to be let into the arena, sellers call out behind their
    /// stalls and others haggle before them, some carry loads from the gates, carts come and go, guards stand
    /// at gates and tunnels and walk the wall. (Those in the houses are placed with their rooms.)
    /// </summary>
    public sealed partial class Colosseum
    {
        private void PeopleTheStreets()
        {
            if (!crowd || _stormed || streetFolk == null || MaterialFor(Part.Folk) == null) // nobody strolls about when riders are coming
            {
                return;
            }

            var go = new GameObject("People") { hideFlags = HideFlags.DontSave, layer = _city.gameObject.layer };
            go.transform.SetParent(_city, false);
            _folk = go.AddComponent<RomanStreetFolk>();
            if (!_folk.Begin(streetFolk, MaterialFor(Part.Folk), () => _view.CityMoves, () => (_view.Eye, _view.Looking), RomanStreetFolk.Reach))
            {
                return; // the streets stay empty
            }

            var random = new System.Random(treeSeed * 100 + 41);
            foreach (RomanStreetFolk.Post post in Posts())
            {
                _folk.Stand(post, random);
            }

            Queues(random);
            Walkers(random);
            Carts(random);
            _view.Welcome();
        }

        /// <summary>
        /// Another group of the same people, whom somebody else moves about: those who have left the streets or their
        /// seats and are after the player (<see cref="RomanMob"/>).
        /// </summary>
        internal bool Join(RomanStreetFolk others, System.Func<(Vector3 at, Vector3 way)> eyes) =>
            others.Begin(streetFolk, MaterialFor(Part.Folk), null, eyes, RomanStreetFolk.ReachInAMob, passable: true);

        /// <summary>What the people of the streets are dyed with, for somebody who dresses fighters in their bodies. The materials are his to destroy.</summary>
        internal bool TryDress(out Material[] skins, out Material[] dyes)
        {
            Material folk = MaterialFor(Part.Folk);
            (skins, dyes) = (null, null);
            if (streetFolk == null || folk == null || !RomanFigures.Read(streetFolk))
            {
                return false;
            }

            skins = System.Array.ConvertAll(RomanStreetFolk.Skins, skin => RomanStreetFolk.Tinted(folk, skin));
            dyes = System.Array.ConvertAll(RomanStreetFolk.Dyes, dye => RomanStreetFolk.Tinted(folk, dye));
            return true;
        }

        /// <summary>Everyone who stands or sits somewhere: those the lots were built with, and those of the streets.</summary>
        private IEnumerable<RomanStreetFolk.Post> Posts()
        {
            foreach (Lot lot in _shown)
            {
                foreach (RomanStreetFolk.Post post in lot.People)
                {
                    yield return post;
                }
            }

            var random = new System.Random(treeSeed * 100 + 7);
            float Between(float a, float b) => a + (float)random.NextDouble() * (b - a);
            RomanStreetFolk.Post At(Act act, Look look, Vector3 at, Vector3 towards, float seat = 0f)
            {
                Vector3 way = towards - at;
                return new RomanStreetFolk.Post { Act = act, Look = look, At = at, Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, Seat = seat };
            }

            // Behind every stall somebody calls out his wares; before most of them somebody haggles.
            foreach (C.Stall stall in C.Stalls)
            {
                Vector3 seller = L.Point(stall.Theta, stall.D + 1.05f), side = L.Tangent(stall.Theta), front = L.Point(stall.Theta, stall.D - 1.3f);
                yield return At(Act.Sell, random.Next(3) == 0 ? Look.Woman : Look.Man, seller, front);
                if (random.Next(5) > 0)
                {
                    Vector3 buyer = front + side * Between(-0.9f, 0.9f);
                    yield return At(random.Next(3) == 0 ? Act.Idle : Act.Talk, random.Next(5) == 0 ? Look.Statesman : random.Next(2) == 0 ? Look.Woman : Look.Man, buyer, seller);
                }
            }

            // Knots of people who have run into each other, all facing the middle of the knot.
            var knots = new List<Vector3>();
            foreach (float degrees in new[] { 5f, 15.5f, 48f, 60f, 121f, 135f, 164.5f, 176f, 206f, 220f, 233f, 249f, 291f, 306f, 326f, 338f, 351f })
            {
                knots.Add(L.Point(degrees * Mathf.Deg2Rad, Between(43.2f, 45.4f)));
            }

            foreach (float degrees in new[] { 12f, 27.5f, 31f, 151f, 169f, 214f, 240f, 262f, 279.5f, 298f, 312f, 355f })
            {
                knots.Add(L.Point(degrees * Mathf.Deg2Rad, 53.6f));
            }

            foreach ((float x, float z) in new[] { (-7f, 96f), (8f, 94f), (-6f, 112f), (7.5f, 113f), (-24f, 104f), (22f, 107f), (-32f, 120f), (31f, 119f), (-26f, 126f) })
            {
                knots.Add(new Vector3(x, 0.03f, z));
            }

            foreach (Vector3 middle in knots)
            {
                int people = 2 + random.Next(3);
                float first = Between(0f, 6f);
                for (int i = 0; i < people; i++)
                {
                    float a = first + i * Mathf.PI * 2f / people + Between(-0.25f, 0.25f);
                    Vector3 at = middle + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (0.55f + people * 0.09f);
                    bool forum = middle.z > 90f && Mathf.Abs(middle.x) < 40f;
                    yield return At(i == 0 || random.Next(3) > 0 ? Act.Talk : Act.Idle, random.Next(forum ? 2 : 6) == 0 ? Look.Statesman : random.Next(3) == 0 ? Look.Woman : Look.Man, at, middle);
                }
            }

            // Guards: at the mouths of the tunnels, the main gate, the city's gates, the temple.
            foreach (float degrees in L.ExitTunnelDegrees)
            {
                float theta = degrees * Mathf.Deg2Rad;
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 at = L.Point(theta, L.OuterD + 1.3f) + L.Tangent(theta) * (s * (L.TunnelHalfWidth + 0.85f));
                    yield return At(Act.Guard, Look.Guard, at, at + L.Normal(theta));
                }
            }

            foreach (float degrees in EntranceDegrees)
            {
                float theta = EntranceArch(degrees);
                Vector3 at = L.Point(theta, L.OuterD + 0.9f) - L.Tangent(theta) * 1.75f;
                yield return At(Act.Guard, Look.Guard, at, at + L.Normal(theta) + L.Tangent(theta) * 0.7f);
            }

            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 porch = new Vector3(s * 2.35f, 0f, -(L.ArenaB + L.OuterD + 1.1f));
                yield return At(Act.Guard, Look.Guard, porch, porch + Vector3.back);
                Vector3 steps = TempleFoot + new Vector3(s * 8.6f, 0f, -1f);
                yield return At(Act.Guard, Look.Guard, steps, steps + Vector3.back);
            }

            for (int g = 0; g < C.MainStreets.Length; g++)
            {
                float theta = C.MainStreets[g].Theta;
                foreach (float s in new[] { -1f, 1f })
                {
                    foreach (float d in new[] { C.WallD - 3.4f, C.WallD + 4.4f })
                    {
                        Vector3 at = L.Point(theta, d) + L.Tangent(theta) * (s * (C.MainStreets[g].Width * 0.5f - 0.9f));
                        yield return At(Act.Guard, Look.Guard, at, at + L.Normal(theta) * (d > C.WallD ? 1f : -1f) - L.Tangent(theta) * (s * 0.5f));
                    }
                }
            }

            // Sitting on the temple steps, close to the edge, their feet two steps lower.
            foreach ((float x, int step, Look look) in new[] { (-6.2f, 4, Look.Man), (-5.1f, 4, Look.Statesman), (4.6f, 6, Look.Man), (6.4f, 3, Look.Man) })
            {
                float rise = TempleFloor / 15f, run = TempleFloor * 1.75f / 15f;
                Vector3 at = TempleFoot + new Vector3(x, (step - 1) * rise, (step + 0.42f) * run);
                yield return At(Act.Rest, look, at, at + Vector3.back + Vector3.right * 0.12f, 2f * rise);
            }
        }

        private void Queues(System.Random random)
        {
            foreach (float degrees in EntranceDegrees)
            {
                float theta = EntranceArch(degrees), into = L.OuterD - ArcadeDepth;
                float side = degrees > 90f && degrees < 270f ? -1f : 1f; // the line bends away from the tunnel or the main gate beside it
                // Out of the arch two farther on, along the wall, back in line, and in at this one.
                float exit = C.Step(theta, side * 11.2f, L.OuterD);
                var way = new List<Vector3> { L.Point(exit, into + 1f), L.Point(exit, L.OuterD + 1.8f) };
                for (int i = 0; i <= 5; i++)
                {
                    way.Add(L.Point(C.Step(theta, side * (12.6f + i * 0.9f), 44f), Mathf.Lerp(L.OuterD + 2.6f, 44.4f, i / 5f)));
                }

                for (int i = 0; i <= 8; i++)
                {
                    way.Add(L.Point(C.Step(theta, side * Mathf.Lerp(15f, 0.8f, i / 8f), 45.6f), Mathf.Lerp(45.8f, 44.6f, i / 8f)));
                }

                way.Add(L.Point(theta, 43.4f));
                way.Add(L.Point(theta, L.OuterD + 1.4f));
                int head = way.Count - 1;
                way.Add(L.Point(theta, into + 1f));
                if (RingOpen)
                {
                    // One sees them behind the arches: they go along the corridor there.
                    float inside = (RingIn + RingOut) * 0.5f;
                    foreach (float along in new[] { 0f, 5.6f, 11.2f })
                    {
                        way.Add(L.Point(C.Step(theta, side * along, L.OuterD), inside));
                    }
                }

                float metres = 0f;
                for (int i = 1; i <= head; i++)
                {
                    metres += Vector3.Distance(way[i - 1], way[i]);
                }

                _folk.Wait(new RomanStreetFolk.Route(way), metres, 12, random);
            }
        }

        /// <summary>A way out along a street or an arc and back on its other side.</summary>
        private static RomanStreetFolk.Route ThereAndBack(System.Func<float, float, Vector3> at, float from, float to, float aside, int pieces)
        {
            var way = new List<Vector3>();
            for (int i = 0; i <= pieces; i++)
            {
                way.Add(at(Mathf.Lerp(from, to, i / (float)pieces), -aside));
            }

            for (int i = 0; i <= pieces; i++)
            {
                way.Add(at(Mathf.Lerp(to, from, i / (float)pieces), aside));
            }

            return new RomanStreetFolk.Route(way);
        }

        private void Walkers(System.Random random)
        {
            void Send(RomanStreetFolk.Route route, int people, int loaded, Look? look = null, float spread = 0.35f)
            {
                for (int i = 0; i < people; i++)
                {
                    Look who = look ?? (random.Next(7) == 0 ? Look.Statesman : random.Next(3) == 0 ? Look.Woman : Look.Man);
                    bool carries = i < loaded;
                    _folk.Walk(carries && who == Look.Statesman ? Look.Man : who, carries, route, route.Length * (i + (float)random.NextDouble() * 0.7f) / people, ((float)random.NextDouble() - 0.5f) * 2f * spread, random);
                }
            }

            // Round the arena in both directions, between the queues and the stone posts.
            foreach ((float d, int way) in new[] { (47.3f, 1), (48.5f, -1) })
            {
                var round = new List<Vector3>();
                for (int i = 0; i < 96; i++)
                {
                    round.Add(L.Point(way * i * Mathf.PI * 2f / 96f, d));
                }

                Send(new RomanStreetFolk.Route(round), 17, 4, spread: 0.2f);
            }

            // Up and down each main street, out through the gate and in again.
            for (int g = 0; g < C.MainStreets.Length; g++)
            {
                float theta = C.MainStreets[g].Theta;
                Send(ThereAndBack((d, aside) => L.Point(theta, d) + L.Tangent(theta) * aside, 51.5f, C.WalkD - 5f, 1.35f, 6), g == 0 ? 20 : 12, g == 0 ? 6 : 4, spread: 0.3f);
            }

            // Along the ring street, from one side of the forum to the other.
            Send(ThereAndBack((t, aside) => L.Point(t, (C.InnerD + C.RingStreetD) * 0.5f + aside), 131f * Mathf.Deg2Rad, 406.5f * Mathf.Deg2Rad, 1.0f, 60), 22, 7, spread: 0.2f);
            // About the square, from the plaza to the temple.
            Send(new RomanStreetFolk.Route(new[] { new Vector3(-11f, 0.03f, 76f), new Vector3(-10.5f, 0.03f, 121f), new Vector3(10.5f, 0.03f, 121f), new Vector3(11f, 0.03f, 76f) }), 9, 1);
            Send(new RomanStreetFolk.Route(new[] { new Vector3(33.5f, 0.03f, 115f), new Vector3(34f, 0.03f, 140f), new Vector3(33f, 0.03f, 116f), new Vector3(20f, 0.03f, 112.8f), new Vector3(-20f, 0.03f, 112.8f), new Vector3(-36.5f, 0.03f, 119f), new Vector3(-37.6f, 0.03f, 98f), new Vector3(-35f, 0.03f, 117f), new Vector3(-20f, 0.03f, 114.8f), new Vector3(20f, 0.03f, 114.8f) }), 8, 2);

            // The watch on the wall: up and down between two gates.
            int run = 0;
            while (run < WallRuns)
            {
                int first = run;
                do
                {
                    run++;
                }
                while (run < WallRuns && Runs[run].Gate < 0);

                var way = new List<Vector3>();
                for (int i = first; i < run; i++)
                {
                    way.Add(OnTheWall(i, i == first ? 0.06f : 0f));
                }

                way.Add(OnTheWall(run - 1, 0.94f));
                for (int i = run - 1; i > first; i--)
                {
                    way.Add(OnTheWall(i, 0f) + Vector3.up * 0.001f);
                }

                Send(new RomanStreetFolk.Route(way), 2, 0, Look.Guard, 0.1f);
            }
        }

        private void Carts(System.Random random)
        {
            var wood = new MeshBuilder { Vary = new System.Random(5), GrainAlong = true };
            var iron = new MeshBuilder();
            var wheelWood = new MeshBuilder { Vary = new System.Random(6), GrainAlong = true };
            var load = new MeshBuilder { Vary = new System.Random(7) };
            CartBody(wood, iron, Vector3.zero, Quaternion.identity);
            Wheel(wheelWood, wheelWood, Vector3.zero, Quaternion.identity);
            for (int i = 0; i < 7; i++)
            {
                load.Tint = new Color(0.76f, 0.66f, 0.50f) * (0.85f + 0.25f * (float)random.NextDouble());
                load.Ellipsoid(new Vector3((i % 2 - 0.5f) * 0.75f, 1.12f + i / 4 * 0.3f, (i % 4 / 2 - 0.5f) * 0.95f), new Vector3(0.4f, 0.24f, 0.46f), 5, 8);
            }

            Mesh Own(MeshBuilder of, string name)
            {
                Mesh mesh = of.ToMesh("Colosseum_" + name);
                mesh.hideFlags = HideFlags.DontSave;
                _ownedMeshes.Add(mesh);
                return mesh;
            }

            Mesh[] cart = { Own(wood, "CartBody"), Own(iron, "CartAxle"), Own(load, "CartLoad") };
            Material[] materials = { MaterialFor(Part.Wood), MaterialFor(Part.Iron), MaterialFor(Part.ClothLight) };
            Mesh wheel = Own(wheelWood, "CartWheel");

            // In at one gate, along the ring street, out at the next, and round outside the wall.
            foreach ((int from, int to, float at) in new[] { (3, 4, 0.12f), (1, 2, 0.4f), (3, 4, 0.62f) })
            {
                float a = C.MainStreets[from].Theta, b = C.MainStreets[to].Theta, ring = (C.InnerD + C.RingStreetD) * 0.5f, outside = C.WalkD - 4.5f;
                var way = new List<Vector3> { L.Point(a, outside - 3f), L.Point(a, 150f), L.Point(a, ring + 5f), L.Point(C.Step(a, 1.4f, ring), ring + 1.4f) };
                for (int i = 1; i < 10; i++)
                {
                    way.Add(L.Point(Mathf.Lerp(a, b, i / 10f), ring));
                }

                way.Add(L.Point(C.Step(b, -1.4f, ring), ring + 1.4f));
                way.Add(L.Point(b, ring + 5f));
                way.Add(L.Point(b, 150f));
                way.Add(L.Point(b, outside - 3f));
                way.Add(L.Point(C.Step(b, -1.6f, outside), outside - 0.6f));
                for (int i = 9; i > 0; i--)
                {
                    way.Add(L.Point(Mathf.Lerp(a, b, i / 10f), outside));
                }

                way.Add(L.Point(C.Step(a, 1.6f, outside), outside - 0.6f));
                var route = new RomanStreetFolk.Route(way);
                _folk.Drive(route, route.Length * at, cart, materials, wheel, 0.62f, random);
            }
        }
    }
}
