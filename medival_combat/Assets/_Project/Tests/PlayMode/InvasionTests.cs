using System;
using System.Collections;
using System.Collections.Generic;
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

        /// <summary>Without a ram, which the stormers bring, or climbers enough for a second band, the gates stand open.</summary>
        private IEnumerator LoadInvasion(string post, bool defended, int climbers = 0, int stormers = 0, int bowmen = 0, int gates = Two, float heartened = 60f)
        {
            Horde.Folder = Application.temporaryCachePath;
            Invasion.Prepare(new InvasionPlan
            {
                Post = Posts.Of(post), Climbers = climbers, Stormers = stormers, Bowmen = bowmen, Defended = defended, Warning = 1f, Heartened = heartened, Gates = gates, Seed = 1,
                FighterPrefab = Load<GameObject>("Prefabs/Duelist.prefab"), Soldiers = Load<SoldierRoster>("Data/SoldierRoster.asset"),
                Weapons = Load<WeaponCatalog>("Data/Weapons/WeaponCatalog.asset"), Mounts = Load<MountRoster>("Data/MountRoster.asset"),
            });
            string path = $"Assets/_Project/Scenes/{InvasionPlan.Scene}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
        }

        /// <summary>
        /// They have no part in what is tested. More than five hundred hold the city, and every frame with all of them
        /// takes many times as long as one with those it is about.
        /// </summary>
        private static void SendAway(IEnumerable<MeleeCombatant> men)
        {
            foreach (MeleeCombatant man in men.Where(m => m != null).ToArray())
            {
                man.gameObject.SetActive(false);
            }
        }

        /// <summary>He is to stand there for as long as the test needs him. A clean hit on a bare head kills, however much health he has.</summary>
        private static void MakeHardToKill(MeleeCombatant man)
        {
            man.Health.SetMax(1000000f);
            foreach (HitZone head in man.GetComponentsInChildren<HitZone>().Where(z => z.Zone == BodyZone.Head))
            {
                head.Wear(ArmourMaterial.Plate);
            }
        }

        /// <summary>
        /// The ladders are carried 126 m and the rams are pushed 110 m: about a minute. The test helps with the blows, of which
        /// the doors take a dozen. To each gate come ten for the ram and four for every ladder: with fewer, whoever has set one up
        /// goes back for the next, and the doors give way before anybody climbs.
        /// </summary>
        [UnityTest]
        public IEnumerator TheMenOnFoot_ClimbTheWallAndRamTheGateAtOnce_AndComeInWhenItBreaks()
        {
            yield return LoadInvasion("wall", defended: false, climbers: 100);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 60f, "they set out");
            MakeHardToKill(invasion.Player);
            Horde horde = invasion.Horde;
            Assert.That((horde.IsShut(0), horde.IsShut(1)), Is.EqualTo((true, true)));
            Vector3 gate = Posts.All[0].Place;
            MeleeCombatant[] here = horde.Men.OrderBy(m => (m.transform.position - gate).sqrMagnitude).Take(50).ToArray();

            yield return Until(() => here.Count(m => !m.IsDead && Colosseum.IsOnTheWalk(m.transform.position)) >= 3, 120f, "they climb to him");
            Assert.That(horde.RamOf(0).Out, Is.LessThan(60f), "meanwhile the ram has come up the road");
            yield return Until(() => horde.RamOf(0).Blows >= 2 && horde.RamOf(1).Blows >= 2, 90f, "both rams strike");
            Assert.That((horde.IsShut(0), horde.IsShut(1)), Is.EqualTo((true, true)), "it takes more than two blows");
            horde.DoorsOf(0).Strike(CityDoors.Strength);
            horde.DoorsOf(1).Strike(CityDoors.Strength);
            Assert.That((horde.IsShut(0), horde.IsShut(1)), Is.EqualTo((false, false)), "both gates are broken in");

            invasion.Player.GetComponent<FirstPersonMotor>().Teleport(Vector3.up * 0.05f, 0f); // on the sand
            yield return Until(() => here.Where(m => !m.IsDead).All(m => m.OnLadder == null && D(m.transform.position) < RomanCityLayout.WallD - 3f), 90f, "down into the city, or in by the gate");
        }

        /// <summary>
        /// The archers run 50 m to their places, and the player is the only one who holds the wall: whoever does not see him from
        /// there looks for another place. He stands beside the gate, where one of those who guard the ladders would. At his post,
        /// 39 m along the wall, the battlements hide him from nearly all of their places.
        /// </summary>
        [UnityTest]
        public IEnumerator BeforeTheRam_ArchersOnFootTakeTheirPlaces_AndShootAtTheWall()
        {
            yield return LoadInvasion("wall", defended: false, climbers: 20, stormers: 20, bowmen: 40);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 60f, "they set out");
            MakeHardToKill(invasion.Player);
            invasion.Player.GetComponent<FirstPersonMotor>().Teleport(Colosseum.BesideGate(0, 0, 3f).at + Vector3.up * 0.05f, 0f);
            Horde horde = invasion.Horde;
            Vector3 gate = Posts.All[0].Place;
            DuelistBrain[] archers = horde.Men.Where(m => m.HasBow && (m.transform.position - gate).sqrMagnitude < (m.transform.position - Posts.All[1].Place).sqrMagnitude).Select(m => m.GetComponent<DuelistBrain>()).ToArray();
            Assert.That(archers.Length, Is.EqualTo(20));
            yield return Until(() => archers.Count(m => m.AtStation) >= 15, 40f, "they stand before the wall");
            Assert.That(horde.RamOf(0).Out, Is.GreaterThan(20f), "and the ram comes after them");
            yield return Until(() => archers.Sum(m => m.ShotsLoosed) >= 5, 40f, "they shoot at him");
        }

        /// <summary>Those behind the ram have 118 m to run, in the west over the bridge. To turn back they would need a few seconds more.</summary>
        [UnityTest]
        public IEnumerator WhenTheDoorsGive_ThoseBehindTheRamRushInByBothGates_AndFightOnWhenTheirChiefFalls()
        {
            yield return LoadInvasion("temple", defended: false, stormers: 100);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 60f, "they set out");
            invasion.Player.Health.SetMax(1000000f);
            Horde horde = invasion.Horde;
            MeleeCombatant[] chiefs = horde.Chiefs.ToArray();
            Assert.That(chiefs.Select(c => c.Ride), Is.EqualTo(new Mount[] { null, null }), "a chief on foot to each road");
            Assert.That(chiefs.Select(c => c.GetComponentInChildren<Banner>()), Is.All.Not.Null);
            MeleeCombatant[] behindTheRams = horde.Men.Where(m => Enumerable.Range(0, Two).Any(g => InvasionRoads.Along(g, m.transform.position) >= 112f && Mathf.Abs(InvasionRoads.AsideOf(g, m.transform.position)) < 8f)).ToArray();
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

            MeleeCombatant chief = chiefs[0];
            MeleeCombatant[] his = behindTheRams.Where(m => m != chief && !m.IsDead && D(m.transform.position) < RomanCityLayout.WallD - 5f).ToArray();
            Fell(chief);
            Assert.That((Morale.IsHigh(invasion.Player.Side), Morale.IsHigh(chief.Side)), Is.EqualTo((true, false)));
            const float turnsBackWithin = 6f;
            for (end = Time.time + turnsBackWithin; Time.time < end;)
            {
                Assert.That(his.Where(m => !m.IsDead).Select(m => D(m.transform.position)), Is.All.LessThan(RomanCityLayout.WallD + 3f), "somebody runs out again");
                yield return null;
            }
        }

        private static MeleeCombatant Man(DuelistBrain brain) => brain.GetComponent<MeleeCombatant>();

        /// <summary>The archers of the others have to come before the wall first: they run 50 m.</summary>
        [UnityTest]
        public IEnumerator OnTheWall_HisSquadShootFromTheBattlements_AndComeDownWhenTheyAreToldTo()
        {
            yield return LoadInvasion("wall", defended: true, climbers: 4, bowmen: 20);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Horn, 90f, "they are drawn up");
            invasion.Player.Health.SetMax(100000f);
            Squad his = invasion.Garrison.His;
            Assert.That(his.Members.Count, Is.GreaterThanOrEqualTo(8), "there is room for them beside him");
            Assert.That(his.Members.Select(m => Man(m).HasBow), Is.All.True);
            Assert.That(invasion.Garrison.Orders.Count(PlayerOrders.Group.Mine).free, Is.EqualTo(his.Members.Count), "they are his to order about");
            SendAway(invasion.Garrison.Men.Except(his.Members.Select(Man)));
            yield return Until(() => his.Members.All(m => m.AtStation), 15f, "each at a gap in the battlements");
            yield return Until(() => his.Members.Any(m => m != null && Man(m).IsDrawing), 40f, "they shoot");

            Vector3 street = invasion.Plan.Post.Before;
            invasion.Player.GetComponent<FirstPersonMotor>().Teleport(street, 0f);
            Assert.That(invasion.Garrison.Orders.Give(PlayerOrders.Command.Follow), Is.True);
            yield return Until(() => his.Members.All(m => m == null || Man(m).IsDead || m.Station == null), 3f, "they come down after him");
        }

        /// <summary>He is watched for as long as it would take him to come back if anybody did: 15 s. Then the test fells the Germans, long before their rams are at the gates.</summary>
        [UnityTest]
        public IEnumerator WhenHeFalls_HeLooksOnAndNobodyComesForTheFallen_AndWithTheLastGermanTheCityIsHeld()
        {
            yield return LoadInvasion("wall", defended: true, climbers: 10, stormers: 10, gates: InvasionRoads.Gates);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they set out");
            Horde horde = invasion.Horde;
            Assert.That(Enumerable.Range(0, InvasionRoads.Gates).Select(g => horde.IsShut(g) && horde.RamOf(g) != null && horde.WallsOf(g) != null), Is.All.True, "a ram and ladders before every gate");
            MeleeCombatant[] first = invasion.Garrison.Men.ToArray(), his = invasion.Garrison.His.Members.Select(Man).ToArray();
            SendAway(first.Except(his));
            Fell(invasion.Player);
            yield return Until(() => invasion.IsWatching, 5f, "he looks on");
            Assert.That(UnityEngine.Object.FindAnyObjectByType<Spectator>().Watched, Is.Not.Null);
            Fell(his[0]);
            yield return new WaitForSeconds(Reinforcements.ReadyAfter + 1f);
            Assert.That((invasion.Player.IsDead, invasion.Current), Is.EqualTo((true, Invasion.State.Fighting)));
            Assert.That(invasion.Garrison.Men.Where(m => m != null), Is.SubsetOf(first), "another came for one who fell");

            foreach (MeleeCombatant man in horde.Men.Where(m => m != null && !m.IsDead).ToArray())
            {
                Fell(man);
            }

            yield return Until(() => invasion.Current == Invasion.State.Over, 1f, "it is over");
            Assert.That((invasion.IsWon, invasion.Senators.Left > 0), Is.EqualTo((true, true)));
        }

        /// <summary>It takes some 20 s until the first of the others falls: their archers have to run to their places before the wall.</summary>
        [UnityTest]
        public IEnumerator TheGarrison_ClosesTheGatesWithShields_AndHisSquadDoesAsHeSays()
        {
            yield return LoadInvasion("temple", defended: true, climbers: 4, bowmen: 12);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Horn, 90f, "they are drawn up");
            Garrison garrison = invasion.Garrison;
            Assert.That(garrison.Men.Select(m => m.Side), Is.All.EqualTo(Sides.First));
            Garrison.Held[] gates = garrison.Places.Take(InvasionRoads.Gates).ToArray();
            Assert.That(garrison.Places.Where(p => p.Squads.Count > 0).Select(p => p.Quota), Is.All.GreaterThanOrEqualTo(8), "the gates and the arena are held");
            Vector3[] archers = garrison.Men.Where(m => m.HasBow).Select(m => m.transform.position).ToArray();
            for (int gate = 0; gate < InvasionRoads.Gates; gate++)
            {
                foreach ((Vector3 at, _) in Colosseum.InTheGatehouse(gate).Concat(Colosseum.OnTheGatehouse(gate)))
                {
                    Assert.That(archers.Any(a => (a - at).sqrMagnitude < 1f), Is.True, $"nobody shoots from {at} in the gatehouse or on the roof of gate {gate}");
                }
            }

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

            // One is in the street behind the south gate, which nobody attacks: its archers see him from no window, and come down for him.
            MeleeCombatant one = invasion.Horde.Men.First(m => m != null && !m.IsDead);
            MakeHardToKill(one);
            DuelistBrain[] above = gates[3].Squads[1].Members.Where(m => m != null && Man(m).HasBow).ToArray();
            one.GetComponent<FirstPersonMotor>().Teleport(ColosseumLayout.Point(RomanCityLayout.MainStreets[3].Theta, 125f, 0.05f), 0f);
            yield return Until(() => above.Any(m => m.Station == null && m.transform.position.y < 5f), 30f, "they come down for him");

            // Who comes on to the plaza has the reserve after him, though no gate is broken.
            one.GetComponent<FirstPersonMotor>().Teleport(garrison.ReserveMen[0].place + garrison.ReserveMen[0].facing * 8f + Vector3.up * 0.05f, 0f);
            yield return Until(() => garrison.ReserveMen[0].squad.Members.Any(m => m != null && m.Opponent == one), 5f, "they go for him");

            // Without senators there is nothing left to hold out for.
            foreach (MeleeCombatant senator in invasion.Senators.Refuges.SelectMany(r => r.Senators.Members).Select(m => m.GetComponent<MeleeCombatant>()).Where(m => !m.IsDead).ToArray())
            {
                Assert.That(invasion.Current, Is.EqualTo(Invasion.State.Fighting));
                Fell(senator);
            }

            Assert.That((invasion.Senators.Left, invasion.Current, invasion.Player.IsDead), Is.EqualTo((0, Invasion.State.Over, false)));
        }

        /// <summary>They go up to a gate, 90 m away, and have to walk back; all that before the ram has broken it, which takes a minute and a half.</summary>
        [UnityTest]
        public IEnumerator WhenTheirChiefFallsBeforeAGateBreaks_ThePickedMenGoOut_AndComeBackToThePlaza()
        {
            yield return LoadInvasion("temple", defended: true, stormers: 20, heartened: 12f);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they charge");
            invasion.Player.Health.SetMax(1000000f);
            Garrison garrison = invasion.Garrison;
            SendAway(garrison.Men.Except(garrison.PickedMen.SelectMany(p => p.squad.Members).Select(Man)));
            float[] Away() => garrison.PickedMen.Select(p => p.squad.Members.Average(m => (m.transform.position - p.place).magnitude)).ToArray();
            Assert.That(Away(), Is.All.LessThan(15f), "they stand on the plaza");
            Fell(invasion.Horde.Chiefs.First());
            yield return Until(() => Away().All(far => far > 20f), 12f, "they go up to the gate");
            yield return Until(() => Away().All(far => far < 15f), 45f, "they are back");
        }

        /// <summary>The ram needs a minute and a half: the doors are struck in at once instead. The plaza is 90 m from the gate, and more for those who have to go round the arena.</summary>
        [UnityTest]
        public IEnumerator ToTheGateThatBreaksFirst_ThePickedMenGo_AndToTheSecond_TheReserve()
        {
            yield return LoadInvasion("temple", defended: true, stormers: 20);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they charge");
            invasion.Player.Health.SetMax(1000000f);
            Garrison garrison = invasion.Garrison;
            MeleeCombatant[] picked = garrison.PickedMen.SelectMany(p => p.squad.Members).Select(Man).ToArray();
            MeleeCombatant[] reserve = garrison.ReserveMen.SelectMany(p => p.squad.Members).Select(Man).ToArray();
            Assert.That(reserve.Length, Is.GreaterThan(70), "there was room for them on the plaza");
            SendAway(garrison.Men.Except(picked).Except(reserve).Except(garrison.Places[1].Squads.SelectMany(s => s.Members).Select(Man)));
            invasion.Horde.DoorsOf(1).Strike(CityDoors.Strength);
            int There(MeleeCombatant[] men, int gate) => men.Count(m => m != null && (m.transform.position - Posts.All[gate].Place).magnitude < 45f);
            yield return Until(() => There(picked, 1) >= 25, 75f, "half of them and more are behind it");
            Assert.That(There(reserve, 0) + There(reserve, 1), Is.Zero, "the others wait for a second gate to break");

            invasion.Horde.DoorsOf(0).Strike(CityDoors.Strength);
            yield return Until(() => There(reserve, 0) >= reserve.Length / 3, 90f, "they run to that one");
        }

        /// <summary>
        /// Halfway up the lowest tier, 5 m above the sand: whoever comes to him has stepped over the seats, or come up the stairs under
        /// them. First 500 men have to be drawn up, and then it is some 60 m from the middle of the sand round to the seats. With
        /// those gone too the senators are the nearest he can get at: from the sand it is 60 m round by both stairs.
        /// </summary>
        [UnityTest]
        public IEnumerator ToOneAmongTheSeats_ThoseOnTheSandComeUp_AndWithNobodyLeft_HeGoesUpToTheSenatorsInTheBox()
        {
            yield return LoadInvasion("wall", defended: true, climbers: 10);
            TestClock.Fast();
            Invasion invasion = Invasion.Active;
            yield return Until(() => invasion.Current == Invasion.State.Fighting, 90f, "they set out");
            invasion.Player.Health.SetMax(100000f);
            Transform[] inTheBox = invasion.Senators.Refuges.SelectMany(r => r.Senators.Members).Select(m => m.transform).Where(m => (m.position - Colosseum.ImperialBox).magnitude < 8f).ToArray();
            Assert.That(inTheBox, Is.Not.Empty, "senators sit in the box");
            MeleeCombatant[] onTheSand = invasion.Garrison.Men.Where(m => m != null && m.transform.position.y < 1f && D(m.transform.position) < 0f).ToArray();
            Assert.That(onTheSand, Is.Not.Empty, "some hold the sand");
            SendAway(invasion.Garrison.Men.Except(onTheSand));
            MeleeCombatant one = invasion.Horde.Men.First(m => m != null && !m.IsDead && m.OnLadder == null);
            one.Health.SetMax(100000f);
            const float d = 7.6f;
            Vector3 seat = ColosseumLayout.Point(Mathf.PI * 1.5f, d, ColosseumLayout.StandHeight(d));
            var brain = one.GetComponent<DuelistBrain>();
            brain.enabled = false; // he stays where he is
            one.GetComponent<FirstPersonMotor>().Teleport(seat + Vector3.up * 0.05f, 0f);
            yield return Until(() => onTheSand.Any(m => !m.IsDead && (m.transform.position - one.transform.position).magnitude < 3f), 40f, "one of them is with him");

            SendAway(onTheSand);
            brain.enabled = true;
            brain.Hold(null); // whatever he was carrying
            one.GetComponent<FirstPersonMotor>().Teleport(Vector3.up * 0.05f, 0f);
            yield return Until(() => one.transform.position.y > 2f && inTheBox.Any(m => (m.position - one.transform.position).magnitude < 2f), 30f, "he is up there and at one of them"); // they come to meet him at its door
        }

        /// <summary>The seats are stepped over in an invasion: whoever steps that high must not strike his head on the arches below. It takes a while until the city stands, and then he walks 20 m of stairs.</summary>
        [UnityTest]
        public IEnumerator FromUnderTheStands_HeGetsUpToTheSeats_AndTheGroundIsWholeToTheImperialBox()
        {
            yield return LoadInvasion("arena", defended: false, climbers: 4);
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

        /// <summary>His own bandages are behind the wall's post, two steps from where he starts.</summary>
        [UnityTest]
        public IEnumerator ARopeShutsItsGateOnce_HeBindsHisWoundsOnce_AndWhenHeGivesUpTheClockStops()
        {
            yield return LoadInvasion("wall", defended: false, climbers: 4);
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

            Assert.That(invasion.Current, Is.EqualTo(Invasion.State.Fighting));
            int decided = 0;
            invasion.Decided += () => decided++;
            float held = invasion.Held;
            invasion.GiveUp();
            yield return new WaitForSeconds(0.2f);
            Assert.That((invasion.Current, decided, invasion.Held), Is.EqualTo((Invasion.State.Over, 1, held)));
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
