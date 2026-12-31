using System;
using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;
using UnityEngine.AI;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// What there is for a sellsword in the Roman city, which lies in the same scene as the arena: a senator who
    /// pays for tournaments, and two who sell. It is there only while the player walks in the city or is on his way
    /// there, first put up when he is, since the city is built bit by bit. The way is told from the sand
    /// on. What he buys here goes to his career; in the arena he still has everything for nothing.
    /// </summary>
    public sealed class RomanWork : MonoBehaviour
    {
        private const float LookEvery = 0.5f;

        private Func<bool> _isInTheCity, _cityStands;
        private Giver.Page _show;
        private Action _close;
        private GameObject _place;
        private Wayfinder _guide;
        private float _next;
        private bool _wasThere;

        /// <summary>Who tells him the way, in the city and on the sand.</summary>
        public Wayfinder Guide => _guide;

        /// <param name="isOutside">He has come out of the colosseum, whatever he still sees of it, or its people are after him.</param>
        /// <param name="cityStands">All of the city is built.</param>
        public void Begin(Func<bool> isInTheCity, Func<bool> isOutside, Func<bool> cityStands, Func<MeleeCombatant> player, Giver.Page show, Action close)
        {
            (_isInTheCity, _cityStands, _show, _close) = (isInTheCity, cityStands, show, close);
            gameObject.AddComponent<SparePractice>().Keep(player, isOutside);
            _guide = new GameObject("Guide").AddComponent<Wayfinder>();
            _guide.Begin(player);
        }

        /// <summary>The page on which he asks for the way.</summary>
        public void Ask()
        {
            BuildAhead();
            _guide.Ask(_show, _close, _place == null ? "羅馬城的人還沒到，過一會兒再問就有。" : null);
        }

        /// <summary>Leads him to this one in the city.</summary>
        public void Lead(string name)
        {
            BuildAhead();
            _guide.Lead(name); // while they are not there yet, he waits for them
        }

        /// <summary>Before he is out there himself; not while the city is still going up, for they need room in it.</summary>
        private void BuildAhead()
        {
            if (_place == null && _cityStands())
            {
                Build();
            }
        }

        private void Update()
        {
            if (Time.time < _next)
            {
                return;
            }

            _next = Time.time + LookEvery;
            if (_guide.IsAwaiting)
            {
                BuildAhead(); // which leads him on
            }

            bool there = _isInTheCity();
            if (there && !_wasThere)
            {
                _guide.Remind();
            }

            _wasThere = there;
            if (there && _place == null)
            {
                Build();
            }

            bool needed = there || _guide.Leading != null;
            if (_place != null && _place.activeSelf != needed)
            {
                _place.SetActive(needed);
            }
        }

        /// <summary>They are not under this one, and would stay behind without it.</summary>
        private void OnDestroy()
        {
            if (_guide != null)
            {
                Destroy(_guide.gameObject);
            }

            if (_place != null)
            {
                Destroy(_place);
            }
        }

        /// <summary>The city's own stone, where there is one.</summary>
        private static PropMaterials Stuff()
        {
            var city = FindAnyObjectByType<Arena.Colosseum>();
            return city != null ? city.Stuff : Stock.Found.Materials;
        }

        private void Build()
        {
            _place = new GameObject("Sellsword"); // not under the arena's things: those are not drawn out here
            var stands = new System.Collections.Generic.List<(Shop shop, Transform stand)>();
            foreach (Shop shop in TownBook.Shops)
            {
                if (shop.Scene == GameScenes.MainMenu)
                {
                    stands.Add((shop, shop.Build(_place.transform, Stock.Found)));
                }
            }

            foreach (Giver.Person person in TownBook.People)
            {
                if (person.Scene != GameScenes.MainMenu)
                {
                    continue;
                }

                Quaternion facing = Quaternion.Euler(0f, person.Yaw, 0f);
                if (!FreeSpot.Find(person.At, facing, new Vector3(0.4f, 0.8f, 0.4f), out Vector3 at, Rounds.Here()))
                {
                    Debug.LogWarning($"[Giver] no room for {person.Name}");
                }

                var man = new GameObject(person.Name).AddComponent<Patron>();
                man.transform.SetParent(_place.transform, false);
                man.transform.SetPositionAndRotation(at, facing);
                man.Who = person;
                man.Talk = () => Giver.Offer(person, _show, _close);
                Opponents.Figure(Stock.Found.Soldiers, Stock.Found.Soldiers.Find(person.Body.Look), man.transform, null, 0);
                _guide.Add(person, man.transform, () => true);
                HonourStone.Build(_place.transform, at + facing * new Vector3(-1.7f, 0f, -0.3f), facing, Stuff(), _show, _close);
            }

            // The ground has been worked out before they stood there: they are cut out of it.
            foreach (BoxCollider solid in _place.GetComponentsInChildren<BoxCollider>())
            {
                var inTheWay = solid.gameObject.AddComponent<NavMeshObstacle>();
                (inTheWay.shape, inTheWay.center, inTheWay.size, inTheWay.carving) = (NavMeshObstacleShape.Box, solid.center, solid.size, true);
            }

            foreach ((Shop shop, Transform stand) in stands)
            {
                _guide.Add(shop, stand);
            }
        }

        /// <summary>He only stands there: nobody lays hands on a senator.</summary>
        private sealed class Patron : Spot
        {
            public Giver.Person Who;
            public Action Talk;

            public override Vector3 Point => transform.position + Vector3.up * 1.4f;
            public override float Size => 0.4f;
            public override float Reach => 7f;
            public override float NameHeight => 0.7f;
            public override bool NeedsSight => true;
            public override string Title => Who.Name;
            public override string Trait => (Who.KeepsTavern ? "晚上有拳賽。" : "有比賽，也有差事。") + $"你有 {PlayerCareer.Current.Money} 枚";
            public override string MineVerb => "談談";
            public override void UseMine() => Talk();
        }
    }
}
