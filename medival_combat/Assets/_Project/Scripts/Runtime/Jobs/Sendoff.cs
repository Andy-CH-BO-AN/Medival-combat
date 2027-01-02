using System.Collections.Generic;
using MedievalCombat.Arena;
using MedievalCombat.Feedback;
using UnityEngine;
using Act = MedievalCombat.Arena.RomanStreetFolk.Act;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;
using Person = MedievalCombat.Arena.RomanStreetFolk.Person;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// The people who see the cavalry off (<see cref="CampaignRun"/>): the senator in the Imperial box, whoever has come
    /// down to the balustrade round the sand to hear him, and those who line the street on both sides of the horses. All of
    /// them are people of the streets (<see cref="RomanStreetFolk"/>), recorded poses that cost next to nothing.
    /// </summary>
    internal sealed class Sendoff : MonoBehaviour
    {
        /// <summary>Round the sand: one from the next, and behind the balustrade (m). Nobody leans where somebody else stands already.</summary>
        private const float ApartUpThere = 1.25f, BehindTheRail = 0.62f, Elbows = 0.9f;
        /// <summary>Along the street: in two rows so far from its middle, one from the next (m).</summary>
        private const float FirstRow = 8.95f, SecondRow = 9.75f, ApartDownHere = 1.15f;
        /// <summary>From behind the arch to the gate, but not where the other street comes across; and at both corners of the plaza (m from the sand).</summary>
        private static readonly (float from, float to)[] Stretches = { (72f, 103f), (111f, 151f) };
        /// <summary>A cheer is heard so often (s).</summary>
        private const float CheersEvery = 3.2f;

        private readonly List<Person> _up = new List<Person>(), _down = new List<Person>();
        private Colosseum _city;
        private System.Func<Vector3, Vector3?> _ground;
        private RomanStreetFolk _public, _box;
        private Person _senator;
        private CombatAudio _audio;
        private float _nextCheer;
        private bool _cheersUp, _cheersDown;

        /// <summary>He is speaking, and his right arm with him.</summary>
        public bool Speaks { set => Do(_senator, value ? Act.Orate : Act.Idle); }

        /// <summary>Those round the sand clap and shout.</summary>
        public bool CheersInTheArena
        {
            set => _cheersUp = Turn(_up, _cheersUp, value);
        }

        /// <summary>Those along the street do.</summary>
        public bool CheersInTheStreet
        {
            set => _cheersDown = Turn(_down, _cheersDown, value);
        }

        /// <summary>Everybody to his place, and nobody in the way of the horses.</summary>
        /// <param name="ground">Where somebody can stand who wants to stand here; null: nowhere near.</param>
        public void Take(Colosseum city, System.Func<Vector3, Vector3?> ground)
        {
            (_city, _ground) = (city, ground);
            var luck = new System.Random(300);
            _public = Group("Public");
            LineTheRail(luck);
            Vector3 stand = Colosseum.Rostrum;
            _box = Group("Box");
            _senator = _box != null ? _box.Stand(Post(Look.Statesman, Act.Idle, stand, Vector3.back), luck) : null;
            RomanStreetFolk folk = city.Folk;
            if (folk == null)
            {
                return;
            }

            folk.Cleared = at => CampaignPlan.IsInTheWay(at) || CampaignPlan.IsOnTheirGround(at);
            foreach ((float from, float to) in Stretches)
            {
                for (float d = from; d <= to; d += ApartDownHere)
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Line(folk, d + Next(luck, 0.25f), side * (FirstRow + Next(luck, 0.12f)), side, luck);
                        if (luck.Next(5) > 0)
                        {
                            Line(folk, d + ApartDownHere * 0.5f + Next(luck, 0.2f), side * (SecondRow + Next(luck, 0.12f)), side, luck);
                        }
                    }
                }
            }
        }

        private static float Next(System.Random luck, float most) => ((float)luck.NextDouble() * 2f - 1f) * most;

        private RomanStreetFolk Group(string name)
        {
            var go = new GameObject("Sendoff " + name) { hideFlags = HideFlags.DontSave, layer = _city.gameObject.layer };
            go.transform.SetParent(_city.Generated, false);
            var group = go.AddComponent<RomanStreetFolk>();
            if (_city.Join(group, () => (_city.City.Eye, _city.City.Looking)))
            {
                return group;
            }

            Destroy(go);
            return null;
        }

        private void LineTheRail(System.Random luck)
        {
            if (_public == null)
            {
                return;
            }

            const float d = L.BalustradeThickness + BehindTheRail;
            int many = Mathf.FloorToInt(L.Perimeter(d) / ApartUpThere);
            foreach (float theta in L.ArcParameters(d, many, 0.11f))
            {
                Vector3 at = L.Point(theta, d, L.PodiumHeight);
                if (_city.HasSpectatorNear(at, Elbows) || !Colosseum.HasRoomAtTheRail(theta))
                {
                    continue;
                }

                _up.Add(_public.Stand(Post(Anybody(luck), luck.Next(3) == 0 ? Act.Talk : Act.Idle, at, -L.Normal(theta)), luck));
            }
        }

        private void Line(RomanStreetFolk folk, float d, float aside, float side, System.Random luck)
        {
            if (_ground(CampaignPlan.InTheStreet(d, aside)) is not Vector3 at)
            {
                return; // a wall, or a stall
            }

            RomanStreetFolk.Post post = Post(Anybody(luck), luck.Next(3) == 0 ? Act.Talk : Act.Idle, at, CampaignPlan.InTheStreet(d) - at);
            post.GivesWay = true;
            _down.Add(folk.Stand(post, luck));
        }

        private static Look Anybody(System.Random luck) => luck.Next(12) switch { 0 => Look.Statesman, < 6 => Look.Woman, _ => Look.Man };

        private static RomanStreetFolk.Post Post(Look look, Act act, Vector3 at, Vector3 facing) =>
            new RomanStreetFolk.Post { Look = look, Act = act, At = at, Yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg };

        /// <summary>The horses are through: the people may walk in the street again, or not.</summary>
        public void Clear(bool street)
        {
            if (_city != null && _city.Folk != null)
            {
                _city.Folk.Cleared = street ? CampaignPlan.IsInTheWay : (System.Func<Vector3, bool>)null;
            }
        }

        private static bool Turn(List<Person> people, bool was, bool cheers)
        {
            if (was == cheers)
            {
                return cheers;
            }

            for (int i = 0; i < people.Count; i++)
            {
                // A senator keeps his arms down. Of the others two in five throw them up.
                Do(people[i], !cheers ? i % 3 == 0 ? Act.Talk : Act.Idle : people[i].Look == Look.Statesman || i % 5 < 3 ? Act.Applaud : Act.Cheer);
            }

            return cheers;
        }

        private static void Do(Person person, Act act)
        {
            if (person != null && RomanFigures.Of(person.Look, act, 0) != null)
            {
                person.Act = act;
            }
        }

        private static void Advance(RomanStreetFolk group, bool moves, float seconds, Vector3 eye, Vector3 looking)
        {
            if (group == null)
            {
                return;
            }

            if (group.gameObject.activeSelf != moves)
            {
                group.gameObject.SetActive(moves);
            }

            if (moves)
            {
                group.Advance(seconds, eye, looking);
            }
        }

        private void Update()
        {
            if (_city == null || _city.City == null)
            {
                return;
            }

            RomanCityView view = _city.City;
            float seconds = Mathf.Min(Time.deltaTime, 0.1f);
            Advance(_public, view.ArenaMoves, seconds, view.Eye, view.Looking);
            // As if somebody stood before him: he is far off, but everybody looks at him.
            Advance(_box, view.ArenaMoves, seconds, Colosseum.Rostrum + new Vector3(0f, 1.6f, -2f), Vector3.forward);
            if (Time.time < _nextCheer || !(_cheersUp || _cheersDown))
            {
                return;
            }

            _nextCheer = Time.time + CheersEvery;
            _audio = _audio != null ? _audio : FindAnyObjectByType<CombatAudio>();
            if (_audio != null && _cheersUp && !view.Outside)
            {
                _audio.PlayCrowd(_city.transform.position, _city.transform.position, 1f);
            }
            else if (_audio != null && _cheersDown && view.Outside)
            {
                _audio.PlayCrowd(CampaignPlan.InTheStreet(C.PlazaD), CampaignPlan.InTheStreet(C.OuterD), 1f);
            }
        }
    }
}
