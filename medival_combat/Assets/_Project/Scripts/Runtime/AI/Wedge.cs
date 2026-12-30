using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// Riders who charge together: one at the tip and in every rank behind him one more than before it, lances
    /// first. They close up as they ride, gather speed together, no faster than the slowest mount, and shortly
    /// before they meet the enemy each picks his own man. Once through they gather again beyond him and come back.
    ///
    /// Behind somebody who leads (<see cref="Lead"/>) they only keep their places after him.
    /// It knows where everybody belongs and when what follows; whom to charge is for
    /// <see cref="Battles.Tactics"/> to say, and how a man rides in it is his own affair (DuelistBrain.Wedge.cs).
    /// </summary>
    public sealed class Wedge
    {
        public enum Phase
        {
            /// <summary>At a slow trot towards the enemy, until everybody has found his place.</summary>
            Closing,
            Charge,
            /// <summary>Everybody for himself, among them.</summary>
            Through,
            /// <summary>To a place behind them.</summary>
            Rally,
            /// <summary>After him who leads.</summary>
            Led,
        }

        /// <summary>With fewer riders there is no wedge, and no more than so many go in one.</summary>
        public const int LeastRiders = 3, MostRiders = 15;
        /// <summary>From one rider to the one beside him, and from rank to rank (m).</summary>
        private const float Beside = 2.6f, Behind = 3.2f;
        /// <summary>The same behind the tip in a file, for a gate or a bridge that is too narrow for a wedge (m): the first three near enough to each other to break a shield wall together (<see cref="Testudo"/>).</summary>
        private const float InFile = 2f, FileBehind = 3.3f;
        /// <summary>They keep so much further behind somebody who leads, and pass him so far to the side (m): a mount before his stops it.</summary>
        private const float ClearOfLead = 1.5f, RoundLead = 5f;
        /// <summary>How fast they ride until all are in their places (m/s), for so long at most (s), and how near each has to be to his (m).</summary>
        private const float ClosingSpeed = 3.5f, ClosingSeconds = 7f, InPlace = 2f;
        /// <summary>How they gather speed (m/s²), and how much of the slowest mount's; whoever has fallen behind so far is waited for (m).</summary>
        private const float Gathers = 4f, OfTheSlowest = 0.95f, WaitsFor = 4f;
        /// <summary>This near to the enemy they gather speed, in their places or not (m).</summary>
        private const float NoTimeToClose = 30f;
        /// <summary>The charge turns after them no faster than this (degrees per second), and no longer when it is this near (m).</summary>
        private const float Turning = 25f, TurnsUntil = 15f;
        /// <summary>From here on everybody picks his own man (m).</summary>
        private const float HandsOverAt = 10f;
        /// <summary>They are through when they are so far beyond them (m), or after so long (s).</summary>
        private const float Beyond = 8f, ThroughSeconds = 6f;
        /// <summary>They gather so far behind them (m), nearer where there is no room, but no nearer than the second; and for so long at most (s), none of theirs being about (m).</summary>
        private const float RallyAt = 35f, RallyAtLeast = 20f, RallySeconds = 5f, RallyClear = 12f, Gathered = 9f;
        /// <summary>They do not wait for the last if the enemy has come so near to where they gather (m).</summary>
        private const float ComesAfter = 26f;

        private static readonly List<MeleeCombatant> Around = new List<MeleeCombatant>();

        private readonly List<DuelistBrain> _riders = new List<DuelistBrain>();
        private readonly bool _once;
        private readonly float _closesUpAt;
        private bool _file;
        private float _since;

        /// <param name="once">One charge, and then everybody fights for himself.</param>
        /// <param name="closesUpAt">So far before their target (m) they close up: one at the tip, and behind him two by two.</param>
        internal Wedge(IEnumerable<DuelistBrain> riders, bool once, float closesUpAt = 0f)
        {
            (_once, _closesUpAt, _file) = (once, closesUpAt, float.IsPositiveInfinity(closesUpAt));
            _riders.AddRange(riders);
            _riders.Sort((a, b) => b.Self.Weapon.Couchable.CompareTo(a.Self.Weapon.Couchable)); // if they are too many, lances rather than swords
            if (_riders.Count > MostRiders)
            {
                _riders.RemoveRange(MostRiders, _riders.Count - MostRiders);
            }
        }

        public Phase Now { get; private set; }
        /// <summary>Whom they charge.</summary>
        public Squad Target { get; private set; }
        /// <summary>He rides at the tip and goes where he likes; null: they go by themselves.</summary>
        public MeleeCombatant Lead { get; private set; }
        /// <summary>Where the tip is or should be, and which way it goes how fast (m/s).</summary>
        public Vector3 Point { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public float Speed { get; private set; }
        /// <summary>They have gathered and wait to be told whom to charge next.</summary>
        public bool NeedsTarget { get; private set; }
        /// <summary>There are too few of them, no room, or it was the last charge.</summary>
        public bool IsOver { get; private set; }
        /// <summary>How often they have charged.</summary>
        public int Charges { get; private set; }
        public int Riders => _riders.Count;

        // ------------------------------------------------------------------ the places

        /// <summary>Where the so many-eth belongs, seen from the tip.</summary>
        internal static Vector3 Shape(int place)
        {
            int rank = 0, first = 0;
            while (place > first + rank)
            {
                first += ++rank;
            }

            return new Vector3((place - first - rank * 0.5f) * Beside, 0f, -rank * Behind);
        }

        /// <summary>The same for these: in a wedge or in a file.</summary>
        private Vector3 Seat(int place) =>
            !_file ? Shape(place) : place == 0 ? Vector3.zero : new Vector3(place % 2 == 1 ? -0.5f * InFile : 0.5f * InFile, 0f, -(place + 1) / 2 * FileBehind);

        /// <summary>His place; -1: he is not one of them.</summary>
        public int PlaceOf(DuelistBrain man) => _riders.IndexOf(man);

        /// <summary>Behind somebody who leads the tip is his.</summary>
        public Vector3 At(int place) => Lead == null
            ? Point + Quaternion.LookRotation(Facing) * Seat(place)
            : Point + Quaternion.LookRotation(Facing) * (Shape(place + 1) + Vector3.back * ClearOfLead);

        /// <summary>Where he rides to get to his place: he who is before the one who leads goes round him, not across his way.</summary>
        internal Vector3 WayTo(int place, Vector3 from)
        {
            Vector3 there = At(place);
            if (Lead == null)
            {
                return there;
            }

            Quaternion turned = Quaternion.LookRotation(Facing);
            Vector3 local = Quaternion.Inverse(turned) * (from - Point);
            if (local.z < -ClearOfLead || (local.z < Behind && Mathf.Abs(local.x) > RoundLead + 1f && Mathf.Abs(Shape(place + 1).x) > RoundLead))
            {
                return there;
            }

            float side = Mathf.Abs(local.x) > 0.5f ? Mathf.Sign(local.x) : place % 2 == 0 ? -1f : 1f;
            return Point + turned * new Vector3(side * RoundLead, 0f, Mathf.Abs(local.x) < RoundLead - 1f ? local.z : -ClearOfLead - 2f);
        }

        // ------------------------------------------------------------------ as time goes

        /// <summary>They go for these now, from wherever they are.</summary>
        internal void Take(Squad target)
        {
            (Target, NeedsTarget, Lead) = (target, false, null);
            Facing = To(target.Centre).normalized;
            FindPlaces();
            Point = Middle + Facing * (DepthOf(_riders.Count) * 0.5f);
            // A file closes up on the move: reined in, it would hold up those who come after it.
            Speed = Mathf.Min(_file ? Mathf.Max(ClosingSpeed, _riders.Count > 0 ? _riders.Average(r => r.Self.Ride.Motor.Speed) : 0f) : ClosingSpeed, Slowest);
            Go(Phase.Closing);
        }

        internal void Follow(MeleeCombatant lead)
        {
            Lead = lead;
            Go(Phase.Led);
            KeepUp();
            FindPlaces();
        }

        /// <summary>Lances to the front, then who is there already; and in every rank from left to right as they come, so that no two cross.</summary>
        private void FindPlaces()
        {
            Vector3 right = Vector3.Cross(Vector3.up, Facing);
            float Ahead(DuelistBrain man) => Vector3.Dot(man.transform.position, Facing) + (man.Self.Weapon.Couchable ? 1000f : 0f);
            _riders.Sort((a, b) => Ahead(b).CompareTo(Ahead(a)));
            int inFront = Lead != null ? 1 : 0;
            for (int first = 0, wide = inFront + 1; first < _riders.Count; first += wide, wide = _file ? 2 : wide + 1)
            {
                _riders.Sort(first, Mathf.Min(wide, _riders.Count - first), Comparer<DuelistBrain>.Create((a, b) =>
                    Vector3.Dot(a.transform.position, right).CompareTo(Vector3.Dot(b.transform.position, right))));
            }
        }

        private float DepthOf(int riders) => -Seat(riders - 1).z;

        private void Go(Phase phase) => (Now, _since) = (phase, Time.time);

        private Vector3 To(Vector3 there)
        {
            Vector3 to = there - Middle;
            to.y = 0f;
            return to.sqrMagnitude > 1e-4f ? to : Facing;
        }

        private Vector3 Middle
        {
            get
            {
                Vector3 sum = Vector3.zero;
                _riders.ForEach(r => sum += r.transform.position);
                return _riders.Count > 0 ? sum / _riders.Count : Point;
            }
        }

        private float Slowest
        {
            get
            {
                float least = float.PositiveInfinity;
                _riders.ForEach(r => least = Mathf.Min(least, r.Self.Ride.Definition.TopSpeed));
                return least * OfTheSlowest;
            }
        }

        /// <summary>How far they are from their places, on the average (m).</summary>
        private float Astray
        {
            get
            {
                float sum = 0f;
                for (int i = 0; i < _riders.Count; i++)
                {
                    Vector3 off = At(i) - _riders[i].transform.position;
                    off.y = 0f;
                    sum += Mathf.Min(off.magnitude, 3f * WaitsFor);
                }

                return sum / Mathf.Max(1, _riders.Count);
            }
        }

        internal void Tick(float dt)
        {
            _riders.RemoveAll(r => r == null || r.Self.IsDead || r.Self.Ride == null || r.IsOnHisOwn);
            IsOver |= _riders.Count < (Lead != null ? LeastRiders - 1 : LeastRiders);
            if (IsOver || NeedsTarget)
            {
                return;
            }

            switch (Now)
            {
                case Phase.Led:
                    IsOver |= Lead == null || Lead.IsDead || Lead.Ride == null;
                    KeepUp();
                    break;
                case Phase.Closing:
                case Phase.Charge:
                    RideOn(dt);
                    break;
                case Phase.Through when Time.time > _since + ThroughSeconds || AreThrough:
                    Gather();
                    break;
                case Phase.Rally:
                    int there = _riders.FindAll(r => (r.transform.position - Point).sqrMagnitude < Gathered * Gathered).Count;
                    NeedsTarget = there * 2 >= _riders.Count || Time.time > _since + RallySeconds || (Target.Centre - Point).sqrMagnitude < ComesAfter * ComesAfter;
                    break;
            }
        }

        /// <summary>Most of them: one or two may be stuck among those they rode into.</summary>
        private bool AreThrough => _riders.FindAll(r => Vector3.Dot(r.transform.position - Target.Centre, Facing) > Beyond).Count * 10 >= _riders.Count * 7;

        private void KeepUp()
        {
            if (Lead != null && Lead.Ride != null)
            {
                Point = Lead.Ride.transform.position;
                Facing = Vector3.ProjectOnPlane(Lead.Ride.transform.forward, Vector3.up).normalized;
                Speed = Mathf.Max(0f, Lead.Ride.Motor.Speed);
            }
        }

        private void RideOn(float dt)
        {
            if (Target.Standing == 0)
            {
                NeedsTarget = true;
                return;
            }

            Vector3 to = Target.Centre - Point;
            to.y = 0f;
            float left = to.magnitude;
            if (left > TurnsUntil)
            {
                Facing = Vector3.RotateTowards(Facing, to / left, Turning * Mathf.Deg2Rad * dt, 0f);
            }

            if (!_file && left < _closesUpAt)
            {
                _file = true;
                FindPlaces();
            }

            float astray = Astray;
            if (Now == Phase.Closing && (astray < InPlace || Time.time > _since + ClosingSeconds || left < NoTimeToClose))
            {
                Go(Phase.Charge);
                Charges++;
            }

            if (Now == Phase.Charge && astray < WaitsFor)
            {
                Speed = Mathf.MoveTowards(Speed, Slowest, Gathers * dt);
            }

            Vector3 point = Point + Facing * (Speed * dt);
            point.y = Target.Centre.y;
            Point = point;
            if (left < HandsOverAt || IsAnybodyNear(Point, HandsOverAt))
            {
                Charges += Now == Phase.Closing ? 1 : 0;
                Go(Phase.Through);
            }
        }

        /// <summary>On behind them the way they came, as far as there is room.</summary>
        private void Gather()
        {
            Vector3 from = Middle, there = Target.Centre + Facing * RallyAt;
            if (NavGround.Current != null && !NavGround.Current.IsStraight(from, there, true, out Vector3 until))
            {
                there = until;
            }

            if (_once || Vector3.Dot(there - Target.Centre, Facing) < RallyAtLeast || IsAnybodyNear(there, RallyClear))
            {
                IsOver = true;
                return;
            }

            (Point, Speed, Facing) = (there, 0f, -Facing); // looking back at them
            FindPlaces();
            Go(Phase.Rally);
        }

        private bool IsAnybodyNear(Vector3 at, float within)
        {
            if (_riders.Count == 0)
            {
                return false;
            }

            Crowd.Foes(_riders[0].Self, at, within, Around);
            return Around.Count > 0;
        }
    }
}
