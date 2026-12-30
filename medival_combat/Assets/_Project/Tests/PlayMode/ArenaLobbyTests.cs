using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Jobs;
using MedievalCombat.Lobby;
using MedievalCombat.Modes;
using MedievalCombat.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// Where the game starts: standing in the arena, what is picked is in the hand and on the body,
    /// and the ways out (gong, gates, quick list) go where they should. Going there is caught, so no
    /// test leaves the scene.
    /// Loading the scene builds the whole colosseum, which nothing here changes for good, so it is
    /// loaded once for all of them. Each test gets a new lobby in it, as in the scene file, with everything else on
    /// that object: sounds, marks on the sand, and the weather, which puts the light and the fires back.
    /// </summary>
    public class ArenaLobbyTests
    {
        private const string Path = "Assets/_Project/Scenes/MainMenu.unity";
        private const string HintsKey = "MedievalCombat.HintsSeen", AskedKey = "MedievalCombat.AskedTheWay";

        private FighterPick _mine, _theirs;
        private DuelField _field, _battleField;
        private bool _theirsArePicked;
        private int[] _sizes;
        private int[][] _shares;
        private DuelDifficulty _difficulty;
        private int _hintsSeen, _askedTheWay;
        private ArenaLobby _lobby;
        /// <summary>The object the lobby is on as the scene file has it, switched off, to be copied for each test.</summary>
        private GameObject _pristine;
        private Transform _place;
        private string _career;
        private readonly List<string> _went = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _mine = new FighterPick { Look = DuelSettings.PlayerLook, Weapon = DuelSettings.PlayerWeapon, Shield = DuelSettings.PlayerShield, Mount = DuelSettings.PlayerMount };
            _theirs = new FighterPick { Look = DuelSettings.OpponentLook, Weapon = DuelSettings.OpponentWeapon, Shield = DuelSettings.OpponentShield, Mount = DuelSettings.OpponentMount, RandomGear = DuelSettings.OpponentRandom };
            _field = DuelSettings.Field;
            _battleField = BattleSettings.Field;
            _theirsArePicked = BattleSettings.TheirsArePicked;
            _sizes = new[] { true, false }.Select(BattleSettings.Size).ToArray();
            _shares = new[] { true, false }.Select(mine => BattleSettings.Shares(mine, DuelField.Grassland)).ToArray();
            _difficulty = DuelSettings.Difficulty;
            _hintsSeen = PlayerPrefs.GetInt(HintsKey, 0);
            _askedTheWay = PlayerPrefs.GetInt(AskedKey, 0);
            Remember(new FighterPick(), new FighterPick { Look = FighterPick.Random });
            DuelSettings.Field = DuelField.Colosseum;
            _went.Clear();
            _career = System.IO.Path.Combine(Application.temporaryCachePath, "ArenaLobbyTests-" + System.Guid.NewGuid().ToString("N"));
            PlayerCareer.Current = new PlayerCareer(new CareerFile(System.IO.Path.Combine(_career, "career.json"))) { WasCalled = true }; // nobody comes running
            TestClock.Fast(); // only the blink of the eyes keeps to the wall clock: see Redressed
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestClock.Restore();
            float end = Time.unscaledTime + 2f;
            while (Blink.IsBusy && Time.unscaledTime < end)
            {
                yield return null; // what it does behind the lids needs the lobby
            }

            GamePause.Reset();
            Cursor.lockState = CursorLockMode.None;
            if (_lobby != null)
            {
                Object.Destroy(_lobby.gameObject);
                yield return null; // it and all it put up are gone before the next one wakes
            }

            Scene scene = SceneManager.GetSceneByPath(Path);
            if (_pristine == null && scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(scene); // it did not load as it should: the next test tries again
            }

            Remember(_mine, _theirs);
            BattleSettings.Field = _battleField;
            for (int side = 0; side < 2; side++)
            {
                BattleSettings.SetSize(side == 0, _sizes[side]);
                foreach (TroopKind kind in BattleSettings.Kinds)
                {
                    BattleSettings.SetShare(side == 0, kind, _shares[side][(int)kind]);
                }
            }

            if (!_theirsArePicked)
            {
                BattleSettings.MatchTheirsToMine();
            }

            BattleMatch.Prepare(null);
            Duty.End();
            PlayerCareer.Current = null; // the player's own is read again when it is needed
            if (System.IO.Directory.Exists(_career))
            {
                System.IO.Directory.Delete(_career, true);
            }

            DuelSettings.Field = _field;
            DuelSettings.Difficulty = _difficulty;
            PlayerPrefs.SetInt(HintsKey, _hintsSeen);
            PlayerPrefs.SetInt(AskedKey, _askedTheWay);
        }

        [OneTimeTearDown]
        public void LeaveTheScene()
        {
            Scene scene = SceneManager.GetSceneByPath(Path);
            if (!scene.isLoaded)
            {
                return;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                root.SetActive(false); // it takes some frames to unload, and must not stand in the way of the next suite
            }

            SceneManager.UnloadSceneAsync(scene);
        }

        private static void Remember(FighterPick mine, FighterPick theirs)
        {
            DuelSettings.PlayerLook = mine.Look;
            DuelSettings.PlayerWeapon = mine.Weapon;
            DuelSettings.PlayerShield = mine.Shield;
            DuelSettings.PlayerMount = mine.Mount;
            DuelSettings.OpponentLook = theirs.Look;
            DuelSettings.OpponentWeapon = theirs.Weapon;
            DuelSettings.OpponentShield = theirs.Shield;
            DuelSettings.OpponentMount = theirs.Mount;
            DuelSettings.OpponentRandom = theirs.RandomGear;
        }

        // ------------------------------------------------------------------ standing there

        [UnityTest]
        public IEnumerator YouStandOnTheSand_WithTheLastWeapon_AndNoFightGoesOn()
        {
            DuelSettings.PlayerLook = 4;
            DuelSettings.PlayerWeapon = 0;
            DuelSettings.PlayerShield = 2;
            yield return Load();

            Assert.That(Object.FindObjectsByType<PlayerCombatInput>().Length, Is.EqualTo(1));
            Assert.That(Object.FindAnyObjectByType<DuelistBrain>(), Is.Null, "nobody fights here");
            Assert.That(Object.FindAnyObjectByType<DuelMatch>(), Is.Null);
            MeleeCombatant player = _lobby.Player;
            Assert.That(player.GetComponent<SoldierBody>().LookIndex, Is.EqualTo(4));
            Assert.That(player.Weapon, Is.EqualTo(_lobby.Picks.Weapons.Get(0)));
            Assert.That(player.Shield, Is.EqualTo(_lobby.Picks.Weapons.Shield(2)));
            Assert.That((player.transform.position - ArenaLobby.StartPlace).magnitude, Is.LessThan(0.3f));
            Assert.That(player.GetComponent<PlayerCombatInput>().Suppressed, Is.False, "the weapon can be swung at once");
            Assert.That(_went, Is.Empty);
        }

        [UnityTest]
        public IEnumerator AnotherWeapon_ComesToTheHand_AndIsRemembered()
        {
            yield return Load();
            FighterPick pick = _lobby.Picks.Mine;
            pick.TakeWeapon(_lobby.Picks.Weapons, 3);
            _lobby.Picks.SetMine(pick);
            yield return new WaitForSeconds(1.5f);
            Assert.That(_lobby.Player.Weapon, Is.EqualTo(_lobby.Picks.Weapons.Get(3)));
            Assert.That(DuelSettings.PlayerWeapon, Is.EqualTo(3));

            // And the other way round: what is changed to by hand is the pick.
            yield return Until(() => _lobby.Player.TryChangeWeapon(_lobby.Picks.Weapons.Get(0)), "the hands never came free");
            yield return new WaitForSeconds(1.5f);
            Assert.That(DuelSettings.PlayerWeapon, Is.Zero);
            Assert.That(_lobby.Player.Weapon, Is.EqualTo(_lobby.Picks.Weapons.Get(0)));
        }

        [UnityTest]
        public IEnumerator AnotherBody_IsWornBehindABlink_WhereYouStood()
        {
            yield return Load();
            _lobby.Player.GetComponent<FirstPersonMotor>().Teleport(new Vector3(4f, 0f, 2f), 50f);
            yield return null;
            MeleeCombatant before = _lobby.Player;
            FighterPick pick = _lobby.Picks.Mine;
            pick.Look = 9;
            _lobby.Picks.SetMine(pick);
            yield return Redressed(before);

            Assert.That(before == null, Is.True, "the old body is gone");
            Assert.That(Object.FindObjectsByType<MeleeCombatant>().Length, Is.EqualTo(1));
            Assert.That(_lobby.Player.GetComponent<SoldierBody>().LookIndex, Is.EqualTo(9));
            Assert.That(Vector3.Distance(_lobby.Player.transform.position, new Vector3(4f, 0f, 2f)), Is.LessThan(0.5f));
            Assert.That(Mathf.DeltaAngle(_lobby.Player.GetComponent<FirstPersonMotor>().Yaw, 50f), Is.EqualTo(0f).Within(1f));
        }

        [UnityTest]
        public IEnumerator AMountPicked_IsRiddenHere()
        {
            yield return Load();
            MeleeCombatant before = _lobby.Player;
            FighterPick pick = _lobby.Picks.Mine;
            pick.Mount = 1;
            _lobby.Picks.SetMine(pick);
            yield return Redressed(before);
            Assert.That(_lobby.Player.Ride, Is.Not.Null);

            before = _lobby.Player;
            pick = _lobby.Picks.Mine;
            pick.Mount = 0;
            _lobby.Picks.SetMine(pick);
            yield return Redressed(before);
            Assert.That(_lobby.Player.Ride, Is.Null);
            Assert.That(DuelSettings.PlayerMount, Is.Zero);
        }

        // ------------------------------------------------------------------ taking things

        [UnityTest]
        public IEnumerator EverythingInTheCatalogs_HasItsPlace_InReachOfTheStart()
        {
            yield return Load();
            Picks picks = _lobby.Picks;
            for (int i = 0; i < picks.Weapons.Count; i++)
            {
                FighterPick pick = picks.Mine;
                pick.TakeWeapon(picks.Weapons, i);
                picks.SetMine(pick);
                Assert.That(Count<WeaponSlot>(s => s.IsMine), Is.EqualTo(1), picks.Weapons.Get(i).name);
            }

            Assert.That(Count<ShieldSlot>(s => true), Is.EqualTo(picks.Weapons.Shields.Count));
            Assert.That(Count<MountStall>(s => true), Is.EqualTo(picks.Mounts.Count));
            foreach (Spot spot in Spot.All)
            {
                if (spot is WeaponSlot || spot is ShieldSlot)
                {
                    Vector3 eye = ArenaLobby.StartPlace + Vector3.up * 1.66f;
                    Assert.That(Vector3.Distance(eye, spot.Point), Is.LessThan(spot.Reach), spot.Title);
                }
            }
        }

        [UnityTest]
        public IEnumerator WhereverYouLookFromTheStart_ThatIsWhatYouUse()
        {
            yield return Load();
            Vector3 eye = ArenaLobby.StartPlace + Vector3.up * 1.66f;
            var spots = new List<Spot>(Spot.All);
            var targets = new List<Gaze.Target>();
            foreach (Spot spot in spots)
            {
                targets.Add(new Gaze.Target(spot.Point, spot.Size, spot.Reach));
            }

            foreach (Spot spot in spots)
            {
                if (Vector3.Distance(eye, spot.Point) < spot.Reach)
                {
                    int looked = Gaze.Pick(eye, (spot.Point - eye).normalized, targets, -1);
                    Assert.That(looked, Is.Not.Negative, spot.Title);
                    Assert.That(spots[looked].Title, Is.EqualTo(spot.Title));
                }
            }

            foreach (Spot spot in spots) // and everybody in the line is to be seen
            {
                if (spot is LineUpMan)
                {
                    bool hidden = Physics.Linecast(eye, spot.Point, out RaycastHit first, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        && !first.transform.IsChildOf(spot.transform);
                    Assert.That(hidden, Is.False, spot.Title + " behind " + (hidden ? first.collider.name : null));
                }
            }

            foreach (Gate gate in _lobby.Gates) // and nothing stands in the way there
            {
                bool blocked = Physics.Linecast(eye, gate.Point - (gate.Point - eye).normalized * 2f, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                Assert.That(blocked, Is.False, gate.Title + " behind " + (blocked ? hit.collider.name : null));
            }
        }

        [UnityTest]
        public IEnumerator TheMountsInTheStable_ShowOneLevelOfDetailAtATime()
        {
            yield return Load();
            int stalls = 0;
            foreach (Spot spot in Spot.All)
            {
                if (spot is MountStall stall)
                {
                    stalls++;
                    var group = stall.GetComponentInChildren<LODGroup>();
                    Assert.That(group, Is.Not.Null, stall.Title);
                    foreach (LOD level in group.GetLODs())
                    {
                        Assert.That(level.renderers.Length, Is.GreaterThan(0), stall.Title);
                    }
                }
            }

            Assert.That(stalls, Is.EqualTo(_lobby.Picks.Mounts.Count));
        }

        [UnityTest]
        public IEnumerator AWeaponTaken_LeavesItsPlace_AndTheOldOneHangsThereAgain()
        {
            DuelSettings.PlayerShield = 1;
            yield return Load();
            WeaponCatalog weapons = _lobby.Picks.Weapons;
            WeaponSlot sword = Weapon(0), axe = Weapon(4);
            Assert.That(weapons.Get(4).IsTwoHanded, Is.True, "the great axe");
            Assert.That((sword.IsThere, axe.IsThere), Is.EqualTo((false, true)));
            Assert.That(sword.MineVerb, Is.Null, "it is in the hand already");

            axe.UseMine();
            Assert.That((sword.IsThere, axe.IsThere), Is.EqualTo((true, false)));
            Assert.That(DuelSettings.PlayerWeapon, Is.EqualTo(4));
            Assert.That(DuelSettings.PlayerShield, Is.Zero, "both hands on the axe");
            Assert.That(Shield(1).IsThere, Is.True, "so the shield hangs there again");
            Assert.That(Shield(1).MineVerb, Is.Null, "and cannot be taken now");
            yield return new WaitForSeconds(1.5f);
            Assert.That(_lobby.Player.Weapon, Is.EqualTo(weapons.Get(4)));
            Assert.That(_lobby.Player.ShieldActive, Is.False);
        }

        [UnityTest]
        public IEnumerator TheSpear_HangsThereOnce_ForBothGrips()
        {
            yield return Load();
            WeaponSlot spear = Weapon(1);
            Assert.That(Weapon(2), Is.EqualTo(spear));
            spear.UseTheirs();
            Assert.That(DuelSettings.OpponentWeapon, Is.EqualTo(1));
            spear.UseTheirs();
            Assert.That(DuelSettings.OpponentWeapon, Is.EqualTo(2), "asked again: the other grip");
        }

        [UnityTest]
        public IEnumerator AShield_IsTakenAndHungBack_ForEitherOfYou()
        {
            yield return Load();
            ShieldSlot shield = Shield(3);
            shield.UseMine();
            Assert.That((DuelSettings.PlayerShield, shield.IsThere), Is.EqualTo((3, false)));
            shield.UseMine();
            Assert.That((DuelSettings.PlayerShield, shield.IsThere), Is.EqualTo((0, true)));
            shield.UseTheirs();
            Assert.That((DuelSettings.OpponentShield, shield.IsThere), Is.EqualTo((3, true)), "the opponent's does not go from the rack");
            shield.UseTheirs();
            Assert.That(DuelSettings.OpponentShield, Is.Zero);
        }

        [UnityTest]
        public IEnumerator TheCrate_LetsTheOpponentDrawAtRandom_UntilHeIsGivenSomething()
        {
            yield return Load();
            Find<CoveredCrate>(c => true).UseTheirs();
            Assert.That(DuelSettings.OpponentRandom, Is.True);
            Assert.That(Shield(1).TheirVerb, Is.Null);
            Weapon(0).UseTheirs();
            Assert.That(DuelSettings.OpponentRandom, Is.False);
        }

        [UnityTest]
        public IEnumerator AMountFromTheStable_IsRidden_AndTakenBack()
        {
            yield return Load();
            MountStall stall = Find<MountStall>(s => s.Title == _lobby.Picks.Mounts.Name(2));
            MeleeCombatant before = _lobby.Player;
            stall.UseMine();
            yield return Redressed(before);
            Assert.That(_lobby.Player.Ride, Is.Not.Null);
            Assert.That(stall.IsThere, Is.False);
            before = _lobby.Player;
            stall.UseMine();
            yield return Redressed(before);
            Assert.That(_lobby.Player.Ride, Is.Null);
            Assert.That(stall.IsThere, Is.True);
        }

        // ------------------------------------------------------------------ whom to fight

        [UnityTest]
        public IEnumerator EveryoneStandsInTheLine_ButTheOnePicked_WhoStandsArmedInFrontOfIt()
        {
            yield return Load();
            int count = _lobby.Picks.Soldiers.Count;
            Assert.That(Count<LineUpMan>(m => m.IsThere), Is.EqualTo(count), "all of them: the random one is picked");
            Assert.That(_lobby.Challenger.Fighter, Is.Null, "nobody knows who comes");

            _lobby.Picks.SetTheirs(new FighterPick { Look = 5, Weapon = 0, Shield = 2 });
            yield return null;
            yield return null;
            Assert.That(Count<LineUpMan>(m => m.IsThere), Is.EqualTo(count));
            Assert.That(Count<LineUpMan>(m => m.IsThere && m.Look == 5), Is.Zero, "he has left the line");
            Assert.That(Count<LineUpMan>(m => m.IsThere && m.Look < 0), Is.EqualTo(1), "and the black one is back in it");
            MeleeCombatant fighter = _lobby.Challenger.Fighter;
            Assert.That(fighter.GetComponent<SoldierBody>().LookIndex, Is.EqualTo(5));
            Assert.That(fighter.Weapon, Is.EqualTo(_lobby.Picks.Weapons.Get(0)));
            Assert.That(fighter.ShieldActive, Is.True);
            Assert.That(fighter.GetComponent<DuelistBrain>().enabled, Is.False);
            Assert.That((fighter.transform.position - Opponents.ChallengerPlace).magnitude, Is.LessThan(0.3f));
            foreach (HitZone zone in fighter.GetComponentsInChildren<HitZone>())
            {
                Assert.That(zone.GetComponent<Collider>().enabled, Is.False, "nothing can hurt him here");
            }
        }

        [UnityTest]
        public IEnumerator StrikingWithAManInTheCrosshair_CallsHimOut()
        {
            yield return Load();
            LineUpMan man = Find<LineUpMan>(m => m.Look == 3);
            var motor = _lobby.Player.GetComponent<FirstPersonMotor>();
            Vector3 to = man.Point - motor.CameraAnchor.position;
            motor.AddLook(new Vector2(Mathf.DeltaAngle(motor.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg), 0f));
            yield return new WaitForSeconds(0.5f); // he takes aim
            Assert.That(_lobby.Focus, Is.EqualTo(man));
            yield return Until(() => _lobby.Player.TryStartAttack(SwingDirection.Right), "he never struck");
            Assert.That(DuelSettings.OpponentLook, Is.EqualTo(3));
            Assert.That(_lobby.Challenger.Fighter, Is.Not.Null);

            // The next blow at the same place finds nobody, and not his neighbour.
            yield return new WaitForSeconds(1.5f);
            yield return Until(() => _lobby.Player.TryStartAttack(SwingDirection.Left), "he never struck");
            Assert.That(DuelSettings.OpponentLook, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator YouStepBack_FromWhereTheOpponentAppears()
        {
            yield return Load();
            var place = new Vector3(0f, 0f, 11f);
            WalkTo(place);
            yield return null;
            _lobby.Picks.SetTheirs(new FighterPick { Look = 4 });
            yield return null;
            Vector3 now = _lobby.Player.transform.position;
            Assert.That(Vector3.Distance(now, place), Is.LessThan(0.6f), "a step, to the side he was on");
            Assert.That(Vector3.ProjectOnPlane(now - Opponents.ChallengerPlace, Vector3.up).magnitude, Is.GreaterThan(2.3f));
        }

        [UnityTest]
        public IEnumerator AsManyTorchesBurn_AsHeIsGood()
        {
            DuelSettings.Difficulty = DuelDifficulty.Easy;
            yield return Load();
            var torches = Find<Torches>(t => true);
            Assert.That(torches.Burning, Is.EqualTo(1));
            torches.UseMine();
            torches.UseMine();
            yield return null;
            Assert.That((torches.Burning, DuelSettings.Difficulty), Is.EqualTo((3, DuelDifficulty.Hard)));
            torches.UseMine();
            yield return null;
            Assert.That((torches.Burning, DuelSettings.Difficulty), Is.EqualTo((1, DuelDifficulty.Easy)));
        }

        [UnityTest]
        public IEnumerator TheSundial_TurnsThroughAllWeather_AndChance()
        {
            WeatherKind was = WeatherSettings.Selected;
            bool wasRandom = WeatherSettings.Random;
            try
            {
                WeatherSettings.Selected = WeatherKind.Clear;
                yield return Load();
                var dial = Find<Sundial>(d => true);
                dial.UseTheirs();
                Assert.That(WeatherSettings.Random, Is.True, "back from the first one: chance");
                dial.UseMine();
                Assert.That((WeatherSettings.Random, WeatherSettings.Selected), Is.EqualTo((false, WeatherKind.Clear)));
                dial.UseMine();
                Assert.That(WeatherSettings.Selected, Is.EqualTo(WeatherSettings.All[1]));
            }
            finally
            {
                WeatherSettings.Selected = was;
                WeatherSettings.Random = wasRandom;
            }
        }

        [Test]
        public void ThingsInARow_TouchButDoNotOverlap()
        {
            float[] places = Armoury.InARow(new[] { 1f, 0.5f, 2f }, out float width);
            Assert.That(width, Is.EqualTo(3.5f).Within(1e-4f));
            Assert.That(places[0], Is.EqualTo(-1.25f).Within(1e-4f));
            Assert.That(places[1], Is.EqualTo(-0.5f).Within(1e-4f));
            Assert.That(places[2], Is.EqualTo(0.75f).Within(1e-4f));
        }

        // ------------------------------------------------------------------ ways out

        [UnityTest]
        public IEnumerator TheGong_StartsTheDuelRightHere()
        {
            DuelSettings.Field = DuelField.Grassland;
            yield return Load();
            _lobby.Gong.UseMine();
            yield return null;
            Assert.That(_went, Is.Empty, "first it is heard");
            yield return new WaitForSeconds(1f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.Duel }), "once, and to the colosseum");
        }

        [UnityTest]
        public IEnumerator TheGong_WithAnyoneMounted_StaysInTheArena()
        {
            DuelSettings.OpponentMount = 1;
            yield return Load();
            _lobby.Gong.UseMine();
            yield return new WaitForSeconds(1f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.Duel }));
        }

        [UnityTest]
        public IEnumerator WalkingIntoTheGrasslandGate_OffersWhatThereIsToDo_AndTheDuelGoesThere()
        {
            yield return Load();
            Gate field = Gate("草地");
            WalkTo(field.transform.position + field.transform.forward * 1f);
            yield return new WaitForSeconds(0.3f);
            Assert.That(_went, Is.Empty, "first he chooses");
            Assert.That(_lobby.Answers.Rows.Any(row => row.Value() == "逛街"), Is.False, "there is no walk on the grassland");
            Choose("單挑");
            yield return new WaitForSeconds(0.3f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.FieldDuel }));
            Assert.That(DuelSettings.Field, Is.EqualTo(DuelField.Grassland), "and Enter goes there again next time");
        }

        [UnityTest]
        public IEnumerator TheBattleAtATownsGate_HasThatTownPicked_AndBackLeadsToTheGate()
        {
            BattleSettings.Field = DuelField.Grassland;
            yield return Load();
            Gate town = Gate(DuelSettings.Label(DuelField.VikingTown));
            WalkTo(town.transform.position + town.transform.forward * 1f);
            yield return new WaitForSeconds(0.3f);
            Choose("會戰");
            Assert.That(_lobby.QuickList.IsOpen, Is.True);
            Assert.That(_lobby.QuickList.List.Rows.Any(row => row.Label == "我方軍隊"), Is.True, "the page of the battle");
            Assert.That(BattleSettings.Field, Is.EqualTo(DuelField.VikingTown));

            _lobby.QuickList.List.Rows[^1].Go();
            Assert.That(_lobby.QuickList.IsOpen, Is.False);
            Assert.That(_lobby.IsAsking, Is.True, "back at the choice");
            Choose("留在場上");
            yield return new WaitForSeconds(0.3f);
            Assert.That(_lobby.IsAsking, Is.False, "the gate does not take him again");
            Assert.That(_lobby.Player.GetComponent<PlayerInputReader>().Suppressed, Is.False);
            Assert.That(_went, Is.Empty);
        }

        [UnityTest]
        public IEnumerator TheGong_AlsoOffersTheBattle_RightHere()
        {
            BattleSettings.Field = DuelField.Grassland;
            yield return Load();
            _lobby.Gong.UseTheirs();
            _lobby.QuickList.List.Rows[0].Go();
            yield return new WaitForSeconds(0.3f);
            Assert.That(BattleSettings.Field, Is.EqualTo(DuelField.Colosseum));
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.Duel }));
        }

        [UnityTest]
        public IEnumerator TheTrainingGate_GoesToTraining_FromAnywhere()
        {
            yield return Load();
            Gate("訓練場").UseMine();
            yield return new WaitForSeconds(0.3f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.FieldTraining }));

            DuelSettings.PlayerMount = 1;
            _went.Clear();
            Gate("訓練場").UseMine();
            yield return new WaitForSeconds(0.3f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.FieldTraining }), "mounted training still enters the grassland");
        }

        [UnityTest]
        public IEnumerator TheTownGates_LeadToTheTowns_ToLookRound()
        {
            yield return Load();
            Gate town = Gate(DuelSettings.Label(DuelField.VikingTown));
            WalkTo(town.transform.position + town.transform.forward * 1f);
            yield return new WaitForSeconds(0.3f);
            Choose("逛街");
            yield return new WaitForSeconds(0.3f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.ExploreVikingTown }));
            Assert.That(DuelSettings.Field, Is.EqualTo(DuelField.Colosseum), "nobody fought there");
        }

        [UnityTest]
        public IEnumerator WorkAtTheMedievalGate_LeadsToTheTown_WithNothingButWhatHeOwns()
        {
            DuelSettings.PlayerMount = 1;
            yield return Load();
            Gate town = Gate(DuelSettings.Label(DuelField.MedievalTown));
            WalkTo(town.transform.position + town.transform.forward * 1f);
            yield return new WaitForSeconds(0.3f);
            Choose("接活");
            yield return new WaitForSeconds(0.3f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.TownExplore }));
            Assert.That(PlayerCareer.OnDuty, Is.True);
            Assert.That(PlayerKit.Rides, Is.False, "the horse of the arena is not his");
        }

        [UnityTest]
        public IEnumerator FightingInATown_IsRememberedForTheNextFight()
        {
            yield return Load();
            Gate(DuelSettings.Label(DuelField.MedievalTown)).UseMine();
            Choose("單挑");
            yield return new WaitForSeconds(0.3f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.DuelTown }));
            Assert.That(DuelSettings.Field, Is.EqualTo(DuelField.MedievalTown));
        }

        [UnityTest]
        public IEnumerator TheQuickList_OffersEveryFieldThereIs()
        {
            yield return Load();
            _lobby.QuickList.Open();
            Take("換裝備和對手");
            var seen = new HashSet<DuelField>();
            foreach (MenuRow row in _lobby.QuickList.List.Rows)
            {
                for (int i = 0; row.Label == "場地" && i < DuelSettings.Fields.Length; i++)
                {
                    seen.Add(DuelSettings.Field);
                    row.Step(1);
                }
            }

            Assert.That(seen.Count, Is.EqualTo(DuelSettings.Fields.Length));
        }

        [UnityTest]
        public IEnumerator TheQuickList_HasAPageForTheBattle_WhichGoesToItsOwnField()
        {
            yield return Load();
            DuelSettings.Field = DuelField.Colosseum;
            BattleSettings.Field = DuelField.VikingTown;
            Assert.That(BattleSettings.Fields.Select(BattleSettings.SceneOf), Is.Unique, "each field to pick is a place of its own");
            _lobby.QuickList.Open();
            _lobby.QuickList.List.Rows.First(row => row.Value() == "會戰").Go();
            _lobby.QuickList.List.Rows[0].Go();
            yield return new WaitForSeconds(0.3f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.ExploreVikingTown }));
        }

        [UnityTest]
        public IEnumerator TheEnemysArmy_GoesByYours_UntilItIsPickedByItself()
        {
            BattleSettings.Field = DuelField.Grassland;
            BattleSettings.MatchTheirsToMine();
            yield return Load();
            _lobby.QuickList.OpenBattle(DuelField.Grassland, () => { });
            PickArmy("我方軍隊", 5, TroopKind.Sword);
            Assert.That(BattleSettings.Shares(false, DuelField.Grassland), Is.EqualTo(new[] { 1, 0, 0, 0 }), "nothing picked for him yet");
            PickArmy("敵方軍隊", 25, TroopKind.Rider);

            BattlePlan plan = BattlePlan.FromSettings(_lobby.Picks, null);
            Assert.That((plan.Men(true), plan.Men(false)), Is.EqualTo((5, 25)));
            Assert.That(plan.SharesOf(true), Is.EqualTo(new[] { 1, 0, 0, 0 }));
            Assert.That(plan.SharesOf(false), Is.EqualTo(new[] { 0, 0, 0, 1 }));
        }

        /// <summary>On the page of that army: this many, all of one kind; and back to the page of the battle.</summary>
        private void PickArmy(string page, int men, TroopKind only)
        {
            Take(page);
            Take("人數");
            Take($"{men} 人");
            foreach (TroopKind kind in BattleSettings.Kinds)
            {
                Take(BattleSettings.Label(kind));
                Take(BattleSettings.ShareLabel(kind == only ? 1 : 0));
            }

            Take("回上一頁");
        }

        private void Take(string row) => _lobby.QuickList.List.Rows.First(r => r.Label == row || (r.Label.Length == 0 && r.Value() == row)).Go();

        [UnityTest]
        public IEnumerator TheMainGate_AsksFirst()
        {
            yield return Load();
            Gate main = Gate("大門");
            WalkTo(main.transform.position + main.transform.forward * 1f);
            yield return new WaitForSeconds(0.3f);
            Assert.That(_lobby.IsAsking, Is.True);
            Assert.That(_lobby.Player.GetComponent<PlayerInputReader>().Suppressed, Is.True, "you stand still for the question");
            Assert.That(_went, Is.Empty);
        }

        [Test]
        public void AGate_TakesYouOnce_UntilYouStepAway()
        {
            var go = new GameObject("Gate");
            try
            {
                var gate = go.AddComponent<Gate>();
                int entered = 0;
                gate.Configure("x", null, () => entered++);
                Assert.That(gate.Watch(new Vector3(0f, 0f, 5f), false), Is.False);
                Assert.That(gate.Watch(new Vector3(0f, 0f, 1f), false), Is.True);
                Assert.That(gate.Watch(new Vector3(0f, 0f, 1f), false), Is.False);
                Assert.That(gate.Watch(new Vector3(0f, 0f, 1.6f), false), Is.False);
                Assert.That(gate.Watch(new Vector3(0f, 0f, 1f), false), Is.False, "not away yet");
                gate.Watch(new Vector3(0f, 0f, 4f), false);
                Assert.That(gate.Watch(new Vector3(0f, 0f, 1f), false), Is.True);
                gate.Watch(new Vector3(0f, 0f, 4f), false);
                Assert.That(gate.Watch(new Vector3(2.5f, 0f, 1f), false), Is.False, "beside it is the wall");
                Assert.That(gate.Watch(new Vector3(0f, 0f, 2f), true), Is.True, "a mount is longer");
                gate.Watch(new Vector3(0f, 0f, 4f), false);
                Assert.That(gate.Watch(new Vector3(0f, 0f, -13f), false), Is.False, "a corridor runs under the stands behind it");
                Assert.That(entered, Is.EqualTo(3));
            }
            finally
            {
                Object.Destroy(go);
            }
        }

        [Test]
        public void AGate_LetsWhoeverIsPutIntoIt_StepAwayFirst()
        {
            var go = new GameObject("Gate");
            try
            {
                var gate = go.AddComponent<Gate>();
                int entered = 0;
                gate.Configure("x", null, () => entered++);
                var place = new Vector3(0f, 0f, 1.8f); // beside it on foot, in it on horseback
                Assert.That(gate.Watch(place, false), Is.False);
                gate.Settle(place, true);
                Assert.That(gate.Watch(place, true), Is.False, "getting into the saddle is not walking in");
                gate.Watch(new Vector3(0f, 0f, 5f), true);
                Assert.That(gate.Watch(place, true), Is.True);
                Assert.That(entered, Is.EqualTo(1));
            }
            finally
            {
                Object.Destroy(go);
            }
        }

        [UnityTest]
        public IEnumerator TheOpponentPicked_IsRemembered_AlsoARandomOne()
        {
            yield return Load();
            _lobby.Picks.SetTheirs(new FighterPick { Look = 9, Weapon = 0, Shield = 6, Mount = 2 });
            Assert.That((DuelSettings.OpponentLook, DuelSettings.OpponentShield, DuelSettings.OpponentMount), Is.EqualTo((9, 6, 2)));
            Assert.That(DuelSettings.OpponentRandom, Is.False);
            _lobby.Picks.SetTheirs(new FighterPick { Look = FighterPick.Random, RandomGear = true });
            Assert.That(DuelSettings.OpponentLook, Is.EqualTo(-1));
            Assert.That(DuelSettings.OpponentRandom, Is.True);
        }

        // ------------------------------------------------------------------ the quick list

        [UnityTest]
        public IEnumerator TheQuickList_HoldsYouStill_AndItsFirstRowIsTheFight()
        {
            yield return Load();
            _lobby.QuickList.Open();
            yield return null;
            Assert.That(_lobby.Player.GetComponent<PlayerInputReader>().Suppressed, Is.True);
            Assert.That(_lobby.Player.GetComponent<PlayerCombatInput>().Suppressed, Is.True);
            _lobby.Gong.UseMine();
            yield return new WaitForSeconds(0.8f);
            Assert.That(_went, Is.Empty, "a late blow on the gong starts nothing under the list");

            _lobby.QuickList.List.Rows[0].Go();
            yield return new WaitForSeconds(0.3f);
            Assert.That(_lobby.QuickList.IsOpen, Is.False);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.Duel }));
        }

        [UnityTest]
        public IEnumerator SteppingThroughBodiesOnTheList_BlinksOnlyOnce_WhenItShuts()
        {
            yield return Load();
            MeleeCombatant before = _lobby.Player;
            _lobby.QuickList.Open();
            for (int look = 1; look <= 3; look++)
            {
                FighterPick pick = _lobby.Picks.Mine;
                pick.Look = look;
                _lobby.Picks.SetMine(pick);
                yield return new WaitForSeconds(0.4f);
                Assert.That(Blink.IsBusy, Is.False, "no blink while the list is open");
            }

            Assert.That(_lobby.Player, Is.EqualTo(before), "the same body behind the list");
            _lobby.QuickList.Close();
            yield return Redressed(before);
            Assert.That(_lobby.Player.GetComponent<SoldierBody>().LookIndex, Is.EqualTo(3));
            Assert.That(_lobby.Player.GetComponent<PlayerInputReader>().Suppressed, Is.False);
        }

        // ------------------------------------------------------------------ hints

        [UnityTest]
        public IEnumerator AHint_GoesOnceItsKeyWasUsed_AndDoesNotComeBack()
        {
            FirstTimeHints.Forget();
            FirstTimeHints.SetSeen(FirstTimeHints.Hint.Walk);
            yield return Load();
            var hints = _lobby.Player.GetComponent<FirstTimeHints>();
            yield return new WaitForSeconds(2f); // none is shown at once
            Assert.That(hints.Current, Is.EqualTo(FirstTimeHints.Hint.Swing), "the first one not known yet");

            yield return Until(() => _lobby.Player.TryStartAttack(SwingDirection.Right), "he never struck");
            Assert.That(hints.Current, Is.Null);
            Assert.That(FirstTimeHints.IsSeen(FirstTimeHints.Hint.Swing), Is.True);
            Assert.That(FirstTimeHints.IsSeen(FirstTimeHints.Hint.Block), Is.False, "nobody to block yet");

            FirstTimeHints.Forget();
            yield return new WaitForSeconds(0.5f);
            Assert.That(hints.Current, Is.EqualTo(FirstTimeHints.Hint.Walk), "asked for again: from the first one on");
        }

        // ------------------------------------------------------------------ the city

        /// <summary>
        /// Up to ten seconds of the game: two crowds have to understand what has happened, and the player lies there
        /// for three before he is back. The ground of the city is worked out by the clock on the wall.
        /// </summary>
        [UnityTest]
        public IEnumerator AStruckCitizen_SetsAllYouComeNearToOnYou_WhereverYouRun_UntilYouAreDown()
        {
            DuelSettings.PlayerWeapon = 0;
            yield return Load();
            var colosseum = Object.FindAnyObjectByType<Colosseum>();
            colosseum.FinishCity();
            MeleeCombatant player = _lobby.Player;
            var motor = player.GetComponent<FirstPersonMotor>();
            RomanMob mob = _lobby.Mob;
            Transform streets = colosseum.Folk.transform;
            yield return null;
            int people = colosseum.Folk.Count;

            Transform victim = Alone(streets);
            Vector3 before = victim.position + victim.forward * 1.25f;
            motor.Teleport(before, victim.eulerAngles.y + 180f);
            float learnt = Time.realtimeSinceStartup + 40f;
            while (!mob.IsReady)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(learnt), "nobody is there to step in for whoever is struck");
                yield return null;
            }

            // Nothing is closed to him here that is open when the Germans come, though the public is there.
            Assert.That(colosseum.HasPublic, Is.True);
            (int tier, float degrees) = Colosseum.Stairways.First(stairs => stairs.tier == 1);
            (float foot, float high) = Colosseum.FootOfTier(tier);
            // By the gate nearest to him: from one end of the city to the country beyond the other is more than one search for a way looks through.
            Vector3 country = Enumerable.Range(0, InvasionRoads.Gates).Select(gate => InvasionRoads.From(gate, InvasionRoads.Length - 10f).at)
                .OrderBy(at => (at - player.transform.position).sqrMagnitude).First();
            foreach ((Vector3 place, string what) in new[]
            {
                (ColosseumLayout.Point(Mathf.PI * 0.5f, (Colosseum.RingIn + Colosseum.RingOut) * 0.5f), "the corridor behind the arches"),
                (ColosseumLayout.Point(Mathf.PI * 0.5f, (Colosseum.InnerRingIn + Colosseum.InnerRingOut) * 0.5f), "the corridor under the seats"),
                (ColosseumLayout.Point(degrees * Mathf.Deg2Rad, foot + 1f, high), "the stairs up to the seats"),
                (country, "the country outside the gates"),
            })
            {
                Assert.That(NavGround.Current.IsReachable(player.transform.position, place, riding: false), Is.True, $"he cannot get to {what}");
            }

            Assert.That(mob.IsRoused, Is.False, "nobody minds him who does nothing");
            yield return Until(() => player.TryStartAttack(SwingDirection.Right), "he never struck");
            yield return Until(() => mob.IsRoused, "the blow went through the man");

            yield return Until(() => Near(streets, player.transform.position) == 0, "some round him go on with what they were at");
            Assert.That(mob.Hunters + mob.Dead, Is.EqualTo(people - colosseum.Folk.Count), "and is after him");
            int first = mob.Hunters;

            Transform far = People(streets).OrderByDescending(who => (who.position - player.transform.position).sqrMagnitude).First();
            motor.Teleport(far.position + far.forward * 3f, 0f);
            yield return Until(() => Near(streets, player.transform.position) == 0, "some there do not mind him");
            Assert.That(mob.Hunters, Is.GreaterThan(first), "and those from before have not given up");
            Assert.That(mob.Hunters + mob.Dead, Is.EqualTo(people - colosseum.Folk.Count), "all of them, however many");

            player.GetComponent<Health>().ApplyHit(new HitInfo(BodyZone.Head, 1000f, true, player.transform.position, Vector3.forward, 1f, null, null));
            int dead = mob.Dead;
            float end = Time.time + 5f;
            while (mob.IsRoused)
            {
                Assert.That(Time.time, Is.LessThan(end), "they never calm down");
                yield return null;
            }

            Assert.That(player.GetComponent<Health>().IsDead, Is.False, "he is back on his feet");
            Assert.That(colosseum.Folk.Count, Is.EqualTo(people - dead), "and the others are back at what they were at");
        }

        /// <summary>The ground of the city is worked out by the clock on the wall, as above.</summary>
        [UnityTest]
        public IEnumerator FromTheSand_FootprintsLeadOutToTheSenator()
        {
            yield return Load();
            Object.FindAnyObjectByType<Colosseum>().FinishCity();
            _lobby.QuickList.Open();
            Take("找路");
            _lobby.Answers.Rows.First(row => row.Value().Contains(TownBook.Senator.Name)).Go();
            Assert.That(_lobby.IsAsking, Is.False);
            Wayfinder guide = _lobby.GetComponent<RomanWork>().Guide;
            float learnt = Time.realtimeSinceStartup + 40f;
            while (guide.Steps.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(learnt), "nobody knows the way");
                yield return null;
            }

            Vector3 off = guide.Steps[^1] - TownBook.Senator.At;
            Assert.That(new Vector2(off.x, off.z).magnitude, Is.LessThan(6f), "it ends before it is there");
        }

        /// <summary>Those in the streets, but the horses.</summary>
        private static IEnumerable<Transform> People(Transform streets) =>
            streets.Cast<Transform>().Where(who => who.name == "Somebody" && who.gameObject.activeSelf && who.childCount == 0);

        /// <summary>How many of them are clearly within reach of what happens here.</summary>
        private static int Near(Transform streets, Vector3 place) => People(streets).Count(who =>
        {
            Vector3 off = who.position - place;
            return Mathf.Abs(off.y) < 6f && new Vector2(off.x, off.z).magnitude < RomanMob.JoinsWithin - 1f;
        });

        /// <summary>Somebody with room before him for the player to stand in.</summary>
        private static Transform Alone(Transform streets)
        {
            Physics.SyncTransforms();
            foreach (Transform who in People(streets))
            {
                Vector3 place = who.position + who.forward * 1.25f;
                if (!Physics.CheckCapsule(place + Vector3.up * 0.75f, place + Vector3.up * 1.6f, 0.4f, ~0, QueryTriggerInteraction.Ignore)
                    && Physics.Raycast(place + Vector3.up, Vector3.down, out RaycastHit ground, 2f) && Mathf.Abs(ground.point.y - who.position.y) < 0.15f)
                {
                    return who;
                }
            }

            Assert.Fail("nobody stands where one can get at him");
            return null;
        }

        // ------------------------------------------------------------------ helpers

        private static T Find<T>(System.Predicate<T> which) where T : Spot
        {
            foreach (Spot spot in Spot.All)
            {
                if (spot is T found && which(found))
                {
                    return found;
                }
            }

            Assert.Fail("no such " + typeof(T).Name);
            return null;
        }

        private static int Count<T>(System.Predicate<T> which) where T : Spot
        {
            int count = 0;
            foreach (Spot spot in Spot.All)
            {
                count += spot is T found && which(found) ? 1 : 0;
            }

            return count;
        }

        private static Gate Gate(string title) => Find<Gate>(g => g.Title == title);

        /// <summary>Takes the answer that begins so, at the gate he is at.</summary>
        private void Choose(string answer) => _lobby.Answers.Rows.First(row => row.Value().StartsWith(answer)).Go();

        private static WeaponSlot Weapon(int index) => Find<WeaponSlot>(s => s.Holds(index));

        private ShieldSlot Shield(int number) => Find<ShieldSlot>(s => s.Title == _lobby.Picks.Weapons.Shield(number).DisplayName);

        private void WalkTo(Vector3 place) => _lobby.Player.GetComponent<FirstPersonMotor>().Teleport(place, 0f);

        /// <summary>Waits for it, but not for ever.</summary>
        private static IEnumerator Until(System.Func<bool> done, string otherwise)
        {
            float end = Time.time + 3f;
            while (!done())
            {
                Assert.That(Time.time, Is.LessThan(end), otherwise);
                yield return null;
            }
        }

        /// <summary>Another player stands (or sits) there behind the blink, and is left alone for a while: he stays so.</summary>
        private IEnumerator Redressed(MeleeCombatant before)
        {
            float end = Time.unscaledTime + 10f; // the lids keep to the wall clock
            while (_lobby.Player == before || Blink.IsBusy)
            {
                Assert.That(Time.unscaledTime, Is.LessThan(end), "nobody else came behind the blink");
                yield return null;
            }

            yield return new WaitForSeconds(1f);
        }

        /// <summary>A new lobby, which reads the settings as they are now. The first one loads the scene for it.</summary>
        private IEnumerator Load()
        {
#if UNITY_EDITOR
            if (_pristine == null)
            {
                yield return LoadTheScene();
            }

            _lobby = Object.Instantiate(_pristine, _place).GetComponent<ArenaLobby>();
            _lobby.Travel = _went.Add;
            for (int frame = 0; frame < 3; frame++)
            {
                yield return null; // everybody is dressed and armed, and the colliders are where they belong
            }
#else
            Assert.Ignore("needs the editor to load scenes by path");
            yield break;
#endif
        }

