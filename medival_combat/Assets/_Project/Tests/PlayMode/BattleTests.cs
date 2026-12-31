using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using MedievalCombat.Sieges;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>The battle of squads: who takes the field, and how it goes from drawing up to its end. The row that leads to it is in <see cref="ArenaLobbyTests"/>.</summary>
    public class BattleTests
    {
        private Scene _scene;
        private bool _hardcore;

        [SetUp]
        public void SetUp()
        {
            _hardcore = BattleSettings.Hardcore;
            BattleSettings.Hardcore = false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            BattleSettings.Hardcore = _hardcore;
            TestClock.Restore();
            GamePause.Reset();
            BattleMatch.Prepare(null);
            Cursor.lockState = CursorLockMode.None;
            if (_scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        private static T Load<T>(string path) where T : Object => UnityEditor.AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/" + path);

        /// <summary>Swordsmen only, and the same ones every time.</summary>
        private IEnumerator LoadBattle(DuelField field, int size, int civilians = 0, bool attacks = false, int[] shares = null, int[] theirs = null, int keepGuards = 0)
        {
            var plan = new BattlePlan
            {
                Field = field, MySize = size, TheirSize = size, Attackers = size, Defenders = size, Civilians = civilians, PlayerAttacks = attacks, MyShares = shares ?? new[] { 1, 0, 0, 0 }, TheirShares = theirs ?? new[] { 1, 0, 0, 0 }, KeepGuards = keepGuards, Seed = 1,
                FighterPrefab = Load<GameObject>("Prefabs/Duelist.prefab"), Soldiers = Load<SoldierRoster>("Data/SoldierRoster.asset"),
                Weapons = Load<WeaponCatalog>("Data/Weapons/WeaponCatalog.asset"), Mounts = Load<MountRoster>("Data/MountRoster.asset"),
            };
            BattleMatch.Prepare(plan);
            string path = $"Assets/_Project/Scenes/{plan.Scene}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
        }

        [Test]
        public void AnArmy_IsAsManyAsAsked_WithArchersAndRidersApart_AndTheBestInTheLead()
        {
            var soldiers = Load<SoldierRoster>("Data/SoldierRoster.asset");
            var weapons = Load<WeaponCatalog>("Data/Weapons/WeaponCatalog.asset");
            var mounts = Load<MountRoster>("Data/MountRoster.asset");
            var shares = new[] { 2, 1, 1, 1 };
            foreach (int size in BattleSettings.Sizes)
            {
                Assert.That(Army.Count(size, shares, int.MaxValue).Sum(), Is.EqualTo(size));
            }

            int[] few = Army.Count(50, shares, 5);
            Assert.That((few.Sum(), few[(int)TroopKind.Rider]), Is.EqualTo((50, 5)), "riders over the most go on foot");
            Assert.That(Army.Count(10, new int[4], 0)[(int)TroopKind.Sword], Is.EqualTo(10), "nothing picked: swords");

            List<List<FighterPick>> squads = Army.Muster(few, soldiers, weapons, mounts, new System.Random(1));
            Assert.That(squads.Sum(s => s.Count), Is.EqualTo(50));
            foreach (List<FighterPick> squad in squads)
            {
                Assert.That(squad.Select(man => man.Mount > 0).Distinct().Count(), Is.EqualTo(1), "all ride or none");
                Assert.That(squad.Select(man => weapons.Get(man.Weapon).IsBow).Distinct().Count(), Is.EqualTo(1), "all archers or none: they are given orders of their own");
                Assert.That(soldiers.Stats(squad[0].Look).tier, Is.GreaterThanOrEqualTo(SoldierTier.Elite));
                Assert.That(squad.Skip(1).Select(man => soldiers.Stats(man.Look).tier), Is.All.InRange(SoldierTier.Soldier, SoldierTier.Veteran));
            }

            foreach (List<FighterPick> squad in Army.Muster(few, soldiers, weapons, mounts, new System.Random(1), garrison: true))
            {
                Assert.That(soldiers.Stats(squad[0].Look).tier, Is.EqualTo(SoldierTier.Hero), "heroes lead those who hold the fortress");
                Assert.That(squad.Skip(1).Select(man => soldiers.Stats(man.Look).tier), Is.All.InRange(SoldierTier.Veteran, SoldierTier.Elite), "no common soldier holds the fortress");
            }

            List<FighterPick> spears = Army.Muster(new[] { 0, 10, 0, 0 }, soldiers, weapons, mounts, new System.Random(1)).SelectMany(squad => squad).ToList();
            Assert.That(spears.Count(man => man.Shield > 0), Is.EqualTo(5), "every other spearman has a shield");
            Assert.That(spears.Select(man => weapons.Get(man.Weapon).IsTwoHanded == (man.Shield == 0)), Is.All.True, "the others need both hands");

            int[] cavalry = Army.Count(50, new[] { 0, 0, 0, 1 }, int.MaxValue);
            List<int> ridden = Army.Muster(cavalry, soldiers, weapons, mounts, new System.Random(1))
                .SelectMany(squad => squad).Select(man => man.Mount).ToList();
            Assert.That(ridden, Is.All.InRange(1, mounts.Count), "every rider has a mount from the roster");
            Assert.That(ridden.Distinct().Count(), Is.GreaterThan(1), "not every rider is on a horse");
        }

        /// <summary>Everybody falls by the test's own hand, long before the two sides meet, so it goes the same way every time.</summary>
        [UnityTest]
        public IEnumerator WhenYouFall_YouWatchAComrade_UntilOneSideIsGone()
        {
            yield return LoadBattle(DuelField.Grassland, 5);
            TestClock.Fast();
            BattleMatch match = BattleMatch.Active;
            Assert.That(match, Is.Not.Null);
            yield return Until(() => match.Current == BattleMatch.State.Fighting, 10f);
            Assert.That((match.Standing(true), match.Standing(false)), Is.EqualTo((5, 5)));
            Assert.That(match.Men(true), Has.Member(match.Player));
            Assert.That(match.Men(true).Select(m => m.Side), Is.All.EqualTo(Sides.First));
            Assert.That(match.Men(false).Select(m => m.Side), Is.All.EqualTo(Sides.Second));
            Assert.That(Object.FindObjectsByType<DuelistBrain>().Length, Is.EqualTo(9), "the opponent of the duel is not there");

            var lights = match.GetComponent<AllegianceLight>();
            MeleeCombatant mate = match.Men(true).First(m => m != match.Player);
            Assert.That(lights.IsLit(mate), Is.True, "a friend close by");
            Assert.That(match.Men(false).Any(lights.IsLit), Is.False, "too far off to tell");
            BattleSettings.Hardcore = true;
            yield return null;
            Assert.That(lights.IsLit(mate), Is.False, "nothing tells them apart in the hardcore mode");

            Assert.That(match.Orders.Give(PlayerOrders.Command.Follow), Is.True, match.Orders.Said);
            IEnumerable<SquadOrder> orders = match.Host.Squads.Where(s => s.Side == Sides.First).Select(s => s.Order);
            Assert.That(orders, Is.All.EqualTo(SquadOrder.Follow));
            var yours = match.Player.GetComponent<SoldierBody>();
            for (int i = 0; i < 3; i++)
            {
                match.Player.Health.ApplyHit(new HitInfo(BodyZone.Torso, 1f, false, match.Player.transform.position + Vector3.up, -match.Player.transform.forward, 5f, null, null));
            }

            float shaken = 0f;
            for (float end = Time.time + 0.3f; Time.time < end;)
            {
                yield return null;
                shaken = Mathf.Max(shaken, Vector3.Distance(Camera.main.transform.position, match.Player.ViewAnchor.position));
                Assert.That(yours.ShowsHeadTo(Camera.main), Is.False, "the camera looks out of your eyes, however hard it is shaken");
            }

            Assert.That(shaken, Is.GreaterThan(0.1f), "nothing shook it");
            Fell(match.Player);
            Assert.That(orders, Is.All.EqualTo(SquadOrder.None), "they wait for a dead man to tell them something");
            yield return Until(() => match.Spectator.enabled, 5f);
            Assert.That(match.Current, Is.EqualTo(BattleMatch.State.Fighting), "the others fight on");
            Assert.That(match.Men(true).Where(m => !m.IsDead), Has.Member(match.Spectator.Watched));
            yield return null; // the camera has gone over to him
            Assert.That(yours.ShowsHeadTo(Camera.main), Is.True, "you are seen from outside now, lying there");

            foreach (MeleeCombatant enemy in match.Men(false))
            {
                Fell(enemy);
            }

            Assert.That((match.Current, match.Won), Is.EqualTo((BattleMatch.State.Over, true)));
        }

        [Test]
        public void AtTheFortress_ThereIsRoomToCloseUp_InTheYardAndTheFields_ButNotInAGatewayOrIndoors()
        {
            Assert.That(FortressLayout.IsRoomy(Vector3.zero), Is.True, "the middle of the yard");
            Assert.That(FortressLayout.IsRoomy(SiegeLayout.Front(false, 0, 230).at), Is.True, "behind the main gate, where its guards stand");
            Assert.That(FortressLayout.IsRoomy(SiegeLayout.Front(true, 0, 230).at), Is.True, "where the attackers are drawn up");
            foreach (FortressLayout.Gate gate in FortressLayout.Gates)
            {
                Assert.That(FortressLayout.IsRoomy(gate.Position), Is.False, "in a gateway");
                Assert.That(FortressLayout.IsRoomy(gate.Out(FortressLayout.DrawTo)), Is.False, "on its bridge");
            }

            Assert.That(FortressLayout.IsRoomy(FortressLayout.Keep.Position), Is.False, "in the keep");
        }

        /// <summary>
        /// About 80 s of play, as long as it takes to push a bridge and a ram up to the gate; the test helps with
        /// the blows. Yours stand still, so that nothing but the engines decides it.
        /// </summary>
        [UnityTest]
        public IEnumerator TheFortress_IsShut_UntilACrewLaysABridge_AndTheRamBreaksTheGate()
        {
            yield return LoadBattle(DuelField.Fortress, 12);
            TestClock.Fast();
            BattleMatch match = BattleMatch.Active;
            Assert.That(match, Is.Not.Null);
            yield return Until(() => match.Current == BattleMatch.State.Fighting, 10f);
            Assert.That(Object.FindObjectsByType<TownVillagerBrain>(), Is.Empty, "the garrison is not there");
            Assert.That(match.Men(true).Select(Outside), Is.All.Negative, "yours are within the walls");
            Assert.That(match.Men(false).Select(Outside), Is.All.GreaterThan(FortressLayout.DitchTo), "theirs are beyond the ditch");
            Vector3 theirs = match.Men(false)[0].transform.position;
            Assert.That(NavGround.Current.IsReachable(theirs, Vector3.zero, false), Is.False, "nobody gets in while the gates are shut");
            bool AnyClosed() => match.Host.Squads.Any(s => s.Side == Sides.First && s.Shell != null);
            Assert.That(match.Orders.Give(PlayerOrders.Command.Form), Is.True, match.Orders.Said);
            yield return Until(AnyClosed, 2f); // in the yard, by those who hold it
            Assert.That(match.Orders.Give(PlayerOrders.Command.Form), Is.True, match.Orders.Said);
            yield return Until(() => !AnyClosed(), 2f);
            foreach (MeleeCombatant man in match.Men(true).Where(m => m != match.Player))
            {
                man.GetComponent<DuelistBrain>().enabled = false;
            }

            BridgeCart cart = match.Siege.Carts.First();
            yield return Until(() => cart.Hands == cart.Places, 25f);
            Fell(match.Men(false).First(m => m.AtWork != null));
            yield return Until(() => cart.Hands < cart.Places, 2f);
            yield return Until(() => cart.Hands == cart.Places, 25f); // another has taken his place

            // Whoever comes late to the front used to push at the backs of the others until the bridge was laid: they are solid, and stay where they are.
            Vector3 Seen(MeleeCombatant man) => cart.transform.InverseTransformPoint(man.transform.position);
            MeleeCombatant[] hands = match.Men(false).Where(m => m.AtWork != null && !m.IsDead).OrderBy(m => Seen(m).z).ToArray(); // the row behind comes first
            MeleeCombatant[] behind = hands.Take(cart.Places / 2).OrderByDescending(m => Seen(m).x).ToArray();
            MeleeCombatant late = hands.Skip(cart.Places / 2).OrderByDescending(m => Seen(m).x).First();
            Vector3 between = (behind[0].transform.position + behind[1].transform.position) * 0.5f;
            late.GetComponent<FirstPersonMotor>().Teleport(between - cart.Forward * 0.6f + Vector3.up * 0.05f, late.transform.eulerAngles.y);
            yield return Until(() => cart.Hands < cart.Places, 2f);
            yield return Until(() => cart.Hands == cart.Places, 5f);
            yield return Until(() => cart.IsLaid, 40f);

            Ram ram = match.Siege.Rams.First();
            yield return Until(() => ram.Blows > 0, 60f);
            CastleGate gate = Object.FindAnyObjectByType<Fortress>().Gates[0];
            Assert.That(gate.Bars, Is.EqualTo(CastleGate.Barrier.Drawbridge), "it takes more than one blow");
            MeleeCombatant[] crew = match.Men(false).Where(m => m.GetComponent<DuelistBrain>().Station?.Work != null).ToArray();
            while (!gate.IsOpen)
            {
                gate.Strike(100f);
            }

            Assert.That(ram.IsThrough, Is.False, "ram has not pushed into the yard yet");
            Squad gateGuards = match.Host.Squads.First(s => s.GuardsGate);
            Squad attackers = match.Host.Squads.First(s => s.Side == Sides.Second);
            Assert.That(gateGuards.WayTo(attackers), Is.Not.Null, "gate guards attack as soon as the gate breaks");

            yield return Until(() => match.Men(false).Except(crew).Any(m => !m.IsDead && Outside(m) < -FortressLayout.WallThick), 60f);
        }

        /// <summary>
        /// About a minute and a half of play: three crossings and three ladders have to be carried up from where
        /// they stand, and only then can anybody leave the ram for them. Yours on the wall stand still, so that
        /// nobody throws the ladders down again.
        /// </summary>
        [UnityTest]
        public IEnumerator AtABreach_MenGetOverTheWallByLadders_WhileTheRamGoesOn_AndTheGuardsWaitBehindTheGate()
        {
            yield return LoadBattle(DuelField.Fortress, 25, shares: new[] { 1, 0, 0, 1 }, theirs: new[] { 4, 0, 1, 0 });
            TestClock.Fast();
            BattleMatch match = BattleMatch.Active;
            yield return Until(() => match.Current == BattleMatch.State.Fighting, 10f);
            match.Player.Health.SetMax(100000f);
            Assert.That(match.Men(true).Any(OnTheWall), Is.True, "nobody guards the breach");
            Assert.That(match.Men(true).Concat(match.Men(false)).All(m => m.Ride == null), Is.True, "nobody rides, though riders were picked");
            // Some of the squad behind the gate are posted at the breach from the start. Those are not meant.
            MeleeCombatant[] behindTheGate = match.Host.Squads.First(s => s.GuardsGate).Members.Select(m => m.GetComponent<MeleeCombatant>()).Where(m => !OnTheWall(m)).ToArray();
            Assert.That(behindTheGate, Is.Not.Empty, "nobody waits behind the gate");
            foreach (MeleeCombatant man in match.Men(true).Where(OnTheWall))
            {
                man.GetComponent<DuelistBrain>().enabled = false;
            }

            AssaultLadder[] ladders = match.Siege.Ladders.ToArray();
            Assert.That(ladders, Has.Length.EqualTo(FortressLayout.LaddersEach));
            Squad[] attackers = match.Host.Squads.Where(s => s.Side == Sides.Second).ToArray();
            yield return Until(() => attackers.Any(s => s.Shell != null), 60f); // under their shields after the engines
            Squad[] shells = attackers.Where(s => s.Shell != null).ToArray();
            yield return Until(() => ladders.All(l => l.Stands != null), 120f);
            yield return Until(() => ladders.Count(l => l.Stands.Climbers.Count > 0) > 1, 40f); // they do not all queue at one
            yield return Until(() => match.Men(false).Any(OnTheWall), 40f);
            Assert.That(match.Siege.IsBreached, Is.True);
            Assert.That(shells.Any(s => s.Shell == null), Is.True, "those for whom there is a way in run for it");
            yield return Until(() => match.Men(false).Where(m => m.HasBow).Any(m => m.IsDead || m.GetComponent<DuelistBrain>().Station == null), 30f); // their archers follow

            // The ram strikes on even now, so that its crew have not left it for the ladders.
            CastleGate gate = Object.FindAnyObjectByType<Fortress>().Gates[0];
            Ram ram = match.Siege.Rams.First();
            int struck = ram.Blows;
            yield return Until(() => ram.Blows >= struck + 2, 40f);
            Assert.That(gate.IsOpen, Is.False, "too soon to tell");
            Assert.That(behindTheGate.Where(m => !m.IsDead).Select(m => m.transform.position.y), Is.All.LessThan(2f), "those behind the gate went up on the wall");
        }

        [Test]
        public void EastGateGuards_StandClearOfTheStableAndPaddock()
        {
            for (int squad = 0; squad < 12; squad++)
            {
                if (!SiegeLayout.IsBehindAGate(squad, 100))
                {
                    continue;
                }

                (Vector3 at, Vector3 _) = SiegeLayout.Front(false, squad, 100);
                Assert.That(FortressLayout.Stable.Holds(at, 1.5f), Is.False, $"squad {squad} stands in the stable");
                Assert.That(FortressLayout.Paddock.Holds(at, 1.5f), Is.False, $"squad {squad} stands in the paddock");
            }
        }

        /// <summary>So many archers that every post is taken: those on the roof of the keep used to be too far from the fight.</summary>
        [UnityTest]
        public IEnumerator NoArcherStandsOnTheKeep_AndKnightsOnFootGuardItsDoor()
        {
            yield return LoadBattle(DuelField.Fortress, 50, civilians: 30, shares: new[] { 0, 0, 1, 0 }, keepGuards: 20);
            BattleMatch match = BattleMatch.Active;
            yield return Until(() => match.Current == BattleMatch.State.Countdown, 10f);
            Vector3[] posted = match.Men(true).Where(m => m.HasBow && m.GetComponent<DuelistBrain>()?.Station != null).Select(m => m.GetComponent<DuelistBrain>().Station.Place).ToArray();
            Assert.That(posted, Is.Not.Empty, "nobody has a post");
            Assert.That(posted.Any(p => FortressLayout.Keep.Holds(p)), Is.False, "somebody is on the keep");
            Assert.That(posted.Min(p => p.y), Is.GreaterThan(FortressLayout.WallTop - 0.5f), "all are up on the walls and towers");

            Assert.That(match.Standing(true), Is.EqualTo(60), "ten of the knights are of those who hold it, ten come on top");
            int knight = Load<SoldierRoster>("Data/SoldierRoster.asset").Find(TownBook.Knight.Look);
            MeleeCombatant[] knights = match.Men(true).Where(m => !m.HasBow && m.GetComponent<SoldierBody>().LookIndex == knight).ToArray();
            Assert.That(knights.Length, Is.EqualTo(20));
            Assert.That(knights.Count(g => g.Weapon.HasMaceHead && g.Shield != null), Is.EqualTo(10), "half with a mace and a shield");
            Assert.That(knights.Count(g => g.Weapon.IsTwoHanded && g.Shield == null), Is.EqualTo(10), "half with a sword for both hands");

            // Half the knights guard the ladder breach on the wall; the other half seal the main gate doorway.
            MeleeCombatant[] wallKnights = knights.Where(OnTheWall).ToArray();
            MeleeCombatant[] gateKnights = knights.Where(k => !OnTheWall(k)).ToArray();
            Assert.That(wallKnights.Length, Is.EqualTo(10), "half of the knights stand on the wall to block ladders");
            Assert.That(gateKnights.Length, Is.EqualTo(10), "half of the knights stand behind the main gate");
            Assert.That(knights.Any(k => FortressLayout.Forecourt.Holds(k.transform.position)), Is.False, "no knights left in the keep forecourt");

            FortressLayout.Gate main = FortressLayout.MainGate;
            Quaternion toGate = Quaternion.Inverse(main.Rotation);
            float[] frontX = gateKnights.Where(g => g.Shield != null).Select(g => (toGate * (g.transform.position - main.Position)).x).OrderBy(x => x).ToArray();
            Assert.That(frontX.Length, Is.EqualTo(5), "five shield knights in the front rank at the main gate");
            Assert.That(frontX[0], Is.LessThan(-main.ClearHalf + 0.1f), "front rank covers the left side of the main gate");
            Assert.That(frontX[^1], Is.GreaterThan(main.ClearHalf - 0.1f), "front rank covers the right side of the main gate");
            for (int i = 1; i < frontX.Length; i++)
            {
                Assert.That(frontX[i] - frontX[i - 1], Is.LessThan(1.4f), "no gap in the front rank across the main gate");
            }

            Assert.That(match.Civilians.All(c => FortressLayout.Forecourt.Holds(c.transform.position)), Is.True, "civilians wait inside the forecourt");
        }

        private static bool OnTheWall(MeleeCombatant man) =>
            !man.IsDead && man.OnLadder == null && Outside(man) < 0f && man.transform.position.y > FortressLayout.WallTop - 0.3f;

        /// <summary>The soldiers of both sides stand still, so that it is about the civilians alone. About half a minute of play: they have to walk up into the keep.</summary>
        [UnityTest]
        public IEnumerator Civilians_HideInTheRooms_AndFightWhoComesIntoTheirs()
        {
            yield return LoadBattle(DuelField.Fortress, 5, civilians: 14);
            TestClock.Fast();
            BattleMatch match = BattleMatch.Active;
            yield return Until(() => match.Current == BattleMatch.State.Fighting, 10f);
            StandStill(match.Men(true).Concat(match.Men(false)).Where(m => m != match.Player));
            Assert.That(match.Civilians.Select(c => c.Weapon), Is.All.Matches<WeaponDefinition>(w => !w.IsTwoHanded && !w.IsBareHanded), "a sword for one hand each");
            (Fortress.Room room, Squad people)[] groups = match.GetComponent<Civilians>().Groups.ToArray();
            Assert.That(groups, Has.Length.EqualTo(Fortress.Rooms.Length), "some in every room");
            yield return Until(() => groups.All(g => g.people.Members.All(m => m.AtStation && g.room.Holds(m.transform.position))), 60f);

            MeleeCombatant intruder = match.Men(false)[0];
            (Fortress.Room room, Squad people) = groups[^1];
            Vector3 middle = (room.Door + people.Members[0].Station.Place) * 0.5f;
            Assert.That(NavGround.Current.TryPlace(middle, false, out Vector3 place, 1.5f) && room.Holds(place), Is.True);
            intruder.GetComponent<FirstPersonMotor>().Teleport(place + Vector3.up * 0.05f, 0f);
            yield return Until(() => intruder.Health.Current < intruder.Health.Max, 20f);
            Assert.That(groups[0].people.Members.All(m => m.AtStation), Is.True, "those in other rooms stay where they are");
        }

        [UnityTest]
        public IEnumerator TheLastAttackerIsYou_TheyOpenAGate_AndTheCiviliansStillDecideIt()
        {
            yield return LoadBattle(DuelField.Fortress, 5, civilians: 7, attacks: true);
            TestClock.Fast();
            BattleMatch match = BattleMatch.Active;
            yield return Until(() => match.Current == BattleMatch.State.Fighting, 10f);
            StandStill(match.Men(false));
            Assert.That(Outside(match.Player), Is.GreaterThan(FortressLayout.DitchTo), "you stand before the wall");
            foreach (MeleeCombatant man in match.Men(true).Where(m => m != match.Player))
            {
                Fell(man);
            }

            Vector3 you = match.Player.transform.position;
            yield return Until(() => NavGround.Current.IsReachable(Vector3.zero, you, false), 60f);

            foreach (MeleeCombatant one in match.Civilians)
            {
                Assert.That(match.Current, Is.EqualTo(BattleMatch.State.Fighting), "while one of them lives it goes on");
                Fell(one);
            }

            Assert.That((match.Current, match.Won, match.Standing(false)), Is.EqualTo((BattleMatch.State.Over, true, 5)), "every guard still stands, and it has fallen");
        }

        private static void StandStill(IEnumerable<MeleeCombatant> men)
        {
            foreach (MeleeCombatant man in men)
            {
                man.GetComponent<DuelistBrain>().enabled = false;
                man.GetComponent<FirstPersonMotor>().SetMoveInput(Vector2.zero, false);
            }
        }

        /// <summary>From the outer face of the wall (m); negative within.</summary>
        private static float Outside(Component man) => FortressLayout.WallGap(man.transform.position.x, man.transform.position.z);

        private static void Fell(MeleeCombatant man) =>
            man.Health.ApplyHit(new HitInfo(BodyZone.Torso, 10000f, true, man.transform.position + Vector3.up, Vector3.back, 5f, null, null));

        private static IEnumerator Until(System.Func<bool> done, float within, [CallerLineNumber] int line = 0)
        {
            float end = Time.time + within;
            while (!done() && Time.time < end)
            {
                yield return null;
            }

            Assert.That(done(), Is.True, $"in time: what line {line} waits for");
        }
    }
#endif
}
