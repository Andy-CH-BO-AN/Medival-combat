using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using UnityEngine;

namespace MedievalCombat.Raids
{
    /// <summary>
    /// Eight to ten bandits who are at home in their camp while the player walks about without a job, for him
    /// to try himself on. They mind only who comes near their own posts, so he can take a few at a time. They
    /// are there only while he is about, and when he goes away others take the places of the fallen.
    /// <see cref="TownRaids"/> puts it there once the ground is known.
    /// </summary>
    public sealed class CampDwellers : MonoBehaviour
    {
        private const int Fewest = 8, Most = 10;
        /// <summary>They come out when he is this near, and are gone when he is that far (m).</summary>
        private const float Near = 75f, Gone = 105f; // the towns themselves lie further off
        /// <summary>From here on, and this long after the last blow, he may leave and find others (m, s).</summary>
        private const float Left = 60f, Quiet = 20f;
        /// <summary>Whom each goes for: near his post; further when he has been hit (m, for so many s).</summary>
        private const float Leash = 12f, StruckLeash = 40f, Angry = 12f;
        private const float LookoutSees = 20f;

        private readonly System.Random _rng = new System.Random();
        private readonly List<(MeleeCombatant man, Station station, float leash)> _men = new List<(MeleeCombatant, Station, float)>();
        private readonly Dictionary<MeleeCombatant, float> _struck = new Dictionary<MeleeCombatant, float>();
        private TownRaids _raids;
        private CampSite _site;
        private MeleeCombatant _player;
        private Transform _root;
        private Host _host;
        private Fallen _fallen;
        private float _lastBlow;
        private bool _coming, _counted;

        /// <summary>Those who are there now, the fallen too.</summary>
        public int Count => _men.Count;

        public void Settle(TownRaids raids, CampSite site, MeleeCombatant player)
        {
            (_raids, _site, _player) = (raids, site, player);
            gameObject.AddComponent<SparePractice>().Keep(player, man => _root != null && man.transform.IsChildOf(_root));
        }

        private void Update()
        {
            if (_player == null)
            {
                return;
            }

            Vector3 at = _player.transform.position;
            float far = _site.Distance(at.x, at.z);
            TakeSides(far < Near);
            if (_root == null)
            {
                if (far < Near)
                {
                    StartCoroutine(ComeOut());
                }

                return;
            }

            if (_coming)
            {
                return;
            }

            bool fallen = false;
            foreach ((MeleeCombatant man, Station station, float leash) in _men)
            {
                fallen |= man.IsDead;
                station.Leash = _struck.TryGetValue(man, out float when) && Time.time < when + Angry ? StruckLeash : leash;
            }

            if (far > Gone || (fallen && far > Left && Time.time > _lastBlow + Quiet))
            {
                Destroy(_root.gameObject);
                _root = null;
                _men.Clear();
                _struck.Clear();
            }
        }

        /// <summary>Nobody goes for a man of no side; near the camp he is one of the town's. In a raid that is not ours to say.</summary>
        private void TakeSides(bool near)
        {
            if (_raids.Current != TownRaids.State.Quiet)
            {
                _counted = false;
                return;
            }

            if (near)
            {
                _player.Side = Sides.Townsfolk;
                _counted = true;
            }
            else if (_counted)
            {
                _player.Side = Sides.None;
                _counted = false;
            }
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            _coming = false;
        }

        /// <summary>One a frame: putting a whole man there takes a moment.</summary>
        private IEnumerator ComeOut()
        {
            _coming = true;
            _root = new GameObject("Camp dwellers").transform;
            _root.SetParent(transform, false);
            _host = _root.gameObject.AddComponent<Host>();
            _fallen = _root.gameObject.AddComponent<Fallen>();
            _fallen.MenOnly = true;
            Squad band = _host.Raise(Sides.Raiders);

            // The chief himself (the first post) is out; which of the others are taken is chance.
            int all = _rng.Next(Fewest, Most + 1);
            Ladder lookout = Ladder.All.FirstOrDefault(ladder => _site.Holds(ladder.Foot));
            List<int> posts = Enumerable.Range(1, CampSite.Posts.Length - 1).OrderBy(_ => _rng.Next()).Take(lookout != null ? all - 1 : all).ToList();
            for (int i = 0; i < posts.Count; i++)
            {
                (Vector2 at, Vector2 looksAt) = CampSite.Posts[posts[i]];
                Vector3 place = _site.Place(at), facing = _site.Place(looksAt) - place;
                if (NavGround.Current != null && NavGround.Current.TryPlace(place, false, out Vector3 free, 3f))
                {
                    place = free;
                }

                Put(band, new Station { Place = place, Facing = new Vector3(facing.x, 0f, facing.z).normalized, Leash = Leash }, bow: i == 0);
                yield return null;
            }

            if (lookout != null)
            {
                Vector3 foot = lookout.Foot;
                Put(band, new Station
                {
                    Place = lookout.Deck, Facing = lookout.Facing, Tower = lookout, Leash = LookoutSees,
                    Only = at => new Vector2(at.x - foot.x, at.z - foot.z).sqrMagnitude < LookoutSees * LookoutSees || Time.time < _lastBlow + Angry,
                }, bow: true);
            }

            _coming = false;
        }

        private void Put(Squad band, Station station, bool bow)
        {
            MeleeCombatant man = Recruit.Bandit($"Dweller_{_men.Count + 1:00}", _root, station.Place, station.Facing, _raids.Settings, bow, _rng, _fallen);
            Recruit.Enlist(man, _host, band, _rng).Hold(station);
            man.Health.Damaged += (_, _) => _struck[man] = _lastBlow = Time.time;
            _men.Add((man, station, station.Leash));
        }
    }
}
