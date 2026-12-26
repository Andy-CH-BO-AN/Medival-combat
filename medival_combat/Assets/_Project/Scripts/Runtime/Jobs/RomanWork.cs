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
    /// pays for tournaments, and two who sell. It is there only while the player walks in the city, first put up
    /// when he does, since the city is built bit by bit. What he buys here goes to his career; in the arena he
    /// still has everything for nothing.
    /// </summary>
    public sealed class RomanWork : MonoBehaviour
    {
        private const float LookEvery = 0.5f;

        private Func<bool> _isInTheCity;
        private Func<MeleeCombatant> _player;
        private Giver.Page _show;
        private Action _close;
        private GameObject _place;
        private Wayfinder _guide;
        private float _next;

        /// <summary>Who tells him the way while he is in the city; else null.</summary>
        public Wayfinder Guide => _guide != null && _guide.isActiveAndEnabled ? _guide : null;

        public void Begin(Func<bool> isInTheCity, Func<MeleeCombatant> player, Giver.Page show, Action close)
        {
            (_isInTheCity, _show, _close) = (isInTheCity, show, close);
            gameObject.AddComponent<SparePractice>().Keep(player);
            _player = player;
        }

        private void Update()
        {
            if (Time.time < _next)
            {
                return;
            }

            _next = Time.time + LookEvery;
            bool there = _isInTheCity();
            if (there && _place == null)
            {
                Build();
            }
            else if (_place != null && _place.activeSelf != there)
            {
                _place.SetActive(there);
            }
        }

        private void Build()
        {
            _place = new GameObject("Sellsword"); // not under the arena's things: those are not drawn out here
            _guide = _place.AddComponent<Wayfinder>();
            _guide.Begin(_player);
            var stands = new System.Collections.Generic.List<(Shop shop, Transform stand)>();
            foreach (Shop shop in TownBook.Shops)
            {
                if (shop.Scene == GameScenes.MainMenu)
                {
                    stands.Add((shop, shop.Build(_place.transform, Stock.Found)));
                }
            }

            // The ground has been worked out before they stood there: they are cut out of it.
            foreach (BoxCollider solid in _place.GetComponentsInChildren<BoxCollider>())
            {
                var inTheWay = solid.gameObject.AddComponent<NavMeshObstacle>();
                (inTheWay.shape, inTheWay.center, inTheWay.size, inTheWay.carving) = (NavMeshObstacleShape.Box, solid.center, solid.size, true);
            }

            foreach (Giver.Person person in TownBook.People)
            {
                if (person.Scene != GameScenes.MainMenu)
                {
                    continue;
                }

                Quaternion facing = Quaternion.Euler(0f, person.Yaw, 0f);
                if (!FreeSpot.Find(person.At, facing, new Vector3(0.4f, 0.8f, 0.4f), out Vector3 at))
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
            public override string Trait => $"有比賽給你。你有 {PlayerCareer.Current.Money} 枚";
            public override string MineVerb => "談談";
            public override void UseMine() => Talk();
        }
    }
}
