using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The stairs under the seats, where one can walk about there: from the inner corridor up to the doorways on the
    /// terrace, and from the outer one, twice as long, to those of the second tier. A doorway that has a way to the
    /// sand right under it stays shut, and so do those of the top tier. (In a battle all have plank doors.)
    /// </summary>
    public sealed partial class Colosseum
    {
        private const float StairWidth = 1.7f, StairSpring = 1.65f, StairRise = 0.55f;
        /// <summary>One step (m).</summary>
        private const float StepRise = 0.2f, StepRun = 0.37f;
        /// <summary>Level behind the doorway, before the stairs begin: beyond it there is room under the seats (m).</summary>
        private const float StairLanding = 1.5f;
        /// <summary>The seats are left out so far behind an open doorway, as far as its block hides it (m).</summary>
        private const float DoorwayHollow = 3.9f;

        private static ArchLine StairArch(float floor) => new ArchLine(StairWidth, floor, floor + StairSpring, StairRise);

        /// <summary>The doorways one can go through: the tier they open on, and the angle.</summary>
        public static IEnumerable<(int tier, float degrees)> Stairways
        {
            get
            {
                for (int tier = 0; tier < 2; tier++)
                {
                    foreach (float degrees in Doorways(tier))
                    {
                        if (HasRoomBelow(degrees))
                        {
                            yield return (tier, degrees);
                        }
                    }
                }
            }
        }

        /// <summary>Where a tier begins, with its doorways: how far from the sand, and how high (m).</summary>
        public static (float d, float y) FootOfTier(int tier)
        {
            float d = L.TerraceDepth, y = L.PodiumHeight;
            for (int below = 0; below < tier; below++)
            {
                d += L.Tiers[below].rows * L.RowRun + L.Tiers[below].walkway;
                y += L.Tiers[below].rows * L.RowRise;
            }

            return (d, y);
        }

        private static bool HasRoomBelow(float degrees)
        {
            foreach (float way in WaysToTheSand)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(way, degrees)) < 5f)
                {
                    return false;
                }
            }

            return true;
        }

        private static (Bay bay, float y)[] _openDoorways;

        /// <summary>In an open doorway or close behind it, where the block it stands in is the roof and no longer the seats.</summary>
        /// <param name="before">Or no further before it than this (m).</param>
        private static bool IsBehindADoorway(Vector3 local, float before = 0f)
        {
            if (_openDoorways == null)
            {
                var all = new List<(Bay, float)>();
                foreach ((int tier, float degrees) in Stairways)
                {
                    (float d, float y) = FootOfTier(tier);
                    all.Add((new Bay(degrees * Mathf.Deg2Rad, d), y));
                }

                _openDoorways = all.ToArray();
            }

            foreach ((Bay bay, float y) in _openDoorways)
            {
                Vector3 off = local - bay.Foot;
                float inward = Vector3.Dot(off, bay.Out);
                if (inward > -before && inward < DoorwayBack && Mathf.Abs(Vector3.Dot(off, bay.Along)) < DoorwayHalf && local.y > y - 0.5f && local.y < y + DoorwayTall)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// How high a man steps up where he is, when one can walk about under the stands: from seat to seat, but not
        /// under them. A body goes on as high as it could step up, so whoever steps as high as a seat strikes his
        /// head on every arch there. Null: as high as anywhere else.
        /// </summary>
        public float? StepAt(Vector3 place)
        {
            const float overTheSeats = L.RowRise + 0.05f, underThem = 0.15f, before = 1f;
            Vector3 local = transform.InverseTransformPoint(place);
            float Out(float d) => local.x * local.x / ((L.ArenaA + d) * (L.ArenaA + d)) + local.z * local.z / ((L.ArenaB + d) * (L.ArenaB + d));
            if (!roadsOpen || Out(L.OuterD + 3f) > 1f || (local.y < 1f && Out(-2f) < 1f))
            {
                return null; // most are out in the city or on the sand: told without looking closely
            }

            C.Locate(local.x, local.z, out _, out float d);
            if (d > RingOut || d < -1.5f)
            {
                return null;
            }

            return local.y > L.StandHeight(d) - 0.5f && !IsBehindADoorway(local, before) ? overTheSeats : underThem;
        }

        private bool IsStairway(int tier, float degrees) => roadsOpen && tier < 2 && HasRoomBelow(degrees);

        /// <summary>Those of <paramref name="doors"/> behind which the row this far into the tier is left out.</summary>
        private List<float> HollowBehind(List<float> doors, int tier, float intoTier) =>
            doors.FindAll(degrees => intoTier < (IsStairway(tier, degrees) ? DoorwayHollow : DoorwayDepth));

        /// <summary>What one bumps into and stands on in a row of seats, with a gap for every stairway and for the block over each tunnel.</summary>
        private void RowCollision(float d, float y, List<float> hollow, int tier)
        {
            void Piece(float from, float to)
            {
                Sweep(_collision, d, y, d, y + L.RowRise, Vector2.left, from, to);
                Sweep(_collision, d, y + L.RowRise, d + L.RowRun, y + L.RowRise, Vector2.up, from, to);
            }

            var gaps = new List<(float from, float to)>();
            foreach (float degrees in hollow.FindAll(degrees => IsStairway(tier, degrees)))
            {
                gaps.Add((Along(degrees * Mathf.Deg2Rad, -DoorwayHalf + 0.1f, d), Along(degrees * Mathf.Deg2Rad, DoorwayHalf - 0.1f, d)));
            }

            if (d < L.PortalBack - 0.1f)
            {
                gaps.AddRange(TunnelGaps(d));
            }

            if (gaps.Count == 0)
            {
                Piece(0f, Mathf.PI * 2f);
                return;
            }

            gaps.Sort((a, b) => a.from.CompareTo(b.from));
            for (int i = 0; i < gaps.Count; i++)
            {
                Piece(gaps[i].to, i + 1 < gaps.Count ? gaps[i + 1].from : gaps[0].from + Mathf.PI * 2f);
            }
        }

        private Mesh _seatSlopes;

        /// <summary>
        /// The seats as ground for those on foot who step from one to the next: a slope over their edges, which is there
        /// only for finding the way (<see cref="AI.NavGround"/> knows no step as high as a seat). Null in a battle.
        /// </summary>
        public List<NavMeshBuildSource> SeatSlopes => _seatSlopes == null ? null : new List<NavMeshBuildSource>
        {
            new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = _seatSlopes, transform = transform.localToWorldMatrix },
        };

        private void BuildSeatSlopes()
        {
            _seatSlopes = null;
            if (!roadsOpen)
            {
                return;
            }

            const float above = 0.02f, behindTheBlock = 0.4f, boxHalf = 7f;
            var slopes = new MeshBuilder();
            for (int tier = 0; tier < L.Tiers.Length; tier++)
            {
                (float d, float y) = FootOfTier(tier);
                float begin = d - L.RowRun, end = begin + L.Tiers[tier].rows * L.RowRun, past = d + DoorwayBack + behindTheBlock;
                float At(float at) => y + (at - begin) * L.RowRise / L.RowRun + above;
                // Round the blocks of the doorways, and below also round those over the tunnels and the Imperial box; further back all the way round.
                var gaps = new List<(float from, float to)>();
                foreach (float degrees in Doorways(tier))
                {
                    gaps.Add((Along(degrees * Mathf.Deg2Rad, -DoorwayHalf, d), Along(degrees * Mathf.Deg2Rad, DoorwayHalf, d)));
                }

                if (tier == 0)
                {
                    past = Mathf.Max(past, L.PortalBack + 0.1f);
                    foreach (float degrees in L.ExitTunnelDegrees)
                    {
                        gaps.Add((Along(degrees * Mathf.Deg2Rad, -L.PortalHalf, d), Along(degrees * Mathf.Deg2Rad, L.PortalHalf, d)));
                    }

                    gaps.Add((Along(Mathf.PI * 0.5f, -boxHalf, d), Along(Mathf.PI * 0.5f, boxHalf, d)));
                }

                gaps.Sort((a, b) => a.from.CompareTo(b.from));
                for (int i = 0; i < gaps.Count; i++)
                {
                    float next = i + 1 < gaps.Count ? gaps[i + 1].from : gaps[0].from + Mathf.PI * 2f;
                    Sweep(slopes, begin, At(begin), past, At(past), Vector2.up, gaps[i].to, next);
                }

                Sweep(slopes, past, At(past), end, At(end), Vector2.up);
                foreach (float degrees in tier == 0 ? L.ExitTunnelDegrees : new float[0])
                {
                    // Behind the block over a tunnel it goes on down to its flat top.
                    const float roof = L.PortalBack - L.RowRun, within = L.PortalHalf - 0.5f;
                    Sweep(slopes, roof, At(roof), past, At(past), Vector2.up, Along(degrees * Mathf.Deg2Rad, -within, d), Along(degrees * Mathf.Deg2Rad, within, d));
                }
            }

            _seatSlopes = slopes.ToMesh("Colosseum_SeatSlopes", tangents: false);
            _seatSlopes.hideFlags = HideFlags.DontSave;
            _ownedMeshes.Add(_seatSlopes);
        }

        private void BuildStairways()
        {
            if (!roadsOpen)
            {
                return;
            }

            foreach ((int tier, float degrees) in Stairways)
            {
                (float start, float y) = FootOfTier(tier);
                BuildStairway(new Bay(degrees * Mathf.Deg2Rad, 0f), start, y, tier == 0 ? InnerRingIn : RingIn);
            }
        }

        /// <summary>From the doorway level for a bit, down the stairs, and level again to the corridor at <paramref name="end"/>.</summary>
        private void BuildStairway(Bay bay, float start, float y, float end)
        {
            const float ground = 0.015f;
            int steps = Mathf.RoundToInt(y / StepRise);
            float rise = (y - ground) / steps, top = start + StairLanding, foot = top + steps * StepRun;
            Hollow(bay, start + 0.2f, y, top, y, 0.9f, 0.8f);
            _collision.Quad(bay.At(-StairWidth * 0.5f, y, start - 0.1f), bay.At(StairWidth * 0.5f, y, start - 0.1f), bay.At(StairWidth * 0.5f, y, start + 0.2f), bay.At(-StairWidth * 0.5f, y, start + 0.2f), Vector3.up); // the threshold
            const float shaded = 3f;
            int pieces = Mathf.CeilToInt((foot - top) / shaded);
            for (int i = 0; i < pieces; i++)
            {
                float a = i / (float)pieces, b = (i + 1) / (float)pieces;
                Hollow(bay, Mathf.Lerp(top, foot, a), Mathf.Lerp(y, ground, a), Mathf.Lerp(top, foot, b), Mathf.Lerp(y, ground, b), 0.72f, 0.72f);
            }

            Hollow(bay, foot, ground, end - JambDepth, ground, 0.72f, 0.8f);

            // Men go down the slope over the edges of the steps.
            const float half = StairWidth * 0.5f, ahead = 0.3f;
            MeshBuilder tread = Mesh(Part.Paving), riser = Mesh(Part.Trim);
            for (int i = 0; i <= steps; i++)
            {
                float from = i == 0 ? start - 0.08f : top + (i - 1 + ahead) * StepRun, to = i == steps ? end + 0.05f : top + (i + ahead) * StepRun, at = i == 0 ? y + 0.012f : y - i * rise; // the first lies over the edge of the walk
                tread.Tint = Color.white * 0.9f;
                tread.NewPiece();
                tread.Quad(bay.At(-half, at, from), bay.At(half, at, from), bay.At(half, at, to), bay.At(-half, at, to), Vector3.up);
                if (i < steps)
                {
                    riser.Tint = Color.white * 0.75f;
                    riser.NewPiece();
                    riser.Quad(bay.At(-half, y - (i + 1) * rise, to), bay.At(half, y - (i + 1) * rise, to), bay.At(half, at, to), bay.At(-half, at, to), bay.Out);
                }
            }

            tread.Tint = riser.Tint = Color.white;
            var wall = new Bay(bay.At(-half, 0f, 0f), -bay.Out, bay.Along); // its "out" is into the passage
            for (float at = top + 3f; at < foot; at += 6f)
            {
                float floor = Mathf.Lerp(y, ground, (at - top) / (foot - top));
                Torch(new Bay(wall.Foot + Vector3.up * (floor - 0.5f), wall.Along, wall.Out), -at, 0.2f, false);
            }
        }

        /// <summary>The walls and the vault of a passage from one floor to another, higher or lower one, seen and bumped into.</summary>
        private void Hollow(Bay bay, float from, float y0, float to, float y1, float shade, float shadeThen)
        {
            MeshBuilder brick = Mesh(Part.Brick);
            brick.Tint = Color.white * ((shade + shadeThen) * 0.5f);
            brick.NewPiece();
            ArchLine a = StairArch(y0), b = StairArch(y1);
            const float below = 0.25f; // under the steps
            const int pieces = 8;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * a.HalfWidth;
                brick.Slab(bay.At(x, y0 - below, from), bay.At(x, y1 - below, to), bay.At(x, b.Spring, to), bay.At(x, a.Spring, from), bay.Along * -s,
                    new Vector2(from, y0 - below), new Vector2(to, y1 - below), new Vector2(to, b.Spring), new Vector2(from, a.Spring));
                _collision.Quad(bay.At(x, y0 - below, from), bay.At(x, y1 - below, to), bay.At(x, b.Crown, to), bay.At(x, a.Crown, from), bay.Along * -s);
            }

            for (int i = 0; i < pieces; i++)
            {
                Vector2 p0 = a.Head(i / (float)pieces), q0 = a.Head((i + 1) / (float)pieces), p1 = b.Head(i / (float)pieces), q1 = b.Head((i + 1) / (float)pieces);
                var inward = new Vector2(0f, a.Centre) - (p0 + q0) * 0.5f;
                brick.Slab(bay.At(p0.x, p0.y, from), bay.At(p1.x, p1.y, to), bay.At(q1.x, q1.y, to), bay.At(q0.x, q0.y, from), (bay.Along * inward.x + Vector3.up * inward.y).normalized,
                    new Vector2(from, p0.x), new Vector2(to, p1.x), new Vector2(to, q1.x), new Vector2(from, q0.x));
            }

            brick.Tint = Color.white;
            float half = a.HalfWidth;
            _collision.Quad(bay.At(-half, y0, from), bay.At(half, y0, from), bay.At(half, y1, to), bay.At(-half, y1, to), Vector3.up);
            _collision.Quad(bay.At(-half, a.Crown, from), bay.At(half, a.Crown, from), bay.At(half, b.Crown, to), bay.At(-half, b.Crown, to), Vector3.down);
        }
    }
}
