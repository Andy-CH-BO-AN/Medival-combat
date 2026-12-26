using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// A squad that has closed up behind and under its shields. The front rank holds them before it, the men at
    /// either end turn outwards and walk sideways, everybody else has his over his head. It goes at a slow walk
    /// and turns slowly. Who falls is replaced from behind; two gaps one soon after the other break it. Its back
    /// is open.
    ///
    /// It knows the places and who has which; where the whole of it goes is the squad's affair
    /// (<see cref="Squad.March"/>), and how a man stands in it his own (DuelistBrain.Ranks.cs).
    /// </summary>
    public sealed class Testudo
    {
        /// <summary>With fewer shields than this nobody closes up, and with fewer than that they give it up.</summary>
        public const int LeastShields = 6, FewestShields = 4;
        /// <summary>It walks this fast (m/s), and turns so fast (degrees per second).</summary>
        public const float Pace = 1.6f, Turning = 30f;
        /// <summary>From one man to the one beside him, and to the one behind him (m).</summary>
        private const float Beside = 0.65f, Behind = 0.75f;
        /// <summary>A place is taken from behind this long after its man is gone (s).</summary>
        private const float ClosesUp = 0.5f;
        /// <summary>So many gaps in the front or the sides within so long (s) break it.</summary>
        private const int TooManyGaps = 2;
        private const float GapsWithin = 4f;
        /// <summary>One of theirs who is with no squad takes a place if he comes this near to it, and has left it from here on (m).</summary>
        private const float ComesIn = 0.35f, HasLeft = 0.9f;
        /// <summary>He stands nearer to another place for so long before he changes to it (s).</summary>
        private const float Changes = 0.3f;

        /// <summary>
        /// Three riders this near to each other (m) who come at a gallop (m/s) break through it if they have so much
        /// momentum between them (kg m/s): on horses in armour or beasts as heavy, not on common ones. For so long
        /// nothing holds them (s).
        /// </summary>
        private const int Three = 3;
        private const float Together = 4f, AtSpeed = 7f, BreakThrough = 22000f, GoThroughFor = 1.5f;
        /// <summary>Who rides at it the way it looks itself, to within this (degrees), comes from behind.</summary>
        private const float FromBehind = 60f;

        /// <summary>Riders who come up against it from the front, no further before it than this and no further beside it than that (m), wear it down.</summary>
        private const float PressedFrom = 4.5f, PressedBeside = 1.5f;

        /// <summary>The shock of a horse that comes at it faster than this (m/s) wears it as much as pressing against it for so long (s): that of a common one at full gallop (kg m/s), a heavier one more.</summary>
        private const float ShockFrom = 5f, ShockIsWorth = 8f, CommonGallop = 6000f;
        private readonly HashSet<Mount> _shocks = new HashSet<Mount>();

        private static readonly List<MeleeCombatant> Pressing = new List<MeleeCombatant>();
        private static readonly List<Mount> Rush = new List<Mount>();

        private sealed class Place
        {
            public DuelistBrain Man;
            public bool IsGuests;
            public bool WasDown;
            public float EmptySince;
        }

        private readonly Squad _squad;
        private readonly List<Place> _places = new List<Place>();
        private readonly List<float> _gaps = new List<float>();
        private readonly List<CharacterController> _bodies = new List<CharacterController>();
        private readonly int _files;
        private Vector3 _point, _facing, _velocity;
        private float _pressed; // by how many riders, and how long (s)
        private float _spin; // radians per second, to the right positive
        private int _guestWants = -1;
        private float _guestSince;
        private CharacterController _guestBody;

        /// <param name="men">Those who close up now; others come later through <see cref="Take"/>.</param>
        /// <param name="middle">Its middle is to be there.</param>
        /// <param name="files">So many abreast; 0: by how many they are.</param>
        public Testudo(Squad squad, IReadOnlyList<DuelistBrain> men, Vector3 middle, Vector3 facing, int files = 0)
        {
            _squad = squad;
            _facing = facing;
            _files = files > 0 ? files : men.Count <= 6 ? 3 : men.Count <= 12 ? 4 : 5;
            foreach (DuelistBrain man in InOrder(men, men.Count))
            {
                _places.Add(new Place { Man = man });
                Mingle(man);
            }

            _point = middle + facing * (Depth * 0.5f);
        }

        /// <summary>The middle of its front rank.</summary>
        public Vector3 Point => _point;
        /// <summary>One of their side who goes with no squad, the player: he may walk in and be one of them. Null: nobody.</summary>
        public MeleeCombatant Guest { get; set; }
        /// <summary>It has got two gaps too soon after each other, or has too few shields left.</summary>
        public bool IsBroken { get; private set; }
        /// <summary>How long riders have pressed against it, added up (s); <see cref="Squad.Endures"/> is as much as it bears.</summary>
        public float Pressed => _pressed;
        /// <summary>From its front rank to its last (m).</summary>
        public float Depth => (Rows - 1) * Behind;
        public float Width => (_files - 1) * Beside;
        private int Rows => (_places.Count + _files - 1) / _files;

        // ------------------------------------------------------------------ who stands where

        /// <summary>
        /// The widest shields in front and then at the ends, of men who can thrust past them. In the middle those
        /// with axes, and who has no shield at the back.
        /// </summary>
        private IEnumerable<DuelistBrain> InOrder(IReadOnlyList<DuelistBrain> men, int count)
        {
            var sorted = new List<DuelistBrain>(men);
            sorted.Sort((a, b) => Worth(b).CompareTo(Worth(a)));
            var placed = new DuelistBrain[count];
            int next = 0;
            foreach (int kind in new[] { 0, 1, 2 }) // the front, the ends, the middle
            {
                for (int i = 0; i < count; i++)
                {
                    if ((i < _files ? 0 : IsAnEnd(i, count) ? 1 : 2) == kind)
                    {
                        placed[i] = sorted[next++];
                    }
                }
            }

            return placed;
        }

        private static float Worth(DuelistBrain man) => !man.Self.ShieldActive ? -1f : (man.Self.CanThrust ? 10f : 0f) + WidthOf(man.Self);

        private static float WidthOf(MeleeCombatant man)
        {
            ShieldBack back = ShieldBack.Of(man.ShieldModel);
            return back != null ? back.Right - back.Left : 0.6f;
        }

        /// <summary>At the left or right end of a full rank behind the first.</summary>
        private bool IsAnEnd(int place, int count) =>
            place >= _files && place / _files * _files + _files <= count && (place % _files == 0 || place % _files == _files - 1);

        private bool IsOuter(int place) => place < _files || IsAnEnd(place, _places.Count);

        /// <summary>His place; -1: he is not one of them.</summary>
        public int PlaceOf(DuelistBrain man) => _places.FindIndex(p => p.Man == man);

        /// <summary>He comes back to his squad: behind the others.</summary>
        public void Take(DuelistBrain man)
        {
            if (PlaceOf(man) < 0)
            {
                _places.Add(new Place { Man = man });
                Mingle(man);
            }
        }

        // ------------------------------------------------------------------ the places

        private Vector3 InBox(int place)
        {
            int row = place / _files, inRow = Mathf.Min(_files, _places.Count - row * _files);
            return new Vector3((place % _files - (inRow - 1) * 0.5f) * Beside, 0f, -row * Behind);
        }

        public Vector3 At(int place) => _point + Quaternion.LookRotation(_facing) * InBox(place);

        /// <summary>How fast the place itself goes: along with the others, and round with them when they turn.</summary>
        public Vector3 VelocityOf(int place) => _velocity + Vector3.Cross(Vector3.up * _spin, At(place) - _point);

        /// <summary>The way whoever has this place looks: forward, or outwards at the ends.</summary>
        public Vector3 FacingOf(int place) =>
            !IsAnEnd(place, _places.Count) ? _facing : Vector3.Cross(Vector3.up, _facing) * (place % _files == 0 ? -1f : 1f);

        public ShieldHold HoldOf(int place) => IsOuter(place) ? ShieldHold.High : ShieldHold.Overhead;

        /// <summary>This one of their side is among them, under their shields rather than in the front rank or at an end.</summary>
        public bool Shelters(MeleeCombatant one)
        {
            int his = one != null && one == Guest ? _places.FindIndex(p => p.IsGuests) : -1;
            return his >= 0 && !IsOuter(his);
        }

        // ------------------------------------------------------------------ as time goes

        /// <summary>The middle of its front rank is there now, and it looks that way.</summary>
        internal void MoveTo(Vector3 point, Vector3 facing, float dt)
        {
            if (dt > 1e-5f)
            {
                _velocity = Vector3.ClampMagnitude((point - _point) / dt, Pace * 1.5f);
                _velocity.y = 0f;
                _spin = Vector3.SignedAngle(_facing, facing, Vector3.up) * Mathf.Deg2Rad / dt;
            }

            (_point, _facing) = (point, facing);
        }

        /// <summary>Notices who is gone, and closes up.</summary>
        internal void Keep()
        {
            int shields = 0;
            for (int i = 0; i < _places.Count; i++)
            {
                Place place = _places[i];
                if (place.IsGuests || place.Man == null && place.EmptySince > 0f)
                {
                    continue;
                }

                DuelistBrain man = place.Man;
                bool dead = man == null || man.Self.IsDead;
                if (dead || !_squad.IsFree(man))
                {
                    Gap(i, dead && !place.WasDown);
                    if (man != null)
                    {
                        Part(man, stillLetsThrough: dead); // they step over him
                    }

                    (place.Man, place.EmptySince, place.WasDown) = (null, Time.time, false);
                    continue;
                }

                shields += man.Self.ShieldActive ? 1 : 0;
                Gap(i, man.IsDown && !place.WasDown);
                place.WasDown = man.IsDown;
            }

            WearDown();
            Welcome();
            CloseUp();
            IsBroken |= shields < FewestShields;
        }

        /// <summary>However well they stand, the weight of horses pushes them back step by step.</summary>
        private void WearDown()
        {
            if (float.IsPositiveInfinity(_squad.Endures))
            {
                return;
            }

            Vector3 aside = Vector3.Cross(Vector3.up, _facing);
            Crowd.Near(_point, PressedFrom + Width * 0.5f + PressedBeside, Pressing);
            foreach (MeleeCombatant one in Pressing)
            {
                Vector3 off = one.transform.position - _point;
                float before = Vector3.Dot(off, _facing);
                if (one.Ride != null && one.Side != _squad.Side && before > 0f && before < PressedFrom && Mathf.Abs(Vector3.Dot(off, aside)) < Width * 0.5f + PressedBeside)
                {
                    _pressed += Time.deltaTime;
                    if (one.Ride.Motor.Speed > ShockFrom && _shocks.Add(one.Ride))
                    {
                        _pressed += ShockIsWorth * MomentumOf(one.Ride) / CommonGallop;
                    }
                }
            }

            IsBroken |= _pressed > _squad.Endures;
        }

        private void Gap(int place, bool there)
        {
            if (!there || !IsOuter(place))
            {
                return;
            }

            OpenGap();
        }

        /// <summary>Somebody or something has made a hole in it.</summary>
        internal void OpenGap()
        {
            _gaps.RemoveAll(at => Time.time > at + GapsWithin);
            _gaps.Add(Time.time);
            IsBroken |= _gaps.Count >= TooManyGaps;
        }

        private void CloseUp()
        {
            for (int i = 0; i < _places.Count; i++)
            {
                Place place = _places[i];
                if (place.Man != null || place.IsGuests || Time.time < place.EmptySince + ClosesUp)
                {
                    continue;
                }

                int heir = HeirTo(i);
                if (heir < 0)
                {
                    _places.RemoveAt(i--);
                    continue;
                }

                // He steps up, and the hole he leaves is filled at once by the one behind him.
                (_places[i], _places[heir]) = (_places[heir], _places[i]);
            }
        }

        /// <summary>The man right behind, if he has a shield or none is needed there; otherwise the last who has; -1: nobody.</summary>
        private int HeirTo(int place)
        {
            bool Fits(int i, bool any) => _places[i].Man != null && (any || !IsOuter(place) || _places[i].Man.Self.ShieldActive);
            if (place + _files < _places.Count && Fits(place + _files, any: false))
            {
                return place + _files;
            }

            foreach (bool any in new[] { false, true })
            {
                for (int i = _places.Count - 1; i > place; i--)
                {
                    if (Fits(i, any))
                    {
                        return i;
                    }
                }
            }

            return -1;
        }

        // ------------------------------------------------------------------ riders

        private readonly Dictionary<Mount, float> _through = new Dictionary<Mount, float>();

        /// <summary>
        /// This man stands in a shield wall that the mount cannot ride down: it stops before it as before any wall.
        /// Only from behind, or when three heavy ones come together at speed, is it ridden over.
        /// </summary>
        public static bool Withstands(Transform man, Mount mount) =>
            man.TryGetComponent(out DuelistBrain one) && one.InTestudo && one.Squad.Shell.Holds(one, mount);

        private static float MomentumOf(Mount mount) => mount.Definition.Momentum(mount.Motor.Speed);

        private bool Holds(DuelistBrain man, Mount mount)
        {
            if (man.IsDown || man.Self.ShieldHold == ShieldHold.AtHisSide || mount.Rider == null || Sides.AreFriends(man.Self, mount.Health)
                || Vector3.Angle(mount.transform.forward, _facing) < FromBehind || (_through.TryGetValue(mount, out float until) && Time.time < until))
            {
                return false;
            }

            Rush.Clear();
            foreach (Mount other in Mount.All)
            {
                if (!other.IsDead && other.Rider != null && other.Motor.Speed >= AtSpeed && (other.transform.position - mount.transform.position).sqrMagnitude < Together * Together
                    && Vector3.Angle(other.transform.forward, mount.transform.forward) < 45f && !Sides.AreFriends(man.Self, other.Health))
                {
                    Rush.Add(other);
                }
            }

            Rush.Sort((a, b) => MomentumOf(b).CompareTo(MomentumOf(a)));
            if (Rush.Count < Three || MomentumOf(Rush[0]) + MomentumOf(Rush[1]) + MomentumOf(Rush[2]) < BreakThrough)
            {
                return true;
            }

            Rush.ForEach(m => _through[m] = Time.time + GoThroughFor);
            return false;
        }

        // ------------------------------------------------------------------ the guest

        /// <summary>He gets the place he stands nearest to, and whoever had it goes to his last one, or to the back.</summary>
        private void Welcome()
        {
            int his = _places.FindIndex(p => p.IsGuests), nearest = -1;
            bool comes = Guest != null && !Guest.IsDead && Guest.Ride == null && Guest.OnLadder == null;
            if (comes)
            {
                float least = float.PositiveInfinity;
                for (int i = 0; i < _places.Count; i++)
                {
                    Vector3 to = At(i) - Guest.transform.position;
                    to.y = 0f;
                    if (to.sqrMagnitude < least)
                    {
                        least = to.sqrMagnitude;
                        nearest = i;
                    }
                }

                float within = his >= 0 ? HasLeft : Beside * 0.5f + ComesIn;
                comes = least < within * within;
            }

            if (!comes)
            {
                if (his >= 0)
                {
                    (_places[his].IsGuests, _places[his].EmptySince) = (false, Time.time);
                    LetGuestThrough(false);
                }

                return;
            }

            if (nearest == his)
            {
                _guestWants = -1;
                return;
            }

            if (_guestWants != nearest)
            {
                (_guestWants, _guestSince) = (nearest, Time.time);
            }

            if (Time.time < _guestSince + (his >= 0 ? Changes : 0f))
            {
                return;
            }

            if (his < 0)
            {
                his = _places.Count;
                _places.Add(new Place { IsGuests = true });
                LetGuestThrough(true);
            }

            (_places[his], _places[nearest]) = (_places[nearest], _places[his]);
            _guestWants = -1;
        }

        // ------------------------------------------------------------------ shoulder to shoulder

        /// <summary>They stand nearer to each other than two bodies fit.</summary>
        private void Mingle(DuelistBrain man)
        {
            if (!man.TryGetComponent(out CharacterController body) || _bodies.Contains(body))
            {
                return;
            }

            _bodies.ForEach(other => Ignore(body, other, true));
            Ignore(body, _guestBody, true);
            _bodies.Add(body);
        }

        private void Part(DuelistBrain man, bool stillLetsThrough = false)
        {
            if (man.TryGetComponent(out CharacterController body) && _bodies.Remove(body) && !stillLetsThrough)
            {
                _bodies.ForEach(other => Ignore(body, other, false));
                Ignore(body, _guestBody, false);
            }
        }

        private void LetGuestThrough(bool through)
        {
            _guestBody ??= Guest != null ? Guest.GetComponent<CharacterController>() : null;
            _bodies.ForEach(other => Ignore(_guestBody, other, through));
            _guestBody = through ? _guestBody : null;
        }

        private static void Ignore(CharacterController a, CharacterController b, bool through)
        {
            if (a != null && b != null && a.enabled && b.enabled)
            {
                Physics.IgnoreCollision(a, b, through);
            }
        }

        /// <summary>It is over: everybody for himself again.</summary>
        internal void Dismiss()
        {
            LetGuestThrough(false);
            foreach (Place place in _places)
            {
                if (place.Man != null)
                {
                    Part(place.Man);
                    place.Man.FallOut();
                }
            }

            _places.Clear();
        }
    }
}
