using System;
using System.Collections.Generic;
using UnityEngine;
using Act = MedievalCombat.Arena.RomanStreetFolk.Act;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The forum north of the arena, on its axis: a paved square with a column and the speakers' platform, the
    /// great temple at its head, smaller ones beside it, a basilica and a row of shops along the sides. Also the
    /// triumphal arch over the street from the eastern tunnel. The great temple and the basilica can be entered.
    /// </summary>
    public sealed partial class Colosseum
    {
        /// <summary>Middle of the front step and size of the buildings one can go into (for people and tests).</summary>
        public static readonly Vector3 TempleFoot = new Vector3(0f, 0f, 126f), BasilicaMiddle = new Vector3(47f, 0f, 122f);
        public const float TempleFloor = 2.9f, TempleWide = 23f, TempleLong = 37f, BasilicaWide = 20f, BasilicaLong = 42f;

        private IEnumerable<(string name, Action build)> ForumLots()
        {
            yield return ("Square", BuildSquare);
            yield return ("GreatTemple", () => Temple(new Bay(TempleFoot, Vector3.right, Vector3.forward), TempleWide, TempleLong, TempleFloor, 9.6f, 0.58f, 8, 3, WhiteMarble, true));
            yield return ("Basilica", BuildBasilica);
            yield return ("SmallTemples", BuildSmallTemples);
            yield return ("Stoa", BuildStoa);
            yield return ("Corners", BuildForumCorners);
        }

        // ------------------------------------------------------------------ the arch

        /// <summary>Where the triumphal arch stands: over the way out of the eastern tunnel into its street.</summary>
        public const float ArchD = 67f;

        private void BuildTriumphalArch()
        {
            C.Street street = C.MainStreets[0];
            const float half = 7.1f, deep = 4.2f, attic = 8.6f, top = 11.6f;
            // Seen from the arena; its depth runs away from there.
            var bay = new Bay(L.Point(street.Theta, ArchD), L.Tangent(street.Theta), L.Normal(street.Theta));
            var back = new Bay(bay.At(0f, 0f, deep), -bay.Along, -bay.Out);
            var ways = new List<Hole> { new Hole(-4.75f, 2.2f, 0f, 3.2f, 1.1f), new Hole(0f, 4.6f, 0f, 4.7f, 2.3f), new Hole(4.75f, 2.2f, 0f, 3.2f, 1.1f) };
            MeshBuilder stone = Mesh(Part.Marble), trim = Mesh(Part.Trim);
            stone.Tint = new Color(0.94f, 0.90f, 0.84f);
            foreach (Bay face in new[] { bay, back })
            {
                Panel(stone, face, -half, half, 0f, top, ways, steps: 10);
                foreach (Hole way in ways)
                {
                    var here = new Bay(face.At(way.X, 0f, 0f), face.Along, face.Out);
                    ArchStones(trim, here, way.Arch, 0f, 0.12f, way.Half > 2f ? 0.5f : 0.3f, way.Half > 2f ? 15 : 9);
                }

                // Four columns before each face, on pedestals, with the entablature breaking out over them.
                foreach (float x in new[] { -6.6f, -3.0f, 3.0f, 6.6f })
                {
                    trim.Box(face.At(x, 0.75f, -0.75f), new Vector3(1.05f, 1.5f, 1.05f), face.FacingOut);
                    trim.Box(face.At(x, 1.46f, -0.75f), new Vector3(1.2f, 0.14f, 1.2f), face.FacingOut);
                    Column(face.At(x, 1.5f, -0.75f), 0.33f, 6.1f, 2, YellowMarble, face.FacingIn);
                    trim.Box(face.At(x, 7.95f, -0.55f), new Vector3(0.95f, 0.7f, 1.15f), face.FacingOut);
                    trim.Box(face.At(x, 8.42f, -0.6f), new Vector3(1.2f, 0.24f, 1.35f), face.FacingOut);
                    Figure(legionaryStatue, Part.Statue, face.At(x, 8.55f, -0.62f), Quaternion.LookRotation(-face.Out), 2.3f, x > 0f);
                    _collision.Box(face.At(x, 3f, -0.75f), new Vector3(1.05f, 6f, 1.05f), face.FacingOut);
                }

                trim.Box(face.At(0f, 7.85f, -0.05f), new Vector3(half * 2f + 0.1f, 0.5f, 0.3f), face.FacingOut);
                trim.Box(face.At(0f, 8.4f, -0.12f), new Vector3(half * 2f + 0.4f, 0.26f, 0.5f), face.FacingOut);
                trim.Box(face.At(0f, top + 0.12f, -0.1f), new Vector3(half * 2f + 0.4f, 0.3f, 0.45f), face.FacingOut);
                // Reliefs: framed panels over the side ways and round shields above them; the attic's field stays blank.
                foreach (float s in new[] { -1f, 1f })
                {
                    stone.Tint = new Color(0.80f, 0.74f, 0.68f);
                    stone.Box(face.At(s * 4.8f, 6.7f, 0.0f), new Vector3(2.0f, 1.4f, 0.12f), face.FacingOut);
                    stone.Tint = new Color(0.94f, 0.90f, 0.84f);
                    for (int i = 0; i < 6; i++)
                    {
                        stone.Ellipsoid(face.At(s * 4.8f - 0.78f + i * 0.31f, 6.6f + 0.12f * (i % 2), -0.06f), new Vector3(0.13f, 0.42f, 0.09f), 5, 7);
                        stone.Ellipsoid(face.At(s * 4.8f - 0.78f + i * 0.31f, 7.12f + 0.12f * (i % 2), -0.07f), Vector3.one * 0.09f, 4, 6);
                    }

                    Wreath(Mesh(Part.Bronze), face.At(s * 4.8f, 10.1f, -0.03f), face.Along, -face.Out, 0.75f);
                }

                stone.Tint = new Color(0.86f, 0.80f, 0.73f);
                stone.Box(face.At(0f, 10.1f, 0f), new Vector3(5.6f, 2.0f, 0.1f), face.FacingOut);
                stone.Tint = new Color(0.94f, 0.90f, 0.84f);
            }

            foreach (float s in new[] { -1f, 1f })
            {
                stone.Quad(bay.At(s * half, 0f, 0f), bay.At(s * half, 0f, deep), bay.At(s * half, top, deep), bay.At(s * half, top, 0f), bay.Along * s);
            }

            stone.Quad(bay.At(-half, top + 0.2f, 0f), bay.At(half, top + 0.2f, 0f), bay.At(half, top + 0.2f, deep), bay.At(-half, top + 0.2f, deep), Vector3.up);
            foreach (Hole way in ways)
            {
                stone.Tint = new Color(0.74f, 0.70f, 0.65f);
                Reveal(stone, bay, way, 0f, deep, sill: false, steps: 10);
                foreach (float s in new[] { -1f, 1f })
                {
                    float x = way.X + s * way.Half;
                    _collision.Quad(bay.At(x, 0f, 0f), bay.At(x, 0f, deep), bay.At(x, way.Spring + 0.5f, deep), bay.At(x, way.Spring + 0.5f, 0f), bay.Along * -s);
                }
            }

            stone.Tint = Color.white;
            Stop(bay, -half, half, 0f, attic, 0.4f, ways);
            Stop(bay, -half, half, 0f, attic, 0.4f, ways, deep - 0.4f);

            // The four-horse chariot on top, in gilt bronze.
            MeshBuilder gold = Mesh(Part.Gold);
            Vector3 roof = bay.At(0f, top + 0.2f, deep * 0.5f);
            Quaternion ahead = Quaternion.LookRotation(-bay.Out);
            trim.Box(roof + Vector3.up * 0.3f, new Vector3(6.4f, 0.6f, 3.6f), bay.FacingOut);
            for (int i = 0; i < 4; i++)
            {
                GiltHorse(gold, roof + Vector3.up * 0.6f + ahead * new Vector3(-1.95f + i * 1.3f, 0f, 0.35f + (i == 1 || i == 2 ? 0.25f : 0f)), ahead, i % 2 == 0);
            }

            gold.Lathe(roof + Vector3.up * 0.9f + ahead * new Vector3(0f, 0f, -1.25f), new[] { new Vector2(0.55f, 0f), new Vector2(0.75f, 0.5f), new Vector2(0.72f, 0.95f), new Vector2(0.62f, 0.95f) }, 12);
            Figure(oratorStatue, Part.Gold, roof + Vector3.up * 1.0f + ahead * new Vector3(0f, 0f, -1.25f), ahead, 2.6f, false);
        }

        /// <summary>A horse in the round, plain enough for the top of an arch.</summary>
        private static void GiltHorse(MeshBuilder gold, Vector3 foot, Quaternion turn, bool raise)
        {
            void Limb(Vector3 a, Vector3 b, float r0, float r1) => gold.Cylinder(foot + turn * a, turn * (b - a), r0, r1, Vector3.Distance(a, b), 7);
            Limb(new Vector3(0f, 1.42f, -0.75f), new Vector3(0f, 1.5f, 0.6f), 0.38f, 0.36f);
            gold.Ellipsoid(foot + turn * new Vector3(0f, 1.42f, -0.75f), Vector3.one * 0.4f, 6, 9);
            gold.Ellipsoid(foot + turn * new Vector3(0f, 1.5f, 0.6f), Vector3.one * 0.37f, 6, 9);
            Limb(new Vector3(0f, 1.55f, 0.65f), new Vector3(0f, 2.35f, 1.15f), 0.3f, 0.17f);
            Limb(new Vector3(0f, 2.42f, 1.08f), new Vector3(0f, 2.05f, 1.62f), 0.18f, 0.09f);
            Limb(new Vector3(0f, 1.6f, -1.05f), new Vector3(0f, 0.8f, -1.4f), 0.1f, 0.04f);
            foreach (float s in new[] { -1f, 1f })
            {
                Limb(new Vector3(s * 0.22f, 1.3f, -0.8f), new Vector3(s * 0.22f, 0f, -0.85f), 0.17f, 0.07f);
                bool lifted = raise == s > 0f;
                Limb(new Vector3(s * 0.2f, 1.35f, 0.65f), new Vector3(s * 0.2f, lifted ? 0.95f : 0f, lifted ? 1.15f : 0.7f), 0.15f, 0.07f);
                if (lifted)
                {
                    Limb(new Vector3(s * 0.2f, 0.95f, 1.15f), new Vector3(s * 0.2f, 0.45f, 1.0f), 0.08f, 0.06f);
                }
            }
        }

        // ------------------------------------------------------------------ the square

        private void BuildSquare()
        {
            MeshBuilder paving = Mesh(Part.Walkway), trim = Mesh(Part.Trim), marble = Mesh(Part.Marble);
            // Slabs of travertine in broad strips, a shade apart.
            for (int i = 0; i < 10; i++)
            {
                float x0 = -38f + i * 7.4f, x1 = x0 + 7.4f;
                paving.Tint = Color.white * (i % 2 == 0 ? 1.04f : 0.93f);
                Level(paving, new Vector3(x0, 0.03f, 78f), new Vector3(x1, 0.03f, 78f), new Vector3(x1, 0.03f, 126f), new Vector3(x0, 0.03f, 126f), Vector3.up, 0.8f);
            }

            paving.Tint = Color.white;
            // The column: a drum of reliefs winds up it to the emperor on top.
            var at = new Vector3(0f, 0f, 104f);
            foreach ((float half, float y, float tall) in new[] { (3.4f, 0f, 0.4f), (3.0f, 0.4f, 0.4f), (2.5f, 0.8f, 3.4f), (2.8f, 4.2f, 0.4f) })
            {
                (tall > 1f ? marble : trim).Box(at + Vector3.up * (y + tall * 0.5f), new Vector3(half * 2f, tall, half * 2f));
            }

            _collision.Box(at + Vector3.up * 2.3f, new Vector3(5.6f, 4.6f, 5.6f));
            _collision.Cylinder(at, Vector3.up, 1.6f, 1.4f, 26f, 12);
            const float shaft = 4.6f, high = 21f, radius = 1.45f;
            marble.Lathe(at, new[] { new Vector2(1.95f, shaft), new Vector2(2.05f, shaft + 0.25f), new Vector2(1.9f, shaft + 0.55f), new Vector2(radius, shaft + 0.7f), new Vector2(radius * 0.9f, shaft + high), new Vector2(1.55f, shaft + high + 0.3f), new Vector2(1.75f, shaft + high + 0.7f) }, 24);
            marble.Box(at + Vector3.up * (shaft + high + 0.85f), new Vector3(3.9f, 0.3f, 3.9f));
            const int turns = 13, each = 20;
            marble.Tint = new Color(0.82f, 0.77f, 0.70f);
            for (int i = 0; i < turns * each; i++)
            {
                float a = i * Mathf.PI * 2f / each, b = (i + 1) * Mathf.PI * 2f / each, t0 = i / (float)(turns * each), t1 = (i + 1) / (float)(turns * each);
                float r0 = Mathf.Lerp(radius, radius * 0.9f, t0) + 0.07f, y0 = shaft + 0.9f + t0 * (high - 1.6f), y1 = shaft + 0.9f + t1 * (high - 1.6f);
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), q = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                marble.Block(at + p * (r0 - 0.1f) + Vector3.up * y0, at + q * (r0 - 0.1f) + Vector3.up * y1, at + q * (r0 - 0.1f) + Vector3.up * (y1 + 0.13f), at + p * (r0 - 0.1f) + Vector3.up * (y0 + 0.13f),
                    at + p * r0 + Vector3.up * y0, at + q * r0 + Vector3.up * y1, at + q * r0 + Vector3.up * (y1 + 0.13f), at + p * r0 + Vector3.up * (y0 + 0.13f));
                if (i % 2 == 0) // the marching figures between the bands
                {
                    marble.Ellipsoid(at + p * r0 + Vector3.up * (y0 + 0.75f), new Vector3(0.12f, 0.42f, 0.12f), 4, 6);
                }
            }

            marble.Tint = Color.white;
            Figure(oratorStatue, Part.Gold, at + Vector3.up * (shaft + high + 1f), Quaternion.LookRotation(Vector3.back), 4.2f, false);

            // The speakers' platform, with the beaks of taken ships on its front.
            var rostra = new Bay(new Vector3(-22f, 0f, 90f), Vector3.right, Vector3.forward);
            marble.Tint = new Color(0.90f, 0.86f, 0.80f);
            Solid(Part.Marble, rostra.At(0f, 0.95f, 2.5f), new Vector3(11f, 1.9f, 5f), rostra.FacingOut);
            marble.Tint = Color.white;
            trim.Box(rostra.At(0f, 1.95f, 2.5f), new Vector3(11.4f, 0.16f, 5.4f), rostra.FacingOut);
            Flight(Part.Trim, new Bay(rostra.At(0f, 0f, 8.6f), Vector3.left, Vector3.back), 2.4f, 0f, 1.98f, 3.4f, 11);
            for (int i = 0; i < 5; i++)
            {
                Vector3 root = rostra.At(-4.2f + i * 2.1f, 1.05f, 0f);
                MeshBuilder bronze = Mesh(Part.Bronze);
                _collision.Box(root + Vector3.back * 0.45f, new Vector3(0.36f, 0.45f, 0.9f));
                bronze.Block(root + new Vector3(-0.22f, -0.25f, 0f), root + new Vector3(0.22f, -0.25f, 0f), root + new Vector3(0.22f, 0.25f, 0f), root + new Vector3(-0.22f, 0.25f, 0f),
                    root + new Vector3(-0.05f, -0.08f, -0.95f), root + new Vector3(0.05f, -0.08f, -0.95f), root + new Vector3(0.05f, 0.1f, -0.95f), root + new Vector3(-0.05f, 0.1f, -0.95f));
            }

            // Bronze and marble men along the sides.
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < 4; i++)
                {
                    var foot = new Vector3(side * 16f, 0f, 90f + i * 9.5f);
                    if (side < 0f && i == 0)
                    {
                        continue; // the platform is there
                    }

                    trim.Box(foot + Vector3.up * 0.15f, new Vector3(2f, 0.3f, 2f));
                    marble.Box(foot + Vector3.up * 1.05f, new Vector3(1.5f, 1.7f, 1.5f));
                    trim.Box(foot + Vector3.up * 1.95f, new Vector3(1.75f, 0.16f, 1.75f));
                    _collision.Box(foot + Vector3.up * 1f, new Vector3(1.6f, 2f, 1.6f));
                    Figure(i % 2 == 0 ? legionaryStatue : oratorStatue, i % 3 == 0 ? Part.Bronze : Part.Statue, foot + Vector3.up * 2.03f, Quaternion.LookRotation(new Vector3(-side, 0f, 0f)), 2.7f, side > 0f);
                }
            }

            foreach (float side in new[] { -1f, 1f }) // fire bowls before the temple steps
            {
                var foot = new Vector3(side * 13.4f, 0f, 123.5f);
                marble.BoxBetween(foot + new Vector3(-0.5f, 0f, -0.5f), foot + new Vector3(0.5f, 1.5f, 0.5f));
                Mesh(Part.Bronze).Cylinder(foot + Vector3.up * 1.5f, Vector3.up, 0.2f, 0.7f, 0.45f, 14);
                _collision.Box(foot + Vector3.up * 0.9f, new Vector3(1f, 1.8f, 1f));
                _lot.Fires.Add((foot + Vector3.up * 1.95f, 0.5f, false));
            }

            // Plane trees along the edge towards the arena.
            foreach (float x in new[] { -33f, -25f, 21f, 29f })
            {
                Tree(Growth.Oak, new Vector3(x, 0f, 80.5f), Next(0.75f, 0.9f));
                _collision.Cylinder(new Vector3(x, 0f, 80.5f), Vector3.up, 0.35f, 0.3f, 3.5f, 7);
            }
        }

        // ------------------------------------------------------------------ temples

        /// <summary>
        /// A Roman temple: a high podium with steps in front only, a deep porch of columns, half columns round
        /// the hall behind it. The bay stands at the middle of the lowest step and looks in. With
        /// <paramref name="open"/> its doors stand open and there is a hall to go into.
        /// </summary>
        private void Temple(Bay bay, float wide, float length, float podium, float columns, float radius, int across, int deep, Color shaft, bool open)
        {
            float half = wide * 0.5f, steps = podium * 1.75f, scale = columns * 0.17f;
            MeshBuilder stone = Mesh(Part.Facade), trim = Mesh(Part.Trim), marble = Mesh(Part.Marble);
            Color warm = new Color(1.02f, 0.97f, 0.90f);
            stone.Tint = warm;
            Solid(Part.Facade, bay.At(0f, podium * 0.5f, (steps + length) * 0.5f), new Vector3(wide, podium, length - steps), bay.FacingOut);
            stone.Tint = Color.white;
            foreach ((float y, float tall, float proud) in new[] { (0.2f, 0.4f, 0.28f), (0.48f, 0.16f, 0.16f), (podium - 0.16f, 0.22f, 0.2f) })
            {
                trim.Box(bay.At(0f, y, (steps + length) * 0.5f), new Vector3(wide + proud * 2f, tall, length - steps + proud * 2f), bay.FacingOut);
            }

            const float cheek = 1.5f;
            Mesh(Part.Trim).Tint = new Color(0.96f, 0.93f, 0.88f);
            Flight(Part.Trim, bay, half - cheek, 0f, podium, steps, Mathf.RoundToInt(podium / 0.19f));
            Mesh(Part.Trim).Tint = Color.white;
            foreach (float s in new[] { -1f, 1f })
            {
                stone.Tint = warm;
                Solid(Part.Facade, bay.At(s * (half - cheek * 0.5f), podium * 0.5f, steps * 0.5f + 0.1f), new Vector3(cheek, podium, steps), bay.FacingOut);
                stone.Tint = Color.white;
                trim.Box(bay.At(s * (half - cheek * 0.5f), podium - 0.08f, steps * 0.5f), new Vector3(cheek + 0.24f, 0.2f, steps + 0.2f), bay.FacingOut);
                Figure(s > 0f ? legionaryStatue : oratorStatue, Part.Bronze, bay.At(s * (half - cheek * 0.5f), podium, 0.95f), Quaternion.LookRotation(-bay.Out), 2.5f, s > 0f);
                _collision.Box(bay.At(s * (half - cheek * 0.5f), podium + 1.2f, 0.95f), new Vector3(0.9f, 2.4f, 0.8f), bay.FacingOut);
            }

            float first = steps + radius * 2f + 0.2f, gap = (wide - radius * 4f) / (across - 1), hall = first + gap * deep, back = length - 0.35f;
            float under = podium, head = podium + columns;
            void Columns(int detail)
            {
                for (int i = 0; i < across; i++)
                {
                    for (int k = 0; k < deep; k++)
                    {
                        if (k > 0 && i > 0 && i < across - 1)
                        {
                            continue; // only the front row runs across
                        }

                        Column(bay.At(-half + radius * 2f + i * gap, under, first + k * gap), radius, columns, detail, shaft, bay.FacingIn);
                    }
                }

                // Half columns along the hall.
                foreach (float s in new[] { -1f, 1f })
                {
                    int along = Mathf.RoundToInt((back - hall) / gap);
                    for (int k = 0; k <= along; k++)
                    {
                        Column(bay.At(s * (half - radius * 2f), under, Mathf.Lerp(hall + radius, back - radius, k / (float)along)), radius, columns, Mathf.Min(1, detail), shaft, bay.FacingIn);
                    }
                }
            }

            For(Detail.Near, () => Columns(columns > 7f ? 2 : 1));
            For(Detail.Far, () => Columns(0));
            for (int i = 0; i < across; i++)
            {
                for (int k = 0; k < (i == 0 || i == across - 1 ? deep : 1); k++)
                {
                    _collision.Box(bay.At(-half + radius * 2f + i * gap, under + 2f, first + k * gap), new Vector3(radius * 2f, 4f, radius * 2f), bay.FacingOut);
                }
            }

            foreach (float s in new[] { -1f, 1f }) // the half columns stand out of the hall's walls
            {
                int along = Mathf.RoundToInt((back - hall) / gap);
                for (int k = 0; k <= along; k++)
                {
                    _collision.Box(bay.At(s * (half - radius * 2f), under + 2f, Mathf.Lerp(hall + radius, back - radius, k / (float)along)), new Vector3(radius * 2f, 4f, radius * 2f), bay.FacingOut);
                }
            }

            // The hall.
            float inner = half - radius * 2f, tallDoor = Mathf.Min(columns * 0.66f, 6.4f);
            Color outside = new Color(1.0f, 0.96f, 0.90f), inside = new Color(0.94f, 0.80f, 0.62f), dado = new Color(0.55f, 0.24f, 0.2f);
            var door = new Hole(0f, open ? 3.2f : 2.6f, under, under + tallDoor);
            Vector3 a = bay.At(-inner, 0f, hall), b = bay.At(inner, 0f, hall), c = bay.At(inner, 0f, back), d = bay.At(-inner, 0f, back);
            var front = new Bay(a, bay.Along, bay.Out);
            var sides = new[] { new Bay(d, -bay.Out, bay.Along), new Bay(c, -bay.Along, -bay.Out), new Bay(b, bay.Out, -bay.Along) };
            float longSide = back - hall;
            const float thick = 0.6f;
            marble.Tint = outside;
            if (open)
            {
                Wall(front, 0f, inner * 2f, under, head, thick, new[] { new Hole(inner, door.Half * 2f, door.Foot, door.Spring) }, Part.Marble, outside, inside, dado, 1.6f);
                for (int i = 0; i < 3; i++)
                {
                    float x0 = i == 1 ? thick : 0f, x1 = i == 1 ? inner * 2f - thick : longSide - thick;
                    // The sides stop at the front wall, the back one between them.
                    Wall(sides[i], i == 2 ? thick : x0, i == 2 ? longSide : x1, under, head, thick, NoHoles, Part.Marble, outside, inside, dado, 1.6f);
                }

                Mesh(Part.Marble).Tint = Color.white;
                For(Detail.Inside, () => TempleHall(new Bay(bay.At(0f, under, hall + thick), bay.Along, bay.Out), inner - thick, longSide - thick * 2f, columns));
                _lot.Rooms.Add(new RomanCityView.Box(bay.At(0f, under + 3f, (hall + back) * 0.5f), bay.FacingOut, new Vector3(inner * 2f + 2f, 7f, longSide + 5f)));
                foreach (float s in new[] { -1f, 1f })
                {
                    // The leaves stand open against the wall of the porch's inner side.
                    BronzeLeaf(new Bay(bay.At(s * (door.Half + 0.02f), under, hall + thick), bay.Out, bay.Along * s), door.Half, tallDoor);
                    _lot.Fires.Add((bay.At(s * (inner - 2.4f), under + 1.35f, back - 6.8f), 0.3f, s > 0f));
                }
            }
            else
            {
                Panel(marble, front, 0f, inner * 2f, under, head, NoHoles);
                foreach (Bay side in sides)
                {
                    Panel(marble, side, 0f, side.Along == -bay.Along ? inner * 2f : longSide, under, head, NoHoles);
                }

                marble.Tint = Color.white;
                _collision.Box(bay.At(0f, (under + head) * 0.5f, (hall + back) * 0.5f), new Vector3(inner * 2f, columns, longSide), bay.FacingOut);
                foreach (float s in new[] { -1f, 1f })
                {
                    BronzeLeaf(new Bay(bay.At(s * door.Half, under, hall - 0.02f), bay.Along * -s, bay.Out), door.Half - 0.01f, tallDoor);
                }
            }

            marble.Tint = Color.white;
            // The door's frame.
            foreach (float s in new[] { -1f, 1f })
            {
                trim.Box(bay.At(s * (door.Half + 0.22f), under + tallDoor * 0.5f, hall - 0.02f), new Vector3(0.44f, tallDoor, 0.2f), bay.FacingOut);
            }

            trim.Box(bay.At(0f, under + tallDoor + 0.24f, hall - 0.05f), new Vector3(door.Half * 2f + 1.1f, 0.48f, 0.28f), bay.FacingOut);
            trim.Box(bay.At(0f, under + tallDoor + 0.56f, hall - 0.14f), new Vector3(door.Half * 2f + 1.5f, 0.16f, 0.46f), bay.FacingOut);

            float top = Entablature(new Bay(bay.At(0f, 0f, 0f), bay.Along, bay.Out), half - radius * 0.9f, head, first - radius * 1.1f, back + radius * 0.4f, scale, new Color(0.88f, 0.80f, 0.72f));
            float gable = (half + 0.1f) * 0.40f, face = first - radius * 1.1f - scale * 0.2f, inset = scale * 0.34f;
            Pediment(bay, half + 0.1f, top, gable, face, back + radius * 0.4f + scale * 0.25f, scale * 0.42f, inset);
            Level(marble, bay.At(-half, top + 0.005f, face), bay.At(half, top + 0.005f, face), bay.At(half, top + 0.005f, face + inset), bay.At(-half, top + 0.005f, face + inset), Vector3.up);
            For(Detail.Near, () => PedimentFigures(bay, half, top, gable, face + inset, inset, 1));
            For(Detail.Far, () => PedimentFigures(bay, half, top, gable, face + inset, inset, 2));
        }

        /// <summary>
        /// Gods in the gable, on their feet towards the middle, sitting and lying towards its corners: the people of
        /// the city (<see cref="RomanFigures"/>) in marble, pressed flat enough to stand on the cornice.
        /// </summary>
        private void PedimentFigures(Bay bay, float half, float y, float rise, float wall, float inset, int level)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                bool left = s < 0f;
                God(0.195f, left ? Look.Statesman : Look.Woman, Act.Idle, 0f, 0.72f, 20f, false);
                God(0.325f, left ? Look.Woman : Look.Statesman, Act.Talk, left ? 0.3f : 0.6f, 0.61f, 35f, false);
                God(0.45f, left ? Look.Man : Look.Fighter, left ? Act.Talk : Act.Idle, 0.2f, 0.49f, 40f, false);
                God(0.585f, left ? Look.Statesman : Look.Woman, Act.Sit, 0f, 0.48f, 62f, false);
                God(0.77f, Look.Fighter, Act.Sit, 0.4f, 0.38f, -90f, true);

                // tall: how high he would stand, as a part of the gable; turn: away from the front, towards its middle
                void God(float at, Look look, Act act, float moment, float tall, float turn, bool lying)
                {
                    if (!(RomanFigures.Cut(look, act, level, moment) is { } cut))
                    {
                        return; // not recorded, or no people in this scene: the gable has its wreath
                    }

                    if (lying)
                    {
                        LayDown(cut.points, cut.normals);
                    }

                    float size = tall * rise / 1.8f;
                    Quaternion way = Quaternion.Euler(0f, s * turn, 0f);
                    float low = float.MaxValue, near = float.MaxValue, far = float.MinValue;
                    for (int i = 0; i < cut.points.Length; i++)
                    {
                        Vector3 p = cut.points[i] = way * cut.points[i] * size;
                        (low, near, far) = (Mathf.Min(low, p.y), Mathf.Min(near, p.z), Mathf.Max(far, p.z));
                    }

                    float flat = Mathf.Min(1f, inset * 1.1f / (far - near)), seat = act == Act.Sit && !lying ? 0.44f * size : 0f;
                    for (int i = 0; i < cut.points.Length; i++)
                    {
                        // He looks along Z in the model, out of the gable here, with his back in the wall.
                        Vector3 p = cut.points[i], n = way * cut.normals[i];
                        n.z /= flat;
                        cut.points[i] = bay.At(s * half * at - p.x, y + p.y - (lying ? low : 0f), wall + 0.04f - (p.z - near) * flat);
                        cut.normals[i] = (bay.Along * -n.x + Vector3.up * n.y - bay.Out * n.z).normalized;
                    }

                    Mesh(Part.Marble).Shape(cut.points, cut.normals, cut.corners, bay.Along);
                    if (seat > 0f)
                    {
                        Mesh(Part.Marble).Box(bay.At(s * half * at, y + seat * 0.5f, wall - inset * 0.3f), new Vector3(0.5f * size, seat, inset * 0.6f), bay.FacingOut);
                    }
                }
            }
        }

        /// <summary>Makes one who lies back on his arm of one who sits: his shins go out straight and his back leans.</summary>
        private static void LayDown(Vector3[] points, Vector3[] normals)
        {
            const float seat = 0.5f, knee = 0.42f;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = points[i];
                float shin = Mathf.Clamp01((seat + 0.02f - p.y) / 0.14f) * Mathf.Clamp01((p.z - 0.2f) / 0.12f), lean = Mathf.Clamp01((p.y - seat) / 0.25f) * Mathf.Clamp01((0.35f - p.z) / 0.1f);
                Turn(new Vector3(0f, seat, knee), Quaternion.Euler(-78f * shin, 0f, 0f));
                Turn(new Vector3(0f, seat, 0f), Quaternion.Euler(-38f * lean, 0f, 0f));

                void Turn(Vector3 joint, Quaternion by)
                {
                    points[i] = joint + by * (points[i] - joint);
                    normals[i] = by * normals[i];
                }
            }
        }

        /// <summary>One leaf of a bronze door: x from its hinge towards the middle.</summary>
        private void BronzeLeaf(Bay bay, float wide, float tall)
        {
            MeshBuilder bronze = Mesh(Part.Bronze);
            bronze.Tint = new Color(0.78f, 0.80f, 0.74f);
            bronze.Box(bay.At(wide * 0.5f, tall * 0.5f, 0.05f), new Vector3(wide, tall, 0.1f), bay.FacingOut);
            bronze.Tint = Color.white;
            for (int i = 0; i < 4; i++)
            {
                float y = tall * (0.14f + i * 0.24f);
                bronze.Box(bay.At(wide * 0.5f, y, -0.02f), new Vector3(wide * 0.72f, tall * 0.18f, 0.06f), bay.FacingOut);
                foreach (float s in new[] { -1f, 1f })
                {
                    bronze.Ellipsoid(bay.At(wide * (0.5f + s * 0.43f), y + tall * 0.12f, 0f), Vector3.one * 0.06f, 4, 7);
                }
            }

            _collision.Box(bay.At(wide * 0.5f, tall * 0.5f, 0.05f), new Vector3(wide, tall, 0.12f), bay.FacingOut);
        }

        /// <summary>The god's house: columns down both sides, his gilded image at the end, an altar with gifts before him.</summary>
        private void TempleHall(Bay bay, float half, float deep, float high)
        {
            MeshBuilder floor = Mesh(Part.Marble), trim = Mesh(Part.Trim);
            for (int i = 0; i < 6; i++)
            {
                for (int k = 0; k < 8; k++)
                {
                    float x0 = Mathf.Lerp(-half, half, i / 6f), x1 = Mathf.Lerp(-half, half, (i + 1) / 6f), z0 = deep * k / 8f, z1 = deep * (k + 1) / 8f;
                    floor.Tint = (i + k) % 2 == 0 ? PurpleMarble : YellowMarble * 0.95f;
                    Level(floor, bay.At(x0, 0.015f, z0), bay.At(x1, 0.015f, z0), bay.At(x1, 0.015f, z1), bay.At(x0, 0.015f, z1), Vector3.up);
                }
            }

            floor.Tint = Color.white;
            const int along = 5;
            for (int k = 0; k < along; k++)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 foot = bay.At(s * (half - 1.3f), 0f, Mathf.Lerp(1.2f, deep - 1.6f, k / (float)(along - 1)));
                    trim.Box(foot + Vector3.up * 0.35f, new Vector3(1.1f, 0.7f, 1.1f), bay.FacingOut);
                    Column(foot + Vector3.up * 0.7f, 0.34f, high - 1.5f, 1, k % 2 == 0 ? GreenMarble : YellowMarble, bay.FacingIn);
                    _collision.Box(foot + Vector3.up * 2f, new Vector3(1.1f, 4f, 1.1f), bay.FacingOut);
                }
            }

            // A beam over each row, and coffers in the ceiling.
            MeshBuilder gold = Mesh(Part.Gold), wood = Mesh(Part.Wood);
            foreach (float s in new[] { -1f, 1f })
            {
                trim.Box(bay.At(s * (half - 1.3f), high - 0.55f, deep * 0.5f), new Vector3(0.8f, 0.5f, deep), bay.FacingOut);
            }

            wood.Tint = new Color(0.42f, 0.26f, 0.20f);
            for (int k = 0; k <= 7; k++)
            {
                wood.Box(bay.At(0f, high - 0.14f, deep * k / 7f), new Vector3(half * 2f, 0.28f, 0.3f), bay.FacingOut);
            }

            for (int i = 0; i <= 5; i++)
            {
                wood.Box(bay.At(Mathf.Lerp(-half, half, i / 5f), high - 0.13f, deep * 0.5f), new Vector3(0.3f, 0.26f, deep), bay.FacingOut);
            }

            wood.Tint = Color.white;
            for (int i = 0; i < 5; i++)
            {
                for (int k = 0; k < 7; k++)
                {
                    gold.Ellipsoid(bay.At(Mathf.Lerp(-half, half, (i + 0.5f) / 5f), high - 0.03f, deep * (k + 0.5f) / 7f), new Vector3(0.28f, 0.08f, 0.28f), 3, 8);
                }
            }

            // The god on his base, in a niche of coloured marble.
            var end = new Bay(bay.At(0f, 0f, deep - 2.2f), bay.Along, bay.Out);
            floor.Tint = Porphyry * 1.4f;
            floor.Box(end.At(0f, 0.8f, 0.6f), new Vector3(3.6f, 1.6f, 2.6f), bay.FacingOut);
            floor.Tint = PurpleMarble * 0.8f;
            floor.Box(end.At(0f, high * 0.42f, 2.12f), new Vector3(4.6f, high * 0.84f, 0.12f), bay.FacingOut);
            floor.Tint = Color.white;
            trim.Box(end.At(0f, 1.66f, 0.6f), new Vector3(3.9f, 0.16f, 2.9f), bay.FacingOut);
            foreach (float s in new[] { -1f, 1f })
            {
                Column(end.At(s * 2.5f, 0f, 1.6f), 0.28f, high * 0.8f, 1, Porphyry * 1.5f, bay.FacingIn);
                _collision.Box(end.At(s * 2.5f, 2f, 1.6f), new Vector3(0.7f, 4f, 0.9f), bay.FacingOut);
            }

            Entablature(end, 3.0f, high * 0.8f, 1.2f, 2.2f, 0.8f, Porphyry * 1.5f);
            _collision.Box(end.At(0f, 1.2f, 0.6f), new Vector3(3.8f, 2.4f, 2.8f), bay.FacingOut);
            Figure(oratorStatue, Part.Gold, end.At(0f, 1.74f, 0.5f), Quaternion.LookRotation(-bay.Out), 4.6f, false);

            // The altar, and what people have brought.
            floor.Box(end.At(0f, 0.5f, -3.4f), new Vector3(1.5f, 1.0f, 0.9f), bay.FacingOut);
            trim.Box(end.At(0f, 1.05f, -3.4f), new Vector3(1.75f, 0.12f, 1.1f), bay.FacingOut);
            _collision.Box(end.At(0f, 0.55f, -3.4f), new Vector3(1.7f, 1.1f, 1.1f), bay.FacingOut);
            Vessel(end.At(-0.45f, 1.11f, -3.4f), 0.2f);
            Jar(end.At(0.5f, 1.11f, -3.45f), 0.34f);
            Loaves(end.At(0.1f, 1.11f, -3.3f));
            for (int i = 0; i < 5; i++)
            {
                Basket(end.At(-1.6f + i * 0.8f, 0f, -1.2f - 0.25f * (i % 2)), 0.24f, i);
            }

            MeshBuilder bronze = Mesh(Part.Bronze);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 foot = bay.At(s * (half + 0.6f - 2.4f), 0f, deep - 6.2f);
                bronze.Cylinder(foot, Vector3.up, 0.24f, 0.06f, 1.0f, 8);
                bronze.Cylinder(foot + Vector3.up, Vector3.up, 0.12f, 0.4f, 0.28f, 12);
                _collision.Cylinder(foot, Vector3.up, 0.24f, 0.34f, 1.28f, 7);
            }
        }

        private void BuildSmallTemples()
        {
            Temple(new Bay(new Vector3(24.5f, 0f, 137f), Vector3.right, Vector3.forward), 12.5f, 23f, 2.2f, 7.0f, 0.42f, 4, 2, PurpleMarble, false);
            // On the east side of the square, looking across it.
            Temple(new Bay(new Vector3(27f, 0f, 90f), Vector3.back, Vector3.right), 12f, 21f, 2.0f, 6.6f, 0.4f, 4, 2, GreenMarble, false);
            // The senate house: tall, plain, of brick, with three windows over its door.
            var bay = new Bay(new Vector3(-24.5f, 0f, 134f), Vector3.right, Vector3.forward);
            const float half = 6.5f, deep = 19f, high = 13f;
            MeshBuilder brick = Mesh(Part.Brick), trim = Mesh(Part.Trim);
            var holes = new[] { new Hole(-3.4f, 1.7f, 7.4f, 9.4f, 0.4f), new Hole(0f, 1.7f, 7.4f, 9.4f, 0.4f), new Hole(3.4f, 1.7f, 7.4f, 9.4f, 0.4f) };
            Panel(brick, bay, -half, half, 0f, high, holes);
            foreach (Hole hole in holes)
            {
                Reveal(brick, bay, hole, 0f, 0.5f);
                Mesh(Part.Opening).Quad(bay.At(hole.X - hole.Half, hole.Foot, 0.5f), bay.At(hole.X + hole.Half, hole.Foot, 0.5f), bay.At(hole.X + hole.Half, hole.Top, 0.5f), bay.At(hole.X - hole.Half, hole.Top, 0.5f), -bay.Out);
            }

            foreach (float s in new[] { -1f, 1f })
            {
                brick.Quad(bay.At(s * half, 0f, 0f), bay.At(s * half, 0f, deep), bay.At(s * half, high, deep), bay.At(s * half, high, 0f), bay.Along * s);
                BronzeLeaf(new Bay(bay.At(s * 1.3f, 0.9f, -0.12f), bay.Along * -s, bay.Out), 1.29f, 4.6f);
            }

            brick.Quad(bay.At(-half, 0f, deep), bay.At(half, 0f, deep), bay.At(half, high, deep), bay.At(-half, high, deep), bay.Out);
            trim.Box(bay.At(0f, 5.8f, -0.1f), new Vector3(3.6f, 0.5f, 0.4f), bay.FacingOut);
            trim.Box(bay.At(0f, high - 0.15f, deep * 0.5f), new Vector3(half * 2f + 0.8f, 0.35f, deep + 0.8f), bay.FacingOut);
            Flight(Part.Trim, new Bay(bay.At(0f, 0f, -1.9f), bay.Along, bay.Out), 3f, 0f, 0.9f, 1.4f, 5);
            Solid(Part.Trim, bay.At(0f, 0.45f, -0.25f), new Vector3(6f, 0.9f, 0.6f), bay.FacingOut);
            Gable(bay.At(0f, high, deep * 0.5f), half * 2f, deep, 2.9f, bay.FacingOut, Part.Brick, Color.white);
            _collision.Box(bay.At(0f, high * 0.5f, deep * 0.5f), new Vector3(half * 2f, high, deep), bay.FacingOut);
        }

        // ------------------------------------------------------------------ the basilica

        /// <summary>
        /// Law court and exchange: a high nave with windows over lower aisles, open to the square through a row
        /// of arches, the judge's platform in the round end.
        /// </summary>
        private void BuildBasilica()
        {
            const float aisle = 5.2f, low = 7.4f, high = 12.6f, thick = 0.7f, step = 0.45f;
            float halfW = BasilicaWide * 0.5f, halfL = BasilicaLong * 0.5f;
            // Its face to the square: along it x runs from north to south as one looks at it from there.
            var front = new Bay(BasilicaMiddle + new Vector3(-halfW, step, halfL), Vector3.back, Vector3.right);
            var south = new Bay(BasilicaMiddle + new Vector3(-halfW, step, -halfL), Vector3.right, Vector3.forward);
            var rear = new Bay(BasilicaMiddle + new Vector3(halfW, step, -halfL), Vector3.forward, Vector3.left);
            var north = new Bay(BasilicaMiddle + new Vector3(halfW, step, halfL), Vector3.left, Vector3.back);
            Color outer = new Color(1f, 0.93f, 0.82f), inner = new Color(0.98f, 0.88f, 0.74f), dado = new Color(0.60f, 0.30f, 0.24f);
            MeshBuilder trim = Mesh(Part.Trim), marble = Mesh(Part.Marble);

            // The floor, two steps above the square.
            Solid(Part.Trim, BasilicaMiddle + Vector3.up * (step * 0.5f), new Vector3(BasilicaWide + 1.6f, step, BasilicaLong + 1.6f), Quaternion.identity);
            trim.Box(BasilicaMiddle + Vector3.up * (step * 0.25f), new Vector3(BasilicaWide + 2.4f, step * 0.5f, BasilicaLong + 2.4f));
            _collision.Box(BasilicaMiddle + Vector3.up * (step * 0.25f), new Vector3(BasilicaWide + 2.4f, step * 0.5f, BasilicaLong + 2.4f));

            const int arches = 9;
            var open = new List<Hole>();
            var windows = new List<Hole>();
            for (int i = 0; i < arches; i++)
            {
                float x = BasilicaLong * (i + 0.5f) / arches;
                open.Add(new Hole(x, 3.0f, 0f, 3.7f, 1.5f));
                windows.Add(new Hole(x, 2.2f, 2.6f, 4.6f, 1.1f));
            }

            Wall(front, 0f, BasilicaLong, 0f, low, thick, open, Part.Marble, outer, inner);
            Wall(rear, 0f, BasilicaLong, 0f, low, thick, windows, Part.Plaster, outer, inner, dado);
            var ends = new[] { new Hole(aisle * 0.5f + 0.2f, 1.8f, 2.6f, 4.6f, 0.9f), new Hole(halfW, 3.4f, 2.8f, 6.0f, 1.0f), new Hole(BasilicaWide - aisle * 0.5f - 0.2f, 1.8f, 2.6f, 4.6f, 0.9f) };
            Wall(south, thick, BasilicaWide - thick, 0f, low, thick, ends, Part.Plaster, outer, inner, dado);
            Wall(north, thick, BasilicaWide - thick, 0f, low, thick, NoHoles, Part.Plaster, outer, inner, dado);
            for (int i = 0; i <= arches; i++) // half columns between the arches
            {
                float x = Mathf.Clamp(BasilicaLong * i / arches, 0.35f, BasilicaLong - 0.35f);
                _collision.Box(front.At(x, 2f, -0.12f), new Vector3(0.6f, 4f, 0.6f), front.FacingOut);
                For(Detail.Near, () => Column(front.At(x, 0f, -0.12f), 0.3f, low - 0.55f, 1, YellowMarble, front.FacingIn));
                For(Detail.Far, () => Column(front.At(x, 0f, -0.12f), 0.3f, low - 0.55f, 0, YellowMarble, front.FacingIn));
            }

            trim.Box(front.At(BasilicaLong * 0.5f, low - 0.3f, -0.2f), new Vector3(BasilicaLong + 0.6f, 0.5f, 0.9f), front.FacingOut);

            // The nave rises over the aisles, with windows.
            float nave = halfW - aisle;
            var upper = new List<Hole>();
            for (int i = 0; i < arches; i++)
            {
                upper.Add(new Hole(BasilicaLong * (i + 0.5f) / arches, 1.7f, low + 2.2f, low + 3.8f, 0.7f));
            }

            foreach (Bay side in new[] { new Bay(front.At(0f, 0f, aisle), front.Along, front.Out), new Bay(rear.At(0f, 0f, aisle), rear.Along, rear.Out) })
            {
                Wall(side, 0f, BasilicaLong, low - 0.9f, high, 0.5f, upper, Part.Plaster, outer, inner);
            }

            foreach (Bay end in new[] { south, north })
            {
                Wall(new Bay(end.At(aisle, 0f, 0f), end.Along, end.Out), 0f, nave * 2f, low, high, 0.5f, new[] { new Hole(nave, 3f, low + 1.6f, low + 3.4f, 1.0f) }, Part.Plaster, outer, inner);
            }

            Gable(BasilicaMiddle + Vector3.up * (step + high), nave * 2f, BasilicaLong, nave * 0.5f, Quaternion.identity, Part.Plaster, outer, ceiling: true);
            foreach (float s in new[] { -1f, 1f }) // lean-to roofs over the aisles
            {
                Vector3 e = BasilicaMiddle + new Vector3(s * (halfW + 0.5f), step + low + 0.02f, 0f), r = BasilicaMiddle + new Vector3(s * nave, step + low + 1.95f, 0f), z = Vector3.forward * (halfL + 0.4f);
                Roof(e - z, e + z, r + z, r - z, 0.12f);
            }

            // Rows of columns between nave and aisles carry the walls above.
            const int rows = 12;
            for (int i = 0; i < rows; i++)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 foot = BasilicaMiddle + new Vector3(s * (nave + 0.0f), step, Mathf.Lerp(-halfL + 2.2f, halfL - 5.5f, i / (float)(rows - 1)));
                    int k = i;
                    For(Detail.Near, () => Column(foot, 0.36f, low - 0.9f, 1, k % 2 == 0 ? GreenMarble : PurpleMarble, Quaternion.identity));
                    For(Detail.Far, () => Column(foot, 0.36f, low - 0.9f, 0, GreenMarble, Quaternion.identity));
                    _collision.Box(foot + Vector3.up * 2f, new Vector3(0.75f, 4f, 0.75f));
                }
            }

            For(Detail.Inside, () => BasilicaHall(step, nave, halfL - thick));
            _lot.Rooms.Add(new RomanCityView.Box(BasilicaMiddle + Vector3.up * 3f, Quaternion.identity, new Vector3(BasilicaWide, 7f, BasilicaLong)));
        }

        /// <summary>Marble floor, the judge's platform in the north, tables of clerks and money changers, benches, lamps.</summary>
        private void BasilicaHall(float y, float nave, float halfL)
        {
            MeshBuilder marble = Mesh(Part.Marble), trim = Mesh(Part.Trim), bronze = Mesh(Part.Bronze);
            float halfW = BasilicaWide * 0.5f - 0.7f;
            for (int i = 0; i < 9; i++)
            {
                float x0 = Mathf.Lerp(-halfW, halfW, i / 9f), x1 = Mathf.Lerp(-halfW, halfW, (i + 1) / 9f);
                for (int k = 0; k < 18; k++)
                {
                    float z0 = Mathf.Lerp(-halfL, halfL, k / 18f), z1 = Mathf.Lerp(-halfL, halfL, (k + 1) / 18f);
                    marble.Tint = (i + k) % 2 == 0 ? WhiteMarble * 0.92f : i > 1 && i < 7 ? PurpleMarble : GreenMarble * 1.3f;
                    Vector3 m = BasilicaMiddle + Vector3.up * (y + 0.012f);
                    Level(marble, m + new Vector3(x0, 0f, z0), m + new Vector3(x1, 0f, z0), m + new Vector3(x1, 0f, z1), m + new Vector3(x0, 0f, z1), Vector3.up);
                }
            }

            marble.Tint = Color.white;
            // The tribunal: steps, a balustrade, the judge's chair and his lamp stands, and the emperor looking on.
            var end = new Bay(BasilicaMiddle + new Vector3(0f, y, halfL - 4.6f), Vector3.right, Vector3.forward);
            Solid(Part.Marble, end.At(0f, 0.5f, 2.3f), new Vector3(nave * 2f, 1f, 4.6f), end.FacingOut);
            trim.Box(end.At(0f, 1.0f, 2.3f), new Vector3(nave * 2f + 0.2f, 0.14f, 4.8f), end.FacingOut);
            Flight(Part.Trim, new Bay(end.At(0f, 0f, -1.5f), end.Along, end.Out), 1.5f, 0f, 1.05f, 1.6f, 6);
            Figure(oratorStatue, Part.Statue, end.At(0f, 1.9f, 3.7f), Quaternion.LookRotation(Vector3.back), 3.0f, false);
            marble.Tint = Porphyry * 1.4f;
            marble.Box(end.At(0f, 1.5f, 3.7f), new Vector3(1.6f, 0.9f, 1.4f), end.FacingOut);
            _collision.Box(end.At(0f, 2.5f, 3.7f), new Vector3(1.6f, 3f, 1.4f), end.FacingOut);
            marble.Tint = Color.white;
            Table(end.At(0f, 1.07f, 1.4f), end.FacingOut, 2.2f, 0.8f);
            _collision.Box(end.At(0f, 1.45f, 1.4f), new Vector3(2.2f, 0.76f, 0.8f), end.FacingOut);
            Stool(end.At(0f, 1.07f, 2.3f));
            for (int i = 0; i < 3; i++)
            {
                Scroll(end.At(-0.6f + i * 0.5f, 1.86f, 1.4f), i * 35f);
            }

            foreach (float s in new[] { -1f, 1f })
            {
                LampStand(end.At(s * 2.0f, 1.07f, 1.0f));
                Swag(end, s * nave * 0.5f - 1.6f, s * nave * 0.5f + 1.6f, 5.8f, 4.3f, 0.8f, Madder);
                HangCloth(end, s * 3.6f, 6.4f, 4.4f, 1.3f, 4.6f, 5, Madder);
            }

            // Clerks and money changers in the aisles, benches down the nave.
            for (int i = 0; i < 4; i++)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 at = BasilicaMiddle + new Vector3(s * (nave + 2.5f), y, -halfL + 4.5f + i * 7.6f);
                    if (s > 0f)
                    {
                        Table(at, Quaternion.Euler(0f, 90f, 0f), 1.9f, 0.85f);
                        _collision.Box(at + Vector3.up * 0.4f, new Vector3(0.85f, 0.8f, 1.9f));
                        Stool(at + new Vector3(0.95f, 0f, 0f));
                        Vessel(at + new Vector3(0f, 0.76f, -0.5f), 0.14f);
                        Scroll(at + new Vector3(0.05f, 0.79f, 0.1f), 20f);
                        for (int k = 0; k < 6; k++)
                        {
                            bronze.Cylinder(at + new Vector3(-0.15f + (k % 3) * 0.09f, 0.76f, 0.5f + (k / 3) * 0.1f), Vector3.up, 0.03f, 0.03f, 0.03f + 0.02f * (k % 4), 7);
                        }
                    }

                    if (i < 3)
                    {
                        Bench(BasilicaMiddle + new Vector3(s * 2.3f, y, -halfL + 9f + i * 5.5f), Quaternion.Euler(0f, 90f, 0f), 2.6f, Part.Marble);
                    }
                }
            }
        }

        private void Scroll(Vector3 at, float yaw)
        {
            MeshBuilder paper = Mesh(Part.ClothLight);
            Vector3 way = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            paper.Cylinder(at - way * 0.17f, way, 0.03f, 0.03f, 0.34f, 7);
            paper.Cylinder(at - way * 0.17f + Vector3.Cross(way, Vector3.up) * 0.14f, way, 0.025f, 0.025f, 0.34f, 7);
        }

        private void LampStand(Vector3 foot)
        {
            MeshBuilder bronze = Mesh(Part.Bronze);
            bronze.Cylinder(foot, Vector3.up, 0.2f, 0.03f, 0.1f, 9);
            bronze.Cylinder(foot, Vector3.up, 0.025f, 0.02f, 1.5f, 6);
            bronze.Cylinder(foot + Vector3.up * 1.5f, Vector3.up, 0.05f, 0.16f, 0.07f, 10);
            bronze.Ellipsoid(foot + Vector3.up * 1.62f, new Vector3(0.12f, 0.05f, 0.08f), 4, 8);
            _collision.Cylinder(foot, Vector3.up, 0.12f, 0.12f, 1.65f, 5);
        }

        // ------------------------------------------------------------------ the sides of the forum

        /// <summary>A long hall of columns with shops behind it.</summary>
        private void BuildStoa()
        {
            const float length = 44f, deep = 12f, high = 5.4f;
            // Its face to the square looks east; x runs from south to north.
            var bay = new Bay(new Vector3(-40f, 0f, 94f), Vector3.forward, Vector3.left);
            MeshBuilder trim = Mesh(Part.Trim), wall = Mesh(Part.Plaster);
            Solid(Part.Trim, bay.At(length * 0.5f, 0.15f, 3f), new Vector3(length + 1f, 0.3f, 7f), bay.FacingOut);
            const int columns = 15;
            for (int i = 0; i < columns; i++)
            {
                float x = Mathf.Lerp(0.5f, length - 0.5f, i / (float)(columns - 1));
                For(Detail.Near, () => Column(bay.At(x, 0.3f, 0.6f), 0.33f, high - 0.3f, 1, WhiteMarble, bay.FacingIn));
                For(Detail.Far, () => Column(bay.At(x, 0.3f, 0.6f), 0.33f, high - 0.3f, 0, WhiteMarble, bay.FacingIn));
                _collision.Box(bay.At(x, 2f, 0.6f), new Vector3(0.7f, 4f, 0.7f), bay.FacingOut);
            }

            float top = Entablature(new Bay(bay.At(length * 0.5f, 0f, 0f), bay.Along, bay.Out), length * 0.5f, high, 0.2f, 1.0f, 0.95f, new Color(0.86f, 0.76f, 0.66f));
            var shops = new Bay(bay.At(0f, 0f, 5.6f), bay.Along, bay.Out);
            for (int i = 0; i < 4; i++)
            {
                var house = new House { From = length * i / 4f, To = length * (i + 1) / 4f, Storeys = 1, Paint = Any(Limewash) * 0.96f, Dado = Any(Dados), Shutters = Any(Paints), Arched = false };
                StreetFront(shops, house, false, i == 0, i == 3);
            }

            wall.Tint = Limewash[4];
            wall.Quad(shops.At(0f, GroundStorey, 0f), shops.At(length, GroundStorey, 0f), shops.At(length, 7.4f, 0f), shops.At(0f, 7.4f, 0f), -bay.Out);
            foreach (float x in new[] { 0f, length })
            {
                Vector3 n = bay.Along * (x == 0f ? -1f : 1f);
                wall.Quad(bay.At(x, 0f, 5.6f), bay.At(x, 0f, deep), bay.At(x, top + 0.2f, deep), bay.At(x, top + 0.2f, 5.6f), n);
                wall.Triangle(bay.At(x, top, 0.3f), bay.At(x, top, deep), bay.At(x, top + 2.6f, deep * 0.5f), n);
            }

            wall.Quad(bay.At(0f, 0f, deep), bay.At(length, 0f, deep), bay.At(length, top + 0.2f, deep), bay.At(0f, top + 0.2f, deep), bay.Out);
            wall.Tint = Color.white;
            MeshBuilder wood = Mesh(Part.Wood);
            Roof(bay.At(-0.4f, top - 0.02f, -0.35f), bay.At(length + 0.4f, top - 0.02f, -0.35f), bay.At(length + 0.4f, top + 2.7f, deep * 0.5f), bay.At(-0.4f, top + 2.7f, deep * 0.5f));
            Roof(bay.At(length + 0.4f, top - 0.02f, deep + 0.35f), bay.At(-0.4f, top - 0.02f, deep + 0.35f), bay.At(-0.4f, top + 2.7f, deep * 0.5f), bay.At(length + 0.4f, top + 2.7f, deep * 0.5f));
            wood.Tint = OldOak * 0.5f;
            wood.Quad(bay.At(0f, high + 0.4f, 0.9f), bay.At(length, high + 0.4f, 0.9f), bay.At(length, high + 0.4f, 5.6f), bay.At(0f, high + 0.4f, 5.6f), Vector3.down);
            wood.Tint = Color.white;
            _collision.Box(bay.At(length * 0.5f, 4f, (5.6f + deep) * 0.5f), new Vector3(length, 8f, deep - 5.6f), bay.FacingOut);
        }

        /// <summary>Behind the forum: the fountain where the aqueduct ends, houses in the corners, cypresses.</summary>
        private void BuildForumCorners()
        {
            // The nymphaeum: two storeys of niches with statues round a long basin.
            Vector3 end = new Vector3(C.AqueductEnd.x, 0f, C.AqueductEnd.y);
            Vector3 way = new Vector3(C.AqueductWay.x, 0f, C.AqueductWay.y).normalized, along = new Vector3(way.z, 0f, -way.x);
            var bay = new Bay(end - way * 1.5f, along, way);
            const float half = 8f, high = 13.5f;
            var niches = new List<Hole>();
            for (int i = 0; i < 5; i++)
            {
                niches.Add(new Hole(-6f + i * 3f, 1.8f, 1.6f, 3.6f, 0.9f));
            }

            var over = new List<Hole>();
            foreach (Hole n in niches)
            {
                over.Add(new Hole(n.X, 1.8f, 7.0f, 9.0f, 0.9f));
            }

            MeshBuilder marble = Mesh(Part.Marble), trim = Mesh(Part.Trim), brick = Mesh(Part.Brick);
            marble.Tint = new Color(0.98f, 0.93f, 0.86f);
            Panel(marble, bay, -half, half, 0f, 6f, niches);
            Panel(marble, bay, -half, half, 6f, high, over);
            marble.Tint = Color.white;
            foreach (List<Hole> row in new[] { niches, over })
            {
                foreach (Hole n in row)
                {
                    brick.Tint = Color.white * 0.7f;
                    Reveal(brick, bay, n, 0f, 1f);
                    brick.Tint = PurpleMarble * 0.5f;
                    brick.Quad(bay.At(n.X - n.Half, n.Foot, 1f), bay.At(n.X + n.Half, n.Foot, 1f), bay.At(n.X + n.Half, n.Top, 1f), bay.At(n.X - n.Half, n.Top, 1f), -bay.Out);
                    brick.Tint = Color.white;
                    Figure(_luck.Next(2) == 0 ? oratorStatue : legionaryStatue, Part.Statue, bay.At(n.X, n.Foot, 0.45f), Quaternion.LookRotation(-bay.Out), 2.2f, n.X > 0f);
                }
            }

            for (int i = 0; i < 6; i++)
            {
                float x = -7.5f + i * 3f;
                Column(bay.At(x, 0.9f, -0.5f), 0.24f, 4.8f, 1, GreenMarble, bay.FacingIn);
                Column(bay.At(x, 6.4f, -0.5f), 0.22f, 4.2f, 1, YellowMarble, bay.FacingIn);
            }

            trim.Box(bay.At(0f, 6.05f, -0.35f), new Vector3(half * 2f + 0.5f, 0.6f, 1.1f), bay.FacingOut);
            trim.Box(bay.At(0f, 11f, -0.35f), new Vector3(half * 2f + 0.5f, 0.7f, 1.1f), bay.FacingOut);
            trim.Box(bay.At(0f, high, 1.4f), new Vector3(half * 2f + 0.6f, 0.4f, 3.4f), bay.FacingOut);
            brick.Tint = Color.white * 0.9f;
            foreach (float s in new[] { -1f, 1f })
            {
                brick.Quad(bay.At(s * half, 0f, 0f), bay.At(s * half, 0f, 3f), bay.At(s * half, high, 3f), bay.At(s * half, high, 0f), bay.Along * s);
            }

            brick.Quad(bay.At(-half, 0f, 3f), bay.At(half, 0f, 3f), bay.At(half, high, 3f), bay.At(-half, high, 3f), bay.Out);
            brick.Tint = Color.white;
            foreach ((Vector3 m, Vector3 size) in new[] { (bay.At(0f, 0.45f, -4.6f), new Vector3(half * 2f + 0.8f, 0.9f, 0.4f)), (bay.At(-half - 0.2f, 0.45f, -2.4f), new Vector3(0.4f, 0.9f, 4.4f)), (bay.At(half + 0.2f, 0.45f, -2.4f), new Vector3(0.4f, 0.9f, 4.4f)) })
            {
                trim.Box(m, size, bay.FacingOut);
            }

            Mesh(Part.Water).Quad(bay.At(-half, 0.68f, -4.5f), bay.At(half, 0.68f, -4.5f), bay.At(half, 0.68f, 0f), bay.At(-half, 0.68f, 0f), Vector3.up);
            _collision.Box(bay.At(0f, 0.45f, -2.4f), new Vector3(half * 2f + 0.8f, 0.9f, 4.8f), bay.FacingOut);
            _collision.Box(bay.At(0f, high * 0.5f, 1.4f), new Vector3(half * 2f, high, 3f), bay.FacingOut);

            // Houses along the lanes behind the basilica and the row of shops, no deeper than what stands behind them allows (its x).
            foreach ((Vector3 from, Vector3 to, float until) in new[]
            {
                (new Vector3(68f, 0f, 148f), new Vector3(60.5f, 0f, 112f), 57.7f), (new Vector3(-55f, 0f, 104f), new Vector3(-61f, 0f, 138f), -52.6f),
                (new Vector3(40f, 0f, 150f), new Vector3(64f, 0f, 150f), 0f), (new Vector3(-42f, 0f, 150f), new Vector3(-31f, 0f, 156f), 0f),
            })
            {
                Bay row = On(from, to);
                float length = Vector3.Distance(from, to);
                int count = Mathf.Max(1, Mathf.RoundToInt(length / 8.4f));
                for (int i = 0; i < count; i++)
                {
                    float middle = length * (i + 0.5f) / count, across = length / count - Next(0f, 0.7f), deep = Next(6f, 6.8f);
                    if (until != 0f)
                    {
                        deep = Mathf.Min(deep, Mathf.Min(Mathf.Abs(row.At(middle - across * 0.5f, 0f, 0f).x - until), Mathf.Abs(row.At(middle + across * 0.5f, 0f, 0f).x - until)));
                    }

                    if (deep > 2.4f)
                    {
                        SmallHouse(row, middle, across, deep, Chance(0.75f) ? 2 : 1, Chance(0.3f));
                    }
                }
            }

            foreach (Vector3 p in new[] { new Vector3(-14.5f, 0f, 138f), new Vector3(-14.5f, 0f, 146f), new Vector3(-14.5f, 0f, 154f), new Vector3(14.8f, 0f, 138f), new Vector3(14.8f, 0f, 146f), new Vector3(14.8f, 0f, 154f), new Vector3(-34f, 0f, 146f), new Vector3(34f, 0f, 146f) })
            {
                Tree(Growth.Cypress, p, Next(0.95f, 1.25f));
                _collision.Cylinder(p, Vector3.up, 0.3f, 0.3f, 3f, 6);
            }
        }
    }
}
