using System;
using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Invasions;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Refuge = MedievalCombat.Invasions.Refuge;

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>The Germans in the Roman city, from the horn to the end. That the roads lead there is in <see cref="ColosseumTests"/>.</summary>
    public class InvasionTests
    {
        private Scene _scene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestClock.Restore();
            GamePause.Reset();
            Invasion.Prepare(null);
            Cursor.lockState = CursorLockMode.None;
            if (_scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        private static T Load<T>(string path) where T : UnityEngine.Object => UnityEditor.AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/" + path);

        private IEnumerator LoadInvasion(string post, int riders, bool defended)
        {
            Invasion.Prepare(new InvasionPlan
            {
                Post = Posts.Of(post), Riders = riders, Defended = defended, Warning = 1f, Seed = 1,
                FighterPrefab = Load<GameObject>("Prefabs/Duelist.prefab"), Soldiers = Load<SoldierRoster>("Data/SoldierRoster.asset"),
                Weapons = Load<WeaponCatalog>("Data/Weapons/WeaponCatalog.asset"), Mounts = Load<MountRoster>("Data/MountRoster.asset"),
            });
            string path = $"Assets/_Project/Scenes/{InvasionPlan.Scene}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
        }

        /// <summary>They ride 134 m to the gate, and one who comes later 180 m: that alone takes 25 s.</summary>
        [UnityTest]
        public IEnumerator Riders_ComeThroughTheGates_AreMadeUpFor_AndTheClockStopsWhenHeGivesUp()
        {
            yield return LoadInvasion("wall", 12, defended: false);
            TestClock.Fast();
            bool decided = false;
            Invasion invasion = Invasion.Active;
            Assert.That(invasion, Is.Not.Null);
            yield return Until(() => invasion.Current == Invasion.State.Horn, 60f, "they are drawn up");
            Assert.That(invasion.Horde.Standing, Is.EqualTo(12));
            Assert.That(invasion.Horde.Men.Select(m => D(m.transform.position)), Is.All.GreaterThan(RomanCityLayout.PlateauD), "out in the country");
            Assert.That(Vector3.Distance(invasion.Player.transform.position, invasion.Plan.Post.Place), Is.LessThan(1f), "the player is at his post, where no horse gets to");

            invasion.Player.Health.SetMax(100000f); // he only looks on
            yield return Until(() => invasion.Horde.Men.Count(m => D(m.transform.position) < RomanCityLayout.OuterD) >= 8, 45f, "most are in the streets");
            MeleeCombatant rider = invasion.Horde.Men.First(m => !invasion.Horde.Chiefs.Contains(m));
            Fell(rider);
            Assert.That(invasion.Horde.Standing, Is.EqualTo(11));
            yield return Until(() => invasion.Horde.Standing == 12, 20f, "another came for him");
            yield return Until(() => invasion.Horde.Men.Any(m => !m.IsDead && m.Ride == null && m.transform.position.y > 6f), 60f, "they got off and came up on the wall");

            invasion.Decided += () => decided = true;
            float held = invasion.Held;
            invasion.GiveUp();
            yield return new WaitForSeconds(0.2f);
            Assert.That((decided, invasion.Held), Is.EqualTo((true, held)));
            Assert.That(held, Is.GreaterThan(5f));
        }

        private static MeleeCombatant Man(DuelistBrain brain) => brain.GetComponent<MeleeCombatant>();

        /// <summary>The riders have to come within a bow's shot first: some 20 s.</summary>
        [UnityTest]
        public IEnumerator OnTheWall_HisSquadShootFromTheBattlements()
        {
            yield return LoadInvasion("wall", 12, defended: true);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Horn, 90f, "they are drawn up");
            invasion.Player.Health.SetMax(100000f);
            Squad his = invasion.Garrison.His;
            Assert.That(his.Members.Select(m => Man(m).HasBow), Is.All.True);
            yield return Until(() => his.Members.All(m => m.AtStation), 15f, "each at a gap in the battlements");
            yield return Until(() => his.Members.Any(m => m != null && Man(m).IsDrawing), 40f, "they shoot");
        }

        [UnityTest]
        public IEnumerator FromTheirGapsOnTheWall_HisSquadComeDownWhenTheyAreToldTo()
        {
            yield return LoadInvasion("wall", 5, defended: true);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Horn, 90f, "they are drawn up");
            Squad his = invasion.Garrison.His;
            yield return Until(() => his.Members.All(m => m.AtStation), 15f, "each at a gap in the battlements");
            Assert.That(invasion.Garrison.Orders.Count(PlayerOrders.Group.Mine).free, Is.EqualTo(his.Members.Count), "they are his to order about");
            Vector3 street = invasion.Plan.Post.Before;
            invasion.Player.GetComponent<FirstPersonMotor>().Teleport(street, 0f);
            Assert.That(invasion.Garrison.Orders.Give(PlayerOrders.Command.Follow), Is.True);
            yield return Until(() => his.Members.All(m => m == null || Man(m).IsDead || m.Station == null), 3f, "they come down after him");
        }

        /// <summary>He lies there for 15 s.</summary>
        [UnityTest]
        public IEnumerator WhenHeFalls_ItGoesOn_AndHeComesOutOfTheArena()
        {
            yield return LoadInvasion("wall", 5, defended: false);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 60f, "they charge");
            MeleeCombatant player = invasion.Player;
            Fell(player);
            yield return Until(() => !player.IsDead, Reinforcements.ReadyAfter + 2f, "he is back");
            yield return null;
            Assert.That(invasion.Current, Is.EqualTo(Invasion.State.Fighting));
            Assert.That(D(player.transform.position), Is.LessThan(3f), "at the edge of the sand");
            Assert.That(player.Health.Current, Is.EqualTo(player.Health.Max));
            Assert.That(player.GetComponent<PlayerCombatInput>().Suppressed, Is.False, "his arms are his own again");
        }

        /// <summary>Two riders to a road. It takes some 20 s: they start 134 m before the gates, and only there is it seen that the walls hold.</summary>
        [UnityTest]
        public IEnumerator TheGarrison_ClosesTheGatesWithShields_AndHisSquadDoesAsHeSays()
        {
            yield return LoadInvasion("temple", 12, defended: true);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Horn, 90f, "they are drawn up");
            Garrison garrison = invasion.Garrison;
            Assert.That(garrison.Men.Select(m => m.Side), Is.All.EqualTo(Sides.First));
            Garrison.Held[] gates = garrison.Places.Take(RomanCityLayout.MainStreets.Length).ToArray();
            Assert.That(gates.Select(g => g.Quota), Is.All.EqualTo(14), "ten shields and four bows");
            Assert.That(garrison.Places.Skip(gates.Length).Select(p => p.Quota), Is.All.GreaterThanOrEqualTo(4), "every building and both tunnels");
            Assert.That(garrison.Places.Where(p => p.IsLastLine).Select(p => p.Quota), Is.EqualTo(new[] { 25, 25 }), "the picked men before the tunnels");
            Assert.That(garrison.Reserve?.Members.Count, Is.EqualTo(10), "the gladiators");
            Assert.That(garrison.Men.Count, Is.GreaterThan(170), "and the citizens");

            Assert.That(invasion.Senators.Refuges.Select(r => r.Left), Is.EqualTo(invasion.Senators.Refuges.Select(r => r.Quota)), "all senators have found room");
            Refuge temple = invasion.Senators.Refuges.First(r => r.Name == "大神廟");
            int senators = invasion.Senators.Left;
            invasion.Senators.Lead(temple);
            Assert.That((invasion.Senators.Led, temple.Left, invasion.Senators.Left), Is.EqualTo((Senators.AtOnce, temple.Quota - Senators.AtOnce, senators)), "some come along with him");
            Assert.That(garrison.His.Members.Count, Is.GreaterThanOrEqualTo(8));
            Assert.That(garrison.Orders.Give(PlayerOrders.Command.Follow), Is.True, garrison.Orders.Said);
            Assert.That(invasion.Host.Squads.Where(s => s.Order == SquadOrder.Follow), Is.EqualTo(new[] { garrison.His }), "nobody else is his to order about");

            yield return Until(() => gates.All(g => g.Squads[0].Shell != null && g.Squads[0].Shell.Width > 3f), 15f, "a shield wall across every gate");
            yield return Until(() => invasion.Horde.Men.Any(m => m == null || m.IsDead), 40f, "the first of them fell");
            Assert.That(garrison.Standing, Is.GreaterThan(160));

            // Without senators there is nothing left to hold out for.
            foreach (MeleeCombatant senator in invasion.Senators.Refuges.SelectMany(r => r.Senators.Members).Select(m => m.GetComponent<MeleeCombatant>()).Where(m => !m.IsDead).ToArray())
            {
                Assert.That(invasion.Current, Is.EqualTo(Invasion.State.Fighting));
                Fell(senator);
            }

            Assert.That((invasion.Senators.Left, invasion.Current, invasion.Player.IsDead), Is.EqualTo((0, Invasion.State.Over, false)));
        }

        /// <summary>They come 15 s after the others have fallen, and it is 130 m from the sand to the gate: that alone takes a minute.</summary>
        [UnityTest]
        public IEnumerator TheFallen_ComeOutOfTheArenaAgain_AndTakeTheirGateBack()
        {
            yield return LoadInvasion("wall", 12, defended: true);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they charge");
            invasion.Player.Health.SetMax(100000f);
            Garrison.Held gate = invasion.Garrison.Places[invasion.Plan.Post.Gate];
            Squad shields = gate.Squads[0];
            foreach (MeleeCombatant man in shields.Members.Select(m => m.GetComponent<MeleeCombatant>()).Where(m => !m.IsDead).ToArray())
            {
                Fell(man);
            }

            yield return Until(() => gate.Lost, 3f, "it is given up");
            yield return Until(() => shields.Standing >= 8, 60f, "others gather for it");
            Assert.That(D(shields.Centre), Is.LessThan(5f), "in the arena");
            yield return Until(() =>
            {
                foreach (MeleeCombatant rider in invasion.Horde.Men.Where(m => m != null && !m.IsDead && D(m.transform.position) < RomanCityLayout.WallD + 40f).ToArray())
                {
                    Fell(rider); // how well they fight is not asked here
                }

                return !gate.Lost;
            }, 120f, "it is theirs again");
            yield return Until(() => shields.Shell != null && shields.Shell.Width > 3f, 20f, "and shut");
        }

        /// <summary>They have to ride 134 m in before that, and out again: some 40 s.</summary>
        [UnityTest]
        public IEnumerator WhenTheirChiefFalls_ThoseOfHisRoadRideBackOut()
        {
            yield return LoadInvasion("wall", 20, defended: false);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Horn, 60f, "they are drawn up");
            invasion.Player.Health.SetMax(100000f);
            MeleeCombatant[] chiefs = invasion.Horde.Chiefs.ToArray();
            Assert.That(chiefs.Length, Is.EqualTo(RomanCityLayout.MainStreets.Length), "one to a road");
            Assert.That(chiefs.Select(c => c.GetComponentInChildren<Banner>()), Is.All.Not.Null);
            int road = invasion.Plan.Post.Gate;
            MeleeCombatant chief = chiefs.OrderBy(c => (c.transform.position - InvasionRoads.From(road, 134f).at).sqrMagnitude).Last(); // far from the player, who might draw them
            MeleeCombatant[] his = invasion.Horde.Men.Where(m => m != chief && (m.transform.position - chief.transform.position).magnitude < 40f).ToArray();
            Assert.That(his, Is.Not.Empty);
            yield return Until(() => his.All(m => D(m.transform.position) < RomanCityLayout.WallD - 5f), 60f, "they are in the city");
            Fell(chief);
            yield return Until(() => his.All(m => D(m.transform.position) > RomanCityLayout.WallD + 5f), Horde.StayAway, "they have ridden out again");
        }

        /// <summary>His own is behind the wall's post, two steps from where he starts.</summary>
        [UnityTest]
        public IEnumerator BehindHisPost_HeBindsHisWoundsOnce_WhileNothingStrikesHim()
        {
            yield return LoadInvasion("wall", 5, defended: false);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Horn, 60f, "they are drawn up");
            BandagePlace[] all = UnityEngine.Object.FindObjectsByType<BandagePlace>();
            Assert.That(all.Length, Is.EqualTo(Posts.All.Count), "one behind every post");
            MeleeCombatant player = invasion.Player;
            BandagePlace place = all.OrderBy(b => (b.transform.position - player.transform.position).sqrMagnitude).First();
            Assert.That(place.MineVerb, Is.Null, "he is not hurt");
            for (int i = 0; i < 6; i++)
            {
                Hurt(player, 6f); // none of them throws him down
            }

            float hurt = player.Health.Current;
            place.IsHeld = () => true;
            place.UseMine();
            yield return new WaitForSeconds(BandagePlace.Seconds * 0.5f);
            Hurt(player, 1f);
            yield return new WaitForSeconds(BandagePlace.Seconds);
            Assert.That(player.Health.Current, Is.LessThan(hurt), "a blow has ended it");
            place.UseMine();
            yield return Until(() => player.Health.Current > hurt, BandagePlace.Seconds + 1f, "bound");
            yield return null;
            Assert.That(place.enabled, Is.False, "the linen is used up");
        }

        [UnityTest]
        public IEnumerator CuttingTheRope_ShutsTheGate_Once()
        {
            yield return LoadInvasion("wall", 5, defended: false);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Horn, 60f, "they are drawn up");
            GateRope[] ropes = UnityEngine.Object.FindObjectsByType<GateRope>();
            Assert.That(ropes.Length, Is.EqualTo(RomanCityLayout.MainStreets.Length));
            GateRope rope = ropes[0];
            Vector3 outward = ColosseumLayout.Normal(RomanCityLayout.MainStreets[rope.Number].Theta), within = rope.Gate.Place + Vector3.up - outward * 2f;
            Assert.That(Physics.Raycast(within, outward, 4f), Is.False, "it stands open");
            rope.UseMine();
            yield return Until(() => rope.Gate.IsShut, 3f, "the grating is down");
            Assert.That((rope.MineVerb, Physics.Raycast(within, outward, 4f)), Is.EqualTo(((string)null, true)), "nobody gets through");
        }

        private static float D(Vector3 at)
        {
            RomanCityLayout.Locate(at.x, at.z, out _, out float d);
            return d;
        }

        private static void Hurt(MeleeCombatant man, float by) =>
            man.Health.ApplyHit(new HitInfo(BodyZone.Torso, by, false, man.transform.position + Vector3.up, Vector3.back, 1f, null, null));

        private static void Fell(MeleeCombatant man) =>
            man.Health.ApplyHit(new HitInfo(BodyZone.Torso, 1000000f, true, man.transform.position + Vector3.up, Vector3.back, 5f, null, null));

        private static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            for (float end = Time.time + seconds; !done();)
            {
                Assert.That(Time.time, Is.LessThan(end), what);
                yield return null;
            }
        }
    }
#endif
}
