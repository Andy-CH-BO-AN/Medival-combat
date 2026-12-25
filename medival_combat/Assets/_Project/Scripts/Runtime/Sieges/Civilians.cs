using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using UnityEngine;

namespace MedievalCombat.Sieges
{
    /// <summary>
    /// The people of the fortress. As it is stormed they run into the keep, some to every room, and stay there,
    /// as far from the door as they can. When an enemy comes into a room those in it go for him with the swords
    /// they have been given; once he is dead they draw back into their corner.
    /// </summary>
    public sealed class Civilians : MonoBehaviour
    {
        /// <summary>They look who is in the room this often (s), and keep fighting for so long after the last one was (s).</summary>
        private const float LookEvery = 0.25f, CalmAfter = 5f;
        /// <summary>One from the other (m).</summary>
        private const float Apart = 1.05f;
        /// <summary>How the bell is struck when the enemy is in the keep.</summary>
        private const int Strokes = 5;
        private const float StrokeEvery = 1.1f;

        private sealed class Group
        {
            public Fortress.Room Room;
            public Squad Squad;
            public float Health;
            public bool Fights;
            public float FightsUntil = float.NegativeInfinity;
        }

        private readonly List<Group> _groups = new List<Group>();
        private IReadOnlyList<MeleeCombatant> _enemies;
        private float _next;
        private bool _tolled;

        /// <summary>Those who share a room, room by room.</summary>
        public IEnumerable<(Fortress.Room room, Squad people)> Groups
        {
            get
            {
                foreach (Group group in _groups)
                {
                    yield return (group.Room, group.Squad);
                }
            }
        }

        /// <summary>Gives each a room, and in it a place of his own. They set out as soon as they are let go.</summary>
        public void Take(Host host, int side, IReadOnlyList<DuelistBrain> people, IReadOnlyList<MeleeCombatant> enemies)
        {
            _enemies = enemies;
            var rooms = new List<(Fortress.Room room, List<Vector3> places)>();
            int each = Mathf.CeilToInt(people.Count / (float)Fortress.Rooms.Length);
            foreach (Fortress.Room room in Fortress.Rooms)
            {
                List<Vector3> places = PlacesIn(room, each);
                if (places.Count > 0)
                {
                    rooms.Add((room, places));
                }
            }

            for (int r = 0, taken = 0; r < rooms.Count; r++)
            {
                (Fortress.Room room, List<Vector3> places) = rooms[r];
                Squad squad = null;
                for (int upTo = people.Count * (r + 1) / rooms.Count, i = 0; taken < upTo; taken++, i++)
                {
                    squad ??= host.Raise(side);
                    Vector3 place = places[i % places.Count], facing = room.Door - place;
                    facing.y = 0f;
                    people[taken].Host = host;
                    squad.Add(people[taken]);
                    people[taken].Hold(new Station { Place = place, Facing = facing.normalized, Leash = 0f });
                }

                if (squad != null)
                {
                    squad.WayTo = _ => null; // they go for nobody of themselves
                    squad.Waits = places[0];
                    _groups.Add(new Group { Room = room, Squad = squad });
                }
            }
        }

        private static List<Vector3> PlacesIn(Fortress.Room room, int number)
        {
            var places = new List<Vector3>();
            foreach (Vector3 spot in room.Spots())
            {
                if (places.Count == number)
                {
                    break;
                }

                if (!places.Exists(p => (p - spot).sqrMagnitude < Apart * Apart)
                    && NavGround.Current.TryPlace(spot, false, out Vector3 place, 0.4f) && Mathf.Abs(place.y - room.Floor) < 0.4f && room.Holds(place)
                    && NavGround.Current.IsReachable(SiegeLayout.Anchor(false), place, false))
                {
                    places.Add(place);
                }
            }

            return places;
        }

        private void Update()
        {
            if (_enemies == null || Time.time < _next)
            {
                return;
            }

            _next = Time.time + LookEvery;
            foreach (Group group in _groups)
            {
                float health = 0f;
                foreach (DuelistBrain one in group.Squad.Members)
                {
                    health += one != null ? one.Self.Health.Current : 0f;
                }

                if (health < group.Health)
                {
                    group.FightsUntil = Time.time + CalmAfter; // struck from outside the door
                }

                group.Health = health;
            }

            foreach (MeleeCombatant enemy in _enemies)
            {
                if (enemy == null || enemy.IsDead || !Fortress.IsInKeep(enemy.transform.position))
                {
                    continue;
                }

                Toll();
                foreach (Group group in _groups)
                {
                    if (group.Room.Holds(enemy.transform.position))
                    {
                        group.FightsUntil = Time.time + CalmAfter;
                    }
                }
            }

            foreach (Group group in _groups)
            {
                bool fights = Time.time < group.FightsUntil;
                if (fights == group.Fights)
                {
                    continue;
                }

                group.Fights = fights;
                foreach (DuelistBrain one in group.Squad.Members)
                {
                    if (one != null && one.Station != null)
                    {
                        one.Station.Only = fights ? group.Room.Holds : null; // otherwise his leash holds him, which is none
                    }
                }
            }
        }

        /// <summary>The enemy is in the keep: everybody is to hear it.</summary>
        private void Toll()
        {
            if (!_tolled)
            {
                _tolled = true;
                StartCoroutine(Ring());
            }
        }

        private static IEnumerator Ring()
        {
            Vector3 bell = FortressLayout.Keep.ToWorld(0f, Fortress.KeepRoof + 2f, 0f);
            for (int i = 0; i < Strokes; i++)
            {
                SiegeSounds.Play(SoundId.AlarmBell, bell, Random.Range(0.85f, 1f), 1f, matters: true);
                yield return new WaitForSeconds(StrokeEvery * Random.Range(0.9f, 1.12f));
            }
        }
    }
}