#if UNITY_EDITOR
        private IEnumerator LoadTheScene()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Path,
                new LoadSceneParameters(LoadSceneMode.Additive));
            var original = Object.FindAnyObjectByType<ArenaLobby>();
            Assert.That(original, Is.Not.Null);
            yield return null;

            // The scene's own, which wakes before the arena round it is built, as it does in the game.
            Assert.That((original.Player.transform.position - ArenaLobby.StartPlace).magnitude, Is.LessThan(0.3f));
            Assert.That(original.Gong, Is.Not.Null);
            Assert.That(original.Challenger, Is.Not.Null);
            Assert.That(original.Gates, Is.Not.Empty);

            // Copied under an object that is switched off, so that it does not wake; in the scene, so
            // that the copies of it are in there too. What the lobby has put up by now is not in the
            // scene file: every copy puts up its own.
            Transform kept = InTheScene("Kept");
            kept.gameObject.SetActive(false);
            GameObject copy = Object.Instantiate(original.gameObject, kept);
            for (int i = copy.transform.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(copy.transform.GetChild(i).gameObject);
            }

            foreach (AudioSource loop in copy.GetComponents<AudioSource>())
            {
                Object.DestroyImmediate(loop); // the crowd's and the weather's, made as they are first heard
            }

            // Put on by the lobby as it woke. A copy of them knows nobody, and every lobby puts on its own.
            foreach (System.Type type in new[] { typeof(RomanWork), typeof(SparePractice), typeof(Tally) })
            {
                foreach (Component one in copy.GetComponents(type))
                {
                    Object.DestroyImmediate(one);
                }
            }

            _place = InTheScene("Place");
            Object.Destroy(original.gameObject);
            yield return null;
            _pristine = copy;
        }

        private static Transform InTheScene(string name)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, SceneManager.GetSceneByPath(Path));
            return go.transform;
        }
#endif
    }
}
