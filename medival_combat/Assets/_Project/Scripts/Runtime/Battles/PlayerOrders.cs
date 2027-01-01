using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// What you tell the squads of your side: Tab goes from one group to the next, 1 has it follow you, 2 hold
    /// the place in your crosshair, 3 go for the enemy as it sees fit, 4 close up into a formation or open it, and 5 has its archers cease or resume
    /// shooting. Men with a task of their own (engines, posts on a wall, ladders) do not mind it. Until you say
    /// anything, and again once you have fallen, every squad does as it sees fit.
    /// </summary>
    [DefaultExecutionOrder(-25)] // before the squads move on
    public sealed class PlayerOrders : MonoBehaviour
    {
        public enum Group
        {
            All,
            Foot,
            Archers,
            Riders,
            /// <summary>The one drawn up behind you; after its last man the nearest there is.</summary>
            Mine,
        }

        public enum Command
        {
            Follow,
            Hold,
            Attack,
            /// <summary>Close up under the shields; again: open up.</summary>
            Form,
            CeaseFire,
        }

        /// <summary>The list stays this long after the last key (s).</summary>
        private const float ShowSeconds = 4f;
        /// <summary>Those who follow are told their places this often (s).</summary>
        private const float FollowEvery = 0.3f;
        /// <summary>The first rank walks this far behind you, and rides (m).</summary>
        private const float Behind = 4f, RidingBehind = 7f;
        /// <summary>He has to go this far for them to come round behind him (m): looking about does not turn them.</summary>
        private const float TurnsAfter = 2f;
        private const float SightMetres = 220f, NothingInSight = 60f;
        private const int Abreast = 3;
        /// <summary>As many files as a squad has where there is room.</summary>
        private const int FilesInTheOpen = 6, FilesInColumn = 2;
        /// <summary>In a column: from one squad to the next, and how closely his way is remembered and how much of it (m).</summary>
        private const float ColumnGap = 2f, TrailStep = 1f, TrailMetres = 400f;
        /// <summary>Whoever falls in waits no further than this behind where he set out (m).</summary>
        private const float FallsInBehind = 8f;
        /// <summary>Where nobody can stand at what he points at, they stand up to this much nearer to him (m).</summary>
        private const float ShortOf = 14f;

        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        private readonly List<Squad> _squads = new List<Squad>();
        private MeleeCombatant _player;
        private PlayerCombatInput _hands;
        private Tactics _tactics;
        private float _touched = float.NegativeInfinity;
        private float _nextFollow, _heldSince = float.PositiveInfinity;
        private readonly List<MeleeCombatant> _closeBy = new List<MeleeCombatant>();
        private Vector3 _heading = Vector3.forward, _was;

        public Group Selected { get; private set; }
        /// <summary>What came of the last order, in words; empty before the first.</summary>
        public string Said { get; private set; } = string.Empty;
        /// <summary>Where the last squads told to hold a place were sent; null after any other order.</summary>
        public Vector3? Marked { get; private set; }
        /// <summary>He is just choosing or has just given an order.</summary>
        public bool IsShown => IsHeard && Time.time < _touched + ShowSeconds;
        /// <summary>Somebody is there to give orders to, and you to give them.</summary>
        public bool IsHeard => enabled && !_player.IsDead && Of(Group.All).Count > 0;
        /// <summary>All of the group's archers have been told not to shoot.</summary>
        public bool HoldsFire
        {
            get
            {
                List<Squad> archers = Of(Selected).FindAll(IsArchers);
                return archers.Count > 0 && archers.TrueForAll(s => s.HoldsFire);
            }
        }

        /// <summary>All of the group who can have been told to close up.</summary>
        public bool AreClosed => AreAllClosed(Of(Selected).FindAll(CanForm));

        /// <summary>There are more squads than one to choose from.</summary>
        public bool HasChoice => _squads.Count > 1;
        public bool HasArchers => _squads.Exists(IsArchers);
        /// <summary>There is nobody in the group but archers, who do not close up.</summary>
        public bool AreAllArchers => Of(Selected).TrueForAll(IsArchers);

        private bool AreAllClosed(List<Squad> squads) => squads.Count > 0 && squads.TrueForAll(s => s.Formed == Forming.Close);
        /// <summary>One that has been told to close up can be told to open up anywhere.</summary>
        private bool CanForm(Squad squad) => !IsArchers(squad) && (squad.Formed == Forming.Close || _tactics.Allows(squad));

        /// <summary>
        /// Those who follow ride or walk two by two, one squad behind the other, the way he has gone: through a street and a
        /// gate. Each stays where it is until it is its turn to fall in.
        /// </summary>
        public bool InColumn
        {
            get => _inColumn;
            set
            {
                if (value == _inColumn)
                {
                    return;
                }

                _inColumn = value;
                _trail.Clear();
                _squads.ForEach(s => s.FilesAtMost = FilesInTheOpen);
            }
        }
        private bool _inColumn;
        /// <summary>The way he has gone since they ride in a column, oldest first.</summary>
        private readonly List<Vector3> _trail = new List<Vector3>();

        public static readonly Group[] Groups = { Group.All, Group.Foot, Group.Archers, Group.Riders, Group.Mine };

        /// <param name="host">Its squads of the player's side, in the order in which they were drawn up.</param>
        /// <param name="his">Only these are his to order about; null: all of his side.</param>
        public void Take(Host host, MeleeCombatant player, Tactics tactics, IEnumerable<Squad> his = null)
        {
            _player = player;
            _hands = player.GetComponent<PlayerCombatInput>();
            _tactics = tactics;
            _squads.AddRange(his ?? host.Squads.Where(s => s.Side == player.Side));
            Selected = HasChoice ? Group.All : Group.Mine;
            _was = player.transform.position;
            _heading = Flat(player.transform.forward).normalized;
            enabled = false;
        }

        // ------------------------------------------------------------------ who

        private static bool IsArchers(Squad squad)
        {
            int standing = 0, bows = 0;
            foreach (DuelistBrain man in squad.Members)
            {
                bool stands = man != null && !man.Self.IsDead;
                standing += stands ? 1 : 0;
                bows += stands && man.Self.IsArcher ? 1 : 0;
            }

            return bows * 2 > standing;
        }

        /// <summary>The squads of this group that still have anybody.</summary>
        public List<Squad> Of(Group group)
        {
            List<Squad> standing = _squads.FindAll(s => s.Standing > 0);
            return group switch
            {
                Group.Riders => standing.FindAll(s => s.Riding && !IsArchers(s)),
                Group.Archers => standing.FindAll(IsArchers),
                Group.Foot => standing.FindAll(s => !s.Riding && !IsArchers(s)),
                Group.Mine when _squads.Count > 0 && _squads[0].Standing == 0 =>
                    standing.OrderBy(s => (s.Centre - _player.transform.position).sqrMagnitude).Take(1).ToList(),
                Group.Mine => _squads.GetRange(0, Mathf.Min(1, _squads.Count)),
                _ => standing,
            };
        }

        /// <summary>How many of the group do as they are told, and how many have something else to do.</summary>
        public (int free, int busy) Count(Group group)
        {
            int free = 0, busy = 0;
            foreach (Squad squad in Of(group))
            {
                foreach (DuelistBrain man in squad.Members)
                {
                    if (man != null && !man.Self.IsDead)
                    {
                        bool own = (man.Station != null && !man.Station.WithHisSquad) || man.Self.OnLadder != null;
                        free += own ? 0 : 1;
                        busy += own ? 1 : 0;
                    }
                }
            }

            return (free, busy);
        }

        public static string Name(Group group) => group switch
        {
            Group.Foot => "步兵",
            Group.Archers => "弓手",
            Group.Riders => "騎兵",
            Group.Mine => "我這一隊",
            _ => "全軍",
        };

        // ------------------------------------------------------------------ what

        /// <summary>The next group in which somebody still stands.</summary>
        public void Next()
        {
            if (!HasChoice)
            {
                return;
            }

            _touched = Time.time;
            Said = string.Empty;
            for (int i = 0; i < Groups.Length; i++)
            {
                Selected = Groups[((int)Selected + 1) % Groups.Length];
                if (Of(Selected).Count > 0)
                {
                    return;
                }
            }
        }

        /// <summary>Tells the selected group.</summary>
        /// <returns>False: nobody could do it; <see cref="Said"/> tells why.</returns>
        public bool Give(Command command)
        {
            _touched = Time.time;
            Marked = null;
            List<Squad> squads = Of(Selected);
            if (squads.Count == 0)
            {
                Said = Name(Selected) + "沒有人了";
                return false;
            }

            switch (command)
            {
                case Command.Follow:
                    // Behind him as he stands now, whatever way he came.
                    _heading = Flat(_player.transform.forward).normalized;
                    _was = _player.transform.position;
                    Follow(squads);
                    Said = Name(Selected) + "跟著你";
                    return true;

                case Command.Hold:
                    if (!Hold(squads))
                    {
                        Said = "那裡走不到";
                        return false;
                    }

                    Said = Name(Selected) + "守在那裡";
                    return true;

                case Command.CeaseFire:
                    squads = squads.FindAll(IsArchers);
                    if (squads.Count == 0)
                    {
                        Said = Name(Selected) + "裡沒有弓手";
                        return false;
                    }

                    bool cease = !squads.TrueForAll(s => s.HoldsFire);
                    squads.ForEach(s => s.HoldsFire = cease);
                    Said = cease ? "弓手停火" : "弓手放箭";
                    return true;

                case Command.Form:
                    return Form(squads);

                default:
                    squads.ForEach(s =>
                    {
                        s.Formed = Forming.AsItSees;
                        s.GuardsGate = false; // told to attack they do not wait for the gate
                        s.Release();
                    });
                    Said = Name(Selected) + "進攻";
                    return true;
            }
        }

        private bool Form(List<Squad> squads)
        {
            squads = squads.FindAll(s => !IsArchers(s));
            if (squads.Count == 0)
            {
                Said = "弓手不結陣";
                return false;
            }

            squads = squads.FindAll(CanForm);
            if (squads.Count == 0)
            {
                Said = "這裡太窄，結不了陣";
                return false;
            }

            if (AreAllClosed(squads.FindAll(s => Tactics.Missing(s) <= 0 || s.Formed == Forming.Close)))
            {
                squads.ForEach(s => s.Formed = Forming.Loose);
                Said = Name(Selected) + "散開";
                return true;
            }

            List<Squad> enough = squads.FindAll(s => Tactics.Missing(s) <= 0);
            if (enough.Count == 0)
            {
                Squad nearly = squads.OrderBy(Tactics.Missing).First();
                Said = $"還差 {Tactics.Missing(nearly)} {(nearly.Riding ? "騎" : "面盾")}，結不了陣";
                return false;
            }

            enough.ForEach(s => s.Formed = Forming.Close);
            Said = enough.Count == squads.Count ? Name(Selected) + "結陣" : $"{enough.Count} 隊結陣，其他隊人不夠";
            return true;
        }

        /// <summary>Everybody does as he sees fit again.</summary>
        public void Dismiss()
        {
            foreach (Squad squad in _squads)
            {
                squad.HoldsFire = false;
                squad.Formed = Forming.AsItSees;
                squad.Release();
            }

            enabled = false;
        }

        /// <summary>Those who follow already, and these with them: each its place behind him.</summary>
        private void Follow(List<Squad> more = null)
        {
            _nextFollow = Time.time + FollowEvery;
            List<Squad> squads = Of(Group.All).FindAll(s => s.Order == SquadOrder.Follow || (more != null && more.Contains(s)));
            if (_inColumn)
            {
                FollowInColumn(squads);
                return;
            }

            Vector3 at = _player.transform.position;
            foreach ((Squad squad, float aside, float back) in Rows(squads))
            {
                float gap = squad.Riding || _player.Ride != null ? RidingBehind : Behind;
                if (squad.Shell != null && _player.Ride == null && Mathf.Approximately(back, 0f) && Mathf.Abs(aside) < 1f)
                {
                    gap = 0f; // they close up round him: he is in the middle of their front rank
                }

                if (Reach(at, Beside(at, _heading, aside, back + gap), squad.Riding, out Vector3 place))
                {
                    squad.Obey(SquadOrder.Follow, place, _heading);
                }
            }
        }

        /// <summary>One squad after the other on the way he has gone. Whoever is not on his way yet stands by until the one before him has gone past.</summary>
        private void FollowInColumn(List<Squad> squads)
        {
            Remember();
            float gone = (_trail.Count - 1) * TrailStep, back = _player.Ride != null ? RidingBehind : Behind;
            foreach (Squad squad in squads.OrderBy(s => s.Riding ? 2 : IsArchers(s) ? 1 : 0))
            {
                float his = back;
                back += squad.DepthIn(FilesInColumn) + ColumnGap;
                if (squad.FilesAtMost > FilesInColumn && gone < his - Flat(squad.Centre - _trail[0]).magnitude)
                {
                    if (squad.Order != SquadOrder.Follow)
                    {
                        squad.Obey(SquadOrder.Follow, squad.Order == SquadOrder.Hold ? squad.Post : squad.Centre, squad.Facing); // he stands by
                    }

                    continue;
                }

                squad.FilesAtMost = FilesInColumn;
                (Vector3 place, Vector3 way) = OnTheTrail(his);
                if (NavGround.Current == null || NavGround.Current.TryPlace(place, squad.Riding, out place))
                {
                    squad.Obey(SquadOrder.Follow, place, way);
                }
            }
        }

        private void Remember()
        {
            Vector3 at = _player.transform.position;
            if (_trail.Count == 0)
            {
                _trail.Add(at);
            }

            for (Vector3 on = at - _trail[^1]; Flat(on).magnitude >= TrailStep; on = at - _trail[^1])
            {
                _trail.Add(_trail[^1] + on * (TrailStep / Flat(on).magnitude));
            }

            if (_trail.Count > TrailMetres / TrailStep)
            {
                _trail.RemoveRange(0, _trail.Count - Mathf.RoundToInt(TrailMetres / TrailStep));
            }
        }

        /// <summary>So far behind him on the way he has gone, and the way on from there. Before its beginning: a little behind that, in line with it.</summary>
        private (Vector3 at, Vector3 way) OnTheTrail(float back)
        {
            int last = _trail.Count - 1, at = last - Mathf.RoundToInt(back / TrailStep), from = Mathf.Clamp(at, 0, last), to = Mathf.Min(from + 3, last);
            Vector3 way = to > from ? Flat(_trail[to] - _trail[from]).normalized : _heading;
            return (_trail[from] - way * (at < 0 ? Mathf.Min(-at * TrailStep, FallsInBehind) : 0f), way);
        }

        private bool Hold(List<Squad> squads)
        {
            Transform eye = _player.ViewAnchor != null ? _player.ViewAnchor : _player.transform;
            Vector3 facing = Flat(eye.forward);
            facing = facing.sqrMagnitude > 1e-4f ? facing.normalized : _player.transform.forward;
            Vector3 aimed = InSight(eye);
            bool any = false;
            foreach ((Squad squad, float aside, float back) in Rows(squads))
            {
                if (!Before(aimed, facing, squad, out Vector3 middle) || !Reach(middle, Beside(middle, facing, aside, back), squad.Riding, out Vector3 place))
                {
                    continue;
                }

                squad.Obey(SquadOrder.Hold, place, facing);
                Marked ??= middle;
                any = true;
            }

            return any;
        }

        /// <summary>Where this squad can walk to there: of a house or a wall, the ground on his side of it.</summary>
        private static bool Before(Vector3 aimed, Vector3 facing, Squad squad, out Vector3 place)
        {
            place = aimed;
            for (float nearer = 0f; nearer <= ShortOf && NavGround.Current != null; nearer += 2f)
            {
                Vector3 at = aimed - facing * nearer;
                if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    at = ground.point; // at the foot of the wall he points at
                }

                if (NavGround.Current.TryPlace(at, squad.Riding, out place, 3f) && NavGround.Current.IsReachable(squad.Centre, place, squad.Riding))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>What his crosshair is on: the ground or a wall, not a man. Nothing: some way off.</summary>
        private static Vector3 InSight(Transform eye)
        {
            int count = Physics.RaycastNonAlloc(eye.position, eye.forward, Hits, SightMetres, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float least = float.PositiveInfinity;
            Vector3 at = default;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance < least && MeleeCombatant.IsEnvironment(Hits[i].collider))
                {
                    least = Hits[i].distance;
                    at = Hits[i].point;
                }
            }

            return least < float.PositiveInfinity ? at : BattleGround.Above(eye.position + Flat(eye.forward).normalized * NothingInSight);
        }

        /// <summary>The place there, or as near to it as one gets going straight from <paramref name="from"/>: not behind the next house.</summary>
        private static bool Reach(Vector3 from, Vector3 wanted, bool riding, out Vector3 place)
        {
            place = wanted;
            if (NavGround.Current == null)
            {
                return true;
            }

            if (!NavGround.Current.IsStraight(from, wanted, riding, out Vector3 until))
            {
                wanted = until;
            }

            return NavGround.Current.TryPlace(wanted, riding, out place);
        }

        /// <summary>Side by side, those on foot before the archers and the riders last, a few to a row.</summary>
        private static List<(Squad squad, float aside, float back)> Rows(List<Squad> squads)
        {
            var places = new List<(Squad, float, float)>();
            float back = 0f;
            foreach (IGrouping<int, Squad> kind in squads.GroupBy(s => s.Riding ? 2 : IsArchers(s) ? 1 : 0).OrderBy(g => g.Key))
            {
                List<Squad> all = kind.ToList();
                for (int first = 0; first < all.Count; first += Abreast)
                {
                    List<Squad> row = all.GetRange(first, Mathf.Min(Abreast, all.Count - first));
                    float apart = row.Max(s => s.Width) + 2f;
                    for (int i = 0; i < row.Count; i++)
                    {
                        places.Add((row[i], (i - (row.Count - 1) * 0.5f) * apart, back));
                    }

                    back += row.Max(s => s.Depth) + 2f;
                }
            }

            return places;
        }

        private static Vector3 Beside(Vector3 at, Vector3 facing, float aside, float back) =>
            at + Vector3.Cross(Vector3.up, facing) * aside - facing * back;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Turning round he meets those who ride behind him, and they stand so close that none of them can get out of his way: when they hold up his horse it goes by them.</summary>
        private void RideThroughThem()
        {
            const float holdsUp = 0.4f, near = 5f, slow = 1f;
            Mounts.Mount ride = _player != null ? _player.Ride : null;
            bool held = ride != null && ride.Motor.WantsOn && ride.Motor.Speed < slow && ride.Motor.HeldBy != null
                && ride.Motor.HeldBy.GetComponentInParent<Mounts.Mount>() is { Rider: not null } other && Sides.AreFriends(_player, other.Rider.Fighter);
            _heldSince = held ? Mathf.Min(_heldSince, Time.time) : float.PositiveInfinity;
            if (Time.time < _heldSince + holdsUp)
            {
                return;
            }

            Crowd.Near(ride.transform.position, near, _closeBy);
            foreach (MeleeCombatant one in _closeBy)
            {
                if (one != _player && one.Ride != null && Sides.AreFriends(_player, one))
                {
                    ride.GoBy(one.Ride.Health);
                }
            }
        }

        // ------------------------------------------------------------------ keys

        private void Update()
        {
            TurnWithHim();
            StandAmongThem();
            RideThroughThem();
            if (Time.time >= _nextFollow)
            {
                Follow();
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || GamePause.IsPaused || !MenuInput.Free || !IsHeard)
            {
                return;
            }

            if (keyboard.tabKey.wasPressedThisFrame)
            {
                Next();
            }
            else if (keyboard.digit1Key.wasPressedThisFrame)
            {
                Give(Command.Follow);
            }
            else if (keyboard.digit2Key.wasPressedThisFrame)
            {
                Give(Command.Hold);
            }
            else if (keyboard.digit3Key.wasPressedThisFrame)
            {
                Give(Command.Attack);
            }
            else if (keyboard.digit4Key.wasPressedThisFrame)
            {
                Give(Command.Form);
            }
            else if (keyboard.digit5Key.wasPressedThisFrame)
            {
                Give(Command.CeaseFire);
            }
        }

        /// <summary>Of a testudo he walks into he is one, and in the middle of it he holds his shield over his head like the others.</summary>
        private void StandAmongThem()
        {
            bool under = false;
            foreach (Squad squad in _squads)
            {
                if (squad.Shell != null)
                {
                    squad.Shell.Guest = _player;
                    under |= squad.Shell.Shelters(_player);
                }
            }

            _hands.ShieldGoesOverhead = under;
        }

        private void OnDisable()
        {
            if (_hands != null)
            {
                _hands.ShieldGoesOverhead = false;
            }
        }

        /// <summary>They stay behind him the way he goes, not the way he looks; backing off or to the side turns nobody.</summary>
        private void TurnWithHim()
        {
            Vector3 went = Flat(_player.transform.position - _was);
            if (went.sqrMagnitude < TurnsAfter * TurnsAfter)
            {
                return;
            }

            _was = _player.transform.position;
            Vector3 looks = Flat(_player.Ride != null ? _player.Ride.transform.forward : _player.transform.forward);
            if (Vector3.Angle(went, looks) < 60f)
            {
                _heading = Vector3.Slerp(_heading, went.normalized, 0.6f);
                _heading = Flat(_heading).sqrMagnitude > 0.01f ? Flat(_heading).normalized : went.normalized;
            }
        }
    }
}
