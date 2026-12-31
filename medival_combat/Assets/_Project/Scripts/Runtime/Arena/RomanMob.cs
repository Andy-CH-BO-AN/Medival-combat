using System;
using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Mounts;
using UnityEngine;
using Act = MedievalCombat.Arena.RomanStreetFolk.Act;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;
using Person = MedievalCombat.Arena.RomanStreetFolk.Person;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Whoever strikes a citizen has the whole Roman city against him, wherever in it he goes: everybody he comes
    /// within <see cref="JoinsWithin"/> of drops what he is at, draws and runs at him, and whoever has joined stays
    /// at it until he is down. There is no limit to how many.
    ///
    /// So that it can be all of them, most only run and shout: they are the people of the streets with their
    /// recorded movements (<see cref="RomanStreetFolk"/>), moved about here (RomanMob.Crowding.cs). Those who get to
    /// him turn into fighters like any other (<see cref="RomanFighter"/>), <see cref="AtOnce"/> of them at a time;
    /// when one falls the next in the ring takes his place. Before anybody has been struck, those in the way of a
    /// blow, an arrow or a horse turn into fighters too, so that it strikes a body.
    /// </summary>
    public sealed partial class RomanMob : MonoBehaviour
    {
        /// <summary>So near he has to come for somebody to join in (m, on the ground plan). In the stands, where they sit shoulder to shoulder, whoever has a face: <see cref="ColosseumNearPublic.Within"/>.</summary>
        public const float JoinsWithin = TownVillagerBrain.JoinsWithin;
        /// <summary>So many can strike and be struck at a time; all others crowd round them until there is room.</summary>
        public const int AtOnce = 24;
        /// <summary>Some more, for whoever is shot at or ridden down farther off.</summary>
        private const int Spare = 6;
        /// <summary>This many floors up or down somebody still hears of it (m).</summary>
        private const float Floors = 14f;
        /// <summary>So often it is looked who has come near (s).</summary>
        private const float LooksEvery = 0.2f;
        /// <summary>Out of the ring into the fight from this near (m).</summary>
        private const float StepsInWithin = 6.5f;
        /// <summary>Missed, they stand there this long before they go on with their day (s).</summary>
        private const float Wonders = 2.5f;
        /// <summary>A blow is meant for whoever stands within its reach and this much more (m), and this far to either side of where he looks (cosine).</summary>
        private const float BlowReach = 1.2f, BlowAside = 0.35f;
        /// <summary>A horse that goes this fast (m/s) runs down whoever is this near before it (m).</summary>
        private const float RidesDownFrom = 2f, RidesDownWithin = 5f;
        private const float GetsUp = 0.45f;

        private enum Mood
        {
            /// <summary>He has heard something, but not yet understood.</summary>
            Hears,
            /// <summary>He turns to look.</summary>
            Turns,
            Draws,
            /// <summary>He has no sword to draw, and curses first.</summary>
            Curses,
            /// <summary>At him, or round him with all the others.</summary>
            Hunts,
        }

        /// <summary>One of those who are after him.</summary>
        private sealed class One
        {
            public Person Who;
            public RomanFighter Body;
            public Mood Mood;
            public float Since, Until;
            public bool FromStands, Fallen, Sat;
            public float Pace, Distance, NextLook, Owed, Real;
            public bool Runs, Straight;
            /// <summary>What he has let go of.</summary>
            public GameObject Load;
            public Vector3 Goes;
            public readonly List<Vector3> Way = new List<Vector3>();
        }

        private readonly List<One> _all = new List<One>();
        private readonly List<Person> _found = new List<Person>();
        private readonly List<RomanFighter> _idle = new List<RomanFighter>(), _coming = new List<RomanFighter>();
        private readonly Dictionary<Look, GameObject> _patterns = new Dictionary<Look, GameObject>();
        private readonly List<GameObject> _dropped = new List<GameObject>();
        private static readonly Look[] Looks = { Look.Man, Look.Woman, Look.Guard, Look.Statesman, Look.Fighter };
        private static readonly float[] Heights = { 1f, 0.965f, 1.03f, 0.985f, 1.015f };

        private Colosseum _colosseum;
        private Func<MeleeCombatant> _who;
        private Transform _space, _asleep;
        private RomanStreetFolk _crowd;
        private RomanCitizens _citizens;
        private Fallen _fallen;
        private CombatAudio _audio;
        private MeleeCombatant _player;
        private PlayerVitals _vitals;
        private System.Random _luck = new System.Random(4711);
        private NavGround _ground;
        private bool _preparing, _far, _quits;
        private int _built;
        private float _nextLook, _nextShout, _nextRoar, _blowUntil;

        /// <summary>Somebody asks for the way through the city: the ground is worked out though the player is still on the sand.</summary>
        public bool WaysAreAskedFor { get; set; }
        /// <summary>The city is after him.</summary>
        public bool IsRoused { get; private set; }
        /// <summary>For every kind of citizen there is somebody waiting to step in.</summary>
        public bool IsReady { get; private set; }
        /// <summary>How many are after him, the fallen not counted; and how many of them can strike and be struck.</summary>
        public int Hunters { get; private set; }
        public int Fighters { get; private set; }
        /// <summary>How many have fallen since the city was last at peace.</summary>
        public int Dead { get; private set; }

        /// <param name="who">The player as he is now: he may change his body.</param>
        public void Begin(Colosseum colosseum, Func<MeleeCombatant> who)
        {
            (_colosseum, _who, _citizens) = (colosseum, who, RomanCitizens.Found);
        }

        private void OnApplicationQuit() => _quits = true;

        private void OnDestroy()
        {
            Follow(null);
            if (_space != null && !_quits && gameObject.scene.isLoaded)
            {
                StandDown(); // the city goes on without it
                Destroy(_space.gameObject);
            }

            if (_preparing || (_ground != null && NavGround.Current == _ground))
            {
                NavGround.Clear();
            }
        }

        // ------------------------------------------------------------------ every frame

        private void Update()
        {
            if (_colosseum == null || _citizens == null || _colosseum.Folk == null || !_colosseum.CityStands)
            {
                return; // nobody is out yet
            }

            if (_crowd == null && !Gather())
            {
                enabled = false;
                return;
            }

            MeleeCombatant player = _who();
            if (player != _player)
            {
                Follow(player);
            }

            if (_player == null)
            {
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            Vector3 at = _space.InverseTransformPoint(_player.transform.position);
            C.Locate(at.x, at.z, out _, out float d);
            bool near = d > -8f || IsRoused; // on his way out, or up into the stands
            if ((near || WaysAreAskedFor) && _ground == null && !_preparing)
            {
                StartCoroutine(LearnTheGround());
            }

            if (d > C.OuterD && !_far && _ground != null && !_preparing && _colosseum.CountryOpen)
            {
                StartCoroutine(LearnTheCountry());
            }

            if (near)
            {
                Muster();
            }

            bool inStands = _colosseum.IsInTheStands(at);
            ExpectBlows(at);
            if (IsRoused)
            {
                if (Time.time >= _nextLook)
                {
                    _nextLook = Time.time + LooksEvery;
                    CallThoseNear(at, inStands);
                }

                Crowd(at, inStands, dt);
                StepIn(inStands);
                Roar(at);
            }
            else
            {
                GoOn();
            }

            CountHeads();
            RomanCityView view = _colosseum.City;
            _crowd.Advance(dt, view.Eye, view.Looking);
        }

        private bool Gather()
        {
            var go = new GameObject("Mob") { hideFlags = HideFlags.DontSave, layer = _colosseum.Folk.gameObject.layer };
            _space = go.transform;
            _space.SetParent(_colosseum.Generated, false);
            _asleep = new GameObject("Patterns") { hideFlags = HideFlags.DontSave }.transform;
            _asleep.gameObject.SetActive(false);
            _asleep.SetParent(_space, false);
            _crowd = go.AddComponent<RomanStreetFolk>();
            _fallen = go.AddComponent<Fallen>();
            _fallen.MenOnly = true; // the player's horse gets up again
            RomanCityView view = _colosseum.City;
            return _colosseum.Join(_crowd, () => (view.Eye, view.Looking));
        }

        private IEnumerator LearnTheGround()
        {
            _preparing = true;
            // Twice a man's radius is two grains of this: no doorway is lost.
            var bounds = new Bounds(new Vector3(0f, 9f, 0f), new Vector3(2f * (L.ArenaA + C.WalkD + 3f), 46f, 2f * (L.ArenaB + C.WalkD + 3f)));
            if (_colosseum.RingOpen)
            {
                bounds = InvasionRoads.Ground; // he can run out into the country
            }

            bounds.center = _space.TransformPoint(bounds.center);
            yield return NavGround.Prepare(bounds, onFootOnly: true, grain: 0.19f, onFoot: _colosseum.SeatSlopes);
            _preparing = false;
            _ground = NavGround.Current;
        }

        /// <summary>He is on his way out, and nothing bars it: all the land out there, which takes longer. Until then what is known has to do.</summary>
        private IEnumerator LearnTheCountry()
        {
            _far = _preparing = true;
            Bounds bounds = C.Country;
            bounds.center = _space.TransformPoint(bounds.center);
            yield return NavGround.Prepare(bounds, onFootOnly: true, grain: 0.19f, onFoot: _colosseum.SeatSlopes, meanwhile: true);
            _preparing = false;
            _ground = NavGround.Current;
        }

        // ------------------------------------------------------------------ the player

        private void Follow(MeleeCombatant player)
        {
            if (_player != null)
            {
                _player.SwingStarted -= OnSwing;
                _player.ThrustStarted -= OnBlow;
                _player.BashStarted -= OnBlow;
                _player.KickStarted -= OnBlow;
                _player.ShotFired -= OnShot;
                if (_vitals != null)
                {
                    _vitals.Respawned -= OnPlayerBack;
                }
            }

            _player = player;
            _vitals = null;
            if (player == null)
            {
                return;
            }

            player.SwingStarted += OnSwing;
            player.ThrustStarted += OnBlow;
            player.BashStarted += OnBlow;
            player.KickStarted += OnBlow;
            player.ShotFired += OnShot;
            if (player.TryGetComponent(out _vitals))
            {
                _vitals.Respawned += OnPlayerBack;
            }

            if (IsRoused)
            {
                foreach (One one in _all)
                {
                    if (one.Body != null)
                    {
                        one.Body.Brain.Provoke(player.transform); // other clothes do not fool them
                    }
                }
            }
        }

        private void OnPlayerBack(PlayerVitals vitals) => StandDown();

        private bool IsPlayers(GameObject attacker)
        {
            if (attacker == null || _player == null)
            {
                return false;
            }

            return attacker.GetComponentInParent<MeleeCombatant>() == _player
                || (_player.Ride != null && attacker.GetComponentInParent<Mount>() == _player.Ride);
        }

        private void OnStruck(Health health, HitInfo hit)
        {
            if (IsPlayers(hit.Attacker) && !_player.IsDead)
            {
                Rouse();
            }
        }

        /// <summary>One of them was struck. From now on he is the enemy of the whole city.</summary>
        public void Rouse()
        {
            if (IsRoused)
            {
                return;
            }

            IsRoused = true;
            Dead = 0;
            _nextLook = 0f;
            _nextRoar = Time.time + 1.2f;
            foreach (One one in _all)
            {
                one.Mood = Mood.Hunts;
                if (one.Body != null)
                {
                    one.Body.Brain.Provoke(_player.transform);
                }
            }
        }

        /// <summary>
        /// He is back on the sand, and nobody sees the streets: everybody is where he was before, but those who fell.
        /// </summary>
        private void StandDown()
        {
            foreach (One one in _all)
            {
                if (one.Fallen)
                {
                    _colosseum.Folk.Forget(one.Who); // his body goes with the others
                    continue;
                }

                Person person = one.Who;
                if (one.Body != null)
                {
                    RomanFighter body = one.Body;
                    Unhook(one);
                    body.Self.Health.Revive();
                    body.StandDown(null);
                    _idle.Add(body);
                    _crowd.Return(person);
                }

                if (one.FromStands)
                {
                    _crowd.StepAside(person);
                    _colosseum.NearPublic.SitDown(person);
                    Destroy(person.Body.gameObject);
                }
                else
                {
                    _colosseum.Folk.TakeBack(person, _crowd);
                }
            }

            _all.Clear();
            foreach (GameObject thing in _dropped)
            {
                Destroy(thing);
            }

            _dropped.Clear();
            _fallen.Clear();
            IsRoused = false;
        }

        // ------------------------------------------------------------------ joining

        private void CallThoseNear(Vector3 at, bool inStands)
        {
            if (_player.IsDead)
            {
                return; // it is over
            }

            _found.Clear();
            _colosseum.Folk.Around(at, JoinsWithin, Floors, _found);
            foreach (Person person in _found)
            {
                Join(person, false);
            }

            if (inStands && _colosseum.NearPublic != null)
            {
                _found.Clear();
                _colosseum.NearPublic.CallAway(at, ColosseumNearPublic.Beyond, _crowd, _found);
                foreach (Person person in _found)
                {
                    Join(person, true);
                }
            }
        }

        private One Join(Person person, bool fromStands)
        {
            var one = new One
            {
                Who = person, FromStands = fromStands, Mood = Mood.Hears, Since = Time.time, Pace = PaceOf(person.Look) * Range(0.93f, 1.08f),
                Sat = person.Act is Act.Sit or Act.Rest or Act.Clap or Act.Fist,
            };
            // Nobody understands at once, and those farther off hear of it later.
            one.Until = Time.time + Range(0.1f, 0.5f) + Mathf.Min(person.Distance, 45f) / 45f;
            if (!fromStands)
            {
                _colosseum.Folk.CallAway(person, _crowd);
            }

            _all.Add(one);
            return one;
        }

        /// <summary>He lets go of the sack or the jar he carries.</summary>
        private GameObject Drop(Person person, RomanStreetFolk.Pose pose)
        {
            RomanFigures.Move move = RomanFigures.MoveOf(person.Look, Act.Carry);
            Mesh load = RomanFigures.LoadOf(move, person.Look);
            if (load == null)
            {
                return null;
            }

            int held = RomanFigures.Bones + (person.Look == Look.Man ? 2 : 0);
            Quaternion facing = Quaternion.Euler(0f, person.Yaw, 0f);
            var go = new GameObject("Dropped") { hideFlags = HideFlags.DontSave, layer = _space.gameObject.layer };
            go.transform.SetParent(_space, false);
            go.transform.SetLocalPositionAndRotation(person.At + facing * pose.At[held] * person.Tall, facing * pose.Turned[held]);
            go.transform.localScale = Vector3.one * person.Tall;
            go.AddComponent<MeshFilter>().sharedMesh = load;
            go.AddComponent<MeshRenderer>().sharedMaterial = person.Clothes[0];
            var box = go.AddComponent<BoxCollider>();
            (box.center, box.size) = (load.bounds.center, load.bounds.size * 0.8f);
            go.AddComponent<Surface>().Kind = SurfaceKind.Straw;
            var body = go.AddComponent<Rigidbody>();
            body.mass = 18f;
            body.angularVelocity = facing * new Vector3(Range(0.5f, 2f), 0f, Range(-1f, 1f));
            _dropped.Add(go);
            return go;
        }

        private static float PaceOf(Look look) => look switch
        {
            Look.Guard => 5.9f,
            Look.Fighter => 6.2f,
            Look.Statesman => 4.6f,
            Look.Woman => 4.7f,
            _ => 5.8f,
        };

        // ------------------------------------------------------------------ blows that are on their way

        private void OnSwing(SwingDirection direction) => OnBlow();

        private void OnBlow() => _blowUntil = Time.time + 0.45f;

        private void OnShot(Arrow arrow)
        {
            // Whoever stands along its way, the nearest first.
            Vector3 from = _space.InverseTransformPoint(arrow.transform.position), way = _space.InverseTransformDirection(arrow.Velocity);
            float speed = way.magnitude;
            way /= Mathf.Max(speed, 0.01f);
            Expect(3, who =>
            {
                Vector3 off = who.At + Vector3.up * 1.05f - from;
                float along = Vector3.Dot(off, way);
                if (along < 0f || along > 70f)
                {
                    return float.PositiveInfinity;
                }

                Vector3 beside = off - way * along + Vector3.up * Arrow.Drop(speed, along);
                return Mathf.Abs(beside.y) < 1.5f && new Vector2(beside.x, beside.z).sqrMagnitude < 1f ? along : float.PositiveInfinity;
            });
        }

        private void ExpectBlows(Vector3 at)
        {
            Transform view = _player.ViewAnchor;
            if (Time.time < _blowUntil && view != null && _player.IsAttacking)
            {
                Vector3 way = _space.InverseTransformDirection(view.forward);
                way.y = 0f;
                way.Normalize();
                float reach = Mathf.Max(_player.ApproximateReach, _player.ApproximateThrustReach) + BlowReach;
                Expect(4, who => Before(who, at, way, reach, BlowAside));
            }

            Mount mount = _player.Ride;
            if (mount != null && mount.Motor.Speed > RidesDownFrom)
            {
                Vector3 way = _space.InverseTransformDirection(mount.transform.forward), nose = _space.InverseTransformPoint(mount.transform.position);
                Expect(3, who => Before(who, nose, way, RidesDownWithin, 0.75f));
            }

            static float Before(Person who, Vector3 at, Vector3 way, float reach, float aside)
            {
                Vector3 off = who.At - at;
                float up = Mathf.Abs(off.y);
                off.y = 0f;
                float far = off.magnitude;
                return up < 1.8f && far < reach && (far < 0.7f || Vector3.Dot(off, way) > far * aside) ? far : float.PositiveInfinity;
            }
        }

        /// <summary>Those for whom this gives the least turn into fighters, so many at most in one frame that nobody notices.</summary>
        private void Expect(int most, Func<Person, float> far)
        {
            for (int k = 0; k < most; k++)
            {
                Person nearest = null;
                One known = null;
                bool sits = false;
                float least = float.PositiveInfinity;
                foreach (One one in _all)
                {
                    if (one.Body == null && !one.Fallen && far(one.Who) is float off && off < least)
                    {
                        (nearest, known, least) = (one.Who, one, off);
                    }
                }

                _found.Clear();
                if (_colosseum.City.CitySeen)
                {
                    _colosseum.Folk.Everybody(_found);
                }

                int streets = _found.Count;
                _colosseum.NearPublic?.Neighbours(_found);
                for (int i = 0; i < _found.Count; i++)
                {
                    float off = far(_found[i]);
                    if (off < least)
                    {
                        (nearest, known, least, sits) = (_found[i], null, off, i >= streets);
                    }
                }

                if (nearest == null)
                {
                    return;
                }

                if (Fighters >= AtOnce + Spare)
                {
                    LetGo(5f);
                }

                RomanFighter body = Fighters < AtOnce + Spare ? Free(nearest) : null;
                if (body == null)
                {
                    return;
                }

                if (known == null)
                {
                    if (sits)
                    {
                        _colosseum.NearPublic.CallAway(nearest, _crowd);
                        known = Join(nearest, true);
                    }
                    else
                    {
                        known = Join(nearest, false);
                    }

                    known.Until = float.PositiveInfinity;
                }

                Embody(known, body);
            }
        }

        // ------------------------------------------------------------------ fighters

        /// <summary>Sees to it that there are always some to step in: they take a moment to make, so one at a time and beforehand.</summary>
        private void Muster()
        {
            for (int i = _coming.Count - 1; i >= 0; i--)
            {
                if (_coming[i].IsReady)
                {
                    _idle.Add(_coming[i]);
                    _coming.RemoveAt(i);
                }
            }

            if (_coming.Count > 0 || Time.frameCount % (IsRoused ? 2 : 12) != 0)
            {
                return;
            }

            foreach (Look look in Looks)
            {
                int ready = _idle.FindAll(one => one.Who == null && Is(one, look)).Count;
                int wanted = look switch { Look.Man => IsRoused ? 6 : 3, Look.Fighter => 1, _ => 2 };
                if (ready < wanted)
                {
                    if (!_patterns.TryGetValue(look, out GameObject pattern))
                    {
                        _patterns[look] = pattern = RomanFighter.Pattern(look, _citizens, _asleep);
                    }

                    if (pattern == null)
                    {
                        continue; // of these none can fight: something is missing, and has been reported
                    }

                    // Under the city, where nobody sees him find his feet.
                    Vector3 aside = _space.TransformPoint(new Vector3(-40f + _built % 9 * 10f, -70f, 40f));
                    RomanFighter fighter = RomanFighter.Build(pattern, look, Heights[_built % Heights.Length], _citizens, _space, aside, _built);
                    if (_colosseum.RingOpen)
                    {
                        fighter.GetComponent<FirstPersonMotor>().StepAt = _colosseum.StepAt; // over the seats after him
                    }

                    _coming.Add(fighter);
                    _built++;
                    return;
                }
            }

            IsReady = _ground != null;
        }

        private static bool Is(RomanFighter fighter, Look look) => fighter.Kind == look;

        /// <summary>Somebody ready to stand in for this one, as tall as he is or nearly.</summary>
        private RomanFighter Free(Person person)
        {
            RomanFighter best = null;
            foreach (RomanFighter one in _idle)
            {
                if (Is(one, person.Look) && (best == null || Mathf.Abs(one.Tall - person.Tall) < Mathf.Abs(best.Tall - person.Tall)))
                {
                    best = one;
                }
            }

            return best;
        }

        private void Embody(One one, RomanFighter body)
        {
            Person person = one.Who;
            float inHand = person.Look is not (Look.Man or Look.Fighter) ? 1f
                : person.Act == Act.Draw ? person.Moment
                : person.Act is Act.Run or Act.Rage or Act.Strike ? 1f : 0f; // gladiators at practice have theirs out
            RomanStreetFolk.Pose pose = _crowd.PoseOf(person);
            _crowd.StepAside(person);
            _idle.Remove(body);
            Fighters++;
            if (person.Act == Act.Carry)
            {
                one.Load = Drop(person, pose);
            }

            one.Body = body;
            one.Since = Time.time;
            Vector3 at = _space.TransformPoint(person.At) + Vector3.up * 0.02f, to = _player.transform.position - at;
            float looks = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; // that one had a blade in the air just now
            body.StandInFor(person, pose, at, _space.eulerAngles.y + person.Yaw, inHand, one.FromStands || _colosseum.IsInTheStands(person.At), looks);
            body.Self.Health.Damaged += OnStruck;
            body.Self.Health.Died += OnStruck;
            body.Self.Health.Died += OnFell;
            if (IsRoused && !_player.IsDead)
            {
                one.Mood = Mood.Hunts;
                body.Brain.Provoke(_player.transform);
            }
        }

        private void Unhook(One one)
        {
            Health health = one.Body.Self.Health;
            health.Damaged -= OnStruck;
            health.Died -= OnStruck;
            health.Died -= OnFell;
            one.Body = null;
        }

        private void OnFell(Health health, HitInfo hit)
        {
            One one = _all.Find(each => each.Body != null && each.Body.Self.Health == health);
            if (one != null && !one.Fallen)
            {
                one.Fallen = true;
                Dead++;
                _fallen.Add(one.Body.Self);
            }
        }

        /// <summary>He is one of the many again, where the fighter stands now.</summary>
        private void Disembody(One one)
        {
            RomanFighter body = one.Body;
            Person person = one.Who;
            Vector3 at = _space.InverseTransformPoint(body.transform.position);
            float yaw = body.transform.eulerAngles.y - _space.eulerAngles.y;
            Unhook(one);
            body.StandDown(_crowd.Blank(person));
            _idle.Add(body);
            Fighters--;
            (person.At, person.Yaw, person.Tall) = (at, yaw, body.Tall);
            person.Act = IsRoused ? Act.Rage : person.Look == Look.Guard ? Act.Guard : Act.Idle;
            _crowd.Return(person);
        }

        /// <summary>From the ring into the fight, one a frame; and out of it who was left behind.</summary>
        private void StepIn(bool inStands)
        {
            if (_player.IsDead || Fighters >= AtOnce)
            {
                if (Fighters >= AtOnce)
                {
                    LetGoOfStragglers();
                }

                return;
            }

            One next = null;
            foreach (One one in _all)
            {
                if (one.Body == null && !one.Fallen && one.Mood == Mood.Hunts && one.Distance < StepsInWithin
                    && Mathf.Abs(one.Who.At.y - _here.y) < 2.2f && (next == null || one.Distance < next.Distance))
                {
                    next = one;
                }
            }

            if (next != null && Free(next.Who) is RomanFighter body)
            {
                Embody(next, body);
            }
        }

        /// <summary>He has run off, and new ones are nearer: the farthest runs with the crowd again.</summary>
        private void LetGoOfStragglers()
        {
            foreach (One one in _all)
            {
                if (one.Body == null && !one.Fallen && one.Distance < StepsInWithin)
                {
                    LetGo(13f);
                    return;
                }
            }
        }

        /// <summary>The farthest fighter beyond so many metres is one of the many again, unless he is hurt or about to strike.</summary>
        private void LetGo(float most)
        {
            One farthest = null;
            foreach (One one in _all)
            {
                if (one.Body != null && !one.Fallen && !one.Body.IsHurt && one.Body.Self.CurrentPhase == MeleeCombatant.Phase.Idle
                    && one.Body.Self.InHand >= 1f && one.Distance > most && Time.time > one.Since + 2f)
                {
                    (farthest, most) = (one, one.Distance);
                }
            }

            if (farthest != null)
            {
                Disembody(farthest);
            }
        }

        /// <summary>Nobody was struck after all: a while later they go on with what they were at.</summary>
        private void GoOn()
        {
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                One one = _all[i];
                if (Time.time < one.Since + Wonders || (one.Body != null && one.Body.Self.CurrentPhase != MeleeCombatant.Phase.Idle))
                {
                    continue;
                }

                if (one.Body != null)
                {
                    Disembody(one);
                }

                _all.RemoveAt(i);
                if (one.Load != null)
                {
                    _dropped.Remove(one.Load);
                    Destroy(one.Load); // he has picked it up again
                }

                if (one.FromStands)
                {
                    _colosseum.NearPublic.SitDown(one.Who);
                    _crowd.StepAside(one.Who);
                    Destroy(one.Who.Body.gameObject);
                }
                else
                {
                    _colosseum.Folk.TakeBack(one.Who, _crowd);
                }
            }
        }

        private void CountHeads()
        {
            (Hunters, Fighters) = (0, 0);
            foreach (One one in _all)
            {
                if (one.Fallen)
                {
                    continue;
                }

                Hunters += IsRoused ? 1 : 0;
                if (one.Body != null)
                {
                    Fighters++;
                }
            }
        }

        // ------------------------------------------------------------------ how it is heard

        private void Shout(Vector3 at, float loud = 1f)
        {
            if (Time.time < _nextShout || Audio == null)
            {
                return;
            }

            _nextShout = Time.time + Range(0.12f, 0.4f);
            _audio.Play(SoundId.Shout, _space.TransformPoint(at) + Vector3.up * 1.6f, loud, Range(0.88f, 1.1f));
        }

        /// <summary>From some dozen on they are heard as one.</summary>
        private void Roar(Vector3 at)
        {
            if (Time.time < _nextRoar || Audio == null)
            {
                return;
            }

            Vector3 middle = Vector3.zero;
            int near = 0;
            foreach (One one in _all)
            {
                if (!one.Fallen && one.Distance < 35f)
                {
                    middle += one.Who.At;
                    near++;
                }
            }

            _nextRoar = Time.time + (near > 5 ? 5.5f : 1f);
            if (near > 5)
            {
                _audio.Play(SoundId.MobRoar, _space.TransformPoint(Vector3.Lerp(at, middle / near, 0.6f)) + Vector3.up * 1.6f, Mathf.Clamp01(near / 40f + 0.25f), Range(0.95f, 1.05f));
            }
        }

        private CombatAudio Audio => _audio != null ? _audio : _audio = FindAnyObjectByType<CombatAudio>();

        private float Range(float a, float b) => a + (float)_luck.NextDouble() * (b - a);
    }
}
