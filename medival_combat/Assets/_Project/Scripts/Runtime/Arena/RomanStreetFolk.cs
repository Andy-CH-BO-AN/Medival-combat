using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The people in the streets of the Roman city. There is no <see cref="Animator"/> and no skinning: each
    /// movement was recorded beforehand as a row of poses (<c>scripts/gen-street-folk.py</c>), all who do the same
    /// share the same meshes, and moving somebody means giving him the next one. The farther off he is, the coarser
    /// his meshes and the fewer poses a second he gets. The few nearest are blended from pose to pose, so that
    /// they move smoothly, and only they are solid.
    ///
    /// Everything stops when <see cref="RomanCityView.CityMoves"/> says that nobody is out there to see it.
    /// </summary>
    public sealed class RomanStreetFolk : MonoBehaviour
    {
        // In the order of LOOKS and ACTS in the script.
        public enum Look { Man, Statesman, Woman, Guard, Fighter, Horse }
        public enum Act { Idle, Talk, Sit, Sell, Walk, Carry, Strike, Guard }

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
        }

        /// <summary>A closed way that people walk round, always in the same direction.</summary>
        public sealed class Route
        {
            private readonly Vector3[] _points;
            private readonly float[] _at;
            public float Length { get; }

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

        private sealed class Person
        {
            public Look Look;
            public Act Act;
            public Vector3 At;
            public float Yaw, Phase, Tall, Along, Speed, Offset, Range;
            public Route Route;
            public Transform Body;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public int Level = -1, Frame = -1, Slot = -1;
            public bool Shown = true, Halted, Blocked;
            /// <summary>Whom he walks beside, and how far ahead of him (m).</summary>
            public Person Beside;
            public float Lead;
            public float Moved, Distance;
            /// <summary>What he pulls: a cart that rolls along behind.</summary>
            public Transform[] Wheels;
        }

        private sealed class Clip
        {
            /// <summary>Points as they are drawn; several can share a place, and only places were recorded.</summary>
            public int Frames, Points, Places, At;
            public float Seconds;
            public Vector2[] Uv;
            public int[] Place;
            public int[] SkinCorners, ClothCorners;
            public Mesh[] Poses;
        }

        /// <summary>A mesh of its own for somebody close by, blended between two poses.</summary>
        private sealed class Slot
        {
            public Mesh Mesh;
            public Clip Clip;
            public Person Who;
            public Vector3[] Points, Normals, Places, Ways;
            public CapsuleCollider Body;
        }

        /// <summary>The three levels of a figure end at these distances (m).</summary>
        public static readonly float[] Reach = { 15f, 45f, 150f };
        private const float SmoothWithin = 10f, SolidWithin = 14f, IndoorsWithin = 17f, ShadowWithin = 32f;
        private const int Slots = 6;
        private const float QueueGap = 0.95f;

        private static readonly Dictionary<int, Clip> Clips = new Dictionary<int, Clip>();
        private static byte[] _data;
        private const int Magic = 0x4B4C4F46; // "FOLK"
        private static TextAsset _read;

        private readonly List<Person> _people = new List<Person>();
        private readonly List<Queue> _queues = new List<Queue>();
        private readonly List<Person> _near = new List<Person>();
        private Slot[] _slots;
        private Material _plain;
        private Material[] _dyes = Array.Empty<Material>();
        private RomanCityView _view;
        private float _clock;
        private int _turn;

        public int Count => _people.Count;
        /// <summary>How many were given a new pose in the last frame, and how many are drawn at all.</summary>
        public int Posed { get; private set; }
        public int Drawn { get; private set; }
        /// <summary>Moves on whenever the streets do.</summary>
        public float Clock => _clock;

        // Undyed wool, and what a town could pay for: madder, weld, woad, walnut.
        private static readonly Color[] Dyes =
        {
            new Color(1.15f, 1.10f, 0.98f), new Color(1.02f, 0.92f, 0.74f), new Color(0.80f, 0.30f, 0.22f), new Color(0.98f, 0.70f, 0.32f), new Color(0.42f, 0.52f, 0.66f),
            new Color(0.62f, 0.46f, 0.34f), new Color(0.56f, 0.62f, 0.42f), new Color(1.10f, 0.98f, 0.88f), new Color(0.72f, 0.40f, 0.44f),
        };

        internal bool Begin(RomanCityView view, TextAsset recorded, Material material)
        {
            if (!Read(recorded))
            {
                return false;
            }

            _view = view;
            _plain = Tinted(material, Color.white);
            _dyes = Array.ConvertAll(Dyes, dye => Tinted(material, dye));
            _slots = new Slot[Slots];
            for (int i = 0; i < Slots; i++)
            {
                var go = new GameObject("Near " + i) { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
                go.transform.SetParent(transform, false);
                var body = go.AddComponent<CapsuleCollider>();
                (body.radius, body.height, body.center, body.enabled) = (0.27f, 1.7f, new Vector3(0f, 0.85f, 0f), false);
                go.AddComponent<Combat.Surface>().Kind = Combat.SurfaceKind.Straw;
                var mesh = new Mesh { name = "Rome_Near", hideFlags = HideFlags.DontSave };
                mesh.MarkDynamic();
                _slots[i] = new Slot { Mesh = mesh, Body = body };
            }

            return true;

            // Without colours of its own a mesh is drawn as white, which the shader takes for twice as bright.
            static Material Tinted(Material of, Color dye) => new Material(of) { hideFlags = HideFlags.DontSave, color = new Color(dye.r * 0.5f, dye.g * 0.5f, dye.b * 0.5f, 1f) };
        }

        private void OnDestroy()
        {
            Scrap(_plain);
            foreach (Material dye in _dyes ?? Array.Empty<Material>())
            {
                Scrap(dye);
            }

            foreach (Slot slot in _slots ?? Array.Empty<Slot>())
            {
                Scrap(slot.Mesh);
            }

            static void Scrap(UnityEngine.Object of)
            {
                if (Application.isPlaying)
                {
                    Destroy(of);
                }
                else
                {
                    DestroyImmediate(of);
                }
            }
        }

        // ------------------------------------------------------------------ who is there

        /// <summary>Somebody who stays where he is.</summary>
        public void Stand(Post post, System.Random random)
        {
            Person person = Make(post.Look, post.Act, random);
            person.At = post.At + Vector3.up * (post.Act == Act.Sit ? post.Seat - 0.47f : 0f);
            person.Yaw = post.Yaw;
            person.Range = post.Indoors ? IndoorsWithin : Reach[2];
            Place(person);
        }

        /// <summary>Somebody who walks round and round, <paramref name="offset"/> metres to the right of the line.</summary>
        public void Walk(Look look, bool loaded, Route route, float along, float offset, System.Random random)
        {
            Person person = Make(look, loaded ? Act.Carry : Act.Walk, random);
            (person.Route, person.Along, person.Offset) = (route, along, offset);
            Follow(person);
            Place(person);
        }

        /// <summary>A line of people who wait to be let in at <paramref name="head"/> metres along the route.</summary>
        public void Wait(Route route, float head, int people, System.Random random)
        {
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
            if (Of(look, act, 0) == null)
            {
                act = Of(look, Act.Idle, 0) != null ? Act.Idle : look == Look.Guard ? Act.Guard : Act.Walk; // he was never taught that
            }

            var go = new GameObject(look.ToString()) { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
            go.transform.SetParent(transform, false);
            var person = new Person
            {
                Look = look, Act = act, Phase = (float)random.NextDouble(), Tall = 0.95f + (float)random.NextDouble() * 0.09f, Speed = 1.12f + (float)random.NextDouble() * 0.28f, Range = Reach[2],
                Body = go.transform, Filter = go.AddComponent<MeshFilter>(), Renderer = go.AddComponent<MeshRenderer>(),
            };
            person.Renderer.sharedMaterials = new[] { _plain, _dyes[random.Next(_dyes.Length)] };
            person.Renderer.lightProbeUsage = LightProbeUsage.Off;
            person.Renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            _people.Add(person);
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
            Pose(person, Of(person.Look, person.Act, 1), 1, 0);
        }

        // ------------------------------------------------------------------ moving

        private void Update()
        {
            if (_view == null || !_view.CityMoves || !Application.isPlaying)
            {
                Posed = 0;
                return;
            }

            Advance(Mathf.Min(Time.deltaTime, 0.1f), _view.Eye, _view.Looking);
        }

        /// <summary>Lets <paramref name="seconds"/> pass in the streets, for eyes at this place (in the colosseum's space).</summary>
        public void Advance(float seconds, Vector3 eye, Vector3 looking)
        {
            _clock += seconds;
            _turn++;
            (Posed, Drawn) = (0, 0);
            _near.Clear();
            bool sparing = RomanCityView.Sparing;
            foreach (Queue queue in _queues)
            {
                Shuffle(queue, seconds);
            }

            for (int i = 0; i < _people.Count; i++)
            {
                Person person = _people[i];
                // Those far off take a step every few frames, and then a longer one.
                int every = !sparing || person.Distance < Reach[0] ? 1 : person.Distance < Reach[1] ? 2 : 4;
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

                person.Moved = 0f;
                Vector3 off = person.At + Vector3.up - eye;
                float distance = person.Distance = off.magnitude;
                bool shown = distance < person.Range * (person.Shown ? 1.06f : 1f);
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

                if (sparing && distance > 5f && Vector3.Dot(off, looking) < distance * -0.1f)
                {
                    continue; // behind him: his shadow may stand still
                }

                int level = !sparing ? 0 : person.Level;
                if (sparing)
                {
                    int wanted = distance < Reach[0] ? 0 : distance < Reach[1] ? 1 : 2;
                    // Finer at once, coarser only when he is clearly past the line.
                    level = level < 0 || wanted < level || (wanted > level && distance > Reach[level] * 1.12f) ? wanted : level;
                }

                if (person.Slot < 0)
                {
                    (Clip clip, float at) = Now(person, level);
                    Pose(person, clip, level, (int)at);
                }

                ShadowCastingMode shadows = !sparing || distance < ShadowWithin ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (person.Renderer.shadowCastingMode != shadows)
                {
                    person.Renderer.shadowCastingMode = shadows;
                }

                person.Body.localPosition = person.At;
                person.Body.localRotation = Quaternion.Euler(0f, person.Yaw, 0f);
            }

            Nearest(eye, looking);
        }

        private void Step(Person person, float seconds, Vector3 eye)
        {
            person.Route.At(person.Along + 0.9f, out Vector3 way);
            // Nobody walks into the player: he waits until the way is free.
            Vector3 off = eye - person.At;
            float ahead = off.x * way.x + off.z * way.z, aside = Mathf.Abs(off.x * way.z - off.z * way.x);
            bool cart = person.Look == Look.Horse;
            person.Blocked = person.Beside?.Blocked ?? (Mathf.Abs(off.y) < 2.4f && ahead > 0f && ahead < (cart ? 2.6f : 1.1f) && aside < (cart ? 1.1f : 0.5f));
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
                if (act != person.Act && Of(person.Look, act, 0) != null)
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

        private void Pose(Person person, Clip clip, int level, int frame)
        {
            if (person.Level == level && person.Frame == frame && person.Filter.sharedMesh != null && ReferenceEquals(person.Filter.sharedMesh, clip.Poses[frame]))
            {
                return;
            }

            (person.Level, person.Frame) = (level, frame);
            person.Filter.sharedMesh = PoseOf(clip, frame);
            Posed++;
        }

        /// <summary>What he does this moment, and how many frames into it he is.</summary>
        private (Clip clip, float at) Now(Person person, int level)
        {
            bool walks = person.Route != null && !person.Halted && !person.Blocked;
            Clip clip = person.Blocked ? Of(person.Look, Act.Idle, level) : null;
            if (person.Blocked && clip == null)
            {
                clip = Of(person.Look, person.Act, level);
                return (clip, person.Phase * clip.Frames % clip.Frames); // a horse just stands
            }

            clip ??= Of(person.Look, person.Act, level);
            return (clip, Mathf.Repeat(_clock / clip.Seconds * (walks ? person.Speed / 1.25f : 1f) + person.Phase, 1f) * clip.Frames % clip.Frames);
        }

        /// <summary>The few who are closest move smoothly, in meshes of their own, and can be bumped into.</summary>
        private void Nearest(Vector3 eye, Vector3 looking)
        {
            _near.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            for (int i = 0; i < Slots; i++)
            {
                Slot slot = _slots[i];
                if (slot.Who != null && (_near.IndexOf(slot.Who) is int place && (place < 0 || place >= Slots)))
                {
                    // Before the mesh becomes somebody else.
                    (Clip clip, float at) = Now(slot.Who, 0);
                    Pose(slot.Who, clip, 0, (int)at);
                    slot.Who.Slot = -1;
                    slot.Who = null;
                }
            }

            for (int k = 0; k < Mathf.Min(Slots, _near.Count); k++)
            {
                Person person = _near[k];
                if (person.Slot >= 0)
                {
                    continue;
                }

                for (int i = 0; i < Slots; i++)
                {
                    if (_slots[i].Who == null)
                    {
                        (_slots[i].Who, person.Slot) = (person, i);
                        break;
                    }
                }
            }

            foreach (Slot slot in _slots)
            {
                Person person = slot.Who;
                if (slot.Body.enabled != (person != null))
                {
                    slot.Body.enabled = person != null;
                }

                if (person == null)
                {
                    continue;
                }

                slot.Body.transform.localPosition = person.At;
                (Clip clip, float t) = Now(person, 0);
                int frame = (int)t;
                Vector3 off = person.At + Vector3.up - eye;
                if (person.Distance > SmoothWithin || (person.Distance > 3f && Vector3.Dot(off, looking) < 0f))
                {
                    Pose(person, clip, 0, frame);
                    continue;
                }

                Blend(slot, clip, frame, (frame + 1) % clip.Frames, t - Mathf.Floor(t));
                person.Filter.sharedMesh = slot.Mesh;
                (person.Level, person.Frame) = (0, -1);
                Posed++;
            }
        }

        private static void Blend(Slot slot, Clip clip, int from, int to, float t)
        {
            if (slot.Clip != clip)
            {
                slot.Clip = clip;
                slot.Points = new Vector3[clip.Points];
                slot.Normals = new Vector3[clip.Points];
                slot.Places = new Vector3[clip.Places];
                slot.Ways = new Vector3[clip.Places];
                slot.Mesh.Clear();
                Decode(clip, from, slot.Points, slot.Normals);
                slot.Mesh.SetVertices(slot.Points);
                Finish(slot.Mesh, clip);
            }

            byte[] data = _data;
            int a = clip.At + from * clip.Places * 9, b = clip.At + to * clip.Places * 9;
            float s = 1f / 12000f, u = (1f - t) * s, v = t * s;
            for (int i = 0; i < clip.Places; i++, a += 9, b += 9)
            {
                slot.Places[i] = new Vector3(
                    (short)(data[a] | data[a + 1] << 8) * u + (short)(data[b] | data[b + 1] << 8) * v,
                    (short)(data[a + 2] | data[a + 3] << 8) * u + (short)(data[b + 2] | data[b + 3] << 8) * v,
                    (short)(data[a + 4] | data[a + 5] << 8) * u + (short)(data[b + 4] | data[b + 5] << 8) * v);
                slot.Ways[i] = new Vector3((sbyte)data[a + 6], (sbyte)data[a + 7], (sbyte)data[a + 8]) * (1f / 127f);
            }

            int[] place = clip.Place;
            for (int i = 0; i < place.Length; i++)
            {
                slot.Points[i] = slot.Places[place[i]];
                slot.Normals[i] = slot.Ways[place[i]];
            }

            slot.Mesh.SetVertices(slot.Points);
            slot.Mesh.SetNormals(slot.Normals);
        }

        // ------------------------------------------------------------------ the recording

        private static Clip Of(Look look, Act act, int level) => Clips.TryGetValue((int)look * 1000 + (int)act * 10 + level, out Clip clip) ? clip : null;

        private static bool Read(TextAsset recorded)
        {
            if (ReferenceEquals(_read, recorded) && _data != null && Clips.Count > 0)
            {
                return true;
            }

            _read = recorded;
            _data = recorded.bytes;
            Clips.Clear();
            using var reader = new System.IO.BinaryReader(new System.IO.MemoryStream(_data));
            if (_data.Length < 12 || reader.ReadInt32() != Magic || reader.ReadInt32() != 1)
            {
                Debug.LogError("StreetFolk.bytes is not what gen-street-folk.py writes; was it fetched with git lfs pull?");
                return false;
            }

            for (int count = reader.ReadInt32(); count > 0; count--)
            {
                int look = reader.ReadByte(), act = reader.ReadByte(), level = reader.ReadByte();
                var clip = new Clip { Frames = reader.ReadByte(), Seconds = reader.ReadSingle(), Points = reader.ReadUInt16(), Places = reader.ReadUInt16() };
                int skin = reader.ReadUInt16(), cloth = reader.ReadUInt16();
                (clip.Uv, clip.Place) = (new Vector2[clip.Points], new int[clip.Points]);
                for (int i = 0; i < clip.Points; i++)
                {
                    clip.Place[i] = reader.ReadUInt16();
                    clip.Uv[i] = new Vector2(reader.ReadUInt16() / 65535f, reader.ReadUInt16() / 65535f);
                }

                clip.SkinCorners = Corners(skin);
                clip.ClothCorners = Corners(cloth);
                clip.At = (int)reader.BaseStream.Position;
                clip.Poses = new Mesh[clip.Frames];
                reader.BaseStream.Position += clip.Frames * clip.Places * 9;
                Clips[look * 1000 + act * 10 + level] = clip;
            }

            return true;

            int[] Corners(int n)
            {
                var corners = new int[n];
                for (int i = 0; i < n; i++)
                {
                    corners[i] = reader.ReadUInt16();
                }

                return corners;
            }
        }

        /// <summary>One pose as a mesh, made when somebody first strikes it and kept from then on.</summary>
        private static Mesh PoseOf(Clip clip, int frame)
        {
            Mesh mesh = clip.Poses[frame];
            if (mesh != null)
            {
                return mesh;
            }

            var points = new Vector3[clip.Points];
            var normals = new Vector3[clip.Points];
            Decode(clip, frame, points, normals);
            clip.Poses[frame] = mesh = new Mesh { name = "Rome_Pose", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            Finish(mesh, clip);
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static void Decode(Clip clip, int frame, Vector3[] points, Vector3[] normals)
        {
            for (int i = 0; i < clip.Points; i++)
            {
                int at = clip.At + (frame * clip.Places + clip.Place[i]) * 9;
                points[i] = new Vector3((short)(_data[at] | _data[at + 1] << 8), (short)(_data[at + 2] | _data[at + 3] << 8), (short)(_data[at + 4] | _data[at + 5] << 8)) * (1f / 12000f);
                normals[i] = new Vector3((sbyte)_data[at + 6], (sbyte)_data[at + 7], (sbyte)_data[at + 8]) * (1f / 127f);
            }
        }

        private static void Finish(Mesh mesh, Clip clip)
        {
            mesh.SetUVs(0, clip.Uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(clip.SkinCorners, 0, false);
            mesh.SetTriangles(clip.ClothCorners, 1, false);
            mesh.bounds = new Bounds(new Vector3(0f, 0.95f, 0f), new Vector3(2.6f, 2.8f, 2.8f)); // one for all poses
        }
    }
}
