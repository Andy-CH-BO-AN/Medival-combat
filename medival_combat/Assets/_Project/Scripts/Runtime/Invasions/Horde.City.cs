using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The same from the gate on: there is no band any more, each goes for himself (<see cref="Errand"/>). Whoever is
    /// before the open gate rides in and on up the street without waiting for anybody; in the city he takes on whom he
    /// meets, and goes from one place to the next. And how they get on, in a file for whoever wants to know.
    /// </summary>
    public sealed partial class Horde
    {
        /// <summary>From so far before an open gate each goes in for himself, and he keeps straight on until he is so far behind it (m).</summary>
        private const float GoesInFrom = 40f, OutOfTheWay = 32f;
        /// <summary>So far up the street lies the place they all make for through the gate (m from the wall).</summary>
        private const float UpTheStreet = 38f;
        /// <summary>He is where he wanted to be this near to it, in the saddle and on foot (m); no longer than this does he go for the same place (s).</summary>
        private const float IsThere = 15f, IsThereOnFoot = 5f, GivesItUp = 90f;
        /// <summary>One who has not got so far (m) in so long (s), and has nobody to fight within the second distance, stands about.</summary>
        private const float Moved = 1.5f, IsAtHim = 12f;
        public const float StandsAbout = 5f;

        /// <summary>The errand of one of them.</summary>
        private sealed class Way : Errand
        {
            public Goal Goal;
            public float Since, ThereSince = float.PositiveInfinity;
        }

        /// <summary>Where he was when he last got on or fought, and when that was (s).</summary>
        private sealed class Track
        {
            public Vector3 At;
            public float Since;
        }

        private readonly Dictionary<DuelistBrain, Track> _tracks = new Dictionary<DuelistBrain, Track>();
        private readonly Dictionary<Goal, int> _boundFor = new Dictionary<Goal, int>();

        /// <summary>How many stand about in a gate or close behind it, with nobody to fight.</summary>
        public int IdleInTheGate { get; private set; }

        /// <summary>Everybody of them who is in the city, or about to ride in, gets his own errand; whoever is out again goes with his band.</summary>
        private void LetThemLoose()
        {
            _boundFor.Clear();
            foreach (Band band in _bands)
            {
                foreach (DuelistBrain man in band.Squad.Members)
                {
                    if (man != null && !man.Self.IsDead && man.Errand is Way { Goal: { } goal })
                    {
                        _boundFor[goal] = _boundFor.TryGetValue(goal, out int n) ? n + 1 : 1;
                    }
                }
            }

            foreach (Road road in _roads)
            {
                (road.Shields, road.AtTheShields) = (ShieldsIn(Posts.All[road.Gate].Place), 0);
            }

            IdleInTheGate = 0;
            foreach (Band band in _bands)
            {
                bool isIn = band.Squad.Standing > 0;
                (band.Inside, band.Idle) = (0, 0);
                foreach (DuelistBrain man in band.Squad.Members)
                {
                    if (man == null || man.Self.IsDead)
                    {
                        continue;
                    }

                    Vector3 at = man.transform.position;
                    C.Locate(at.x, at.z, out _, out float d);
                    Send(band, man, at, d);
                    isIn &= man.IsOnHisOwn;
                    band.Inside += d < C.WallD - C.WallHalf ? 1 : 0;
                    Follow(band, man, at, d);
                }

                band.IsIn = isIn;
            }
        }

        private void Send(Band band, DuelistBrain man, Vector3 at, float d)
        {
            Road road = band.Road;
            var way = man.Errand as Way;
            bool inside = way != null && way.Goal != band.Gate ? d < C.WallD + 6f : d < C.WallD - 3f && at.y < Overhead;
            Vector3 gate = band.Gate.Place;
            float left = Flat(at - gate).magnitude;
            if (inside && (road.IsAway || _leaves))
            {
                if (way == null || !way.Leaves)
                {
                    man.Errand = way = new Way { Leaves = true };
                }

                way.Before = way.Place = band.Goal.Before;
                way.PushesOn = left < OutOfTheWay;
                return;
            }

            if (!inside)
            {
                bool goesIn = !road.IsAway && !_leaves && band.Goal == band.Gate && !road.Grating.IsShut && MayGoIn(band) && !band.Shoots
                    && d > C.WallD - 3f && at.y < Overhead && left < GoesInFrom && man.Self.OnLadder == null && man.Station == null
                    && !(man.InWedge && band.Squad.Wedge.Now is Wedge.Phase.Closing or Wedge.Phase.Charge);
                if (!goesIn)
                {
                    man.Errand = null;
                    return;
                }

                if (way?.Goal != band.Gate)
                {
                    man.Errand = way = new Way { Goal = band.Gate, Since = Time.time, Before = band.Gate.Before, Place = band.Gate.Before, PushesOn = true };
                }

                way.MeetsShields = road.Shields != null;
                road.AtTheShields += left < RoomToCharge && man.Self.Ride != null ? 1 : 0;
                return;
            }

            if (way?.Goal == null || way.Leaves || way.Goal == band.Gate || IsDoneWith(way, man, at))
            {
                bool isFirst = way?.Goal == null || way.Goal == band.Gate;
                Goal goal = isFirst && band.Then != null && IsWorthIt(band.Then, band) ? band.Then : Next(band, at, way?.Goal);
                man.Errand = way = new Way { Goal = goal, Since = Time.time, OnFoot = goal.OnFoot };
                _boundFor[goal] = _boundFor.TryGetValue(goal, out int n) ? n + 1 : 1;
            }

            if (way.Goal.Prey?.Leader != null)
            {
                way.Goal.Place = way.Goal.Prey.Leader.transform.position;
            }

            (way.Before, way.Place) = (way.Goal.Before, way.Goal.Place);
            way.PushesOn = left < OutOfTheWay && man.Self.Ride != null;
        }

        /// <summary>There is nobody left there to look for, he has looked about there, or he does not get there.</summary>
        private static bool IsDoneWith(Way way, DuelistBrain man, Vector3 at)
        {
            Goal goal = way.Goal;
            if (Time.time > way.Since + GivesItUp || goal.Refuge is { Left: 0 } || goal.Prey is { Standing: 0 })
            {
                return true;
            }

            bool there = goal.OnFoot ? man.Self.Ride == null && (goal.Place - at).sqrMagnitude < IsThereOnFoot * IsThereOnFoot : Flat(goal.Before - at).sqrMagnitude < IsThere * IsThere;
            way.ThereSince = there ? Mathf.Min(way.ThereSince, Time.time) : float.PositiveInfinity;
            return there && (!goal.OnFoot || Time.time > way.ThereSince + LooksThrough);
        }

        /// <summary>Whether he gets on, or has somebody to fight.</summary>
        private void Follow(Band band, DuelistBrain man, Vector3 at, float d)
        {
            if (!_tracks.TryGetValue(man, out Track track))
            {
                _tracks[man] = track = new Track { At = at, Since = Time.time };
            }

            bool fights = man.Opponent != null && (man.Opponent.transform.position - at).sqrMagnitude < IsAtHim * IsAtHim;
            if (fights || (at - track.At).sqrMagnitude > Moved * Moved)
            {
                (track.At, track.Since) = (at, Time.time);
            }
            else if (Time.time > track.Since + StandsAbout)
            {
                band.Idle++;
                IdleInTheGate += d < C.WallD + C.WallHalf && at.y < Overhead && Flat(at - band.Gate.Place).sqrMagnitude < 30f * 30f ? 1 : 0;
            }
        }

        private void Forget()
        {
            foreach (DuelistBrain man in _tracks.Keys.Where(m => m == null || m.Self.IsDead).ToList())
            {
                _tracks.Remove(man);
            }
        }

        // ------------------------------------------------------------------ how they get on

        private const string FileName = "invasion-bands.csv";
        private const string Heading = "seconds,gate,kind,standing,riding,goal,metres,inside,fighting,idle,halted,why";
        private const float WritesEvery = 5f;
        private float _nextWrite;
        private bool _hasFile;

        /// <summary>Beside the frame times; it begins anew with every invasion.</summary>
        public static string FilePath => Path.Combine(Folder ?? Application.persistentDataPath, FileName);
        /// <summary>Elsewhere, for the tests: they are not to write over what was last played. Null: where it belongs.</summary>
        public static string Folder { get; set; }

        /// <summary>Every few seconds a line for each band.</summary>
        private void WriteDown()
        {
            if (Time.time < _nextWrite)
            {
                return;
            }

            _nextWrite = Time.time + WritesEvery;
            var text = new StringBuilder();
            if (!_hasFile)
            {
                text.Append(Heading).Append('\n');
            }

            foreach (Band band in _bands)
            {
                int standing = 0, riding = 0, fighting = 0;
                foreach (DuelistBrain man in band.Squad.Members)
                {
                    if (man != null && !man.Self.IsDead)
                    {
                        standing++;
                        riding += man.Self.Ride != null ? 1 : 0;
                        fighting += man.Opponent != null ? 1 : 0;
                    }
                }

                text.Append(FormattableString.Invariant($"{Time.time - _chargedAt:0},{band.Road.Gate},{band.Kind},{standing},{riding},{NameOf(band)},{Metres(band.Road.Gate, band.Squad.Centre):0},"))
                    .Append(FormattableString.Invariant($"{band.Inside},{fighting},{band.Idle},{(!band.IsIn && band.Squad.Halts ? 1 : 0)},{band.Why}")).Append('\n');
            }

            try
            {
                if (_hasFile)
                {
                    File.AppendAllText(FilePath, text.ToString());
                }
                else
                {
                    File.WriteAllText(FilePath, text.ToString());
                    Debug.Log($"[Horde] how the bands get on is written to {FilePath}");
                }

                _hasFile = true;
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                _nextWrite = float.PositiveInfinity;
                Debug.LogWarning($"[Horde] {FilePath} not written: {problem.Message}");
            }
        }

        private string NameOf(Band band)
        {
            Goal goal = band.Goal;
            return band.IsIn ? "city" : goal == band.Gate ? "gate" : goal == band.Climb ? "ladder" : goal == _his ? "post" : goal.Refuge != null ? "senators" : goal.Prey != null ? "wall" : goal.Outside != null ? "away" : "square";
        }

        private string WhyOf(Band band)
        {
            Road road = band.Road;
            return band.IsIn ? "each for himself"
                : band.Squad.Wedge != null ? "wedge " + band.Squad.Wedge.Now
                : band.Shoots ? "shoots at the wall"
                : band.WaitsForTheBridge ? "waits before the bridge"
                : band.InLine ? !road.Doors.IsOpen ? "doors shut" : road.Grating.IsShut ? "grating down" : "lets those in armour go first"
                : band.Goal == band.Climb ? "climbs or carries"
                : band.Squad.Engaged ? "fights"
                : road.Shields != null && band.Goal == band.Gate ? "shields in the gate"
                : "on its way";
        }
    }
}
