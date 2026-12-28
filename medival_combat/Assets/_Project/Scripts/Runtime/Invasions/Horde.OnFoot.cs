using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The same on foot, before the gate. The archers run ahead of the ram to either side of the road, each to a place of
    /// his own from where he sees the walk of the wall, and shoot until the way in is free. Between them wait those with
    /// shields, band behind band close behind the ram.
    /// </summary>
    public sealed partial class Horde
    {
        /// <summary>The first archers are drawn up so far from the gate (m), before the ram: so nobody has to get past it on the bridge. Each band on foot stands so far behind the one before it (m).</summary>
        private const float BowmenFrom = 76f, BandsOnFoot = 5.6f;
        /// <summary>They shoot from so far before the wall, or as near to it as the bridge leaves room (m): nearer nobody shows over the battlements. And row behind row over so many metres.</summary>
        private const float BowsFrom = 22f, BeforeTheBridge = 15f, BowsDeep = 14f;
        /// <summary>To either side of the middle they leave this much free, and beside each other they stand so far apart (m).</summary>
        private const float FreeLane = 8.5f, BowsApart = 1.6f;
        /// <summary>Where the ladders come straight over the field the archers stand no further aside than this (m): they pass beside them.</summary>
        private const float ClearOfTheLadders = 16.5f;
        /// <summary>On the right hand the ram is drawn back when the gate is broken: up to here nobody stands on that side (m from the middle).</summary>
        private const float RamsSide = 12.5f;
        /// <summary>One who sees nobody to shoot at for so long looks for another place (s).</summary>
        private const float LooksElsewhere = 5f;
        /// <summary>Once no shields stop the gate any more they follow the others in after so long (s).</summary>
        private const float BowmenFollow = 8f;
        /// <summary>Behind the ram they stand no more than so many abreast, and to the left of it by so much, for it is drawn back to the right (m); and from here on the archers on the wall reach them (m).</summary>
        private const int FilesBehindTheRam = 4;
        private const float LeftOfTheRam = 3f, UnderArrows = 65f;
        /// <summary>Whoever is no further out than so much from the middle of the wall is on it or behind it (m).</summary>
        private const float BehindTheWall = 3f;

        /// <summary>How many bands of its kind on the same flank came before this one.</summary>
        private int InFront(Band band) => _bands.TakeWhile(b => b != band).Count(b => b.Road == band.Road && b.Kind == band.Kind && b.Flank == band.Flank && b.Squad.Standing > 0);

        /// <summary>Where the band waits that has so many before it.</summary>
        private Vector3 BehindRam(Road road, int before)
        {
            float metres = road.Ram.Out + BehindTheRam + before * BandsOnFoot;
            Vector3 at = road.Ram.Place(metres);
            if (!InvasionRoads.IsNarrow(road.Gate, metres))
            {
                at += Vector3.Cross(Vector3.up, road.Doors.Outward) * LeftOfTheRam;
            }

            at.y = LandAt(at);
            return _levy.Ground.TryPlace(at, false, out Vector3 place, 3f) ? place : at; // the bridge is lower at its ends than in the middle
        }

        /// <summary>Row by row, the middle ones first and on both sides in turn; each row looks between those before it.</summary>
        private void FindBowPlaces(Road road)
        {
            if (road.Bowmen.Quota == 0)
            {
                return;
            }

            float bridge = InvasionRoads.NarrowOf(road.Gate).from, from = bridge > 0f ? Mathf.Min(BowsFrom, bridge - BeforeTheBridge) : BowsFrom, to = bridge > 0f ? Mathf.Min(from + BowsDeep, bridge) : from + BowsDeep;
            Vector3 middle = InvasionRoads.From(road.Gate, BeforeTheGate).at;
            int row = 0;
            for (float metres = from; metres <= to; metres += BowsApart, row++)
            {
                float edge = InvasionRoads.HasField(road.Gate) ? ClearOfTheLadders : InvasionRoads.At(road.Gate, metres).Half - 1f;
                for (float aside = FreeLane + row % 2 * BowsApart * 0.5f; aside <= edge; aside += BowsApart)
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        if (side > 0f && aside < RamsSide)
                        {
                            continue;
                        }

                        Vector3 at = InvasionRoads.Middle(road.Gate, metres) + Vector3.Cross(Vector3.up, InvasionRoads.From(road.Gate, metres).inward) * (side * aside);
                        at.y = LandAt(at);
                        if (_levy.Ground.TryPlace(at, false, out Vector3 place, 0.8f) && !road.BowPlaces.Exists(p => (p - place).sqrMagnitude < BowsApart * BowsApart * 0.5f)
                            && _levy.Ground.IsReachable(middle, place, false))
                        {
                            road.BowPlaces.Add(place);
                        }
                    }
                }
            }
        }

        /// <summary>Of archers who have come up the road later: as long as the ram is on the bridge before them nobody gets past it, and they go behind the others.</summary>
        private static bool FollowsTheRam(Band band)
        {
            Road road = band.Road;
            float bridgeEnds = InvasionRoads.NarrowOf(road.Gate).from;
            return band.Kind == Kind.Bowmen && road.Ram != null && !road.Doors.IsOpen && bridgeEnds > 0f && road.Ram.Out > bridgeEnds && InvasionRoads.MetresFrom(road.Gate, band.Squad.Centre) > road.Ram.Out;
        }

        /// <summary>
        /// Of archers on foot: they shoot as long as anybody holds the wall and the gate is held. With nobody left up there they go up
        /// the ladders themselves, or in by the broken gate; and when they are all that is left before this gate they take hold of the ram and the ladders.
        /// </summary>
        /// <returns>True: each of them has his place, and there is nothing to lead.</returns>
        private bool KeepsTheWallUnderFire(Band band)
        {
            if (band.Kind != Kind.Bowmen)
            {
                return false;
            }

            Road road = band.Road;
            float since = Time.time - road.Doors.OpenedAt;
            bool isFree = road.Doors.IsOpen && !road.Grating.IsShut && (since >= ArchersWait || (since >= BowmenFollow && road.Shields == null));
            band.Shoots = !_leaves && _charges && band.Storms && !isFree && !AreAllThatIsLeft(road) && !FollowsTheRam(band) && road.BowPlaces.Count > 0 && (road.WallHeld || (!road.Doors.IsOpen && !road.Walls.IsUp(band.Flank)));
            foreach (DuelistBrain man in band.Squad.Members)
            {
                if (man == null || man.Self.IsDead)
                {
                    continue;
                }

                if (!band.Shoots)
                {
                    if (man.Station != null && _tookPlaceAt.Remove(man)) // else he has his hands on the ram or a ladder
                    {
                        man.Hold(null);
                    }

                    continue;
                }

                C.Locate(man.transform.position.x, man.transform.position.z, out _, out float d);
                if (man.Self.OnLadder != null || d < C.WallD + C.WallHalf)
                {
                    if (man.Station != null)
                    {
                        man.Hold(null);
                    }

                    continue; // he is up or in already, and fights on there
                }

                int has = man.Station != null ? road.BowPlaces.FindIndex(p => p == man.Station.Place) : -1;
                if (has >= 0 && !(man.AtStation && man.SeesNobodyFor > LooksElsewhere && Time.time > _tookPlaceAt[man] + LooksElsewhere))
                {
                    if (!man.AtStation)
                    {
                        _tookPlaceAt[man] = Time.time;
                    }

                    continue;
                }

                if (NextBowPlace(road, has, out Vector3 place))
                {
                    _tookPlaceAt[man] = Time.time;
                    man.Hold(new Station { Place = place, Facing = -road.Doors.Outward, Rooted = true });
                }
            }

            if (!band.Shoots)
            {
                return false;
            }

            (band.ThereSince, band.IsStuck, band.GotTo, band.GotThere) = (float.PositiveInfinity, false, band.Squad.Centre, Time.time);
            (band.Squad.Waits, band.Squad.Presses) = (band.Squad.Centre, false);
            return true;
        }

        /// <summary>Nobody comes for the fallen, and of this road's men only archers on foot are left, and maybe the chief: now all of them have to lend a hand.</summary>
        private bool AreAllThatIsLeft(Road road) => !_plan.MadeUp && road.Musters.Where(m => m != road.Bowmen).Sum(m => m.Standing) <= (road.Chief != null ? 1 : 0);

        /// <summary>The men of this band may be told to carry a ladder or to push the ram: archers only when nobody else is left to do it.</summary>
        private bool LendsAHand(Band band) => band.Kind != Kind.Bowmen || AreAllThatIsLeft(band.Road);

        /// <summary>The next after this one that nobody has; there may be more archers than places, then he goes with his band.</summary>
        private bool NextBowPlace(Road road, int after, out Vector3 place)
        {
            for (int i = 1; i <= road.BowPlaces.Count; i++)
            {
                place = road.BowPlaces[(after + i) % road.BowPlaces.Count];
                Vector3 there = place;
                if (!_bands.Exists(b => b.Kind == Kind.Bowmen && b.Road == road && b.Squad.Members.Any(m => m != null && !m.Self.IsDead && m.Station != null && m.Station.Place == there)))
                {
                    return true;
                }
            }

            place = default;
            return false;
        }

        /// <summary>Since when each archer has stood at the place he has now (s).</summary>
        private readonly Dictionary<DuelistBrain, float> _tookPlaceAt = new Dictionary<DuelistBrain, float>();
    }
}
