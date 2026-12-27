using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The stairs under the seats, on the day the Germans come: from the inner corridor up to the doorways on the
    /// terrace, and from the outer one, twice as long, to those of the second tier. A doorway that has a way to the
    /// sand right under it stays shut, and so do those of the top tier. (On other days all have plank doors.)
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

        /// <summary>The doorways one can go through then: the tier they open on, and the angle.</summary>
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

        /// <summary>
        /// Every way into the arena in an invasion: the arch before it, on the plaza, and where one comes out: at the edge
        /// of the sand, or in front of a doorway among the seats.
        /// </summary>
        public static IEnumerable<(Vector3 arch, Vector3 inside)> WaysIn
        {
            get
            {
                const float outside = 2f, onTheSand = -1.5f, before = 1f;
                foreach (float degrees in WaysToTheSand)
                {
                    float theta = degrees * Mathf.Deg2Rad;
                    yield return (L.Point(theta, L.OuterD + outside), L.Point(theta, onTheSand));
                }

                foreach ((int tier, float degrees) in Stairways)
                {
                    float theta = degrees * Mathf.Deg2Rad;
                    (float d, float y) = FootOfTier(tier);
                    yield return (L.Point(theta, L.OuterD + outside), L.Point(theta, d - before, y));
                }
            }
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

        /// <summary>In an open doorway or close behind it, where the block it stands in is the roof and no longer the seats.</summary>
        private static bool IsBehindADoorway(Vector3 local)
        {
            foreach ((int tier, float degrees) in Stairways)
            {
                (float d, float y) = FootOfTier(tier);
                var bay = new Bay(degrees * Mathf.Deg2Rad, d);
                Vector3 off = local - bay.Foot;
                float inward = Vector3.Dot(off, bay.Out);
                if (inward > 0f && inward < DoorwayBack && Mathf.Abs(Vector3.Dot(off, bay.Along)) < DoorwayHalf && local.y > y - 0.5f && local.y < y + DoorwayTall)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsStairway(int tier, float degrees) => roadsOpen && tier < 2 && HasRoomBelow(degrees);

        /// <summary>Those of <paramref name="doors"/> behind which the row this far into the tier is left out.</summary>
        private List<float> HollowBehind(List<float> doors, int tier, float intoTier) =>
            doors.FindAll(degrees => intoTier < (IsStairway(tier, degrees) ? DoorwayHollow : DoorwayDepth));

        /// <summary>What one bumps into and stands on in a row of seats, with a gap for every stairway.</summary>
        private void RowCollision(float d, float y, List<float> hollow, int tier)
        {
            void Piece(float from, float to)
            {
                Sweep(_collision, d, y, d, y + L.RowRise, Vector2.left, from, to);
                Sweep(_collision, d, y + L.RowRise, d + L.RowRun, y + L.RowRise, Vector2.up, from, to);
            }

            List<float> gaps = hollow.FindAll(degrees => IsStairway(tier, degrees));
            if (gaps.Count == 0)
            {
                Piece(0f, Mathf.PI * 2f);
                return;
            }

            for (int i = 0; i < gaps.Count; i++)
            {
                float next = i + 1 < gaps.Count ? gaps[i + 1] : gaps[0] + 360f;
                Piece(Along(gaps[i] * Mathf.Deg2Rad, DoorwayHalf - 0.1f, d), Along(next * Mathf.Deg2Rad, -DoorwayHalf + 0.1f, d));
            }
        }

        private Mesh _seatSlopes;

        /// <summary>
        /// The seats as ground for those on foot who step from one to the next: a slope over their edges, which is there
        /// only for finding the way (<see cref="AI.NavGround"/> knows no step as high as a seat). Null but in an invasion.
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
                // Round the blocks of the doorways, and below also round the Imperial box; further back all the way round.
                var gaps = new List<(float from, float to)>();
                foreach (float degrees in Doorways(tier))
                {
                    gaps.Add((Along(degrees * Mathf.Deg2Rad, -DoorwayHalf, d), Along(degrees * Mathf.Deg2Rad, DoorwayHalf, d)));
                }

                if (tier == 0)
                {
                    gaps.Add((Along(Mathf.PI * 0.5f, -boxHalf, d), Along(Mathf.PI * 0.5f, boxHalf, d)));
                }

                gaps.Sort((a, b) => a.from.CompareTo(b.from));
                for (int i = 0; i < gaps.Count; i++)
                {
                    float next = i + 1 < gaps.Count ? gaps[i + 1].from : gaps[0].from + Mathf.PI * 2f;
                    Sweep(slopes, begin, At(begin), past, At(past), Vector2.up, gaps[i].to, next);
                }

                Sweep(slopes, past, At(past), end, At(end), Vector2.up);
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
            Hollow(bay, start + 0.2f, y, top, y, 0.62f, 0.5f);
            _collision.Quad(bay.At(-StairWidth * 0.5f, y, start - 0.1f), bay.At(StairWidth * 0.5f, y, start - 0.1f), bay.At(StairWidth * 0.5f, y, start + 0.2f), bay.At(-StairWidth * 0.5f, y, start + 0.2f), Vector3.up); // the threshold
            const float shaded = 3f;
            int pieces = Mathf.CeilToInt((foot - top) / shaded);
            for (int i = 0; i < pieces; i++)
            {
                float a = i / (float)pieces, b = (i + 1) / (float)pieces;
                Hollow(bay, Mathf.Lerp(top, foot, a), Mathf.Lerp(y, ground, a), Mathf.Lerp(top, foot, b), Mathf.Lerp(y, ground, b), 0.42f, 0.42f);
            }

            Hollow(bay, foot, ground, end - JambDepth, ground, 0.42f, 0.5f);

            // Men go down the slope over the edges of the steps.
            const float half = StairWidth * 0.5f, ahead = 0.3f;
            MeshBuilder tread = Mesh(Part.Paving), riser = Mesh(Part.Trim);
            for (int i = 0; i <= steps; i++)
            {
                float from = i == 0 ? start - 0.08f : top + (i - 1 + ahead) * StepRun, to = i == steps ? end + 0.05f : top + (i + ahead) * StepRun, at = i == 0 ? y + 0.012f : y - i * rise; // the first lies over the edge of the walk
                tread.Tint = Color.white * 0.66f;
                tread.NewPiece();
                tread.Quad(bay.At(-half, at, from), bay.At(half, at, from), bay.At(half, at, to), bay.At(-half, at, to), Vector3.up);
                if (i < steps)
                {
                    riser.Tint = Color.white * 0.5f;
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
