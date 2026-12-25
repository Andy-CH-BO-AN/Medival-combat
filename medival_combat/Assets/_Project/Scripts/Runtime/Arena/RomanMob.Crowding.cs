using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using UnityEngine;
using Act = MedievalCombat.Arena.RomanStreetFolk.Act;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;
using Person = MedievalCombat.Arena.RomanStreetFolk.Person;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// How those who are after him get there and what they look like doing it. They have no bodies to bump into things
    /// with: they keep to the ground that is known (<see cref="NavGround"/>), out of each other's way, and wait in a
    /// ring round those who fight, the more of them the wider.
    /// </summary>
    public sealed partial class RomanMob
    {
        /// <summary>The ring begins this far from him (m), and each of them takes up so much more of its radius squared (m²).</summary>
        private const float RingFrom = 3.4f, RingEach = 0.62f;
        /// <summary>They keep so far from each other (m), and from him.</summary>
        private const float Elbows = 0.95f, ArmsLength = 1.5f;
        /// <summary>At most so many look for a new way in one frame.</summary>
        private const int WaysAtOnce = 8;
        private const float TurnsBy = 480f;

        private readonly Dictionary<long, int> _cells = new Dictionary<long, int>();
        private int[] _nextInCell = new int[64];
        private Vector3 _here;
        private float _nextSort;

        private static long CellOf(float x, float z) => ((long)Mathf.FloorToInt(x) << 32) ^ (uint)Mathf.FloorToInt(z);

        private static bool InStands(Vector3 place)
        {
            if (place.y < L.PodiumHeight - 0.6f)
            {
                return false;
            }

            C.Locate(place.x, place.z, out _, out float d);
            return d > 0f && d < L.OuterD;
        }

        private void Crowd(Vector3 at, bool inStands, float dt)
        {
            _here = at;
            bool over = _player.IsDead;
            foreach (One one in _all)
            {
                if (one.Body != null && !one.Fallen)
                {
                    one.Who.At = _space.InverseTransformPoint(one.Body.transform.position);
                }

                Vector3 off = one.Who.At - at;
                one.Distance = Mathf.Sqrt(off.x * off.x + off.z * off.z);
            }

            if (Time.time >= _nextSort)
            {
                _nextSort = Time.time + 0.15f;
                _all.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            }

            SortIntoCells();
            int ways = WaysAtOnce, before = Fighters; // the innermost places are those of the ones who fight
            for (int i = 0; i < _all.Count; i++)
            {
                One one = _all[i];
                if (one.Fallen)
                {
                    continue;
                }

                if (_luck.NextDouble() < dt * 0.2f && one.Distance < 25f && one.Mood >= Mood.Curses && !over)
                {
                    Shout(one.Who.At);
                }

                if (one.Body != null)
                {
                    continue;
                }

                if (one.Mood != Mood.Hunts)
                {
                    TakeIn(one, dt, over);
                    continue;
                }

                float ring = Mathf.Sqrt(RingFrom * RingFrom + before++ * RingEach);
                one.Owed += dt;
                float seems = Mathf.Min(one.Distance, one.Who.Distance);
                int every = seems > 24f ? 3 : seems > 12f ? 2 : 1; // far off nobody sees it, and then they take a longer step
                if ((Time.frameCount + i) % every == 0)
                {
                    bool climbs = inStands && InStands(one.Who.At);
                    if (Time.time >= one.NextLook && ways > 0)
                    {
                        ways--;
                        one.NextLook = Time.time + (one.Distance > 25f ? 1.1f : 0.45f) + Range(0f, 0.3f);
                        LookForWay(one, climbs);
                    }

                    Hunt(one, ring, climbs, over, i, one.Owed);
                    one.Owed = 0f;
                }

                Animate(one, dt);
            }
        }

        // ------------------------------------------------------------------ taking it in

        private void TakeIn(One one, float dt, bool over)
        {
            Person person = one.Who;
            bool done = Time.time >= one.Until;
            switch (one.Mood)
            {
                case Mood.Hears when !done:
                    if (person.Act is Act.Walk or Act.Carry)
                    {
                        person.At += Quaternion.Euler(0f, person.Yaw, 0f) * Vector3.forward * (person.Speed * dt);
                    }

                    break;

                case Mood.Hears:
                    if (person.Act == Act.Carry && one.Distance < 32f)
                    {
                        Drop(person, _crowd.PoseOf(person));
                    }

                    one.Mood = Mood.Turns;
                    one.Until = Time.time + (one.Sat ? GetsUp : 0.32f);
                    one.Goes = person.At + Quaternion.Euler(0f, person.Yaw, 0f) * Vector3.forward * 0.38f; // up off the bench
                    Begin(person, person.Look == Look.Guard ? Act.Guard : Act.Idle);
                    break;

                case Mood.Turns:
                    if (one.Sat)
                    {
                        person.At = Vector3.MoveTowards(person.At, one.Goes, 0.38f / GetsUp * dt);
                    }

                    FaceHim(person, dt);
                    if (done && !over)
                    {
                        bool draws = person.Look is Look.Man or Look.Fighter;
                        one.Mood = draws ? Mood.Draws : person.Look == Look.Guard ? Mood.Hunts : Mood.Curses;
                        one.Until = Time.time + (draws ? MeleeCombatant.DrawSeconds : Range(0.5f, 1.2f));
                        one.Since = Time.time;
                        Begin(person, draws ? Act.Draw : Act.Rage);
                        Shout(person.At);
                    }

                    break;

                case Mood.Draws:
                {
                    FaceHim(person, dt);
                    float was = person.Moment;
                    int frames = RomanFigures.MoveOf(person.Look, Act.Draw).Frames;
                    person.Moment = Mathf.Clamp01((Time.time - one.Since) / MeleeCombatant.DrawSeconds) * (frames - 1f) / frames;
                    if (was < MeleeCombatant.LeavesAt && person.Moment >= MeleeCombatant.LeavesAt && one.Distance < 30f && Audio != null)
                    {
                        _audio.Play(Feedback.SoundId.SwordDraw, _space.TransformPoint(person.At) + Vector3.up);
                    }

                    if (done)
                    {
                        one.Mood = Mood.Hunts;
                        Begin(person, Act.Rage);
                    }

                    return;
                }

                case Mood.Curses:
                    FaceHim(person, dt);
                    if (done)
                    {
                        one.Mood = Mood.Hunts;
                    }

                    break;
            }

            Animate(one, dt);
        }

        /// <summary>Goes over to another movement, everybody somewhere else in it.</summary>
        private void Begin(Person person, Act act)
        {
            if (person.Act != act)
            {
                person.Act = act;
                person.Moment = act is Act.Draw or Act.Rage ? 0f : (float)_luck.NextDouble();
            }
        }

        private void FaceHim(Person person, float dt)
        {
            Vector3 to = _here - person.At;
            person.Yaw = Mathf.MoveTowardsAngle(person.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, TurnsBy * dt);
        }

        // ------------------------------------------------------------------ getting there

        private void LookForWay(One one, bool climbs)
        {
            one.Way.Clear();
            one.Straight = climbs;
            if (climbs || _ground == null || NavGround.Current != _ground)
            {
                return; // over the benches, or nobody knows the ground yet and he stays where he is
            }

            Vector3 from = _space.TransformPoint(one.Who.At), to = _space.TransformPoint(_here);
            if (!_ground.TryPlace(from, false, out Vector3 on, 0.35f))
            {
                // Behind a counter or among the benches: first out to where one can walk.
                if (_ground.TryPlace(from, false, out on))
                {
                    _ground.TryFindWay(on, to, false, one.Way);
                    one.Way.Insert(0, on);
                }

                return;
            }

            one.Straight = _ground.IsStraight(from, to, false, out _);
            if (!one.Straight)
            {
                _ground.TryFindWay(from, to, false, one.Way);
            }
        }

        private void Hunt(One one, float ring, bool climbs, bool over, int index, float dt)
        {
            Person person = one.Who;
            Vector3 at = person.At, goal = _here;
            float left = one.Distance;
            if (!one.Straight)
            {
                while (one.Way.Count > 0 && Flat(_space.InverseTransformPoint(one.Way[0]) - at).sqrMagnitude < 0.16f)
                {
                    one.Way.RemoveAt(0);
                }

                goal = one.Way.Count > 0 ? _space.InverseTransformPoint(one.Way[0]) : at;
                left = 0f;
                Vector3 last = at;
                foreach (Vector3 corner in one.Way)
                {
                    Vector3 next = _space.InverseTransformPoint(corner);
                    left += Vector3.Distance(last, next);
                    last = next;
                }
            }

            // Once he stands he waits until there is clearly room before him.
            bool goes = !over && left > ring + (one.Runs ? 0.15f : 0.9f);
            Vector3 way = Flat(goal - at);
            float far = way.magnitude;
            way = far > 0.01f ? way / far : Vector3.zero;
            one.Real = Mathf.MoveTowards(one.Real, goes && far > 0.01f ? one.Pace : 0f, (goes ? 12f : 20f) * dt);
            Vector3 step = way * Mathf.Min(one.Real * dt, Mathf.Max(far, 0.01f));
            if (!goes && !over && one.Distance < ArmsLength + 0.8f)
            {
                step = Flat(at - _here).normalized * (1.6f * dt); // too near for one who only shouts
            }

            step += Room(at, index) * dt;
            Vector3 now = Step(at, step, climbs, dt);
            float speed = Flat(now - at).magnitude / Mathf.Max(dt, 1e-4f);
            person.At = now;
            one.Runs = goes && (one.Runs ? speed > 0.7f : one.Real > 1.2f);
            if (goes && speed < 0.4f)
            {
                one.Real = Mathf.Min(one.Real, 1.5f); // stuck behind the others: he does not run on the spot
            }

            Begin(person, one.Runs ? Act.Run : Act.Rage);
            if (one.Runs)
            {
                Vector3 moved = now - at;
                Vector3 looks = Flat(moved).sqrMagnitude > 1e-6f ? moved : way;
                person.Yaw = Mathf.MoveTowardsAngle(person.Yaw, Mathf.Atan2(looks.x, looks.z) * Mathf.Rad2Deg, TurnsBy * dt);
            }
            else
            {
                FaceHim(person, dt);
            }
        }

        private static Vector3 Flat(Vector3 way) => new Vector3(way.x, 0f, way.z);

        private Vector3 Step(Vector3 at, Vector3 step, bool climbs, float dt)
        {
            Vector3 to = at + step;
            if (climbs)
            {
                C.Locate(to.x, to.z, out float theta, out float d);
                d = Mathf.Clamp(d, 0.7f, L.GalleryEndD - 0.7f);
                Vector3 on = L.Point(theta, d, L.StandHeight(d));
                on.y = Mathf.MoveTowards(at.y, on.y, 3.5f * dt); // up a row, not through it
                return on;
            }

            if (_ground == null || NavGround.Current != _ground)
            {
                return at;
            }

            if (_ground.TryStep(_space.TransformPoint(at), _space.TransformPoint(to), out Vector3 place))
            {
                Vector3 on = _space.InverseTransformPoint(place);
                on.y = Mathf.MoveTowards(at.y, on.y, 4f * dt + Flat(step).magnitude);
                return on;
            }

            return to; // on his way out from behind something
        }

        /// <summary>All who are after him by the square metre they stand on.</summary>
        private void SortIntoCells()
        {
            _cells.Clear();
            if (_nextInCell.Length < _all.Count)
            {
                _nextInCell = new int[_all.Count * 2];
            }

            for (int i = 0; i < _all.Count; i++)
            {
                if (_all[i].Fallen)
                {
                    continue;
                }

                long cell = CellOf(_all[i].Who.At.x, _all[i].Who.At.z);
                _nextInCell[i] = _cells.TryGetValue(cell, out int first) ? first : -1;
                _cells[cell] = i;
            }
        }

        /// <summary>Which way his neighbours, and the one they are after, push him, and how fast (m/s).</summary>
        private Vector3 Room(Vector3 at, int index)
        {
            Vector3 push = Vector3.zero;
            for (int x = -1; x <= 1; x++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    if (!_cells.TryGetValue(CellOf(at.x + x, at.z + z), out int other))
                    {
                        continue;
                    }

                    for (; other >= 0; other = _nextInCell[other])
                    {
                        if (other != index)
                        {
                            push += Away(at, _all[other].Who.At, Elbows, index > other);
                        }
                    }
                }
            }

            return Vector3.ClampMagnitude((push + Away(at, _here, ArmsLength, true)) * 4.2f, 2.6f);
        }

        private static Vector3 Away(Vector3 at, Vector3 from, float room, bool first)
        {
            Vector3 off = Flat(at - from);
            float far = off.magnitude;
            if (far >= room || Mathf.Abs(at.y - from.y) > 1.8f)
            {
                return Vector3.zero;
            }

            return far > 0.02f ? off / far * (1f - far / room) : first ? Vector3.right : Vector3.left; // on the very same spot
        }

        // ------------------------------------------------------------------ what it looks like

        private void Animate(One one, float dt)
        {
            Person person = one.Who;
            RomanFigures.Clip clip = RomanFigures.Of(person.Look, person.Act, 0);
            if (clip == null)
            {
                return;
            }

            float rate = person.Act switch
            {
                // As fast as his feet have to be for the way he makes.
                Act.Run => Mathf.Clamp(Mathf.Max(one.Real, 2f) / StrideOf(person.Look), 0.7f, 1.45f),
                Act.Rage => 0.8f + one.Pace % 0.4f,
                _ => 1f,
            };
            person.Moment = Mathf.Repeat(person.Moment + dt / clip.Seconds * rate, 1f);
        }

        /// <summary>How fast somebody goes whose feet do not slide as he was recorded running (m/s); under a long skirt nobody sees it.</summary>
        private static float StrideOf(Look look) => look switch
        {
            Look.Statesman => 3.4f,
            Look.Woman => 3.4f,
            _ => 5.2f,
        };
    }
}
