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
            Horde.Folder = null;
            Cursor.lockState = CursorLockMode.None;
            if (_scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        private static T Load<T>(string path) where T : UnityEngine.Object => UnityEditor.AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/" + path);

        /// <summary>So many gates are attacked in most of these: the north-eastern and, over the bridge, the north-western.</summary>
        private const int Two = 2;

        private IEnumerator LoadInvasion(string post, int riders, bool defended, int climbers = 0, float heartened = 60f, int stormers = 0, int bowmen = 0, int gates = Two, bool madeUp = false)
        {
            Horde.Folder = Application.temporaryCachePath;
            Invasion.Prepare(new InvasionPlan
            {
                Post = Posts.Of(post), Riders = riders, Climbers = climbers, Stormers = stormers, Bowmen = bowmen, Defended = defended, Warning = 1f, Heartened = heartened, Gates = gates, MadeUp = madeUp, Seed = 1,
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
            yield return LoadInvasion("wall", 12, defended: false, madeUp: true);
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

        /// <summary>It is 134 m to the gates, and as far again to the temple.</summary>
        [UnityTest]
        public IEnumerator AllOfThem_StormTheirGate_AndAfterAFightTheyGoOnToTheirGoal()
        {
            yield return LoadInvasion("temple", 10, defended: false);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 60f, "they charge");
            MeleeCombatant player = invasion.Player;
            player.Health.SetMax(100000f);
            MeleeCombatant[] first = invasion.Horde.Men.ToArray();
            yield return Until(() => first.All(m => D(m.transform.position) < RomanCityLayout.WallD), 30f, "nobody rides about outside");

            // He stands in the way of those who are bound for his post, and is gone again.
            Post post = invasion.Plan.Post;
            MeleeCombatant[] his = first.OrderBy(m => (m.transform.position - Posts.All[post.Gate].Place).sqrMagnitude).Take(5).ToArray();
            var motor = player.GetComponent<FirstPersonMotor>();
            motor.Teleport(his[0].transform.position + his[0].transform.forward * 8f, 0f);
            yield return Until(() => his.Any(m => m.GetComponent<DuelistBrain>().Opponent == player), 5f, "they go for him");
            motor.Teleport(post.Place, 0f);
            yield return Until(() => his.Count(m => (m.transform.position - post.Before).magnitude < 20f) >= 3, 60f, "and on to the temple");
        }

        /// <summary>
        /// Band after band goes over the bridge two abreast: 15 bands some 3 s apart and 134 m to ride,
        /// that takes a good minute.
        /// </summary>
        [UnityTest]
        public IEnumerator AllTheRidersOfTheWesternRoad_GetOverTheBridge_AndThroughTheOpenGate()
        {
            yield return LoadInvasion("temple", 300, defended: false);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they charge");
            invasion.Player.Health.SetMax(1000000f);
            Vector3 gate = Posts.All[1].Place, other = Posts.All[0].Place;
            MeleeCombatant[] western = invasion.Horde.Men.Where(m => (m.transform.position - gate).sqrMagnitude < (m.transform.position - other).sqrMagnitude).ToArray();
            Assert.That(western.Length, Is.EqualTo(150));
            int Outside() => western.Count(m => !m.IsDead && D(m.transform.position) > RomanCityLayout.WallD);
            float end = Time.time + 110f;
            while (Outside() > 7) // one or the other may have got off or been thrown
            {
                Assert.That(Time.time, Is.LessThan(end), $"{Outside()} of 150 are still outside, {invasion.Horde.Stuck} bands do not get on");
                yield return null;
            }
        }

        /// <summary>They ride 134 m, those of the west over the bridge, and have to break the shields in the gate: that takes a good minute.</summary>
        [UnityTest]
        public IEnumerator ThroughTheOpenGate_TheyRideOnAndFight_AndNobodyStandsAboutBehindIt()
        {
            yield return LoadInvasion("temple", 150, defended: true);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they charge");
            invasion.Player.Health.SetMax(1000000f);
            Horde horde = invasion.Horde;
            DuelistBrain[] first = horde.Men.Select(m => m.GetComponent<DuelistBrain>()).ToArray();
            bool GotOn(DuelistBrain man)
            {
                Vector3 at = man.transform.position;
                return man.Opponent != null || (D(at) < RomanCityLayout.WallD - 3f && Posts.All.Take(2).All(p => (p.Place - at).magnitude > 30f));
            }

            const int hemmedIn = 2; // one or the other may have been thrown, or have no room for his horse
            float end = Time.time + 110f;
            for (bool done = false; !done;)
            {
                DuelistBrain[] left = first.Where(m => m != null && !Man(m).IsDead).ToArray();
                int on = left.Count(GotOn);
                done = on >= left.Length * 0.8f;
                Assert.That(horde.IdleInTheGate, Is.LessThanOrEqualTo(hemmedIn), $"so many have stood behind a gate for {Horde.StandsAbout} s with nobody to fight, see {Horde.FilePath}");
                Assert.That(Time.time, Is.LessThan(end), $"only {on} of {left.Length} are in the city or fight, see {Horde.FilePath}");
                yield return null;
            }
        }

        /// <summary>The ladders are carried 126 m and the ram is pushed 110 m, and then it needs a dozen blows: a minute and a half.</summary>
        [UnityTest]
        public IEnumerator TheMenOnFoot_ClimbTheWallAndRamTheGateAtOnce_AndComeInWhenItBreaks()
        {
            yield return LoadInvasion("wall", 0, defended: false, climbers: 40);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 60f, "they set out");
            invasion.Player.Health.SetMax(100000f);
            Horde horde = invasion.Horde;
            Assert.That((horde.IsShut(0), horde.IsShut(1)), Is.EqualTo((true, true)));
            Vector3 gate = Posts.All[0].Place;
            MeleeCombatant[] here = horde.Men.OrderBy(m => (m.transform.position - gate).sqrMagnitude).Take(20).ToArray();

            yield return Until(() => here.Count(m => !m.IsDead && Colosseum.IsOnTheWalk(m.transform.position)) >= 3, 120f, "they climb to him");
            Assert.That(horde.RamOf(0).Out, Is.LessThan(60f), "meanwhile the ram has come up the road");
            yield return Until(() => !horde.IsShut(0) && !horde.IsShut(1), 90f, "both gates are broken in");
            Assert.That(horde.RamOf(0).Blows, Is.GreaterThanOrEqualTo(Mathf.FloorToInt(CityDoors.Strength)));

            invasion.Player.GetComponent<FirstPersonMotor>().Teleport(Vector3.up * 0.05f, 0f); // on the sand
            yield return Until(() => here.Where(m => !m.IsDead).All(m => m.OnLadder == null && D(m.transform.position) < RomanCityLayout.WallD - 3f), 90f, "down into the city, or in by the gate");
        }

        /// <summary>The ram needs a minute and a half until the doors give, and only then do they set out: over the bridge, two abreast.</summary>
        [UnityTest]
        public IEnumerator WhenTheWesternGateBreaks_ThoseDrawnUpBehindTheBridgeRideOverItAtOnce()
        {
            yield return LoadInvasion("temple", 300, defended: false, climbers: 100);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they set out");
            invasion.Player.Health.SetMax(1000000f);
            Vector3 gate = Posts.All[1].Place, other = Posts.All[0].Place;
            MeleeCombatant[] western = invasion.Horde.Men.Where(m => m.Ride != null && (m.transform.position - gate).sqrMagnitude < (m.transform.position - other).sqrMagnitude).ToArray();
            Assert.That(western.Length, Is.EqualTo(150));
            yield return Until(() => !invasion.Horde.IsShut(1), 150f, "the doors give");
            float bridgeEnds = InvasionRoads.NarrowOf(1).from;
            int Over() => western.Count(m => D(m.transform.position) < RomanCityLayout.WallD || InvasionRoads.Along(1, m.transform.position) < bridgeEnds);
            float end = Time.time + 40f;
            while (Over() < 75)
            {
                Assert.That(Time.time, Is.LessThan(end), $"only {Over()} of 150 are over the bridge, see {Horde.FilePath}");
                yield return null;
            }
        }

        /// <summary>The ram needs the better part of a minute to the gate, and over the bridge they ride behind it.</summary>
        [UnityTest]
        public IEnumerator UntilTheGateBreaks_TheRidersStandDrawnUpBeforeIt_AndLetTheRamThrough()
        {
            yield return LoadInvasion("temple", 60, defended: false, climbers: 40);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 60f, "the horn has been blown");
            Horde horde = invasion.Horde;
            MeleeCombatant[] riders = horde.Men.Where(m => m.Ride != null && !m.HasBow).ToArray();
            yield return Until(() => horde.RamOf(0).Out < 12f && horde.RamOf(1).Out < 12f, 90f, "both rams have come to their gates");
            bool Stands(MeleeCombatant m)
            {
                Vector3 to = Posts.All.Take(2).Select(p => p.Place - m.transform.position).OrderBy(v => v.sqrMagnitude).First();
                to.y = 0f;
                return m.IsDead || m.Ride == null || (Mathf.Abs(m.Ride.Motor.Speed) < 1f && to.magnitude > 50f && to.magnitude < 150f && Vector3.Angle(m.Ride.transform.forward, to) < 45f);
            }

            yield return Until(() => riders.Count(Stands) >= riders.Length * 9 / 10, 30f, "they stand on the road and look at the gate");
            Assert.That(horde.IsShut(0) || horde.IsShut(1), Is.True, "all that before the gates are broken");
        }

        /// <summary>The archers stand in front until the ladders are up, which takes most of a minute.</summary>
        [UnityTest]
        public IEnumerator WhenTheGateBreaks_ThoseInArmourAreTheFirstThrough()
        {
            yield return LoadInvasion("temple", 60, defended: false, climbers: 40);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 60f, "the horn has been blown");
            Horde horde = invasion.Horde;
            Vector3 gate = Posts.All[0].Place;
            MeleeCombatant[] archers = horde.Men.Where(m => m.Ride != null && m.HasBow && (m.transform.position - gate).sqrMagnitude < (m.transform.position - Posts.All[1].Place).sqrMagnitude).ToArray();
            yield return Until(() => archers.All(m => m.IsDead || D(m.transform.position) < RomanCityLayout.WallD + 20f), 90f, "the archers are at the wall");
            Assert.That(horde.IsShut(0), Is.True);
            horde.DoorsOf(0).Strike(CityDoors.Strength);
            bool IsThrough(MeleeCombatant m) => m.Ride != null && D(m.transform.position) < RomanCityLayout.WallD - 4f && (m.transform.position - gate).magnitude < 40f;
            yield return Until(() => horde.Men.Any(IsThrough), 25f, "they are through");
            Assert.That(horde.Men.First(IsThrough).Ride.Definition.name, Is.EqualTo("ArmouredHorse"));
            yield return Until(() => horde.Men.Count(IsThrough) >= 10, 25f, "and the others after them");
        }

        /// <summary>The archers run 50 m to their places, and the player is the only one who holds the wall: whoever does not see him from there looks for another place.</summary>
        [UnityTest]
        public IEnumerator BeforeTheRam_ArchersOnFootTakeTheirPlaces_AndShootAtTheWall()
        {
            yield return LoadInvasion("wall", 0, defended: false, climbers: 20, stormers: 20, bowmen: 40);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 60f, "they set out");
            invasion.Player.Health.SetMax(1000000f);
            Horde horde = invasion.Horde;
            Vector3 gate = Posts.All[0].Place;
            DuelistBrain[] archers = horde.Men.Where(m => m.HasBow && (m.transform.position - gate).sqrMagnitude < (m.transform.position - Posts.All[1].Place).sqrMagnitude).Select(m => m.GetComponent<DuelistBrain>()).ToArray();
            Assert.That(archers.Length, Is.EqualTo(20));
            yield return Until(() => archers.Count(m => m.AtStation) >= 15, 40f, "they stand before the wall");
            Assert.That(horde.RamOf(0).Out, Is.GreaterThan(20f), "and the ram comes after them");
            yield return Until(() => archers.Sum(m => m.ShotsLoosed) >= 5, 40f, "they shoot at him");
        }

        /// <summary>Those behind the ram have 118 m to run, in the west over the bridge.</summary>
        [UnityTest]
        public IEnumerator WhenTheDoorsGive_ThoseBehindTheRamRushInByBothGates()
        {
            yield return LoadInvasion("temple", 0, defended: false, climbers: 20, stormers: 100, bowmen: 40);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 60f, "they set out");
            invasion.Player.Health.SetMax(1000000f);
            Horde horde = invasion.Horde;
            Assert.That(horde.Chiefs.Select(c => c.Ride), Is.EqualTo(new Mount[] { null, null }), "a chief on foot to each road");
            MeleeCombatant[] behindTheRams = horde.Men.Where(m => !m.HasBow && Enumerable.Range(0, Two).Any(g => InvasionRoads.Along(g, m.transform.position) >= 112f && Mathf.Abs(InvasionRoads.AsideOf(g, m.transform.position)) < 8f)).ToArray();
            Assert.That(behindTheRams.Length, Is.EqualTo(100));
            horde.DoorsOf(0).Strike(CityDoors.Strength);
            horde.DoorsOf(1).Strike(CityDoors.Strength);
            float end = Time.time + 60f;
            for (int inside = 0; inside < 80;)
            {
                inside = behindTheRams.Count(m => D(m.transform.position) < RomanCityLayout.WallD - 3f);
                Assert.That(Time.time, Is.LessThan(end), $"only {inside} of 100 are in, see {Horde.FilePath}");
                yield return null;
            }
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
            Assert.That(his.Members.Count, Is.GreaterThanOrEqualTo(8), "there is room for them beside him");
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
            yield return LoadInvasion("wall", 5, defended: false, madeUp: true);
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

        /// <summary>He is watched for as long as it would take him to come back if anybody did: 15 s.</summary>
        [UnityTest]
        public IEnumerator WhenHeFalls_HeStaysDownAndLooksOn_AndNobodyComesForTheOthers()
        {
            yield return LoadInvasion("wall", 12, defended: true);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they set out");
            int ours = invasion.Garrison.Raised;
            Fell(invasion.Player);
            yield return Until(() => invasion.IsWatching, 5f, "he looks on");
            Assert.That(UnityEngine.Object.FindAnyObjectByType<Spectator>().Watched, Is.Not.Null);
            Fell(invasion.Garrison.His.Members[0].GetComponent<MeleeCombatant>());
            yield return new WaitForSeconds(Reinforcements.ReadyAfter + 1f);
            Assert.That((invasion.Player.IsDead, invasion.Garrison.Raised, invasion.Current), Is.EqualTo((true, ours, Invasion.State.Fighting)));
        }

        [UnityTest]
        public IEnumerator WhenTheLastOfThemFallsBeforeTheFiveShutGates_TheCityIsHeld()
        {
            yield return LoadInvasion("wall", 0, defended: true, climbers: 10, stormers: 10, gates: InvasionRoads.Gates);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they set out");
            Horde horde = invasion.Horde;
            Assert.That(Enumerable.Range(0, InvasionRoads.Gates).Select(g => horde.IsShut(g) && horde.RamOf(g) != null && horde.WallsOf(g) != null), Is.All.True, "a ram and ladders before every gate");
            foreach (MeleeCombatant man in horde.Men.Where(m => m != null && !m.IsDead).ToArray())
            {
                Fell(man);
            }

            yield return Until(() => invasion.Current == Invasion.State.Over, 1f, "it is over");
            Assert.That((invasion.IsWon, invasion.Senators.Left > 0), Is.EqualTo((true, true)));
        }

        /// <summary>Six riders to a road. It takes some 20 s: they start 134 m before the gates, and only there is it seen that the walls hold.</summary>
        [UnityTest]
        public IEnumerator TheGarrison_ClosesTheGatesWithShields_AndHisSquadDoesAsHeSays()
        {
            yield return LoadInvasion("temple", 12, defended: true);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Horn, 90f, "they are drawn up");
            Garrison garrison = invasion.Garrison;
            Assert.That(garrison.Men.Select(m => m.Side), Is.All.EqualTo(Sides.First));
            Garrison.Held[] gates = garrison.Places.Take(InvasionRoads.Gates).ToArray();
            Assert.That(garrison.Places.Select(p => p.Quota), Is.All.GreaterThanOrEqualTo(8), "gates, buildings and the arena are held");
            Assert.That(garrison.Men.Count(m => m.HasBow && D(m.transform.position) < 3f && m.transform.position.y > 2f), Is.GreaterThan(20), "archers over the sand");
            Assert.That(garrison.Reserve?.Members.Count, Is.EqualTo(10), "the gladiators");
            Assert.That(garrison.Men.Count, Is.GreaterThan(500), "there was room for all of them");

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
            Assert.That(garrison.Standing, Is.GreaterThan(480));

            // Without senators there is nothing left to hold out for.
            foreach (MeleeCombatant senator in invasion.Senators.Refuges.SelectMany(r => r.Senators.Members).Select(m => m.GetComponent<MeleeCombatant>()).Where(m => !m.IsDead).ToArray())
            {
                Assert.That(invasion.Current, Is.EqualTo(Invasion.State.Fighting));
                Fell(senator);
            }

            Assert.That((invasion.Senators.Left, invasion.Current, invasion.Player.IsDead), Is.EqualTo((0, Invasion.State.Over, false)));
        }

        /// <summary>They come 15 s after the others have fallen, when the first riders have come in by the open gate.</summary>
        [UnityTest]
        public IEnumerator TheFallen_ComeOutOfTheArenaAgain_AndGoForTheNearestEnemy()
        {
            yield return LoadInvasion("wall", 12, defended: true, madeUp: true);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they charge");
            invasion.Player.Health.SetMax(100000f);
            Garrison garrison = invasion.Garrison;
            var first = garrison.Men.ToList();
            Squad shields = garrison.Places[invasion.Plan.Post.Gate].Squads[0];
            foreach (MeleeCombatant man in shields.Members.Select(m => m.GetComponent<MeleeCombatant>()).Where(m => !m.IsDead).ToArray())
            {
                Fell(man);
            }

            MeleeCombatant[] came = Array.Empty<MeleeCombatant>();
            yield return Until(() => (came = garrison.Men.Where(m => m != null && !m.IsDead && !first.Contains(m)).ToArray()).Length >= 6, 40f, "others come");
            Assert.That(came.Select(m => D(m.transform.position)), Is.All.LessThan(30f), "out of the arena");
            yield return Until(() => came.Count(m => m != null && !m.IsDead && m.GetComponent<DuelistBrain>().Opponent != null) >= 3, 60f, "they are at the enemy");
        }

        /// <summary>The way in is free, so that they are in the streets after some 25 s; then half a minute of fighting.</summary>
        [UnityTest]
        public IEnumerator WithAnEnemyNearby_NobodyStandsIdle()
        {
            yield return LoadInvasion("temple", 20, defended: true);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they charge");
            invasion.Player.Health.SetMax(100000f);
            Garrison garrison = invasion.Garrison;
            foreach (MeleeCombatant man in garrison.Places.Take(InvasionRoads.Gates).SelectMany(g => g.Squads[0].Members).Select(m => m.GetComponent<MeleeCombatant>()).ToArray())
            {
                Fell(man);
            }

            bool IsInside(MeleeCombatant m) => m != null && !m.IsDead && D(m.transform.position) < RomanCityLayout.WallD - 5f;
            yield return Until(() => invasion.Horde.Men.Count(IsInside) >= 8, 45f, "they are in the streets");
            // Not those who hold a place in ranks, and not those in the arena.
            Squad[] free = garrison.Places.Skip(InvasionRoads.Gates).Where(p => !p.InTheArena).Select(p => p.Squads[0]).Append(garrison.Reserve).ToArray();
            var since = new System.Collections.Generic.Dictionary<MeleeCombatant, (Vector3 at, float from)>();
            for (float end = Time.time + 30f; Time.time < end;)
            {
                MeleeCombatant[] germans = invasion.Horde.Men.Where(IsInside).ToArray();
                MeleeCombatant[] guards = free.SelectMany(s => s.Members).Where(m => m != null).Select(Man).Where(IsInside).ToArray();
                foreach (MeleeCombatant man in germans.Concat(guards))
                {
                    MeleeCombatant[] others = germans.Contains(man) ? guards : germans;
                    Vector3 at = man.transform.position;
                    bool busy = man.GetComponent<DuelistBrain>().Opponent != null || man.GetComponent<HitReactions>().IsDown
                        || !others.Any(o => (o.transform.position - at).magnitude < 25f && Mathf.Abs(o.transform.position.y - at.y) < 2f);
                    if (busy || !since.TryGetValue(man, out (Vector3 at, float from) stood) || (stood.at - at).sqrMagnitude > 0.25f)
                    {
                        since[man] = (at, Time.time);
                        continue;
                    }

                    Assert.That(Time.time - stood.from, Is.LessThan(6f), $"{man.name} stands about at {at} with an enemy near");
                }

                yield return null;
            }
        }

        /// <summary>They have to ride 134 m in before that, which takes some 25 s; to turn back they would need a few seconds more.</summary>
        [UnityTest]
        public IEnumerator WhenTheirChiefFalls_TheyFightOn_AndItIsTheOthersWhoTakeHeart()
        {
            yield return LoadInvasion("wall", 20, defended: false);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Horn, 60f, "they are drawn up");
            invasion.Player.Health.SetMax(100000f);
            MeleeCombatant[] chiefs = invasion.Horde.Chiefs.ToArray();
            Assert.That(chiefs.Length, Is.EqualTo(Two), "one to a road");
            Assert.That(chiefs.Select(c => c.GetComponentInChildren<Banner>()), Is.All.Not.Null);
            int road = invasion.Plan.Post.Gate;
            MeleeCombatant chief = chiefs.OrderBy(c => (c.transform.position - InvasionRoads.From(road, 134f).at).sqrMagnitude).Last(); // far from the player, who might draw them
            MeleeCombatant[] his = invasion.Horde.Men.Where(m => m != chief && (m.transform.position - chief.transform.position).magnitude < 40f).ToArray();
            Assert.That(his, Is.Not.Empty);
            yield return Until(() => his.All(m => D(m.transform.position) < RomanCityLayout.WallD - 5f), 60f, "they are in the city");
            Fell(chief);
            Assert.That((Morale.IsHigh(invasion.Player.Side), Morale.IsHigh(chief.Side)), Is.EqualTo((true, false)));
            const float turnsBackWithin = 10f;
            float end = Time.time + turnsBackWithin;
            while (Time.time < end)
            {
                Assert.That(his.Where(m => !m.IsDead).Select(m => D(m.transform.position)), Is.All.LessThan(RomanCityLayout.WallD + 3f), "somebody rides out again");
                yield return null;
            }
        }

        /// <summary>They go up to a gate, 90 m away, and have to walk back; all that before the ram has broken it, which takes a minute and a half.</summary>
        [UnityTest]
        public IEnumerator WhenTheirChiefFallsBeforeAGateBreaks_ThePickedMenGoOut_AndComeBackToThePlaza()
        {
            yield return LoadInvasion("temple", 0, defended: true, heartened: 12f, stormers: 20);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they charge");
            invasion.Player.Health.SetMax(1000000f);
            float[] Away() => invasion.Garrison.PickedMen.Select(p => p.squad.Members.Average(m => (m.transform.position - p.place).magnitude)).ToArray();
            Assert.That(Away(), Is.All.LessThan(15f), "they stand on the plaza");
            Fell(invasion.Horde.Chiefs.First());
            yield return Until(() => Away().All(far => far > 20f), 12f, "they go up to the gate");
            yield return Until(() => Away().All(far => far < 15f), 45f, "they are back");
        }

        /// <summary>The ram needs a minute and a half: the doors are struck in at once instead. The plaza is 90 m from the gate, and more for those who have to go round the arena.</summary>
        [UnityTest]
        public IEnumerator ToTheGateThatBreaksFirst_ThePickedMenGo()
        {
            yield return LoadInvasion("temple", 0, defended: true, stormers: 60);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they charge");
            invasion.Player.Health.SetMax(1000000f);
            invasion.Horde.DoorsOf(1).Strike(CityDoors.Strength);
            Vector3 gate = Posts.All[1].Place;
            int There() => invasion.Garrison.PickedMen.SelectMany(p => p.squad.Members).Count(m => m != null && (m.transform.position - gate).magnitude < 45f);
            yield return Until(() => There() >= 25, 75f, "half of them and more are behind it");
        }

        /// <summary>
        /// Halfway up the lowest tier, 5 m above the sand: whoever comes to him has stepped over the seats, or come up the stairs under
        /// them. First 500 men have to be drawn up, and then it is some 60 m from the middle of the sand round to the seats.
        /// </summary>
        [UnityTest]
        public IEnumerator ToOneAmongTheSeats_ThoseOnTheSandComeUp()
        {
            yield return LoadInvasion("wall", 0, defended: true, climbers: 10);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they set out");
            MeleeCombatant[] onTheSand = invasion.Garrison.Men.Where(m => m != null && m.transform.position.y < 1f && D(m.transform.position) < 0f).ToArray();
            Assert.That(onTheSand, Is.Not.Empty, "some hold the sand");
            MeleeCombatant one = invasion.Horde.Men.First(m => m != null && !m.IsDead && m.OnLadder == null);
            one.Health.SetMax(100000f);
            const float d = 7.6f;
            Vector3 seat = ColosseumLayout.Point(Mathf.PI * 1.5f, d, ColosseumLayout.StandHeight(d));
            one.GetComponent<DuelistBrain>().enabled = false; // he stays where he is
            one.GetComponent<FirstPersonMotor>().Teleport(seat + Vector3.up * 0.05f, 0f);
            yield return Until(() => onTheSand.Any(m => !m.IsDead && (m.transform.position - one.transform.position).magnitude < 3f), 40f, "one of them is with him");
        }

        /// <summary>The seats are stepped over in an invasion: whoever steps that high must not strike his head on the arches below. It takes a while until the city stands, and then he walks 20 m of stairs.</summary>
        [UnityTest]
        public IEnumerator FromUnderTheStands_HeGetsUpToTheSeats_AndTheGroundIsWholeToTheImperialBox()
        {
            yield return LoadInvasion("arena", 5, defended: false);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Horn, 60f, "they are drawn up");
            Assert.That(NavGround.Current.IsReachable(Vector3.zero, Colosseum.ImperialBox, false), Is.True, "from the sand up to the box");
            invasion.Player.GetComponent<PlayerInputReader>().enabled = false;
            var motor = invasion.Player.GetComponent<FirstPersonMotor>();
            foreach (int tier in new[] { 0, 1 })
            {
                (float d, float y) = Colosseum.FootOfTier(tier);
                float theta = Colosseum.Stairways.First(s => s.tier == tier).degrees * Mathf.Deg2Rad;
                float corridor = tier == 0 ? (Colosseum.InnerRingIn + Colosseum.InnerRingOut) * 0.5f : (Colosseum.RingIn + Colosseum.RingOut) * 0.5f;
                Vector3 seats = ColosseumLayout.Point(theta, d - 1f, y);
                motor.Teleport(ColosseumLayout.Point(theta, corridor, 0.05f), Quaternion.LookRotation(-ColosseumLayout.Normal(theta)).eulerAngles.y);
                motor.SetMoveInput(Vector2.up, false);
                yield return Until(() => (motor.transform.position - seats).magnitude < 1f, 15f, $"up the stairs to tier {tier}");
            }
        }

        /// <summary>With nobody else near they are the nearest he can get at; from the sand it is 60 m round by both stairs.</summary>
        [UnityTest]
        public IEnumerator OnTheSand_WithNobodyElseLeft_HeGoesUpToTheSenatorsInTheBox()
        {
            yield return LoadInvasion("wall", 0, defended: true, climbers: 10);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they set out");
            invasion.Player.Health.SetMax(100000f);
            foreach (MeleeCombatant man in invasion.Garrison.Men.Where(m => m != null && !m.IsDead).ToArray())
            {
                Fell(man);
            }

            MeleeCombatant one = invasion.Horde.Men.First(m => m != null && !m.IsDead && m.OnLadder == null);
            one.Health.SetMax(100000f);
            one.GetComponent<DuelistBrain>().Hold(null); // whatever he was carrying
            one.GetComponent<FirstPersonMotor>().Teleport(Vector3.up * 0.05f, 0f);
            yield return Until(() => (one.transform.position - Colosseum.ImperialBox).magnitude < 5f, 60f, "he is up there");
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
            Assert.That(ropes.Length, Is.EqualTo(InvasionRoads.Gates));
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
