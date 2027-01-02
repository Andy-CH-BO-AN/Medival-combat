using System;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Arena;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Where everybody of the campaign (<see cref="CampaignRun"/>) stands and rides: the three hundred in the arena and on the
    /// plaza, each with his line from there out of the city, his place before the gate, where they gather, and where
    /// the five hundred wait. Worked out from the lie of the city alone, so it can be checked without a scene.
    /// </summary>
    internal sealed class CampaignPlan
    {
        public enum Arm { Heavy, Melee, Archers }

        /// <summary>One rider: where he waits, looking which way, the line he rides from there out of the gate, his place before it, and where he gathers.</summary>
        public sealed class Rider
        {
            public Vector3 Waits, Facing, Outside, Gathers;
            public List<Vector3> Line;
            /// <summary>He is at the head of his band, and wears another helmet.</summary>
            public bool Leads;
        }

        /// <summary>About ten of one kind who stay together, and where they stand among the others: the how many-th row, and column from the left.</summary>
        public sealed class Band
        {
            public Arm Arm;
            public int Row, Column;
            public readonly List<Rider> Riders = new List<Rider>();
            /// <summary>Which of the four lanes it takes, from the left.</summary>
            public int Lane => Column switch { 0 => 0, 1 => Row % 2 == 0 ? 0 : 1, 2 => 1, 3 => 2, 4 => Row % 2 == 0 ? 3 : 2, _ => 3 };
        }

        public enum Kind { Spears, Bows, Horse, HeavyHorse, HorseBows }

        /// <summary>About ten of theirs: the middle of the front rank.</summary>
        public readonly struct Post
        {
            public readonly Kind Kind;
            public readonly int Men;
            public readonly Vector3 At;

            public Post(Kind kind, int men, Vector3 at) => (Kind, Men, At) = (kind, men, at);
            public bool Rides => Kind is Kind.Horse or Kind.HeavyHorse or Kind.HorseBows;
        }

        /// <summary>So many in all there is room for: with him, and against him.</summary>
        private const int MostMates = 299, MostEnemies = 500;
        /// <summary>Of his: the officers, the heavy ones with them in the arena, and those who shoot.</summary>
        private const int Officers = 6, HeavyOnes = 52, Bowmen = 96;

        /// <summary>From the middle of the street: the two lanes through the tunnel, and the four through the arch and the gate (m).</summary>
        private const float InTheTunnel = 1.4f;
        private static readonly float[] Lanes = { -C.SideWay, -InTheTunnel, InTheTunnel, C.SideWay };
        /// <summary>The people leave so much room on either side of the middle of the street (m).</summary>
        public const float KeepsClear = C.SideWay + 1.5f;

        /// <summary>In the arena he stands so far before its middle, the officers on both sides of him and the heavy ones in rows behind (m).</summary>
        private const float HeZ = 8f, Beside = 2.8f, FirstRowZ = -2.6f, RowsZ = 4.7f, InTheRow = 2.7f;
        private static readonly int[] Rows = { 18, 18, 16 };

        /// <summary>On the plaza they stand in so many files round the arena, the first so far from the sand, the first rank so far from the street (m).</summary>
        private const int Files = 5;
        private const float FirstFileD = 40.7f, FilesApart = 1.92f, FirstRank = 18f, RanksApart = 4.2f;

        /// <summary>Before the gate: the front so far from the wall, the columns from so far left of the gate, and how far bands and riders are from each other (m).</summary>
        private const int Columns = 6, Abreast = 4;
        private const float FrontOutside = 110f, LeftOutside = -60f, ColumnsOutside = 15f, RowsOutside = 17f, RidersApart = 3.4f, RidersBehind = 4.5f;

        /// <summary>The middle of their front rank: open ground that slopes up a little, 400 metres from the gate. They are to gather this far before it (m).</summary>
        public static readonly Vector2 Field = new Vector2(557f, 189f);
        private const float GathersAt = 115f, ColumnsGathered = 20f, RowsGathered = 14f;

        private static float Street => C.MainStreets[WayOut.Street].Theta;

        public IReadOnlyList<Band> Bands => _bands;
        private readonly List<Band> _bands = new List<Band>();
        /// <summary>Those from the arena in the order in which they leave it, in pairs; and on each lane those from the plaza.</summary>
        public readonly List<Rider> FromTheArena = new List<Rider>();
        public readonly List<Rider>[] FromThePlaza = { new List<Rider>(), new List<Rider>(), new List<Rider>(), new List<Rider>() };
        public readonly List<Post> Enemies = new List<Post>();

        /// <summary>Where he sits in the arena, looking up to the Imperial box.</summary>
        public static Vector3 His => new Vector3(0f, 0f, HeZ);
        /// <summary>The way they look when they have drawn up before the gate.</summary>
        public static Vector3 Out => L.Normal(Street);
        /// <summary>The way they ride from the gate to the field, and the middle of the line in which they gather.</summary>
        public static Vector3 On => Flat(Field - Plan(InTheStreet(C.WallD))).normalized;
        public static Vector3 Gathering => Land(Flat(Field) - On * GathersAt);

        /// <param name="mates">So many with him.</param>
        /// <param name="enemies">A fifth of them ride. With fewer than there is room for, every squad is smaller.</param>
        public CampaignPlan(int mates = MostMates, int enemies = MostEnemies)
        {
            mates = Mathf.Min(mates, MostMates);
            int heavy = HeavyOnes * mates / MostMates, bowmen = Bowmen * mates / MostMates;
            // The heavy ones in front; those who shoot behind the others, and on the left and the right.
            for (int column = 0; column < Columns; column++)
            {
                _bands.Add(new Band { Arm = Arm.Heavy, Row = 0, Column = column });
            }

            foreach ((int row, string arms) in new[] { (1, "mmmmmm"), (2, "mmmmmm"), (3, "ammmaa"), (4, "aaaaaa"), (5, "  a   ") })
            {
                for (int column = 0; column < Columns; column++)
                {
                    if (arms[column] != ' ')
                    {
                        _bands.Add(new Band { Arm = arms[column] == 'm' ? Arm.Melee : Arm.Archers, Row = row, Column = column });
                    }
                }
            }

            InTheArena(heavy);
            Fill(Arm.Melee, mates - Officers - heavy - bowmen);
            Fill(Arm.Archers, bowmen);
            OnThePlaza(-1f, 0, 1);
            OnThePlaza(1f, 3, 2);
            foreach (Band band in _bands)
            {
                for (int i = 0; i < band.Riders.Count; i++)
                {
                    Rider rider = band.Riders[i];
                    (rider.Outside, rider.Gathers) = (Outside(band, i), Gathers(band, i));
                    LeadOut(rider, Lanes[band.Lane]);
                }
            }

            DrawUpTheOthers(Mathf.RoundToInt(Mathf.Min(enemies, MostEnemies) / 50f));
        }

        private static Vector3 Flat(Vector2 p) => new Vector3(p.x, 0f, p.y);
        private static Vector2 Plan(Vector3 p) => new Vector2(p.x, p.z);
        private static Vector3 Land(Vector3 p) => new Vector3(p.x, C.Height(p.x, p.z), p.z);

        /// <summary>So far from the sand in the line of the tunnel, the street and the gate, and so far to the right of its middle.</summary>
        public static Vector3 InTheStreet(float d, float aside = 0f)
        {
            Vector3 at = L.Point(Street, d) - L.Tangent(Street) * aside;
            return d > C.WallD ? Land(at) : at;
        }

        /// <summary>This place lies so far from the sand in the line of the street, and so far to the right of its middle.</summary>
        public static (float d, float aside) Along(Vector3 at)
        {
            Vector3 from = at - L.Point(Street, 0f), ahead = L.Normal(Street);
            return (from.x * ahead.x + from.z * ahead.z, from.x * ahead.z - from.z * ahead.x);
        }

        /// <summary>They ride here, or right beside it: nobody may stand in this part of the street and of the gate.</summary>
        public static bool IsInTheWay(Vector3 at)
        {
            (float d, float aside) = Along(at);
            return d > L.OuterD - 2f && d < C.WallD + 30f && Mathf.Abs(aside) < KeepsClear;
        }

        /// <summary>The same on the plaza, where they wait on both sides of the street.</summary>
        public static bool IsOnTheirGround(Vector3 at)
        {
            const float room = 1.4f, far = L.ArenaA + FirstFileD + (Files - 1) * FilesApart + 2f;
            float near = L.ArenaB + L.OuterD - 1f, off = at.x * at.x + at.z * at.z;
            if (off < near * near || off > far * far)
            {
                return false; // asked for everybody in the city, and most are far from it
            }

            C.Locate(at.x, at.z, out float theta, out float d);
            float degrees = Mathf.DeltaAngle(Street * Mathf.Rad2Deg, theta * Mathf.Rad2Deg);
            return d > L.OuterD + 0.5f && d < FirstFileD + (Files - 1) * FilesApart + room && degrees > Reaches.right && degrees < Reaches.left;
        }

        /// <summary>So far round the arena they stand on both sides of the street (degrees).</summary>
        private static readonly (float right, float left) Reaches = (Round(-1f), Round(1f));
        private static float Round(float side) => Mathf.DeltaAngle(Street * Mathf.Rad2Deg, C.Step(Street, side * (FirstRank + 26f * RanksApart), FirstFileD) * Mathf.Rad2Deg);

        // ------------------------------------------------------------------ inside

        /// <summary>He who is nearest to the tunnel rides first, so that nobody has to get past anybody; by turns they go to the left and to the right.</summary>
        private void InTheArena(int heavy)
        {
            var seats = new List<(Vector3 at, bool leads)>();
            for (int i = 0; i < Officers; i++)
            {
                seats.Add((new Vector3((i / 2 + 1) * (i % 2 == 0 ? Beside : -Beside), 0f, HeZ), true));
            }

            for (int row = 0; row < Rows.Length; row++)
            {
                for (int i = 0; i < Rows[row]; i++)
                {
                    seats.Add((new Vector3((i - (Rows[row] - 1) * 0.5f) * InTheRow, 0f, FirstRowZ - row * RowsZ), false));
                }
            }

            seats.RemoveRange(Officers + heavy, seats.Count - Officers - heavy);
            Vector3 mouth = InTheStreet(0f);
            int[] turns = { 0, 3, 1, 4, 2, 5 }; // a band on the left, one on the right
            int next = 0;
            foreach ((Vector3 at, bool leads) in seats.OrderBy(seat => (seat.at - mouth).sqrMagnitude))
            {
                var rider = new Rider { Waits = at, Facing = Vector3.forward, Leads = leads };
                FromTheArena.Add(rider);
                _bands[turns[next++ % turns.Length]].Riders.Add(rider);
            }

            OneOfficerEach();
        }

        /// <summary>The officers sit together, so some bands have got several and others none: each of those changes with the one who rides nearest to him.</summary>
        private void OneOfficerEach()
        {
            List<Band> heavy = _bands.GetRange(0, Columns);
            foreach (Band without in heavy.FindAll(band => !band.Riders.Exists(rider => rider.Leads)))
            {
                Band with = heavy.Find(band => band.Riders.Count(rider => rider.Leads) > 1);
                if (with == null)
                {
                    return;
                }

                Rider officer = with.Riders.FindLast(rider => rider.Leads);
                int place = FromTheArena.IndexOf(officer);
                Rider other = without.Riders.OrderBy(rider => Mathf.Abs(FromTheArena.IndexOf(rider) - place)).First();
                with.Riders[with.Riders.IndexOf(officer)] = other;
                without.Riders[without.Riders.IndexOf(other)] = officer;
            }

            heavy.ForEach(band => band.Riders.Sort((a, b) => b.Leads.CompareTo(a.Leads)));
        }

        /// <summary>Those who go with him besides, hired men: from where they stand in the arena they ride behind the others, and draw up in the last row.</summary>
        public Band Joins(IReadOnlyList<Vector3> stand)
        {
            var band = new Band { Arm = Arm.Melee, Row = 5, Column = 3 };
            for (int i = 0; i < stand.Count; i++)
            {
                var rider = new Rider { Waits = stand[i], Facing = Vector3.forward, Outside = Outside(band, i), Gathers = Gathers(band, i) };
                LeadOut(rider, Lanes[band.Lane]);
                band.Riders.Add(rider);
                FromTheArena.Add(rider);
            }

            _bands.Add(band);
            return band;
        }

        private void Fill(Arm arm, int men)
        {
            List<Band> bands = _bands.FindAll(band => band.Arm == arm);
            for (int i = 0; i < bands.Count; i++)
            {
                for (int k = men * i / bands.Count; k < men * (i + 1) / bands.Count; k++)
                {
                    bands[i].Riders.Add(new Rider());
                }
            }
        }

        /// <summary>
        /// In files round the arena on one side of the street, the first rank before it. From the outer files they ride through the side
        /// ways of the arch, from the inner ones through its middle: so none crosses the way of another.
        /// </summary>
        /// <param name="side">1: to the right of whoever comes out.</param>
        private void OnThePlaza(float side, int outer, int inner)
        {
            List<Rider>[] queues = { Queue(outer), Queue(inner) };
            int[] taken = { 0, 0 };
            for (int rank = 0; taken[0] < queues[0].Count || taken[1] < queues[1].Count; rank++)
            {
                for (int file = Files - 1; file >= 0; file--)
                {
                    int left0 = queues[0].Count - taken[0], left1 = queues[1].Count - taken[1];
                    int which = file > Files / 2 ? 0 : file < Files / 2 ? 1 : left0 > left1 ? 0 : 1;
                    if (taken[which] == queues[which].Count)
                    {
                        continue;
                    }

                    Rider rider = queues[which][taken[which]++];
                    float d = FirstFileD + file * FilesApart, theta = C.Step(Street, -side * (FirstRank + rank * RanksApart), d);
                    (rider.Waits, rider.Facing) = (L.Point(theta, d), L.Tangent(theta) * side);
                    rider.Line = new List<Vector3>(); // round to the street
                    const float step = 4f;
                    for (float back = FirstRank + rank * RanksApart; back > FirstRank - 0.1f; back -= step)
                    {
                        rider.Line.Add(L.Point(C.Step(Street, -side * back, d), d));
                    }

                    rider.Line.Add(InTheStreet(d, Lanes[which == 0 ? outer : inner]));
                }
            }

            FromThePlaza[outer] = queues[0];
            FromThePlaza[inner] = queues[1];
        }

        /// <summary>Those of the plaza who take this lane, the front row first.</summary>
        private List<Rider> Queue(int lane) => _bands.Where(band => band.Row > 0 && band.Lane == lane).OrderBy(band => band.Row).SelectMany(band => band.Riders).ToList();

        /// <summary>Out of the gate and past what stands beside the road there: on open land each finds his own way.</summary>
        private static void LeadOut(Rider rider, float lane)
        {
            const float runsUp = 9f, fans = 41f, fanned = 58f, turn = 7f, leaves = 20f;
            List<Vector3> corners = rider.Line;
            if (corners == null)
            {
                float file = Mathf.Sign(lane) * InTheTunnel;
                corners = new List<Vector3> { rider.Waits, InTheStreet(-runsUp, file), InTheStreet(fans, file), InTheStreet(fanned, lane) };
            }

            corners.Add(InTheStreet(C.WallD + leaves, lane));
            rider.Line = LaneRide.Lay(corners, turn);
        }

        // ------------------------------------------------------------------ outside

        private static Vector3 InTheBand(int number, Vector3 middle, Vector3 on) =>
            middle + Vector3.Cross(Vector3.up, on) * ((number % Abreast - (Abreast - 1) * 0.5f) * RidersApart) - on * (number / Abreast * RidersBehind);

        private static Vector3 Outside(Band band, int number) =>
            Land(InTheBand(number, InTheStreet(C.WallD + FrontOutside - band.Row * RowsOutside, LeftOutside + band.Column * ColumnsOutside), L.Normal(Street)));

        private static Vector3 Gathers(Band band, int number) => Land(InTheBand(number,
            Gathering + Vector3.Cross(Vector3.up, On) * ((band.Column - (Columns - 1) * 0.5f) * ColumnsGathered) - On * (band.Row * RowsGathered), On));

        /// <summary>The foot in three lines and the bowmen behind them, riders on both flanks.</summary>
        private void DrawUpTheOthers(int size)
        {
            const float apart = 10.5f, lines = 9f;
            Vector3 right = Vector3.Cross(Vector3.up, On);
            void Line(Kind kind, int squads, float aside, float back)
            {
                for (int i = 0; i < squads; i++)
                {
                    Enemies.Add(new Post(kind, size, Land(Flat(Field) + right * ((i - (squads - 1) * 0.5f) * aside) + On * back)));
                }
            }

            Line(Kind.Spears, 12, apart, 0f);
            Line(Kind.Spears, 11, apart, lines);
            Line(Kind.Spears, 11, apart, lines * 2f);
            Line(Kind.Bows, 6, apart * 2f, lines * 3f);
            Kind[] wing = { Kind.HeavyHorse, Kind.Horse, Kind.Horse, Kind.Horse, Kind.HorseBows };
            const float wingAt = 79f, wingRows = 13f;
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < wing.Length; i++)
                {
                    Enemies.Add(new Post(wing[i], size, Land(Flat(Field) + right * (side * (wingAt + i % 2 * 22f)) + On * (i / 2 * wingRows + 4f))));
                }
            }
        }
    }
}
