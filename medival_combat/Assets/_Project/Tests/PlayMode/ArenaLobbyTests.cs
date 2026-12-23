using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using MedievalCombat.Modes;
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
    /// </summary>
    public class ArenaLobbyTests
    {
        private const string Path = "Assets/_Project/Scenes/MainMenu.unity";

        private FighterPick _mine, _theirs;
        private DuelField _field;
        private DuelDifficulty _difficulty;
        private ArenaLobby _lobby;
        private readonly List<string> _went = new List<string>();

        [SetUp]
        public void SetUp()
        {
            _mine = new FighterPick { Look = DuelSettings.PlayerLook, Weapon = DuelSettings.PlayerWeapon, Shield = DuelSettings.PlayerShield, Mount = DuelSettings.PlayerMount };
            _theirs = new FighterPick { Look = DuelSettings.OpponentLook, Weapon = DuelSettings.OpponentWeapon, Shield = DuelSettings.OpponentShield, Mount = DuelSettings.OpponentMount, RandomGear = DuelSettings.OpponentRandom };
            _field = DuelSettings.Field;
            _difficulty = DuelSettings.Difficulty;
            Remember(new FighterPick(), new FighterPick { Look = FighterPick.Random });
            DuelSettings.Field = DuelField.Colosseum;
            _went.Clear();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GamePause.Reset();
            Cursor.lockState = CursorLockMode.None;
            Scene scene = SceneManager.GetSceneByPath(Path);
            if (scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(scene);
            }

            Remember(_mine, _theirs);
            DuelSettings.Field = _field;
            DuelSettings.Difficulty = _difficulty;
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
            yield return new WaitUntil(() => _lobby.Player.TryChangeWeapon(_lobby.Picks.Weapons.Get(0)));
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
            yield return new WaitForSeconds(1.5f);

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
            FighterPick pick = _lobby.Picks.Mine;
            pick.Mount = 1;
            _lobby.Picks.SetMine(pick);
            yield return new WaitForSeconds(1.5f);
            Assert.That(_lobby.Player.Ride, Is.Not.Null);

            pick = _lobby.Picks.Mine;
            pick.Mount = 0;
            _lobby.Picks.SetMine(pick);
            yield return new WaitForSeconds(1.5f);
            Assert.That(_lobby.Player.Ride, Is.Null);
            Assert.That(DuelSettings.PlayerMount, Is.Zero);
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
        public IEnumerator TheGong_WithAnyoneMounted_GoesToTheGrassland()
        {
            DuelSettings.OpponentMount = 1;
            yield return Load();
            _lobby.Gong.UseMine();
            yield return new WaitForSeconds(1f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.FieldDuel }));
        }

        [UnityTest]
        public IEnumerator WalkingIntoAGate_GoesWhereItLeads()
        {
            yield return Load();
            Gate field = Gate("草地");
            WalkTo(field.transform.position + field.transform.forward * 1f);
            yield return new WaitForSeconds(0.3f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.FieldDuel }));
            Assert.That(DuelSettings.Field, Is.EqualTo(DuelField.Grassland), "and Enter goes there again next time");
        }

        [UnityTest]
        public IEnumerator TheTrainingGate_GoesToTraining_FromAnywhere()
        {
            yield return Load();
            Gate("訓練場").UseMine();
            yield return new WaitForSeconds(0.3f);
            Assert.That(_went, Is.EqualTo(new[] { GameScenes.Training }));
        }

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
            }

            Assert.That(_lobby.Player, Is.EqualTo(before), "the same body behind the list");
            _lobby.QuickList.Close();
            yield return new WaitForSeconds(1.2f);
            Assert.That(_lobby.Player.GetComponent<SoldierBody>().LookIndex, Is.EqualTo(3));
            Assert.That(_lobby.Player.GetComponent<PlayerInputReader>().Suppressed, Is.False);
        }

        // ------------------------------------------------------------------ helpers

        private Gate Gate(string title)
        {
            foreach (Gate gate in _lobby.Gates)
            {
                if (gate.Title == title)
                {
                    return gate;
                }
            }

            Assert.Fail("no gate " + title);
            return null;
        }

        private void WalkTo(Vector3 place) => _lobby.Player.GetComponent<FirstPersonMotor>().Teleport(place, 0f);

        private IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Path,
                new LoadSceneParameters(LoadSceneMode.Additive));
            _lobby = Object.FindAnyObjectByType<ArenaLobby>();
            Assert.That(_lobby, Is.Not.Null);
            _lobby.Travel = _went.Add;
            yield return null;
            yield return null;
#else
            Assert.Ignore("needs the editor to load scenes by path");
            yield break;
#endif
        }
    }
}
