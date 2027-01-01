using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>What a squad has been told to do.</summary>
    public enum SquadOrder
    {
        /// <summary>Nothing: it goes for the enemy as it sees fit.</summary>
        None,
        /// <summary>To keep to somebody, whose place it is told again and again.</summary>
        Follow,
        /// <summary>To go to a place and stay there.</summary>
        Hold,
    }

    /// <summary>What a squad has been told about closing up: under its shields, or for riders into a wedge.</summary>
    public enum Forming
    {
        /// <summary>When it helps (<see cref="Battles.Tactics"/>).</summary>
        AsItSees,
        /// <summary>As long as there are enough of them.</summary>
        Close,
        /// <summary>Not at all.</summary>
        Loose,
    }

    /// <summary>
    /// About ten who go together. The squad has one way to go, worked out for all of them; each has a place
    /// in its ranks, beside and behind the point that moves along that way. Who meets an enemy fights him;
    /// afterwards he falls in again.
    /// </summary>
    public sealed class Squad
    {
        /// <summary>The point waits when its men are further from their places than this (m).</summary>
        private const float Patience = 4f;
        private const float FootSpacing = 1.7f, RidingSpacing = 4f;
        /// <summary>Under orders its men go for nobody who is further than this from where it stands or is to stand (m), on foot and in the saddle.</summary>
        private const float FootLeash = 12f, RidingLeash = 25f;
        /// <summary>He whom it follows may move this far before it makes for his new place (m).</summary>
        private const float Slack = 2.5f, SlackInRanks = 0.6f;
        /// <summary>Under their shields the point waits when they are further behind than this (m).</summary>
        private const float PatienceInRanks = 0.7f;
        /// <summary>Under their shields they go sideways or back only so far; for any longer way they turn (m).</summary>
        private const float SideStep = 3f;
        /// <summary>Broken up, they do not close up again sooner than this (s).</summary>
        private const float ClosesUpAgain = 8f;
        /// <summary>Riders who have given up their wedge do not form one again sooner than this (s).</summary>
        private const float WedgeAgain = 5f;
        /// <summary>From one corner of its way to the next it rises by more than this only up a ladder: nothing else is as steep (m).</summary>
        private const float LadderRises = 1.8f;
        /// <summary>How fast those on foot go when they have broken out for a charge (m/s).</summary>
        private const float RushSpeed = 5.5f;

        private readonly List<DuelistBrain> _members = new List<DuelistBrain>();
        private readonly List<Vector3> _way = new List<Vector3>();
        private Vector3 _point;
        /// <summary>Where the point has been, a metre apart, the newest last.</summary>
        private readonly List<Vector3> _trail = new List<Vector3>();
        private float _astray;
        private bool _started;
        private Vector3 _post, _postFacing;
        private float _mayCloseUp;
        private float _rushesUntil;

        public Squad(int side)
        {
            Side = side;
        }

        public int Side { get; }
        public IReadOnlyList<DuelistBrain> Members => _members;
        /// <summary>The first who still stands; null when none does.</summary>
        public DuelistBrain Leader { get; private set; }
        public bool Riding { get; private set; }
        /// <summary>The enemies it goes for.</summary>
        public Squad Target { get; private set; }
        /// <summary>The middle of those who still stand, without the men on towers.</summary>
        public Vector3 Centre { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public int Standing { get; private set; }
        /// <summary>Where one has to go to get at these enemies; null: not now. Unset: to where they are.</summary>
        public Func<Squad, Vector3?> WayTo { get; set; }
        /// <summary>Where it waits while there is nobody it could get at; null: where it is.</summary>
        public Vector3? Waits { get; set; }
        /// <summary>Where its men look while they wait there; null: the way they came.</summary>
        public Vector3? WaitsFacing { get; set; }
        /// <summary>In open ranks no more than so many abreast: over a bridge, or in a narrow place.</summary>
        public int FilesAtMost { get; set; } = 6;
        /// <summary>On horseback it goes there as fast as it can, not at a canter.</summary>
        public bool Gallops { get; set; }
        /// <summary>No horse gets to where it is sent: its riders get off near this place. Null: they stay in the saddle.</summary>
        public Vector3? GetsOff { get; set; }
        /// <summary>It has been set to guard a gate, and does not run off to where others fight as long as that may still hold.</summary>
        public bool GuardsGate { get; set; }
        /// <summary>Says of a place that whoever is there is no business of this squad, unless he comes at them; null: everybody is. Orders go before it.</summary>
        public Func<Vector3, bool> Ignores { get; set; }
        /// <summary>Its riders make for one place together: the squad does not halt because some of them fight, and nobody rides out again for another charge or looks for a way round his own. Behind them he waits his turn.</summary>
        public bool Presses { get; set; }
        /// <summary>Its mounted archers keep to the way they are sent and shoot from it at whoever shows himself, on a wall too: they neither ride at anybody nor circle him.</summary>
        public bool Skirmishes { get; set; }
        /// <summary>It does not halt because some of them have somebody to fight.</summary>
        private bool GoesOn => Presses || Skirmishes;
        /// <summary>A third of them are fighting: the squad halts, and the rest look further round for somebody to fight.</summary>
        public bool Engaged { get; private set; }

        /// <summary>What it has been told to do. Men with a post of their own (<see cref="DuelistBrain.Station"/>) or up on a tower do not mind it.</summary>
        public SquadOrder Order { get; private set; }
        /// <summary>Under no orders its riders have no places in it: between one errand and the next each rides straight on, and does not turn round for a point behind him.</summary>
        public bool EachForHimself { get; set; }
        /// <summary>Behind somebody in the saddle its point stays with him and does not wait for its riders: they rein in when it is behind them, and each would wait for the other.</summary>
        private bool KeepsUp => Riding && Order == SquadOrder.Follow && Shell == null;
        /// <summary>Its archers do not draw their bows.</summary>
        public bool HoldsFire { get; set; }
        /// <summary>Where it has been told to stand: the middle of its front rank.</summary>
        public Vector3 Post => _post;

        /// <summary>Whether it has been told to close up.</summary>
        public Forming Formed { get; set; }
        /// <summary>Under its shields it stands so many abreast, to fill a passage, and turns to nobody; 0: as its number asks for.</summary>
        public int Abreast { get; set; }
        /// <summary>When its shield wall was last broken (s).</summary>
        public float BrokeAt { get; private set; } = float.NegativeInfinity;
        /// <summary>Under its shields it stands for so long at most, and does not close up again for as long (s).</summary>
        public float ClosedAtMost { get; set; } = float.PositiveInfinity;
        /// <summary>So long it has been closed up (s).</summary>
        public float ClosedFor => Shell != null ? Time.time - _closedAt : 0f;
        /// <summary>Holding a place its men go for anybody this near to it (m); null: as near as any squad's.</summary>
        public float? Leash { get; set; }
        /// <summary>Whoever has nobody to fight while it halts does not stand like a post: he shifts about his place and shakes his weapon.</summary>
        public bool Restless { get; set; }
        /// <summary>Arrows come from above: whoever has nobody to fight holds his shield over his head, as he goes and as he waits.</summary>
        public bool UnderShields { get; set; }
        /// <summary>Its point has not moved for a moment: its men are where they are to be, or wait.</summary>
        internal bool Halts => Time.time > _movedAt + 1f;
        private float _movedAt, _closedAt;

        /// <summary>It closes up before a charge without being told, where others wait for the order.</summary>
        public bool KnowsTheCharge { get; set; }
        /// <summary>The shield wall it goes in now; null: in loose ranks.</summary>
        public Testudo Shell { get; private set; }
        /// <summary>The wedge its riders charge in; null: each rides as he sees fit.</summary>
        public Wedge Wedge { get; private set; }
        /// <summary>Under their shields they stand still and turn this way, whatever comes from there; null: they go on.</summary>
        public Vector3? Braces { get; set; }

        /// <summary>Free to go where the squad goes: he stands, on foot and on the ground, and has no post and nothing else to do.</summary>
        internal bool IsFree(DuelistBrain man) => man != null && !man.Self.IsDead && man.Self.Ride == null && !man.Aloft && man.Station == null && !man.HasOwnTask;

        /// <summary>The middle of those who are free to close up; there are none: of all of them.</summary>
        public Vector3 Mustered
        {
            get
            {
                Vector3 sum = Vector3.zero;
                int count = 0;
                foreach (DuelistBrain man in _members)
                {
                    if (IsFree(man))
                    {
                        sum += man.transform.position;
                        count++;
                    }
                }

                return count > 0 ? sum / count : Centre;
            }
        }

        /// <summary>How many shields it could close up behind.</summary>
        public int Shields
        {
            get
            {
                int shields = 0;
                foreach (DuelistBrain man in _members)
                {
                    shields += IsFree(man) && man.Self.ShieldActive ? 1 : 0;
                }

                return shields;
            }
        }

        /// <summary>Closes up behind its shields, where it stands and looking that way.</summary>
        /// <returns>False: it has too few of them, or has just been broken up.</returns>
        public bool CloseUp(Vector3 facing)
        {
            facing = Flat(facing);
            if (Shell != null || Time.time < _mayCloseUp || Shields < Testudo.LeastShields || facing.sqrMagnitude < 1e-4f)
            {
                return Shell != null;
            }

            Facing = facing.normalized;
            _closedAt = Time.time;
            Shell = new Testudo(this, _members.FindAll(IsFree), Mustered, Facing, Abreast);
            _point = Shell.Point;
            _trail.Clear();
            _way.Clear(); // until its next plan
            Braces = null;
            return true;
        }

        /// <summary>Everybody goes and fights for himself again.</summary>
        /// <param name="rush">They run at the enemy.</param>
        public void OpenUp(bool rush = false)
        {
            _rushesUntil = rush ? Time.time + 10f : _rushesUntil;
            if (Shell == null)
            {
                return;
            }

            _mayCloseUp = Time.time + (Shell.IsBroken ? ClosesUpAgain : ClosedFor >= ClosedAtMost ? ClosedAtMost : 1f);
            Shell.Dismiss();
            Shell = null;
            Braces = null;
        }

        /// <summary>How many riders it could form a wedge of.</summary>
        public int Riders => _members.FindAll(Rides).Count;

        private static bool Rides(DuelistBrain man) => man != null && !man.Self.IsDead && man.Self.Ride != null && !man.Self.IsArcher && man.Station == null && !man.IsOnHisOwn;

        /// <summary>Its riders charge these together.</summary>
        /// <param name="once">One charge, and they do not gather again.</param>
        /// <param name="closesUpAt">So far before them (m) they close up behind the tip two by two, to get through a gate; infinite: from the start, on a narrow way.</param>
        /// <returns>False: there are too few of them, or they have just given it up.</returns>
        public bool ChargeInWedge(Squad target, bool once, float closesUpAt = 0f)
        {
            if (Riders < Wedge.LeastRiders || Time.time < _mayCloseUp)
            {
                return false;
            }

            if (Wedge == null || Wedge.Lead != null)
            {
                Wedge = new Wedge(_members.FindAll(Rides), once, closesUpAt);
            }

            Wedge.Take(target);
            return true;
        }

        /// <summary>They ride behind him, he at the tip.</summary>
        public bool RideBehind(MeleeCombatant lead)
        {
            if (Riders < Wedge.LeastRiders - 1)
            {
                return false;
            }

            Wedge = new Wedge(_members.FindAll(Rides), once: false);
            Wedge.Follow(lead);
            return true;
        }

        /// <summary>Each rides for himself again.</summary>
        public void EndWedge()
        {
            if (Wedge != null)
            {
                Wedge = null;
                _mayCloseUp = Time.time + WedgeAgain;
                _way.Clear();
                if (Leader != null)
                {
                    StartFromTheLeader();
                }
            }
        }

        /// <summary>The places of its men are where it is to stand, from the start, also of those who are still on an errand: nobody's place moves as they come in one by one.</summary>
        private bool _comesInOneByOne;
        internal bool ComesInOneByOne => _comesInOneByOne && Order == SquadOrder.Hold;

        /// <summary>Told to stand there, looking that way. Again and again with a new place for a squad that follows somebody.</summary>
        /// <param name="oneByOne">Its men come there each by himself, and not behind its point.</param>
        public void Obey(SquadOrder order, Vector3 place, Vector3 facing, bool oneByOne = false)
        {
            _comesInOneByOne = oneByOne;
            bool isNew = order != Order || order == SquadOrder.Hold;
            _postFacing = facing;
            float slack = Shell != null ? SlackInRanks : Slack;
            if (!isNew && (place - _post).sqrMagnitude < slack * slack)
            {
                return;
            }

            bool follows = order == SquadOrder.Follow && Order != order && Riding;
            Order = order;
            _post = place;
            if (Standing == 0)
            {
                return;
            }

            if ((isNew && Engaged) || follows)
            {
                StartFromTheLeader();
            }

            Target = null;
            FindWay(_post);
        }

        /// <summary>It goes for the enemy again as it sees fit.</summary>
        public void Release()
        {
            Order = SquadOrder.None;
            _comesInOneByOne = false;
            _way.Clear(); // until its next plan
        }

        /// <summary>Under orders, or on guard: this place is no business of its men, unless somebody comes at them from there.</summary>
        internal bool IsOutOfBounds(Vector3 at)
        {
            if (Order == SquadOrder.None)
            {
                return Ignores != null && Ignores(at);
            }

            float leash = Leash ?? (Riding ? RidingLeash : FootLeash);
            return Flat(at - _post).sqrMagnitude > leash * leash && Flat(at - _point).sqrMagnitude > leash * leash;
        }

        /// <summary>Storming a place the point goes no further before the middle of its men than this (m).</summary>
        private const float GoesBefore = 22f;
        /// <summary>Each of them is on an errand of his own.</summary>
        private bool _nobodyFollows;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Takes him in; his rank is the order of joining.</summary>
        public void Add(DuelistBrain man)
        {
            _members.RemoveAll(m => m == null || m.Self.IsDead); // he has the place of one who fell
            _members.Add(man);
            man.Join(this);
        }

        /// <summary>He goes to another squad, which takes him in next.</summary>
        internal void Remove(DuelistBrain man) => _members.Remove(man);

        internal void Count()
        {
            Standing = 0;
            Leader = null;
            int riding = 0, fighting = 0, afoot = 0, alone = 0;
            DuelistBrain aloft = null;
            Vector3 sum = Vector3.zero;
            _astray = 0f;
            foreach (DuelistBrain man in _members)
            {
                if (man == null || man.Self.IsDead)
                {
                    continue;
                }

                Standing++;
                riding += man.Self.Ride != null ? 1 : 0;
                alone += man.IsOnHisOwn ? 1 : 0;
                if (man.Aloft || man.HasOwnTask)
                {
                    aloft ??= man; // the others go on without him
                    continue;
                }

                Leader ??= man;
                afoot++;
                fighting += man.Opponent != null ? 1 : 0;
                sum += man.transform.position;
                // One who is lost does not hold up the rest, nor under orders one who fights: he follows when he is too far behind.
                _astray += Shell != null ? Mathf.Min(man.Astray, 2f) : Order != SquadOrder.None && man.Opponent != null ? 0f : Mathf.Min(man.Astray, (Order == SquadOrder.Follow ? 4f : 2f) * Patience);
            }

            if (Standing == 0)
            {
                if (Shell != null)
                {
                    BrokeAt = Time.time; // the last of them fell at once
                    OpenUp();
                }

                return;
            }

            _nobodyFollows = alone == Standing;
            Leader ??= aloft;
            Centre = afoot > 0 ? sum / afoot : Leader.transform.position;
            _astray /= Mathf.Max(1, afoot);
            Riding = riding * 2 > Standing;
            Engaged = fighting * 3 >= Mathf.Max(1, afoot);
            if (!_started)
            {
                _started = true;
                _point = Centre;
                Facing = Leader.transform.forward;
            }

            if (Shell != null)
            {
                foreach (DuelistBrain man in _members)
                {
                    if (IsFree(man))
                    {
                        Shell.Take(man);
                    }
                }

                Shell.Keep();
                if (Shell.IsBroken)
                {
                    BrokeAt = Time.time;
                    OpenUp();
                }
            }
        }

        /// <summary>Picks whom to go for, and the way there.</summary>
        internal void Plan(IReadOnlyList<Squad> all)
        {
            if (Standing == 0 || Wedge != null || _nobodyFollows)
            {
                return;
            }

            if (Order != SquadOrder.None)
            {
                Target = null;
                FindWay(_post);
                return;
            }

            Squad best = null;
            Vector3 goal = default;
            float least = float.PositiveInfinity;
            foreach (Squad other in all)
            {
                if (other.Side == Side || other.Standing == 0)
                {
                    continue;
                }

                Vector3? there = WayTo == null ? other.Centre : WayTo(other);
                if (there == null)
                {
                    continue;
                }

                float cost = Vector3.Distance(Centre, there.Value) - (other == Target ? 8f : 0f);
                foreach (Squad friend in all)
                {
                    cost += friend != this && friend.Side == Side && friend.Standing > 0 && friend.Target == other ? 15f : 0f;
                }

                if (cost < least)
                {
                    least = cost;
                    best = other;
                    goal = there.Value;
                }
            }

            Target = best;
            if (best == null && Waits != null)
            {
                goal = Waits.Value;
            }
            else if (best == null && !FindSomebody(out goal))
            {
                _way.Clear();
                return;
            }

            // Behind a fight the point waits among its men, and goes on from there.
            if (Engaged && !GoesOn)
            {
                StartFromTheLeader();
            }

            FindWay(goal);
        }

        private void StartFromTheLeader()
        {
            if (Shell != null)
            {
                return; // it stands where it stands
            }

            _point = Leader.transform.position;
            _trail.Clear();
        }

        private void FindWay(Vector3 goal)
        {
            if (_comesInOneByOne && Order == SquadOrder.Hold)
            {
                (_point, Facing) = (goal, _postFacing);
                _way.Clear();
                _trail.Clear();
                return;
            }

            if (!KeepsUp && (_point - Centre).sqrMagnitude > 900f)
            {
                StartFromTheLeader(); // it has lost its men
            }

            if (NavGround.Current == null || !NavGround.Current.TryFindWay(_point, goal, Riding, _way))
            {
                _way.Clear();
                _way.Add(goal);
            }
        }

        /// <summary>An enemy who goes with no squad: the player, when he is the last of his side.</summary>
        private bool FindSomebody(out Vector3 where)
        {
            where = default;
            float least = float.PositiveInfinity;
            foreach (MeleeCombatant one in MeleeCombatant.All)
            {
                float distance = Vector3.Distance(one.transform.position, Centre);
                if (!one.IsDead && Sides.AreEnemies(Leader.Self, one) && distance < least)
                {
                    least = distance;
                    where = one.transform.position;
                }
            }

            return least < float.PositiveInfinity;
        }

        /// <summary>The point goes on along the way, and waits for its men.</summary>
        internal void March(float dt)
        {
            bool ordered = Order != SquadOrder.None;
            if (Shell != null)
            {
                MarchInRanks(dt, ordered);
                return;
            }

            if (Wedge != null)
            {
                Wedge.Tick(dt);
                (_point, Facing) = (Wedge.Point, Wedge.Facing);
                return;
            }

            float patience = (Riding ? 1.5f : 1f) * (Order == SquadOrder.Follow || Gallops ? 2f : 1f) * Patience; // further ahead of them, so that they run
            // Storming a place it waits for nobody, or its foremost would hold up everybody behind them in the gate; it only does not lose them.
            bool waits = Presses ? Flat(_point - Centre).sqrMagnitude > GoesBefore * GoesBefore : _astray > patience && !KeepsUp;
            if (Standing == 0 || _nobodyFollows || (Engaged && !ordered && !GoesOn) || waits)
            {
                _movedAt = Engaged ? _movedAt : Time.time; // it waits for its men, who are to run
                return;
            }

            if (_way.Count == 0)
            {
                if (ordered)
                {
                    float turn = Vector3.SignedAngle(Facing, _postFacing, Vector3.up);
                    Facing = Quaternion.AngleAxis(Mathf.Clamp(turn, -90f * dt, 90f * dt), Vector3.up) * Facing;
                }

                return;
            }

            // Whoever is followed may run or gallop; its men keep up as well as they can, and it waits for them.
            float left = (Order == SquadOrder.Follow ? Riding ? 13f : 6f : Riding ? Gallops ? 11f : 6f : Time.time < _rushesUntil ? RushSpeed : 3.8f) * Morale.Of(Side) * dt;
            float height = _point.y;
            while (left > 0f && _way.Count > 0)
            {
                Vector3 to = _way[0] - _point;
                float distance = to.magnitude;
                _movedAt = distance > 0.5f ? Time.time : _movedAt; // it plans the way to where it stands again and again
                if (to.y > LadderRises && to.y * to.y > Flat(to).sqrMagnitude)
                {
                    // The ground under a ladder would hold it back at the foot, and its men with it. It is up there at once, and they climb after it.
                    (_point, height) = (_way[0], _way[0].y);
                    _way.RemoveAt(0);
                    _trail.Clear(); // nobody has his place below any more
                    continue;
                }

                if (distance <= left)
                {
                    _point = _way[0];
                    _way.RemoveAt(0);
                    left -= distance;
                    continue;
                }

                _point += to * (left / distance);
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f)
                {
                    Facing = Vector3.RotateTowards(Facing, to.normalized, 1.5f * dt, 0f);
                }

                left = 0f;
                // Between two corners the way lies over a bridge or under a brow, not straight: a point below the deck would lead its men under it.
                if (NavGround.Current != null && NavGround.Current.TryPlace(new Vector3(_point.x, height, _point.z), Riding, out Vector3 ground, 1.8f))
                {
                    _point.y = ground.y;
                }
            }

            if (_trail.Count == 0 || (_trail[_trail.Count - 1] - _point).sqrMagnitude > 1f)
            {
                _trail.Add(_point);
                if (_trail.Count > 60)
                {
                    _trail.RemoveAt(0);
                }
            }
        }

        /// <summary>The same under their shields: slowly, and turned the way they go before they go there.</summary>
        private void MarchInRanks(float dt, bool ordered)
        {
            while (_way.Count > 0 && Flat(_way[0] - _point).sqrMagnitude < 0.01f)
            {
                _way.RemoveAt(0);
            }

            Vector3 to = _way.Count > 0 ? Flat(_way[0] - _point) : Vector3.zero;
            bool stays = ordered || (Target == null && Waits != null); // where it waits it does not turn its back to go a step
            bool steps = stays && _way.Count == 1 && to.sqrMagnitude < SideStep * SideStep;
            Vector3 wanted = Braces ?? (_way.Count > 0 && !steps ? to : ordered ? _postFacing : Facing);
            float turn = Vector3.SignedAngle(Facing, wanted, Vector3.up);
            bool waits = Standing == 0 || _astray > PatienceInRanks;
            if (!waits)
            {
                Facing = Quaternion.AngleAxis(Mathf.Clamp(turn, -Testudo.Turning * dt, Testudo.Turning * dt), Vector3.up) * Facing;
                if (Braces == null && _way.Count > 0 && !(Engaged && !ordered) && Mathf.Abs(turn) < 25f)
                {
                    _point = Vector3.MoveTowards(_point, _way[0], Testudo.Pace * dt);
                }
            }

            Shell.MoveTo(_point, Facing, dt);
        }

        private int Files => Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(_members.Count * 2f)), 1, FilesAtMost);
        private float Spacing => Riding ? RidingSpacing : FootSpacing;
        /// <summary>The room it takes up in its ranks, from side to side and from front to back (m).</summary>
        public float Width => Shell != null ? Shell.Width + FootSpacing : Files * Spacing;
        public float Depth => Shell != null ? Shell.Depth + FootSpacing : DepthIn(Files);
        /// <summary>The same in open ranks of so many files (m).</summary>
        public float DepthIn(int files) => Mathf.Ceil(Standing / (float)files) * Spacing;

        /// <summary>How far along the way it came somebody stands here: the number of the nearest place; -1: he is not on it.</summary>
        private int AlongTheTrail(Vector3 at)
        {
            int nearest = -1;
            float least = 2f * 2f;
            for (int i = 0; i < _trail.Count; i++)
            {
                float far = (_trail[i] - at).sqrMagnitude;
                if (far < least)
                {
                    least = far;
                    nearest = i;
                }
            }

            return nearest;
        }

        /// <summary>Where this one belongs now: in ranks behind the point, or where there is no room for them, one behind the other the way it came.</summary>
        internal Vector3 PlaceOf(DuelistBrain man)
        {
            if (EachForHimself && Order == SquadOrder.None && man.Self.Ride != null)
            {
                const float on = 8f;
                return man.transform.position + Flat(man.Self.Ride.transform.forward).normalized * on;
            }

            int inShell = Shell != null ? Shell.PlaceOf(man) : -1;
            if (inShell >= 0)
            {
                return Shell.At(inShell);
            }

            int rank = 0;
            foreach (DuelistBrain other in _members) // the ranks close up
            {
                if (other == man)
                {
                    break;
                }

                rank += other != null && !other.Self.IsDead && (!other.HasOwnTask || (_comesInOneByOne && other.IsOnHisOwn)) ? 1 : 0;
            }

            int files = Files;
            Vector3 right = Vector3.Cross(Vector3.up, Facing);
            Vector3 place = Riding && Formed == Forming.Close ? _point + Quaternion.LookRotation(Facing) * Wedge.Shape(rank) : _point + right * ((rank % files - (files - 1) * 0.5f) * Spacing) - Facing * (rank / files * Spacing);
            if (rank == 0 || NavGround.Current == null || NavGround.Current.IsStraight(_point, place, Riding, out Vector3 until))
            {
                return rank == 0 && files % 2 == 0 ? _point : place;
            }

            if (_trail.Count == 0)
            {
                return until;
            }

            int his = Mathf.Max(0, _trail.Count - 1 - Mathf.RoundToInt(rank * Spacing));
            // He is ahead of it already: back up a stair he would only meet those who come down.
            return AlongTheTrail(man.transform.position) > his + 2 ? _point : _trail[his];
        }
    }
}
