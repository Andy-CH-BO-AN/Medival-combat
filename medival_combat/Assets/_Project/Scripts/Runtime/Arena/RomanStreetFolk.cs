using System;
using System.Collections.Generic;
using MedievalCombat.App;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The people in the streets of the Roman city, and those of the public in the stands whom the player has come
    /// near to (<see cref="ColosseumNearPublic"/>). There is no <see cref="Animator"/>: each movement was recorded
    /// beforehand as a row of poses (<c>scripts/gen-street-folk.py</c>), all who do the same share the same meshes,
    /// and moving somebody means giving him the next one. The farther off he is, the coarser his meshes and the
    /// fewer poses a second he gets. The nearest are whole models, moved smoothly by their bones
    /// (<see cref="RomanCloseUp"/>), and only they are solid. How far off is as it seems to the player: through the
    /// closed-in view over his bow whoever is in it seems nearer (<see cref="FarSight"/>).
    ///
    /// Everything stops when nobody is there to see it (<see cref="RomanCityView"/>).
    /// </summary>
    public sealed class RomanStreetFolk : MonoBehaviour
    {
        // In the order of LOOKS and ACTS in the script.
        public enum Look { Man, Statesman, Woman, Guard, Fighter, Horse }
        public enum Act { Idle, Talk, Sit, Sell, Walk, Carry, Strike, Guard, Rest, Clap, Fist, Cheer, Draw, Run, Rage, Applaud, Orate }

        /// <summary>A place where somebody does something, standing or sitting.</summary>
        public struct Post
        {
            public Act Act;
            public Look Look;
            public Vector3 At;
            /// <summary>Which way he looks (degrees), and how high he sits (m).</summary>
            public float Yaw, Seat;
            /// <summary>In a room: seen from close by only.</summary>
            public bool Indoors;
            /// <summary>Nobody bumps into him: he steps back from the player.</summary>
            public bool GivesWay;
        }

        /// <summary>A closed way that people walk round, always in the same direction.</summary>
        public sealed class Route
        {
            private readonly Vector3[] _points;
            private readonly float[] _at;
            public float Length { get; }
            /// <summary>Corner by corner, the first one again at the end.</summary>
            public IReadOnlyList<Vector3> Points => _points;

            public Route(IReadOnlyList<Vector3> points)
            {
                int n = points.Count;
                _points = new Vector3[n + 1];
                _at = new float[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    _points[i] = points[i % n];
                    _at[i] = i == 0 ? 0f : _at[i - 1] + Vector3.Distance(_points[i], _points[i - 1]);
                }

                Length = _at[n];
            }

            /// <summary>The place so many metres along it, and the way it goes there.</summary>
            public Vector3 At(float metres, out Vector3 way)
            {
                metres = Mathf.Repeat(metres, Length);
                int low = 0, high = _at.Length - 1;
                while (high - low > 1)
                {
                    int middle = (low + high) / 2;
                    if (_at[middle] <= metres)
                    {
                        low = middle;
                    }
                    else
                    {
                        high = middle;
                    }
                }

                Vector3 step = _points[high] - _points[low];
                way = step.normalized;
                return _points[low] + step * ((metres - _at[low]) / Mathf.Max(1e-4f, _at[high] - _at[low]));
            }
        }

        /// <summary>People who wait their turn: the first goes in after a while, comes out again elsewhere and joins the end.</summary>
        private sealed class Queue
        {
            public Route Route;
            /// <summary>Where the first one stands, in metres along the route.</summary>
            public float Head;
            public readonly List<Person> Line = new List<Person>();
            public float NextIn;
        }

        /// <summary>How somebody near by holds himself, bone by bone, in his own space: he goes on from here when he begins something else.</summary>
        internal sealed class Pose
        {
            /// <summary>He was seen so long ago that nobody remembers how he stood (s).</summary>
            private const float Forgotten = 0.3f;

            public readonly Vector3[] At;
            public readonly Quaternion[] Turned;
            private readonly Vector3[] _fromAt;
            private readonly Quaternion[] _fromTurned;
            private RomanFigures.Move _move;
            private float _asOf = float.NegativeInfinity, _left;

            public Pose(int bones) => (At, Turned, _fromAt, _fromTurned) = (new Vector3[bones], new Quaternion[bones], new Vector3[bones], new Quaternion[bones]);

            public bool IsKnown(float clock) => clock - _asOf < Forgotten;

            /// <summary>What <see cref="At"/> and <see cref="Turned"/> hold is how he stands now, whoever put it there.</summary>
            public void Is(float clock) => (_asOf, _move, _left) = (clock, null, 0f);

            /// <summary>His time is counted by another clock from now on.</summary>
            public void Rebase(float was, float now) => _asOf += now - was;

            /// <summary>He is at this moment of this movement, or on his way over to it.</summary>
            /// <param name="step">How much of that way he makes now (1: all).</param>
            public void Take(RomanFigures.Move move, float moment, float clock, float step)
            {
                bool known = IsKnown(clock);
                if (move != _move || !known)
                {
                    _left = known ? 1f : 0f;
                    if (known)
                    {
                        At.CopyTo(_fromAt, 0);
                        Turned.CopyTo(_fromTurned, 0);
                    }

                    _move = move;
                }

                _asOf = clock;
                RomanFigures.Sample(move, moment, At, Turned);
                if (_left <= 0f)
                {
                    return;
                }

                _left = Mathf.Max(0f, _left - step);
                float back = Mathf.SmoothStep(0f, 1f, _left);
                for (int i = 0; i < At.Length; i++)
                {
                    At[i] = Vector3.LerpUnclamped(At[i], _fromAt[i], back);
                    Turned[i] = Quaternion.SlerpUnclamped(Turned[i], _fromTurned[i], back);
                }
            }
        }

        /// <summary>What somebody was at before he was called away, to go back to it.</summary>
        private struct Business
        {
            public Act Act;
            public Vector3 At;
            public float Yaw, Phase, Along, Range;
            public Route Route;
            public Queue Line;
            public Person Beside;
        }

        internal sealed class Person
        {
            public Look Look;
            public Act Act;
            public Vector3 At;
            public float Yaw, Phase, Tall = 1f, Along, Speed = 1f, Offset, Range;
            public Route Route;
            public Transform Body;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            /// <summary>His skin, and what he wears.</summary>
            public Material[] Clothes;
            public int Level = -1, Frame = -1, Slot = -1;
            public bool Shown = true, Halted, Blocked;
            /// <summary>Whom he walks beside, and how far ahead of him (m).</summary>
            public Person Beside;
            public float Lead;
            public float Moved;
            /// <summary>How far off he seems (m).</summary>
            public float Distance;
            /// <summary>What he pulls: a cart that rolls along behind.</summary>
            public Transform[] Wheels;
            /// <summary>Somebody else moves him and says how far into what he does he is (<see cref="Moment"/>, 0 to 1).</summary>
            public bool Free;
            public float Moment;
            /// <summary>His horse stands until its driver is back.</summary>
            public bool Held;
            /// <summary>He gives way to the player, and comes back to this place.</summary>
            public Vector3? Home;
            public Pose Pose;
        }

        /// <summary>The three thinned-out levels of a figure end at these distances (m); in the stands, where many sit close together, sooner.</summary>
        public static readonly float[] Reach = { 16f, 45f, 150f }, ReachInTheStands = { 9f, 45f, 150f };
        /// <summary>And in a crowd of hundreds who all come to one place (<see cref="RomanMob"/>).</summary>
        public static readonly float[] ReachInAMob = { 10f, 36f, 150f };
        /// <summary>So many of the nearest are whole models, if they are this near (m); from a little farther they are recorded again.</summary>
        public const int CloseUps = 12;
        public const float CloseWithin = 10f, CloseBeyond = 11.5f;
        /// <summary>How high whoever sits does so in the recording (m).</summary>
        public const float SeatHeight = 0.47f, StepHeight = 0.387f;
        private const float SolidWithin = 14f, IndoorsWithin = 17f, ShadowWithin = 70f;
        /// <summary>Whoever is whole already gives way only to somebody nearer by this much (m).</summary>
        private const float Stays = 0.7f;
        private const float QueueGap = 0.95f;
        /// <summary>Whoever gives way to the player does so when he is this near (m), and steps this fast (m/s).</summary>
        public const float GivesWayAt = 1.3f, GivesWayBy = 5f;
        /// <summary>So many get finer meshes in one frame, the others in the next ones: some have to be made first.</summary>
        private const int FinerAtOnce = 10;

        private readonly List<Person> _people = new List<Person>();
        private readonly List<Queue> _queues = new List<Queue>();
        private readonly List<Person> _near = new List<Person>();
        private readonly Stack<Person> _away = new Stack<Person>();
        private readonly Dictionary<Person, Business> _called = new Dictionary<Person, Business>();
        private RomanCloseUp[] _whole;
        private float[] _reach = Reach;
        private float _shadows = ShadowWithin;
        private Func<bool> _moves;
        private Material[] _skins = Array.Empty<Material>();
        private Material[] _dyes = Array.Empty<Material>();
        private Func<(Vector3 at, Vector3 way)> _eyes;
        private float _clock;
        private int _turn;

        public int Count => _people.Count;
        /// <summary>Places that are kept free for somebody to come through (in the colosseum's space): who stood there has gone, and who comes to it waits. Null: nowhere.</summary>
        public Func<Vector3, bool> Cleared { get; set; }
        /// <summary>How many were given a new pose in the last frame, and how many are drawn at all.</summary>
        public int Posed { get; private set; }
        public int Drawn { get; private set; }
        /// <summary>Moves on whenever the streets do.</summary>
        public float Clock => _clock;

        /// <summary>Those near by who are whole models at the moment.</summary>
        public int Whole { get; private set; }

        /// <summary>The same few faces look like more people when not all have been out in the same sun.</summary>
        internal static readonly Color[] Skins = { Color.white, new Color(0.86f, 0.80f, 0.76f), new Color(1.06f, 1.02f, 0.97f), new Color(0.74f, 0.66f, 0.60f) };

        /// <summary>Undyed wool, and what a town could pay for: madder, weld, woad, walnut. Of light, not of the screen.</summary>
        internal static readonly Color[] Dyes =
        {
            new Color(1.15f, 1.10f, 0.98f), new Color(1.02f, 0.92f, 0.74f), new Color(0.80f, 0.30f, 0.22f), new Color(0.92f, 0.70f, 0.38f), new Color(0.42f, 0.52f, 0.66f),
            new Color(0.62f, 0.46f, 0.34f), new Color(0.56f, 0.62f, 0.42f), new Color(1.10f, 0.98f, 0.88f), new Color(0.72f, 0.40f, 0.44f),
        };

        /// <param name="moves">Whether anybody can see them at the moment; null: somebody else lets the time pass for them.</param>
        /// <param name="passable">Blades go through the nearest too, though feet do not.</param>
        /// <param name="eyes">Where the player's eyes are and which way they look, in the colosseum's space.</param>
        internal bool Begin(TextAsset recorded, Material material, Func<bool> moves, Func<(Vector3 at, Vector3 way)> eyes, float[] reach, bool passable = false)
        {
            if (!RomanFigures.Read(recorded))
            {
                return false;
            }

            (_moves, _eyes, _reach) = (moves, eyes, reach);
            _shadows = reach == Reach ? ShadowWithin : reach == ReachInAMob ? reach[1] : reach[0]; // the rest of the public throws none either
            _skins = Array.ConvertAll(Skins, skin => Tinted(material, skin));
            _dyes = Array.ConvertAll(Dyes, dye => Tinted(material, dye));
            _whole = new RomanCloseUp[CloseUps];
            for (int i = 0; i < CloseUps; i++)
            {
                _whole[i] = new RomanCloseUp(transform, i, passable);
            }

            return true;
        }

        /// <summary>Without colours of its own a mesh is drawn as white, which the shader takes for twice as bright.</summary>
        internal static Material Tinted(Material of, Color dye) => new Material(of) { hideFlags = HideFlags.DontSave, color = new Color(dye.r * 0.5f, dye.g * 0.5f, dye.b * 0.5f, 1f).gamma };

        private void OnDestroy()
        {
            foreach (Material[] materials in new[] { _skins, _dyes })
            {
                foreach (Material material in materials)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(material);
                    }
                    else
                    {
                        DestroyImmediate(material);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ who is there

        /// <summary>Somebody who stays where he is. What he does there may change (<see cref="Person.Act"/>).</summary>
        internal Person Stand(Post post, System.Random random)
        {
            Person person = Make(post.Look, post.Act, random);
            person.At = post.At + Vector3.up * (post.Act == Act.Sit ? post.Seat - SeatHeight * person.Tall : post.Act == Act.Rest ? post.Seat - StepHeight * person.Tall : 0f);
            person.Yaw = post.Yaw;
            person.Range = post.Indoors ? IndoorsWithin : _reach[2];
            person.Home = post.GivesWay ? person.At : (Vector3?)null;
            Place(person);
            return person;
        }

        /// <summary>
        /// Somebody of the public in the stands, as the player comes near: who, at which moment of what he does,
        /// where his feet are. <see cref="Leave"/> takes him away again.
        /// </summary>
        internal Person Arrive(Look look, Act act, float moment, Vector3 at, float yaw, float tall, int dye, int skin)
        {
            Person person = _away.Count > 0 ? _away.Pop() : New();
            (person.Look, person.Act, person.At, person.Yaw, person.Tall, person.Range) = (look, act, at, yaw, tall, float.PositiveInfinity);
            person.Phase = moment - _clock / RomanFigures.Of(look, act, 0).Seconds;
            person.Level = person.Frame = -1;
            person.Moved = 0f;
            person.Distance = (at + Vector3.up - _eyes().at).magnitude;
            person.Renderer.sharedMaterials = person.Clothes = new[] { _skins[skin], _dyes[dye] };
            person.Shown = true;
            person.Body.gameObject.SetActive(true);
            Place(person);
            _people.Add(person);
            return person;
        }

        internal void Leave(Person person)
        {
            if (person.Slot >= 0)
            {
                Release(_whole[person.Slot]);
            }

            person.Body.gameObject.SetActive(false);
            _people.Remove(person);
            _away.Push(person);
        }

        /// <summary>
        /// Everybody within <paramref name="reach"/> metres of this place, on the ground plan (in the colosseum's
        /// space), but horses; and not whoever is on another floor, <paramref name="above"/> metres up or down.
        /// </summary>
        internal void Around(Vector3 place, float reach, float above, List<Person> into)
        {
            foreach (Person person in _people)
            {
                Vector3 off = person.At - place;
                if (person.Look != Look.Horse && off.x * off.x + off.z * off.z <= reach * reach && Mathf.Abs(off.y) <= above)
                {
                    into.Add(person);
                }
            }
        }

        /// <summary>He drops what he is at and leaves these streets for <paramref name="to"/>. What he was at is kept for him.</summary>
        internal void CallAway(Person person, RomanStreetFolk to)
        {
            var was = new Business { Act = person.Act, At = person.At, Yaw = person.Yaw, Phase = person.Phase, Along = person.Along, Range = person.Range, Route = person.Route, Beside = person.Beside };
            foreach (Queue queue in _queues)
            {
                if (queue.Line.Remove(person))
                {
                    was.Line = queue;
                }
            }

            if (person.Beside != null)
            {
                person.Beside.Held = true;
            }

            _called[person] = was;
            person.Moment = Now(person).moment;
            Hand(person, to);
            (person.Route, person.Beside, person.Halted, person.Blocked, person.Free, person.Range) = (null, null, false, false, true, _reach[2]);
        }

        /// <summary>He is back where he was called away from, as if nothing had happened.</summary>
        internal void TakeBack(Person person, RomanStreetFolk from)
        {
            if (!_called.TryGetValue(person, out Business was))
            {
                return;
            }

            _called.Remove(person);
            from.Hand(person, this);
            (person.Act, person.At, person.Yaw, person.Phase, person.Along, person.Range, person.Route, person.Beside) = (was.Act, was.At, was.Yaw, was.Phase, was.Along, was.Range, was.Route, was.Beside);
            person.Free = false;
            if (was.Line != null)
            {
                was.Line.Line.Add(person);
                was.Line.Line.Sort((a, b) => b.Along.CompareTo(a.Along));
            }

            if (was.Beside != null)
            {
                was.Beside.Held = false;
            }

            if (person.Route != null && was.Line == null)
            {
                Follow(person);
            }

            Place(person);
        }

        /// <summary>He will not come back. A cart without its driver is taken away.</summary>
        internal void Forget(Person person)
        {
            if (_called.TryGetValue(person, out Business was) && was.Beside != null)
            {
                _people.Remove(was.Beside);
                Destroy(was.Beside.Body.gameObject);
            }

            _called.Remove(person);
            Destroy(person.Body.gameObject);
        }

        /// <summary>One of the public from the stands, who has got up and will not sit down again: he is <paramref name="to"/>'s now.</summary>
        internal void Release(Person person, RomanStreetFolk to)
        {
            person.Moment = Now(person).moment;
            Hand(person, to);
            (person.Free, person.Range) = (true, _reach[2]);
        }

        private void Hand(Person person, RomanStreetFolk to)
        {
            if (person.Slot >= 0)
            {
                Release(_whole[person.Slot]);
            }

            _people.Remove(person);
            person.Pose?.Rebase(_clock, to._clock);
            person.Body.SetParent(to.transform, false);
            to._people.Add(person);
        }

        /// <summary>All but the horses.</summary>
        internal void Everybody(List<Person> into)
        {
            foreach (Person person in _people)
            {
                if (person.Look != Look.Horse)
                {
                    into.Add(person);
                }
            }
        }

        /// <summary>He is not to be seen for now: a soldier stands where he stood.</summary>
        internal void StepAside(Person person)
        {
            if (person.Slot >= 0)
            {
                Release(_whole[person.Slot]);
            }

            person.Body.gameObject.SetActive(false);
            _people.Remove(person);
        }

        /// <summary>
        /// The city keeps this ground free from now on: whoever stands there goes, and whoever would come across it on his
        /// way, carts and queues too, for nobody waits at its edge until it is all over.
        /// </summary>
        internal void MakeWay(Func<Vector3, bool> closed)
        {
            var across = new Dictionary<Route, bool>();
            bool Crosses(Route route)
            {
                if (!across.TryGetValue(route, out bool crosses))
                {
                    for (float at = 0f; at < route.Length && !crosses; at += 1f)
                    {
                        crosses = closed(route.At(at, out _));
                    }

                    across[route] = crosses;
                }

                return crosses;
            }

            _queues.RemoveAll(queue => Crosses(queue.Route));
            foreach (Person person in _people.FindAll(one => one.Route != null ? Crosses(one.Route) : closed(one.At)))
            {
                StepAside(person);
            }
        }

        /// <summary>Here he is again, among these.</summary>
        internal void Return(Person person)
        {
            person.Shown = true;
            person.Body.gameObject.SetActive(true);
            person.Level = person.Frame = -1;
            person.Moved = 0f;
            person.Distance = (person.At + Vector3.up - _eyes().at).magnitude;
            Place(person);
            _people.Add(person);
        }

        /// <summary>A pose for somebody else to fill in: he goes on from there.</summary>
        internal Pose Blank(Person person)
        {
            person.Pose ??= new Pose(RomanFigures.MoveOf(person.Look, person.Act).Bones);
            person.Pose.Is(_clock);
            return person.Pose;
        }

        /// <summary>Where his bones are this moment: as he was last seen, or as what he does has them.</summary>
        internal Pose PoseOf(Person person)
        {
            person.Pose ??= new Pose(RomanFigures.MoveOf(person.Look, person.Act).Bones);
            if (!person.Pose.IsKnown(_clock))
            {
                (Act act, float moment) = Now(person);
                person.Pose.Take(RomanFigures.MoveOf(person.Look, act), moment, _clock, 1f);
            }

            return person.Pose;
        }

        private readonly HashSet<Route> _onFoot = new HashSet<Route>(), _driven = new HashSet<Route>();
        /// <summary>The ways people walk or queue along, and those of the carts: whatever stands there they go through.</summary>
        public IReadOnlyCollection<Route> OnFoot => _onFoot;
        public IReadOnlyCollection<Route> Driven => _driven;

        /// <summary>Somebody who walks round and round, <paramref name="offset"/> metres to the right of the line.</summary>
        public void Walk(Look look, bool loaded, Route route, float along, float offset, System.Random random)
        {
            _onFoot.Add(route);
            Person person = Make(look, loaded ? Act.Carry : Act.Walk, random);
            (person.Route, person.Along, person.Offset) = (route, along, offset);
            Follow(person);
            Place(person);
        }

        /// <summary>A line of people who wait to be let in at <paramref name="head"/> metres along the route.</summary>
        public void Wait(Route route, float head, int people, System.Random random)
        {
            _onFoot.Add(route);
            var queue = new Queue { Route = route, Head = head, NextIn = 3f + (float)random.NextDouble() * 5f };
            for (int i = 0; i < people; i++)
            {
                Person person = Make(random.Next(4) == 0 ? Look.Woman : random.Next(6) == 0 ? Look.Statesman : Look.Man, i % 3 == 1 ? Act.Talk : Act.Idle, random);
                (person.Route, person.Along) = (route, head - i * QueueGap);
                person.Offset = (float)(random.NextDouble() - 0.5) * 0.5f;
                Follow(person);
                person.Yaw += (float)(random.NextDouble() - 0.5) * 70f;
                Place(person);
                queue.Line.Add(person);
            }

            _queues.Add(queue);
        }

        /// <summary>A horse before a cart, with its driver at its head.</summary>
        public void Drive(Route route, float along, Mesh[] cart, Material[] materials, Mesh wheel, float wheelHigh, System.Random random)
        {
            _driven.Add(route);
            Person horse = Make(Look.Horse, Act.Walk, random);
            (horse.Route, horse.Along, horse.Tall, horse.Speed) = (route, along, 1f, 1.32f);
            var wheels = new List<Transform>();
            for (int i = 0; i < cart.Length; i++)
            {
                Transform part = Part("Cart", cart[i], materials[i], horse.Body);
                part.localPosition = new Vector3(0f, 0f, -3.1f);
            }

            foreach (float side in new[] { -1f, 1f })
            {
                Transform part = Part("Wheel", wheel, materials[0], horse.Body);
                part.localPosition = new Vector3(side * 0.92f, wheelHigh, -3.1f);
                wheels.Add(part);
            }

            horse.Wheels = wheels.ToArray();
            var box = horse.Body.gameObject.AddComponent<BoxCollider>();
            (box.center, box.size) = (new Vector3(0f, 0.9f, -1.6f), new Vector3(1.9f, 1.8f, 5.6f));
            horse.Body.gameObject.AddComponent<Rigidbody>().isKinematic = true;
            Follow(horse);
            Place(horse);

            Person driver = Make(Look.Man, Act.Walk, random);
            (driver.Beside, driver.Lead) = (horse, 0.7f);
            (driver.Route, driver.Along, driver.Offset, driver.Speed) = (route, along + driver.Lead, -0.95f, horse.Speed);
            Follow(driver);
            Place(driver);

            Transform Part(string name, Mesh mesh, Material material, Transform on)
            {
                var go = new GameObject(name) { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
                go.transform.SetParent(on, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                return go.transform;
            }
        }

        private Person Make(Look look, Act act, System.Random random)
        {
            if (RomanFigures.Of(look, act, 0) == null)
            {
                act = RomanFigures.Of(look, Act.Idle, 0) != null ? Act.Idle : look == Look.Guard ? Act.Guard : Act.Walk; // he was never taught that
            }

            Person person = New();
            (person.Look, person.Act, person.Range) = (look, act, _reach[2]);
            (person.Phase, person.Tall, person.Speed) = ((float)random.NextDouble(), 0.95f + (float)random.NextDouble() * 0.09f, 1.12f + (float)random.NextDouble() * 0.28f);
            person.Renderer.sharedMaterials = person.Clothes = new[] { _skins[look == Look.Horse ? 0 : random.Next(_skins.Length)], _dyes[random.Next(_dyes.Length)] };
            _people.Add(person);
            return person;
        }

        private Person New()
        {
            var go = new GameObject("Somebody") { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
            go.transform.SetParent(transform, false);
            var person = new Person { Body = go.transform, Filter = go.AddComponent<MeshFilter>(), Renderer = go.AddComponent<MeshRenderer>() };
            person.Renderer.lightProbeUsage = LightProbeUsage.Off;
            person.Renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return person;
        }

        private static void Follow(Person person)
        {
            person.At = person.Route.At(person.Along, out Vector3 way) + new Vector3(way.z, 0f, -way.x) * person.Offset;
            person.Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }

        private void Place(Person person)
        {
            person.Body.localPosition = person.At;
            person.Body.localRotation = Quaternion.Euler(0f, person.Yaw, 0f);
            person.Body.localScale = Vector3.one * person.Tall;
            Record(person, 1);
        }

        // ------------------------------------------------------------------ moving

        private void Update()
        {
            if (_moves == null)
            {
                return; // Advance is called for them
            }

            if (!Application.isPlaying || !_moves())
            {
                Posed = Whole = 0;
                return;
            }

            (Vector3 eye, Vector3 way) = _eyes();
            Advance(Mathf.Min(Time.deltaTime, 0.1f), eye, way);
        }

        /// <summary>Lets <paramref name="seconds"/> pass in the streets, for eyes at this place (in the colosseum's space).</summary>
        public void Advance(float seconds, Vector3 eye, Vector3 looking)
        {
            _clock += seconds;
            _turn++;
            (Posed, Drawn) = (0, 0);
            _near.Clear();
            bool sparing = RomanCityView.Sparing;
            int finer = 0;
            foreach (Queue queue in _queues)
            {
                Shuffle(queue, seconds);
            }

            for (int i = 0; i < _people.Count; i++)
            {
                Person person = _people[i];
                // Those far off take a step every few frames, and then a longer one.
                int every = !sparing || person.Distance < Mathf.Max(_reach[0], SolidWithin) ? 1 : person.Distance < _reach[1] ? 2 : 4;
                person.Moved += seconds;
                if ((_turn + i) % every != 0)
                {
                    Drawn += person.Shown ? 1 : 0;
                    continue;
                }

                if (person.Route != null && !person.Halted)
                {
                    Step(person, person.Moved, eye);
                }

                if (person.Home != null)
                {
                    Vector3 back = Jobs.RaceLane.StepBack(person.Home.Value, Quaternion.Euler(0f, person.Yaw, 0f) * Vector3.forward, eye, GivesWayAt);
                    person.At = Vector3.MoveTowards(person.At, back, GivesWayBy * person.Moved);
                }

                person.Moved = 0f;
                Vector3 off = person.At + Vector3.up - eye;
                float distance = person.Distance = FarSight.Seems(off, looking);
                bool shown = distance < person.Range * (person.Shown ? 1.06f : 1f) && !(Cleared?.Invoke(person.At) ?? false);
                if (shown != person.Shown)
                {
                    person.Shown = shown;
                    person.Body.gameObject.SetActive(shown);
                }

                if (!shown)
                {
                    continue;
                }

                Drawn++;
                if (distance < SolidWithin && person.Look != Look.Horse)
                {
                    _near.Add(person);
                }

                ShadowCastingMode shadows = (!sparing && _reach != ReachInTheStands) || distance < _shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (person.Renderer.shadowCastingMode != shadows)
                {
                    person.Renderer.shadowCastingMode = shadows;
                }

                if (sparing && distance > 5f && Vector3.Dot(off, looking) < distance * -0.1f)
                {
                    continue; // behind him: his shadow may stand still
                }

                int level = !sparing ? 0 : person.Level;
                if (sparing)
                {
                    int wanted = distance < _reach[0] ? 0 : distance < _reach[1] ? 1 : 2;
                    // Finer at once, coarser only when he is clearly past the line.
                    level = level < 0 || wanted < level || (wanted > level && distance > _reach[level] * 1.12f) ? wanted : level;
                    if (person.Slot < 0 && person.Level >= 0 && level < person.Level && ++finer > FinerAtOnce)
                    {
                        level = person.Level;
                    }
                }

                if (person.Slot < 0)
                {
                    Record(person, level);
                }

                person.Body.localPosition = person.At;
                person.Body.localRotation = Quaternion.Euler(0f, person.Yaw, 0f);
            }

            Nearest(eye, looking, seconds);
        }

        private void Step(Person person, float seconds, Vector3 eye)
        {
            person.Route.At(person.Along + 0.9f, out Vector3 way);
            // Nobody walks into the player: he waits until the way is free.
            Vector3 off = eye - person.At;
            float ahead = off.x * way.x + off.z * way.z, aside = Mathf.Abs(off.x * way.z - off.z * way.x);
            bool cart = person.Look == Look.Horse;
            person.Blocked = person.Held || (person.Beside?.Blocked ?? (Mathf.Abs(off.y) < 2.4f && ahead > 0f && ahead < (cart ? 2.6f : 1.1f) && aside < (cart ? 1.1f : 0.5f)));
            person.Blocked |= Cleared != null && !Cleared(person.At) && Cleared(person.At + way * 0.9f);
            if (person.Blocked)
            {
                return;
            }

            person.Along = person.Beside != null ? person.Beside.Along + person.Lead : person.Along + person.Speed * seconds;
            float before = person.Yaw;
            Follow(person);
            person.Yaw = Mathf.MoveTowardsAngle(before, person.Yaw, 200f * seconds);
            if (person.Wheels != null)
            {
                foreach (Transform wheel in person.Wheels)
                {
                    wheel.localRotation = Quaternion.Euler(person.Along / 0.62f * Mathf.Rad2Deg, 0f, 0f);
                }
            }
        }

        /// <summary>The line moves up when the first has gone in; whoever comes out walks to its end.</summary>
        private static void Shuffle(Queue queue, float seconds)
        {
            queue.NextIn -= seconds;
            for (int i = 0; i < queue.Line.Count; i++)
            {
                Person person = queue.Line[i];
                float place = i == 0 ? queue.Head : Mathf.Min(queue.Head, queue.Line[i - 1].Along) - QueueGap * (i == 0 ? 0f : 1f);
                bool behind = person.Along < place - 0.25f || (person.Act == Act.Walk && person.Along < place - 0.03f);
                Act act = behind ? Act.Walk : i % 3 == 1 ? Act.Talk : Act.Idle;
                if (act != person.Act && RomanFigures.Of(person.Look, act, 0) != null)
                {
                    person.Act = act;
                    person.Halted = !behind;
                }

                person.Halted = !behind;
            }

            if (queue.NextIn > 0f || queue.Line.Count == 0 || !queue.Line[0].Halted)
            {
                return;
            }

            // In he goes: a turn of the route farther back he comes out again and walks to the end of the line.
            Person first = queue.Line[0];
            queue.Line.RemoveAt(0);
            first.Along -= queue.Route.Length;
            first.Act = Act.Walk;
            first.Halted = false;
            queue.Line.Add(first);
            queue.NextIn = 5f + first.Phase * 6f;
        }

        // ------------------------------------------------------------------ poses

        /// <summary>Gives him the recorded pose of this moment.</summary>
        private void Record(Person person, int level)
        {
            (Act act, float moment) = Now(person);
            RomanFigures.Clip clip = RomanFigures.Of(person.Look, act, level);
            int frame = Mathf.Min((int)(moment * clip.Frames), clip.Frames - 1);
            if (person.Level == level && person.Frame == frame && ReferenceEquals(person.Filter.sharedMesh, clip.Poses[frame]) && person.Filter.sharedMesh != null)
            {
                return;
            }

            (person.Level, person.Frame) = (level, frame);
            person.Filter.sharedMesh = RomanFigures.PoseOf(clip, frame);
            Posed++;
        }

        /// <summary>What he does this moment, and how far into it he is (0 to 1).</summary>
        private (Act act, float moment) Now(Person person)
        {
            Act act = person.Act;
            if (person.Free)
            {
                return (act, person.Moment);
            }

            if (person.Blocked)
            {
                act = RomanFigures.Of(person.Look, Act.Idle, 0) != null ? Act.Idle : Act.Guard;
                if (RomanFigures.Of(person.Look, act, 0) == null)
                {
                    return (person.Act, Mathf.Repeat(person.Phase, 1f)); // a horse just stands
                }
            }

            bool walks = person.Route != null && !person.Halted && !person.Blocked;
            return (act, Mathf.Repeat(_clock / RomanFigures.Of(person.Look, act, 0).Seconds * (walks ? person.Speed / 1.25f : 1f) + person.Phase, 1f));
        }

        /// <summary>The few who are closest are whole, move smoothly and can be bumped into.</summary>
        private void Nearest(Vector3 eye, Vector3 looking, float seconds)
        {
            // Whoever has a model keeps it a little longer, or two at the same distance would take turns.
            _near.Sort((a, b) => (a.Distance - (a.Slot >= 0 ? Stays : 0f)).CompareTo(b.Distance - (b.Slot >= 0 ? Stays : 0f)));
            foreach (RomanCloseUp whole in _whole)
            {
                if (whole.Who != null && (_near.IndexOf(whole.Who) is int place && (place < 0 || place >= CloseUps)))
                {
                    Release(whole);
                }
            }

            for (int k = 0; k < Mathf.Min(CloseUps, _near.Count); k++)
            {
                for (int i = 0; _near[k].Slot < 0 && i < CloseUps; i++)
                {
                    if (_whole[i].Who == null)
                    {
                        (_whole[i].Who, _near[k].Slot) = (_near[k], i);
                    }
                }
            }

            Whole = 0;
            foreach (RomanCloseUp whole in _whole)
            {
                Person person = whole.Who;
                whole.Stand(person);
                if (person == null)
                {
                    continue;
                }

                Vector3 off = person.At + Vector3.up - eye;
                bool shown = person.Distance < (whole.Shown ? CloseBeyond : CloseWithin) && (person.Distance < 4f || Vector3.Dot(off, looking) > person.Distance * -0.1f);
                (Act act, float moment) = Now(person);
                RomanFigures.Move move = shown ? RomanFigures.MoveOf(person.Look, act) : null;
                if (move == null)
                {
                    whole.Show(null, 0f, person);
                    Record(person, 0);
                    continue;
                }

                whole.Show(move, moment, person, _clock, seconds);
                person.Frame = -1;
                Posed++;
                Whole++;
            }
        }

        /// <summary>He is one of the many again.</summary>
        private void Release(RomanCloseUp whole)
        {
            Person person = whole.Who;
            whole.Show(null, 0f, person);
            Record(person, 0);
            person.Slot = -1;
            whole.Who = null;
            whole.Stand(null);
        }
    }
}
