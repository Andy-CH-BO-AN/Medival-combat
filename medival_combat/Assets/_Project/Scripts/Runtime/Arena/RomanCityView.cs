using System.Collections.Generic;
using MedievalCombat.App;
using UnityEngine;
using UnityEngine.Rendering;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Decides what of the arena and the city round it is drawn and kept moving. Whoever is on the sand cannot
    /// see the city, except when he looks down an open tunnel, and whoever is in the streets cannot see the seats: the side
    /// out of sight is not drawn, and nothing there moves. Only from the windows at the top of the stands are both
    /// sides seen at once; the streets are far below then, and move as little as what is far off does. What changes
    /// does so in the tunnels and under the roof of the gallery, with some way between changing and changing back.
    ///
    /// Of the city, each lot is drawn finely near by and plainly from afar, and a room's furniture only for
    /// somebody at its door. What is not drawn still throws its shadow where that can be seen: the arena's falls on
    /// the square before it. What lies in the closed-in view over a drawn bow counts as so much nearer
    /// (<see cref="FarSight"/>). <see cref="Sparing"/> turns all of it off, to compare.
    /// </summary>
    public sealed class RomanCityView : MonoBehaviour
    {
        /// <summary>A lot is drawn finely from this near (m), and plainly again from a little farther.</summary>
        public const float FineWithin = 46f, PlainBeyond = 54f;
        /// <summary>Rooms are furnished for those this near to them (m).</summary>
        private const float RoomWithin = 9f, RoomBeyond = 13f;
        /// <summary>Fires farther off than this are out (m).</summary>
        private const float FireWithin = 45f;
        /// <summary>He is up among the windows of the gallery from this height of the eyes (m), and down again below the other.</summary>
        private const float UpAbove = 17.2f, DownBelow = 16.2f;

        /// <summary>Turning the head this little changes nothing (cosine, 2 degrees).</summary>
        private const float TurnedCos = 0.9994f;
        /// <summary>From the sand a tunnel shows something only to one who has what shows there in the picture, or this near its edge (degrees), to begin and to stop.</summary>
        private const float FacingFrom = 3.5f, FacingUntil = 5.5f;
        /// <summary>From outside, the benches show through a tunnel to one this near its mouth (m).</summary>
        private const float DeepWithin = 28f, DeepBeyond = 33f;
        /// <summary>From farther in than this (m before the wall) the city behind a tunnel is drawn plainly.</summary>
        private const float PlainInside = 8f;

        /// <summary>On in play. Off, everything is drawn finely and moves, for comparison (F4 with the readout up).</summary>
        public static bool Sparing { get; set; } = true;

        /// <summary>A box that stands at any angle: a room, or a place where nobody rides.</summary>
        public readonly struct Box
        {
            public readonly Vector3 Centre, Size;
            public readonly Quaternion Turn;

            public Box(Vector3 centre, Quaternion turn, Vector3 size) => (Centre, Turn, Size) = (centre, turn, size);

            public bool Contains(Vector3 place) => SqrDistance(place) <= 0f;

            public float SqrDistance(Vector3 place)
            {
                Vector3 off = Quaternion.Inverse(Turn) * (place - Centre);
                var over = new Vector3(Mathf.Max(0f, Mathf.Abs(off.x) - Size.x * 0.5f), Mathf.Max(0f, Mathf.Abs(off.y) - Size.y * 0.5f), Mathf.Max(0f, Mathf.Abs(off.z) - Size.z * 0.5f));
                return over.sqrMagnitude;
            }
        }

        /// <summary>Renderers of one lot by <c>Colosseum.Detail</c>.</summary>
        public sealed class Lot
        {
            internal readonly List<Renderer>[] Drawn = { new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
            internal readonly List<(GameObject go, Vector3 at)> Fires = new List<(GameObject, Vector3)>();
            internal IReadOnlyList<Box> Rooms;
            internal Bounds Bounds;
            internal bool Any, Known, Seen = true, Fine = true, Furnished = true;

            internal void Add(int detail, Renderer renderer, Bounds bounds)
            {
                Drawn[detail].Add(renderer);
                if (Any)
                {
                    Bounds.Encapsulate(bounds);
                }
                else
                {
                    (Bounds, Any) = (bounds, true);
                }
            }
        }

        private readonly List<Lot> _lots = new List<Lot>();
        private readonly List<Renderer> _public = new List<Renderer>(), _benches = new List<Renderer>();
        private readonly List<GameObject> _arenaFires = new List<GameObject>();
        private Colosseum _colosseum;
        private Camera _camera;
        private Vector3 _seenFrom = new Vector3(0f, -999f, 0f), _seenTowards;
        private float _edge = 51f; // of the picture, left and right (degrees)
        private float _nearer = 1f, _edgeThen; // how much nearer things seemed when it was last decided, and the edge then
        /// <summary>The two tunnels, and then the ways from the gates of the sand, open in an invasion only.</summary>
        private static readonly float[] Ways = System.Linq.Enumerable.ToArray(Colosseum.WaysToTheSand);
        private readonly bool[] _facing = new bool[Ways.Length];
        private Environment.WeatherKind _weather; // when he left the arena
        private bool _up, _under, _outside, _force = true, _sparedBefore = true, _publicSeen = true;

        /// <summary>The viewer is out in the city (or in a tunnel past its middle).</summary>
        public bool Outside => _outside;
        /// <summary>The streets move: someone is out there, or this is switched off.</summary>
        public bool CityMoves { get; private set; } = true;
        /// <summary>The city, or a part of it, is drawn at all.</summary>
        public bool CitySeen { get; private set; } = true;
        public bool ArenaMoves { get; private set; } = true;
        /// <summary>Of the eyes, in the colosseum's space.</summary>
        public Vector3 Eye { get; private set; }
        public Vector3 Looking { get; private set; } = Vector3.forward;
        public int LotCount => _lots.Count;

        internal void Watch(Colosseum colosseum) => _colosseum = colosseum;

        internal void Take(Lot lot)
        {
            _lots.Add(lot);
            _force = true;
            if (!Application.isPlaying)
            {
                Set(lot, true, true, true); // the editor shows all of it
            }
        }

        /// <summary>The people have come out: see to them too.</summary>
        internal void Welcome() => _force = true;

        /// <summary>How many lots are drawn finely, plainly and not at all.</summary>
        public (int fine, int plain, int hidden) Count()
        {
            (int fine, int plain, int hidden) = (0, 0, 0);
            foreach (Lot lot in _lots)
            {
                if (!lot.Seen) hidden++;
                else if (lot.Fine) fine++;
                else plain++;
            }

            return (fine, plain, hidden);
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
            }

            if (_camera != null)
            {
                Transform at = _camera.transform;
                float across = Camera.VerticalToHorizontalFieldOfView(_camera.fieldOfView, _camera.aspect) * 0.5f;
                // A view that has closed in will open again, and then what lies beside it has to be there.
                _edge = Mathf.Atan(Mathf.Tan(across * Mathf.Deg2Rad) * FarSight.Times) * Mathf.Rad2Deg;
                Look(_colosseum.transform.InverseTransformPoint(at.position), _colosseum.transform.InverseTransformDirection(at.forward));
            }
        }

        /// <summary>Decides anew for eyes at <paramref name="eye"/> (in the colosseum's space).</summary>
        public void Look(Vector3 eye, Vector3 way)
        {
            (Eye, Looking) = (eye, way);
            if (!_force && Sparing == _sparedBefore && FarSight.Times == _nearer && Mathf.Abs(_edge - _edgeThen) < 0.5f && (eye - _seenFrom).sqrMagnitude < 0.09f && Vector3.Dot(way, _seenTowards) > TurnedCos)
            {
                return;
            }

            (_seenFrom, _seenTowards, _force, _sparedBefore, _nearer, _edgeThen) = (eye, way, false, Sparing, FarSight.Times, _edge);
            float d = eye.x * eye.x + eye.z * eye.z < 16f * 16f ? -5f : Offset(eye);
            _up = eye.y > (_up ? DownBelow : UpAbove);
            // Changing sides in the middle of a tunnel, or by dropping in over the wall (a flying camera).
            _outside = d > L.OuterD + 0.5f || (InTunnel(eye) && d > (_outside ? 17f : 21f));

            // Under the stands, when one can walk about there, both sides may show round the next corner.
            bool ring = _colosseum != null && _colosseum.RingOpen, under = _under = ring && _colosseum.IsUnderTheStands(eye, _under ? 0.5f : 1f, 0.5f);
            bool all = !Sparing || _outside || _up || under;
            var ways = new Cone[_colosseum != null ? _colosseum.OpenWayCount : L.ExitTunnelDegrees.Length];
            bool anyWay = under;
            for (int i = 0; i < ways.Length; i++)
            {
                float theta = Ways[i] * Mathf.Deg2Rad;
                var through = new Cone(theta, eye, ring ? Colosseum.RingIn : L.OuterD, i < L.ExitTunnelDegrees.Length ? L.TunnelHalfWidth : L.WayHalfWidth);
                _facing[i] = through.Open && _colosseum.GatesOpen && Shows(through, theta, d, _facing[i]);
                ways[i] = _facing[i] ? through : default;
                anyWay |= ways[i].Open;
            }

            CityMoves = CitySeen = all || anyWay;
            ArenaMoves = !Sparing || !_outside || anyWay;
            if (_outside && _colosseum != null && !_colosseum.CityStands)
            {
                _colosseum.FinishCity(); // he was quicker than the masons
            }

            foreach (Lot lot in _lots)
            {
                bool seen = all;
                for (int i = 0; !seen && i < ways.Length; i++)
                {
                    seen = ways[i].Shows(lot.Bounds);
                }

                float off = FarSight.Seems(lot.Bounds, eye, way);
                bool fine = !Sparing || (off < (lot.Fine ? PlainBeyond : FineWithin) && (_outside || d > PlainInside || FarSight.IsOpen)), furnished = !Sparing;
                for (int i = 0; !furnished && lot.Rooms != null && i < lot.Rooms.Count; i++)
                {
                    float within = lot.Furnished ? RoomBeyond : RoomWithin;
                    furnished = FarSight.Seems(Mathf.Sqrt(lot.Rooms[i].SqrDistance(eye)), Vector3.Dot(lot.Rooms[i].Centre - eye, way)) < within;
                }

                Set(lot, seen, fine, furnished);
                foreach ((GameObject go, Vector3 at) in lot.Fires)
                {
                    bool burns = seen && (!Sparing || FarSight.Seems(at - eye, way) < FireWithin);
                    if (go.activeSelf != burns)
                    {
                        go.SetActive(burns);
                    }
                }
            }

            ShowPublic(!Sparing || !_outside || anyWay);
            GameObject folk = _colosseum != null && _colosseum.Folk != null ? _colosseum.Folk.gameObject : null;
            if (folk != null && folk.activeSelf != CitySeen)
            {
                folk.SetActive(CitySeen);
            }
        }

        /// <summary>In one of the rooms that can be entered: no rain there.</summary>
        internal bool InRoom(Vector3 place)
        {
            foreach (Lot lot in _lots)
            {
                for (int i = 0; lot.Rooms != null && i < lot.Rooms.Count; i++)
                {
                    if (lot.Rooms[i].Contains(place))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Whether what can be seen through a tunnel is in the picture, and from outside near enough to be more than a dark hole.</summary>
        private bool Shows(in Cone through, float theta, float d, bool already)
        {
            if (d > 0f && d < L.OuterD)
            {
                return true; // in the tunnel
            }

            if (_outside)
            {
                Vector3 mouth = L.Point(theta, L.OuterD) - Eye;
                float near = already ? DeepBeyond : DeepWithin;
                if (mouth.x * mouth.x + mouth.z * mouth.z > near * near)
                {
                    return false;
                }
            }

            return through.Beside(Looking) < _edge + (already ? FacingUntil : FacingFrom);
        }

        /// <summary>Low enough to be in a tunnel, and not on the benches above it.</summary>
        private static bool InTunnel(Vector3 eye) => eye.y < L.TunnelVaultHeight + 2f;

        private static float Offset(Vector3 eye)
        {
            C.Locate(eye.x, eye.z, out _, out float d);
            return d;
        }

        private static void Set(Lot lot, bool seen, bool fine, bool furnished)
        {
            if (lot.Known && (lot.Seen, lot.Fine, lot.Furnished) == (seen, fine, furnished))
            {
                return;
            }

            (lot.Known, lot.Seen, lot.Fine, lot.Furnished) = (true, seen, fine, furnished);
            foreach (Renderer r in lot.Drawn[0]) r.enabled = seen;
            foreach (Renderer r in lot.Drawn[1]) r.enabled = seen && fine;
            foreach (Renderer r in lot.Drawn[3]) r.enabled = seen && furnished;
            foreach (Renderer r in lot.Drawn[2])
            {
                r.enabled = seen;
                r.shadowCastingMode = fine ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            }
        }

        /// <summary>The seats with the thousands on them, those among them who move, and the braziers.</summary>
        private void ShowPublic(bool seen)
        {
            if (seen == _publicSeen || _colosseum == null || _colosseum.Generated == null)
            {
                return;
            }

            _publicSeen = seen;
            if (_benches.Count == 0)
            {
                Transform seated = _colosseum.Generated.Find("Public");
                if (seated != null)
                {
                    _public.AddRange(seated.GetComponentsInChildren<Renderer>(true));
                }

                foreach (Transform child in _colosseum.Generated)
                {
                    if ((child.name == "Fire" || child.name == "FireLight") && Offset(child.localPosition) < (_colosseum.RingOpen ? Colosseum.RingIn : L.OuterD)) // not the bowls before the main gate, nor the torches behind the open arches
                    {
                        _arenaFires.Add(child.gameObject);
                    }
                    else if (child.name == "Tread" || child.name == "Riser") // not the sand: that shows at the end of a tunnel
                    {
                        _benches.Add(child.GetComponent<Renderer>());
                    }
                }
            }

            foreach (Renderer r in _public)
            {
                r.enabled = seen;
            }

            foreach (Renderer r in _benches)
            {
                r.shadowCastingMode = seen ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            }

            foreach (GameObject fire in _arenaFires)
            {
                fire.SetActive(seen);
            }

            if (_colosseum.SpectatorPool != null)
            {
                _colosseum.SpectatorPool.gameObject.SetActive(seen);
            }

            // Weather that changed meanwhile was mirrored in an arena without its public: look at it again.
            Environment.WeatherController weather = Environment.WeatherController.Active;
            if (weather != null)
            {
                if (seen && weather.Current != _weather)
                {
                    weather.MirrorAgain();
                }

                _weather = weather.Current;
            }
        }

        /// <summary>What can be seen through an exit tunnel, seen from above: a fan of directions.</summary>
        private readonly struct Cone
        {
            public readonly bool Open;
            private readonly Vector3 _eye, _out, _along;
            private readonly float _from, _to, _sign, _past;

            /// <param name="outer">So far from the edge of the sand it ends (m).</param>
            /// <param name="half">Half its width (m).</param>
            public Cone(float theta, Vector3 eye, float outer, float half)
            {
                half += 0.15f;
                (_eye, _out, _along) = (eye, L.Normal(theta), L.Tangent(theta));
                Vector3 off = eye - L.Point(theta, 0f);
                float at = Vector3.Dot(off, _out), aside = Vector3.Dot(off, _along);
                (_sign, _past) = (at <= outer ? 1f : -1f, 0f);
                (_from, _to) = (0f, 0f);
                Open = false;
                if (!InTunnel(eye))
                {
                    return;
                }

                // The two mouths lie at these distances ahead; the view has to pass both (one, from inside).
                float first = _sign > 0f ? -at : at - outer, last = _sign > 0f ? outer - at : at;
                float from = (-half - aside) / Mathf.Max(0.3f, last), to = (half - aside) / Mathf.Max(0.3f, last);
                if (first > 0.01f)
                {
                    from = Mathf.Max(from, (-half - aside) / first);
                    to = Mathf.Min(to, (half - aside) / first);
                }
                else if (Mathf.Abs(aside) > half + 0.5f)
                {
                    return; // beside the tunnel, in the thick of the stands
                }

                (_from, _to, _past, Open) = (from, to, last, from < to);
            }

            /// <summary>How far to the side of a gaze the nearest of what shows lies (degrees).</summary>
            public float Beside(Vector3 way)
            {
                float gaze = Mathf.Atan2(Vector3.Dot(way, _along), Vector3.Dot(way, _out) * _sign) * Mathf.Rad2Deg;
                float off = Mathf.Max(0f, Mathf.Max(Mathf.Atan(_from) * Mathf.Rad2Deg - gaze, gaze - Mathf.Atan(_to) * Mathf.Rad2Deg));
                return Mathf.Min(off, 360f - off);
            }

            public bool Shows(Bounds bounds)
            {
                if (!Open)
                {
                    return false;
                }

                float low = float.PositiveInfinity, high = float.NegativeInfinity;
                bool ahead = false, behind = false;
                for (int i = 0; i < 4; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x, 0f, (i & 2) == 0 ? bounds.min.z : bounds.max.z) - _eye;
                    float far = Vector3.Dot(corner, _out) * _sign, aside = Vector3.Dot(corner, _along);
                    if (far < _past * 0.5f + 0.5f)
                    {
                        behind = true;
                        continue;
                    }

                    ahead = true;
                    low = Mathf.Min(low, aside / far);
                    high = Mathf.Max(high, aside / far);
                }

                // A lot that also reaches round to this side (the ground) counts as seen.
                return ahead && (behind || (low < _to && high > _from));
            }
        }
    }
}
