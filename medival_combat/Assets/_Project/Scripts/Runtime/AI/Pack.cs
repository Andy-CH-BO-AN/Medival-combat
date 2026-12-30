using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// About ten who run through a city behind one of them. Only he looks out for the next enemy and for the way to
    /// him; the others run where he has run, and nobody waits for anybody. As soon as he is at somebody, one of them is
    /// struck, or one of them has an enemy close by, all of them fight, each whoever is nearest to him. Whoever has done
    /// with his own helps those who have not, he who leads as well, and only when nobody fights any more does he
    /// run on.
    /// </summary>
    public sealed class Pack
    {
        /// <summary>So many run behind one.</summary>
        public const int MostFollowers = 12;
        /// <summary>Somebody this near to one of them, whom he gets at, and all of them fight (m).</summary>
        public const float Meets = 6f;
        /// <summary>Fighting they mind whoever is this near (m).</summary>
        public const float FightsWithin = 15f;
        /// <summary>He who has struck or been struck so lately (s) still fights, though the other is a few steps off; after nobody has for so long (s) all of them have done.</summary>
        private const float StruckLately = 5f, Done = 1f;
        /// <summary>One who is this far from the next of them is not waited for (m).</summary>
        private const float Apart = 30f;

        /// <summary>He leaves a mark every so far (m), and so many are kept.</summary>
        private const float Mark = 1f;
        private const int Marks = 60;
        /// <summary>The first run so far behind him, and each row so far behind the last (m); so many abreast, so far beside each other (m).</summary>
        private const float Behind = 2.5f, RowsApart = 1.7f, Beside = 1.4f;
        private const int Files = 3;
        /// <summary>Each makes for the mark so many ahead of the one he has got to. He has got to one so near to it, and on a side where there is no room so near to its line (m).</summary>
        private const int LooksAhead = 3;
        private const float GotTo = 2.4f, OnItsLine = 0.9f;
        /// <summary>For so long he has got no further along it: is there not a later one he sees from where he is? (s)</summary>
        private const float LagsFor = 1f;
        /// <summary>Further than this from where he should be on the trail he looks for it anew (m), so far about him (m) and no more often than this (s).</summary>
        private const float OffTheTrail = 5f, FindsItWithin = 15f, LooksForItEvery = 0.5f;
        private const float OneFloor = 1.8f;
        /// <summary>Every so often it is seen how far he who leads has got (s): not even so far (m), and another goes first.</summary>
        private const float StuckFor = 2f, GotOn = 1.2f;

        private struct Step
        {
            public Vector3 At, Right;
            /// <summary>So far he had run when he left it (m): when a frame takes long there is more than a step between two of them.</summary>
            public float Along;
            /// <summary>From the mark before it one can also run beside the leader, to his right and to his left. If not both, nobody cuts a corner, and with room on neither side all run one behind the other.</summary>
            public bool RightIsFree, LeftIsFree;
            public bool IsOpen => RightIsFree && LeftIsFree;
        }

        /// <summary>He who leads is the first.</summary>
        private readonly List<DuelistBrain> _men = new List<DuelistBrain>();
        private readonly List<Step> _trail = new List<Step>();
        private int _gone; // marks that have been taken away at the far end
        private float _run; // how far he who leads has run, up to the last mark (m)
        private Vector3 _ledFrom, _last;
        private float _gotOnAt, _foughtAt, _nextCount;

        public Pack(DuelistBrain leader)
        {
            Take(leader);
            (_last, _ledFrom, _gotOnAt) = (leader.transform.position, leader.transform.position, Time.time);
            LeaveMark(leader.transform.position);
        }

        /// <summary>Whom the others run after; null: nobody is left.</summary>
        public DuelistBrain Leader => _men.Count > 0 ? _men[0] : null;
        public IReadOnlyList<DuelistBrain> Men => _men;
        /// <summary>All of them fight, and nobody runs on.</summary>
        public bool Fights { get; private set; }

        // ------------------------------------------------------------------ who belongs to it

        private void Take(DuelistBrain man)
        {
            man.Pack?.Leave(man);
            _men.Add(man);
            man.Pack = this;
            man.OnTrail = -1;
        }

        /// <summary>Takes him in behind the others, if there is room and he gets on to the trail from where he stands.</summary>
        public bool TryTake(DuelistBrain man)
        {
            if (_men.Count == 0 || _men.Count > MostFollowers || man.Pack == this || Time.time < man.GoesAloneUntil || man.Self.HasBow != Leader.Self.HasBow || !TryFind(man.transform.position, out int mark))
            {
                return false;
            }

            Take(man);
            man.OnTrail = mark;
            return true;
        }

        public void Leave(DuelistBrain man)
        {
            bool led = Leader == man;
            if (!_men.Remove(man))
            {
                return;
            }

            if (man.Pack == this)
            {
                man.Pack = null;
            }

            if (led && _men.Count > 0)
            {
                Follow(Nearest(man.transform.position, null), man);
            }
        }

        /// <summary>This one goes first from now on, to where the other was going and by the way he knew.</summary>
        private void Follow(DuelistBrain next, DuelistBrain before)
        {
            Vector3 at = next.transform.position;
            // What the other has left behind him since leads to where he fell or stuck.
            int kept = TryFind(at, out int mark) ? mark - _gone + 1 : 0;
            _trail.RemoveRange(kept, _trail.Count - kept);

            _men.Remove(next);
            _men.Insert(0, next);
            next.TakeOver(before);
            (_last, _ledFrom, _gotOnAt) = (at, at, Time.time);
        }

        private DuelistBrain Nearest(Vector3 to, DuelistBrain but)
        {
            DuelistBrain nearest = null;
            float least = float.PositiveInfinity;
            foreach (DuelistBrain man in _men)
            {
                float far = man == but ? float.PositiveInfinity : (man.transform.position - to).sqrMagnitude;
                (least, nearest) = far < least ? (far, man) : (least, nearest);
            }

            return nearest;
        }

        // ------------------------------------------------------------------ every frame

        /// <summary>Whoever leads or keeps count of them calls it once a frame.</summary>
        /// <returns>False: nobody is left.</returns>
        public bool Tick()
        {
            for (int i = _men.Count - 1; i >= 0; i--)
            {
                DuelistBrain man = _men[i];
                if (man == null)
                {
                    _men.RemoveAt(i);
                }
                else if (!man.RunsInPack)
                {
                    Leave(man);
                }
            }

            if (_men.Count == 0)
            {
                return false;
            }

            Vector3 at = Leader.transform.position;
            if (Leader.Self.OnLadder != null)
            {
                CutTheTrail(at); // up or down a ladder each has to get by himself
            }
            else if (Flat(at - _last).sqrMagnitude > Mark * Mark || Mathf.Abs(at.y - _last.y) > Mark)
            {
                LeaveMark(at);
            }

            if (Fights)
            {
                _gotOnAt = Time.time;
                if (Time.time >= _nextCount)
                {
                    _nextCount = Time.time + 0.25f;
                    _foughtAt = DoesAnybodyFight() ? Time.time : _foughtAt;
                    if (Time.time > _foughtAt + Done)
                    {
                        RunOn();
                    }
                }

                return true;
            }

            if (Leader.IsAtHim(Meets))
            {
                Fight();
            }
            else if (!Leader.WantsOn)
            {
                (_ledFrom, _gotOnAt) = (at, Time.time);
            }
            else if (Time.time > _gotOnAt + StuckFor)
            {
                // Not the moment he has moved a little: held up he steps from side to side.
                bool isStuck = (at - _ledFrom).sqrMagnitude < GotOn * GotOn && _men.Count > 1;
                (_ledFrom, _gotOnAt) = (at, Time.time);
                if (isStuck)
                {
                    LetAnotherLead();
                }
            }

            return true;
        }

        /// <summary>The foremost of the others.</summary>
        private void LetAnotherLead()
        {
            DuelistBrain before = Leader, next = null;
            foreach (DuelistBrain man in _men)
            {
                if (man != before && (next == null || man.OnTrail > next.OnTrail))
                {
                    next = man;
                }
            }

            Follow(next, before);
            before.OnTrail = -1;
        }

        // ------------------------------------------------------------------ all fight, or nobody does

        /// <summary>Somebody has met an enemy: all of them turn to at once.</summary>
        public void Fight()
        {
            _foughtAt = Time.time;
            if (Fights)
            {
                return;
            }

            Fights = true;
            foreach (DuelistBrain man in _men)
            {
                man.TurnsTo();
            }
        }

        private void RunOn()
        {
            Fights = false;
            for (int i = _men.Count - 1; i >= 0; i--)
            {
                if (_men.Count > 1 && StillFights(_men[i]))
                {
                    Leave(_men[i]); // far from everybody: he is not called away from it, and nobody waits for him
                }
            }

            (_ledFrom, _gotOnAt) = (Leader.transform.position, Time.time);
            foreach (DuelistBrain man in _men)
            {
                man.LetsGo();
                man.OnTrail = -1;
            }
        }

        private bool DoesAnybodyFight()
        {
            foreach (DuelistBrain man in _men)
            {
                if (StillFights(man) && (_men.Count == 1 || (Nearest(man.transform.position, man).transform.position - man.transform.position).sqrMagnitude < Apart * Apart))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>He has somebody close by whom he gets at, or a few steps off one with whom he has only just exchanged blows. An arrow is not a fight.</summary>
        private static bool StillFights(DuelistBrain man) => man.IsAtHim(Meets) || (man.IsAtHim(FightsWithin) && Time.time < man.StruckAt + StruckLately);

        /// <summary>The nearest of the others who has not done with his own yet; null: all have.</summary>
        internal DuelistBrain WhoNeedsHelp(DuelistBrain man)
        {
            DuelistBrain nearest = null;
            float least = Apart * Apart;
            foreach (DuelistBrain other in _men)
            {
                float far = (other.transform.position - man.transform.position).sqrMagnitude;
                if (other != man && far < least && StillFights(other))
                {
                    (least, nearest) = (far, other);
                }
            }

            return nearest;
        }

        // ------------------------------------------------------------------ the trail

        private void CutTheTrail(Vector3 at)
        {
            _gone += _trail.Count;
            _trail.Clear();
            _last = at;
        }

        /// <summary>He looks once how much room there is, for all who come after him.</summary>
        private void LeaveMark(Vector3 at)
        {
            Vector3 way = Flat(at - _last);
            _run += way.magnitude;
            Vector3 right = Vector3.Cross(Vector3.up, way.sqrMagnitude > 1e-4f ? way.normalized : Flat(Leader.transform.forward).normalized);
            _trail.Add(new Step { At = at, Right = right, Along = _run, RightIsFree = IsFree(_last, at, right * Beside), LeftIsFree = IsFree(_last, at, right * -Beside) });
            _last = at;
            if (_trail.Count > Marks)
            {
                _trail.RemoveAt(0);
                _gone++;
            }
        }

        private static bool IsFree(Vector3 from, Vector3 to, Vector3 beside)
        {
            NavGround ground = NavGround.Current;
            return ground == null || (ground.IsStraight(to, to + beside, false, out _) && ground.IsStraight(from + beside, to + beside, false, out _));
        }

        /// <summary>The last mark he can walk to straight from here.</summary>
        private bool TryFind(Vector3 from, out int mark)
        {
            const int apart = 4; // it is enough to try every so many of them
            for (int i = _trail.Count - 1; i >= 0; i -= apart)
            {
                Vector3 to = _trail[i].At;
                if (Flat(to - from).sqrMagnitude < FindsItWithin * FindsItWithin && Mathf.Abs(to.y - from.y) < OneFloor * 2f
                    && (NavGround.Current == null || NavGround.Current.IsStraight(from, to, false, out _)))
                {
                    mark = i + _gone;
                    return true;
                }
            }

            mark = -1;
            return false;
        }

        /// <summary>Where he runs next to stay behind the one who leads.</summary>
        /// <returns>False: he has lost the trail.</returns>
        internal bool TryLead(DuelistBrain man, out Vector3 next)
        {
            Vector3 at = next = man.transform.position;
            int mark = man.OnTrail;
            if (mark >= _gone + _trail.Count)
            {
                mark = _gone + _trail.Count - 1;
            }

            bool isOff = mark < _gone || Flat(_trail[mark - _gone].At - at).sqrMagnitude > OffTheTrail * OffTheTrail || Mathf.Abs(_trail[mark - _gone].At.y - at.y) > OneFloor * 1.5f;
            if (isOff && Time.time < man.LooksForTrailAt)
            {
                return false;
            }

            if (isOff || Time.time > man.GotOnAt + LagsFor)
            {
                (man.LooksForTrailAt, man.GotOnAt) = (Time.time + LooksForItEvery, Time.time);
                if (!TryFind(at, out int found))
                {
                    man.OnTrail = -1;
                    return false;
                }

                // Held up by others he goes on for the next one, unless a later one is as good; with a wall before it he goes back to one he gets at.
                bool isBlocked = isOff || (NavGround.Current != null && mark + 1 < _gone + _trail.Count && !NavGround.Current.IsStraight(at, _trail[mark + 1 - _gone].At, false, out _));
                mark = isBlocked ? found : Mathf.Max(mark, found);
            }

            int place = Mathf.Max(0, _men.IndexOf(man) - 1);
            float upTo = _run + Flat(Leader.transform.position - _last).magnitude - Behind - place / Files * RowsApart;
            int his = _gone + _trail.Count - 1;
            while (his >= _gone && _trail[his - _gone].Along > upTo)
            {
                his--;
            }

            int to = mark;
            for (int i = mark + 1; i <= Mathf.Min(his, mark + LooksAhead); i++)
            {
                Step one = _trail[i - _gone];
                mark = HasGotTo(one, at) ? i : mark; // also past one he has not come by, where the trail turns back
                if (!one.IsOpen && mark < i)
                {
                    to = to > mark ? to : i;
                    break; // past a narrow place only when he is in it
                }

                to = i;
            }

            man.GotOnAt = mark != man.OnTrail || mark >= his ? Time.time : man.GotOnAt;
            man.OnTrail = mark;
            if (mark >= his)
            {
                return true; // he is where he belongs, or ahead of it: he stays until the others have gone on
            }

            Step step = _trail[to - _gone];
            float side = place % Files == 1 ? 1f : place % Files == 2 ? -1f : 0f;
            bool isFree = side > 0f ? step.RightIsFree : step.LeftIsFree, isOtherFree = side > 0f ? step.LeftIsFree : step.RightIsFree;
            next = step.At + step.Right * (isFree ? side * Beside : isOtherFree ? -side * Beside : 0f);
            return true;
        }

        private static bool HasGotTo(in Step mark, Vector3 at)
        {
            Vector3 off = Flat(at - mark.At);
            float beside = Vector3.Dot(off, mark.Right);
            bool isInside = mark.IsOpen || (beside > 0f ? mark.RightIsFree : mark.LeftIsFree) || off.sqrMagnitude < OnItsLine * OnItsLine;
            return isInside && off.sqrMagnitude < GotTo * GotTo && Mathf.Abs(mark.At.y - at.y) < OneFloor;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
