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

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>The Germans in the Roman city, from the horn to the player's fall. That the roads lead there is in <see cref="ColosseumTests"/>.</summary>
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
        public IEnumerator Riders_ComeThroughTheGates_AreMadeUpFor_AndTheClockStopsWithThePlayer()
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

            // Behind every post there is linen, and over every gate a rope that he may cut once.
            Assert.That(UnityEngine.Object.FindObjectsByType<BandagePlace>().Length, Is.EqualTo(Posts.All.Count));
            GateRope[] ropes = UnityEngine.Object.FindObjectsByType<GateRope>();
            Assert.That(ropes.Length, Is.EqualTo(RomanCityLayout.MainStreets.Length));
            GateRope rope = ropes.First(r => r.Number != invasion.Plan.Post.Gate);
            rope.UseMine();
            yield return Until(() => rope.Gate.IsShut, 3f, "the grating is down");
            Assert.That((rope.MineVerb, Physics.Raycast(rope.Gate.Place + new Vector3(0f, 1f, 0f) - 2f * Outward(rope.Number), Outward(rope.Number), 4f)), Is.EqualTo(((string)null, true)), "nobody gets through");
            invasion.Player.Health.ApplyHit(new HitInfo(BodyZone.Torso, 60f, false, invasion.Player.transform.position, Vector3.back, 5f, null, null));
            invasion.Player.Health.Mend(1000f);
            Assert.That(invasion.Player.Health.Current, Is.EqualTo(invasion.Player.Health.Max));

            invasion.Player.Health.SetMax(100000f); // he only looks on
            yield return Until(() => invasion.Horde.Men.Count(m => D(m.transform.position) < RomanCityLayout.OuterD) >= 8, 45f, "most are in the streets");
            MeleeCombatant rider = invasion.Horde.Men[0];
            Fell(rider);
            Assert.That(invasion.Horde.Standing, Is.EqualTo(11));
            yield return Until(() => invasion.Horde.Standing == 12, 20f, "another came for him");
            yield return Until(() => invasion.Horde.Men.Any(m => !m.IsDead && m.Ride == null && m.transform.position.y > 6f), 60f, "they got off and came up on the wall");

            invasion.Decided += () => decided = true;
            Fell(invasion.Player);
            float held = invasion.Held;
            yield return new WaitForSeconds(0.2f);
            Assert.That((decided, invasion.Held), Is.EqualTo((true, held)));
            Assert.That(held, Is.GreaterThan(5f));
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
            Assert.That(garrison.Reserve?.Members.Count, Is.EqualTo(10), "the gladiators");
            Assert.That(garrison.Men.Count, Is.GreaterThan(130), "and the citizens");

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
            Assert.That(garrison.Standing, Is.GreaterThan(120));

            // A gate where nobody is left is lost.
            Garrison.Held gate = gates[invasion.Plan.Post.Gate];
            foreach (MeleeCombatant man in gate.Squads[0].Members.Select(m => m.GetComponent<MeleeCombatant>()).Where(m => !m.IsDead).ToArray())
            {
                Fell(man);
            }

            yield return Until(() => gate.Lost, 3f, "it is given up");
            Assert.That(gates.Count(g => g.Lost), Is.EqualTo(1));

            // When senators are left in the arena only, everybody comes to the sand.
            foreach (MeleeCombatant senator in invasion.Senators.Refuges.Where(r => !r.IsLast).SelectMany(r => r.Senators.Members).Select(m => m.GetComponent<MeleeCombatant>()).ToArray())
            {
                Fell(senator);
            }

            yield return Until(() => garrison.StandsLast, 3f, "the last stand");
            Assert.That(garrison.Places.Where(p => !p.Lost).Count(), Is.EqualTo(ColosseumLayout.ExitTunnelDegrees.Length), "only the tunnels are held");
            Squad runs = gates.First(g => g != gate).Squads[0];
            yield return Until(() => D(runs.Centre) < RomanCityLayout.WallD - 20f, 15f, "they have left their gate for the arena");

            // Without senators there is nothing left to hold out for.
            foreach (MeleeCombatant senator in invasion.Senators.Refuges.Where(r => r.IsLast).SelectMany(r => r.Senators.Members).Select(m => m.GetComponent<MeleeCombatant>()).ToArray())
            {
                Assert.That(invasion.Current, Is.EqualTo(Invasion.State.Fighting));
                Fell(senator);
            }

            Assert.That((invasion.Senators.Left, invasion.Current, invasion.Player.IsDead), Is.EqualTo((0, Invasion.State.Over, false)));
        }

        private static Vector3 Outward(int gate) => ColosseumLayout.Normal(RomanCityLayout.MainStreets[gate].Theta);

        private static float D(Vector3 at)
        {
            RomanCityLayout.Locate(at.x, at.z, out _, out float d);
            return d;
        }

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
