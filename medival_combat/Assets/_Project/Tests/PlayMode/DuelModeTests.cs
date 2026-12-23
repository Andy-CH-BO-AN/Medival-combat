using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Modes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The main menu, the 1 vs 1 duel flow (countdown, first death decides, no respawn, result)
    /// and pausing. Scenes are loaded additively from the generated assets and unloaded after.
    /// </summary>
    public class DuelModeTests
    {
        private const string MenuPath = "Assets/_Project/Scenes/MainMenu.unity";
        private const string DuelPath = "Assets/_Project/Scenes/Duel_Colosseum.unity";

        private string _loaded;
        private DuelDifficulty _savedDifficulty;
        private DuelField _savedField;
        private int _savedPlayerWeapon;
        private int _savedOpponentWeapon;
        private int _savedPlayerShield;
        private int _savedOpponentShield;
        private int _savedPlayerLook;
        private int _savedOpponentLook;
        private bool _savedOpponentRandom;

        [SetUp]
        public void SetUp()
        {
            _savedDifficulty = DuelSettings.Difficulty;
            _savedField = DuelSettings.Field;
            _savedPlayerWeapon = DuelSettings.PlayerWeapon;
            _savedOpponentWeapon = DuelSettings.OpponentWeapon;
            _savedPlayerShield = DuelSettings.PlayerShield;
            _savedOpponentShield = DuelSettings.OpponentShield;
            _savedPlayerLook = DuelSettings.PlayerLook;
            _savedOpponentLook = DuelSettings.OpponentLook;
            _savedOpponentRandom = DuelSettings.OpponentRandom;
            DuelSettings.PlayerWeapon = 0;
            DuelSettings.OpponentWeapon = 0;
            DuelSettings.PlayerShield = 0;
            DuelSettings.OpponentShield = 0;
            DuelSettings.PlayerLook = 0;
            DuelSettings.OpponentLook = -1;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GamePause.Reset();
            DuelSettings.Difficulty = _savedDifficulty;
            DuelSettings.Field = _savedField;
            DuelSettings.PlayerWeapon = _savedPlayerWeapon;
            DuelSettings.OpponentWeapon = _savedOpponentWeapon;
            DuelSettings.PlayerShield = _savedPlayerShield;
            DuelSettings.OpponentShield = _savedOpponentShield;
            DuelSettings.PlayerLook = _savedPlayerLook;
            DuelSettings.OpponentLook = _savedOpponentLook;
            DuelSettings.OpponentRandom = _savedOpponentRandom;
            if (_loaded != null)
            {
                Scene scene = SceneManager.GetSceneByPath(_loaded);
                if (scene.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(scene);
                }

                _loaded = null;
            }
        }

        // ------------------------------------------------------------------ main menu

        [UnityTest]
        public IEnumerator MainMenu_LoadsFirst_WithTwoIdleDuellists()
        {
#if UNITY_EDITOR
            UnityEditor.EditorBuildSettingsScene[] scenes = UnityEditor.EditorBuildSettings.scenes;
            Assert.That(scenes.Length, Is.EqualTo(10));
            Assert.That(scenes[0].path, Is.EqualTo(MenuPath), "the game opens on the menu");
            Assert.That(scenes[1].path, Is.EqualTo(DuelPath));
            Assert.That(scenes.Select(s => s.path), Has.Member("Assets/_Project/Scenes/Duel_MedievalTown.unity"));
            Assert.That(scenes.Select(s => s.path), Has.Member("Assets/_Project/Scenes/MedievalTown.unity"));
#endif
            yield return Load(MenuPath);
            yield return new WaitForSeconds(1f);

            Assert.That(Object.FindAnyObjectByType<MainMenu>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<PlayerCombatInput>(), Is.Null, "no player on the menu");
            DuelistBrain[] brains = Object.FindObjectsByType<DuelistBrain>();
            Assert.That(brains.Length, Is.EqualTo(2));
            foreach (DuelistBrain brain in brains)
            {
                Assert.That(brain.enabled, Is.False);
                Assert.That(brain.GetComponent<Mannequin>().IsLimp, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator MainMenu_ModeFirst_ThenShowsTheFightersPicked()
        {
            DuelSettings.OpponentRandom = false;
            yield return Load(MenuPath);
            yield return null;
            var menu = Object.FindAnyObjectByType<MainMenu>();
            Assert.That(menu.Current, Is.EqualTo(MainMenu.Page.Modes));
            Assert.That(menu.Mine, Is.Null, "nobody to pick before the mode");

            menu.Open(MainMenu.Page.Duel);
            menu.PickMine(new FighterPick { Look = 4, Weapon = 2, Shield = 0 });
            menu.PickTheirs(new FighterPick { Look = 9, Weapon = 0, Shield = 6 });
            yield return null;
            yield return null;
            Assert.That(Object.FindObjectsByType<MeleeCombatant>().Length, Is.EqualTo(2), "only the two picked");
            Assert.That(menu.Mine.GetComponent<SoldierBody>().LookIndex, Is.EqualTo(4));
            Assert.That(menu.Mine.GetComponent<SoldierBody>().IsAnimated, Is.True);
            Assert.That(menu.Mine.Weapon.IsTwoHanded, Is.True);
            Assert.That(menu.Theirs.GetComponent<SoldierBody>().LookIndex, Is.EqualTo(9));
            Assert.That(menu.Theirs.ShieldActive, Is.True);
            Assert.That((DuelSettings.PlayerLook, DuelSettings.PlayerWeapon), Is.EqualTo((4, 2)), "remembered for the duel");
            Assert.That((DuelSettings.OpponentLook, DuelSettings.OpponentShield), Is.EqualTo((9, 6)));

            menu.PickTheirs(new FighterPick { Look = FighterPick.Random, RandomGear = true });
            Assert.That(menu.Theirs, Is.Null, "a random opponent is not given away");
            Assert.That(DuelSettings.OpponentLook, Is.EqualTo(-1));
            Assert.That(DuelSettings.OpponentRandom, Is.True);

            menu.Open(MainMenu.Page.Training);
            yield return null;
            Assert.That(menu.Mine.GetComponent<SoldierBody>().LookIndex, Is.EqualTo(4), "the same pick for the training ground");
            Assert.That(Object.FindObjectsByType<MeleeCombatant>().Length, Is.EqualTo(1), "alone");

            menu.Open(MainMenu.Page.Town);
            yield return null;
            Assert.That(menu.Mine.GetComponent<SoldierBody>().LookIndex, Is.EqualTo(4), "the same pick for medieval town free roam");
            Assert.That(Object.FindObjectsByType<MeleeCombatant>().Length, Is.EqualTo(1), "alone");

            menu.Open(MainMenu.Page.Modes);
            yield return null;
            Assert.That(menu.Mine, Is.Null);
            Assert.That(Object.FindObjectsByType<DuelistBrain>().Length, Is.EqualTo(2), "the backdrop is back");
        }

#if UNITY_EDITOR
        [Test]
        public void FighterPick_AShieldAndATwoHandedGrip_ExcludeEachOther()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponCatalog>("Assets/_Project/Data/Weapons/WeaponCatalog.asset");
            var pick = new FighterPick();
            pick.TakeWeapon(catalog, 2); // the spear in two hands
            pick.TakeShield(catalog, 3);
            Assert.That((pick.Weapon, pick.Shield), Is.EqualTo((1, 3)), "the spear goes to one hand");
            pick.TakeWeapon(catalog, 2);
            Assert.That(pick.Shield, Is.Zero, "both hands on the spear");

            for (int i = 0; i < catalog.Count; i++)
            {
                pick = new FighterPick { Weapon = i };
                pick.TakeShield(catalog, 1);
                Assert.That(pick.Shield == 1, Is.EqualTo(!catalog.Get(pick.Weapon).IsTwoHanded), catalog.Get(i).name);
                Assert.That(pick.Weapon == i || pick.Shield == 1, Is.True, "a weapon that needs both hands stays, without the shield");
            }
        }
#endif

        [Test]
        public void DuelSettings_RemembersTheDifficulty()
        {
            DuelSettings.Difficulty = DuelDifficulty.Hard;
            Assert.That(DuelSettings.Difficulty, Is.EqualTo(DuelDifficulty.Hard));
            Assert.That(DuelSettings.Profile(DuelDifficulty.Hard).reactionTime, Is.EqualTo(DuelistProfile.Hard.reactionTime));
            Assert.That(DuelSettings.Profile(DuelDifficulty.Easy).defendChance, Is.LessThan(DuelSettings.Profile(DuelDifficulty.Normal).defendChance));
        }

        [Test]
        public void DuelSettings_RemembersTheField()
        {
            (int mine, int theirs) = (DuelSettings.PlayerMount, DuelSettings.OpponentMount);
            try
            {
                DuelSettings.PlayerMount = DuelSettings.OpponentMount = 0;
                DuelSettings.Field = DuelField.MedievalTown;
                Assert.That(DuelSettings.Field, Is.EqualTo(DuelField.MedievalTown));
                Assert.That(DuelSettings.Scene, Is.EqualTo(GameScenes.DuelTown));
                DuelSettings.Field = DuelField.VikingTown;
                Assert.That(DuelSettings.Scene, Is.EqualTo(GameScenes.DuelVikingTown));
                DuelSettings.OpponentMount = 1;
                Assert.That(DuelSettings.Scene, Is.EqualTo(GameScenes.FieldDuel), "nobody rides in the towns");
                DuelSettings.OpponentMount = 0;
                DuelSettings.Field = DuelField.Colosseum;
                Assert.That(DuelSettings.Scene, Is.EqualTo(GameScenes.Duel));
            }
            finally
            {
                (DuelSettings.PlayerMount, DuelSettings.OpponentMount) = (mine, theirs);
            }
        }

        [Test]
        public void SoundSettings_SilenceEverything_AndAreRemembered()
        {
            bool was = SoundSettings.Enabled;
            try
            {
                SoundSettings.Enabled = false;
                Assert.That(AudioListener.volume, Is.Zero);
                AudioListener.volume = 1f; // as when the game starts
                SoundSettings.Apply();
                Assert.That(AudioListener.volume, Is.Zero, "still off on the next start");

                SoundSettings.Enabled = true;
                Assert.That(AudioListener.volume, Is.EqualTo(1f));
            }
            finally
            {
                SoundSettings.Enabled = was;
            }
        }

        [Test]
        public void EffectSettings_AreRemembered_EachOnItsOwn()
        {
            bool blood = EffectSettings.Blood, blur = EffectSettings.MotionBlur, depth = EffectSettings.DepthOfField;
            try
            {
                EffectSettings.Blood = true;
                EffectSettings.MotionBlur = true;
                EffectSettings.DepthOfField = true;

                EffectSettings.MotionBlur = false;
                Assert.That(EffectSettings.MotionBlur, Is.False);
                Assert.That(EffectSettings.MotionBlurLabel, Does.EndWith("關"));
                Assert.That(EffectSettings.DepthOfField, Is.True);
                Assert.That(EffectSettings.DepthOfFieldLabel, Does.EndWith("開"));

                EffectSettings.DepthOfField = false;
                EffectSettings.Blood = false;
                EffectSettings.MotionBlur = true;
                Assert.That(EffectSettings.DepthOfField, Is.False);
                Assert.That(EffectSettings.Blood, Is.False);
                Assert.That(EffectSettings.BloodLabel, Does.EndWith("關"));
                Assert.That(EffectSettings.MotionBlur, Is.True);
            }
            finally
            {
                EffectSettings.Blood = blood;
                EffectSettings.MotionBlur = blur;
                EffectSettings.DepthOfField = depth;
            }
        }

        [Test]
        public void EffectSettings_SwitchTheirOwnCopies_NotTheProfileAsset()
        {
            bool blurWas = EffectSettings.MotionBlur, depthWas = EffectSettings.DepthOfField;
            try
            {
                // The asset: both set up (a build leaves out the shaders of effects no profile sets up) but inactive.
                VolumeProfile asset = UniversalRenderPipeline.asset.volumeProfile;
                Assert.That(asset.TryGet(out MotionBlur assetBlur), Is.True);
                Assert.That(asset.TryGet(out DepthOfField assetDepth), Is.True);
                Assert.That(assetBlur.IsActive() && assetDepth.IsActive(), Is.True, "strong enough to count as used");
                Assert.That(assetBlur.active || assetDepth.active, Is.False, "stills and the scene view stay sharp");

                EffectSettings.MotionBlur = true;
                EffectSettings.DepthOfField = true;
                var volume = GameObject.Find(EffectSettings.VolumeName).GetComponent<Volume>();
                Assert.That(volume.isGlobal && volume.isActiveAndEnabled, Is.True);
                Assert.That(volume.sharedProfile.TryGet(out MotionBlur blur), Is.True);
                Assert.That(volume.sharedProfile.TryGet(out DepthOfField depth), Is.True);
                Assert.That(blur.active && depth.active, Is.True);
                Assert.That(blur.intensity.value, Is.EqualTo(assetBlur.intensity.value), "as strong as the asset says");
                Assert.That(depth.mode.value, Is.EqualTo(DepthOfFieldMode.Gaussian), "blurs only what is far, never the hands");
                Assert.That(depth.gaussianStart.value, Is.GreaterThan(25f), "farther than most arrows are shot");

                EffectSettings.MotionBlur = false;
                Assert.That((blur.active, depth.active), Is.EqualTo((false, true)));
                EffectSettings.DepthOfField = false;
                Assert.That((blur.active, depth.active), Is.EqualTo((false, false)));

                blur.active = true; // as when the game starts
                EffectSettings.Apply();
                Assert.That(blur.active, Is.False, "still off on the next start");
                Assert.That(assetBlur.active || assetDepth.active, Is.False, "the asset is untouched");
            }
            finally
            {
                EffectSettings.MotionBlur = blurWas;
                EffectSettings.DepthOfField = depthWas;
            }
        }

        // ------------------------------------------------------------------ duel flow

        [UnityTest]
        public IEnumerator Duel_GivesBothFighters_TheWeaponsPickedInTheMenu()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponCatalog>("Assets/_Project/Data/Weapons/WeaponCatalog.asset");
#else
            WeaponCatalog catalog = null;
#endif
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Count, Is.GreaterThanOrEqualTo(3), "sword, spear one hand, spear two hands");
            DuelSettings.PlayerWeapon = 1;
            DuelSettings.OpponentWeapon = 2;
            yield return Load(DuelPath);
            yield return null;

            DuelMatch match = Object.FindAnyObjectByType<DuelMatch>();
            Assert.That(match.Player.GetComponent<MeleeCombatant>().Weapon, Is.EqualTo(catalog.Get(1)));
            Assert.That(match.Opponent.GetComponent<MeleeCombatant>().Weapon, Is.EqualTo(catalog.Get(2)));
            Assert.That(match.Player.GetComponent<MeleeCombatant>().ShieldActive, Is.False);
        }

        [UnityTest]
        public IEnumerator Duel_DressesBothFighters_AsPickedInTheMenu()
        {
            DuelSettings.PlayerLook = 5;
            DuelSettings.OpponentLook = 16;
            yield return Load(DuelPath);
            yield return null;
            yield return null;

            DuelMatch match = Object.FindAnyObjectByType<DuelMatch>();
            foreach ((Component fighter, int look) in new (Component, int)[] { (match.Player, 5), (match.Opponent, 16) })
            {
                var body = fighter.GetComponent<SoldierBody>();
                Assert.That(body.LookIndex, Is.EqualTo(look));
                Assert.That(body.IsAnimated, Is.True, "its bones were paired after it was dressed");
                Assert.That(fighter.GetComponentsInChildren<Animator>().Length, Is.EqualTo(1), "the first body is gone");
            }
        }

        [Test]
        public void DuelSettings_RemembersTheLooks_AndARandomOpponent()
        {
            DuelSettings.PlayerLook = 7;
            DuelSettings.OpponentLook = 3;
            Assert.That(DuelSettings.PlayerLook, Is.EqualTo(7));
            Assert.That(DuelSettings.OpponentLook, Is.EqualTo(3));
            DuelSettings.OpponentLook = -1;
            Assert.That(DuelSettings.OpponentLook, Is.EqualTo(-1));
        }

        [UnityTest]
        public IEnumerator Duel_GivesTheOpponentAShield_AndItsSpearInOneHand()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponCatalog>("Assets/_Project/Data/Weapons/WeaponCatalog.asset");
#else
            WeaponCatalog catalog = null;
#endif
            Assert.That(catalog.Shields.Count, Is.EqualTo(6));
            Assert.That(catalog.Get(2).IsTwoHanded, Is.True);
            DuelSettings.OpponentWeapon = 2;
            DuelSettings.OpponentShield = 3;
            yield return Load(DuelPath);
            yield return null;

            var opponent = Object.FindAnyObjectByType<DuelMatch>().Opponent.GetComponent<MeleeCombatant>();
            Assert.That(opponent.Shield, Is.EqualTo(catalog.Shields[2]));
            Assert.That(opponent.ShieldActive, Is.True);
            Assert.That(opponent.Weapon, Is.EqualTo(catalog.Get(2).AlternateGrip), "a shield needs the other hand");
        }

        [Test]
        public void DuelSettings_RemembersTheWeapons()
        {
            DuelSettings.PlayerWeapon = 2;
            DuelSettings.OpponentWeapon = 1;
            Assert.That(DuelSettings.PlayerWeapon, Is.EqualTo(2));
            Assert.That(DuelSettings.OpponentWeapon, Is.EqualTo(1));
            DuelSettings.PlayerShield = 2;
            Assert.That(DuelSettings.PlayerShield, Is.EqualTo(2));
            Assert.That(DuelSettings.OpponentShield, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Duel_CountdownHoldsBoth_ThenTheFightStarts()
        {
            DuelSettings.Difficulty = DuelDifficulty.Hard;
            yield return Load(DuelPath);
            yield return null;

            DuelMatch match = Object.FindAnyObjectByType<DuelMatch>();
            Assert.That(match, Is.Not.Null);
            Assert.That(Object.FindObjectsByType<DuelistBrain>().Length, Is.EqualTo(1), "one opponent");
            Assert.That(Object.FindAnyObjectByType<TrainingDummy>(), Is.Null, "nothing respawns in a duel");
            Assert.That(match.Current, Is.EqualTo(DuelMatch.State.Countdown));
            Assert.That(match.Opponent.enabled, Is.False);
            Assert.That(match.Opponent.Profile.reactionTime, Is.EqualTo(DuelistProfile.Hard.reactionTime), "menu difficulty");
            Assert.That(match.Player.GetComponent<PlayerCombatInput>().Suppressed, Is.True);
            Assert.That(match.Player.GetComponent<PlayerVitals>().AutoRespawn, Is.False);

            float end = Time.time + match.CountdownSeconds + 1f;
            while (match.Current == DuelMatch.State.Countdown && Time.time < end)
            {
                yield return null;
            }

            Assert.That(match.Current, Is.EqualTo(DuelMatch.State.Fighting));
            Assert.That(match.Opponent.enabled, Is.True);
            Assert.That(match.Player.GetComponent<PlayerCombatInput>().Suppressed, Is.False);
            Assert.That(match.Player.GetComponent<PlayerInputReader>().Suppressed, Is.False);
        }

        [UnityTest]
        public IEnumerator Duel_KillingTheOpponent_Wins_AndShowsTheResult()
        {
            yield return Load(DuelPath);
            yield return null;
            DuelMatch match = Object.FindAnyObjectByType<DuelMatch>();
            match.ResultDelay = 0.5f;
            bool? decided = null;
            match.Decided += won => decided = won;

            Kill(match.Opponent.GetComponent<Health>(), match.Player.gameObject);
            yield return null;

            Assert.That(decided, Is.True);
            Assert.That(match.Current, Is.EqualTo(DuelMatch.State.Over));
            Assert.That(match.PlayerWon, Is.True);
            Assert.That(Object.FindAnyObjectByType<PauseMenu>().Allowed, Is.False, "Esc now goes to the menu");
            Assert.That(match.Opponent.GetComponent<Mannequin>().IsLimp, Is.True, "the opponent falls");

            yield return new WaitForSeconds(0.7f);
            Assert.That(match.ShowingResult, Is.True);
            Assert.That(match.Player.GetComponent<PlayerCombatInput>().Suppressed, Is.True, "the winner stands down");
            Assert.That(match.Opponent.GetComponent<Health>().IsDead, Is.True, "and the opponent stays down");
        }

        [UnityTest]
        public IEnumerator Duel_DyingLoses_AndThePlayerDoesNotRespawn()
        {
            yield return Load(DuelPath);
            yield return null;
            DuelMatch match = Object.FindAnyObjectByType<DuelMatch>();
            var vitals = match.Player.GetComponent<PlayerVitals>();

            Kill(match.Player, match.Opponent.gameObject);
            yield return new WaitForSeconds(vitals.RespawnDelay + 0.5f);

            Assert.That(match.Current, Is.EqualTo(DuelMatch.State.Over));
            Assert.That(match.PlayerWon, Is.False);
            Assert.That(match.Player.IsDead, Is.True, "no respawn in a duel");
            Assert.That(vitals.RespawnCountdown, Is.EqualTo(0f));
            Assert.That(match.ShowingResult, Is.True);
        }

        [UnityTest]
        public IEnumerator Duel_RunsAFewSecondsOfFightingWithoutErrors()
        {
            yield return Load(DuelPath);
            DuelMatch match = Object.FindAnyObjectByType<DuelMatch>();
            match.CountdownSeconds = 0.2f;
            yield return new WaitForSeconds(5f);

            Assert.That(match.Current, Is.Not.EqualTo(DuelMatch.State.Countdown));
            Vector3 gap = match.Opponent.transform.position - match.Player.transform.position;
            Assert.That(gap.magnitude, Is.LessThan(12f), "the opponent walked over from 18 m");
        }

        // ------------------------------------------------------------------ pause

        [UnityTest]
        public IEnumerator Pause_FreezesTime_AndHitStopDoesNotUnfreezeIt()
        {
            yield return Load(DuelPath);
            yield return null;

            HitStop.Request(0.05f);
            GamePause.Pause();
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            float until = Time.unscaledTime + 0.2f;
            while (Time.unscaledTime < until)
            {
                yield return null;
            }

            Assert.That(HitStop.IsActive, Is.False, "the hit-stop ran out");
            Assert.That(Time.timeScale, Is.EqualTo(0f), "still paused");

            GamePause.Resume();
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        // ------------------------------------------------------------------ helpers

        private IEnumerator Load(string path)
        {
#if UNITY_EDITOR
            _loaded = path;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load scenes by path");
            yield break;
#endif
        }

        private static void Kill(Health victim, GameObject attacker)
        {
            Vector3 point = victim.transform.position + Vector3.up * 1.6f;
            var hit = new HitInfo(BodyZone.Head, 1000f, true, point, victim.transform.forward * -1f, 8f, attacker, null);
            victim.ApplyHit(hit);
        }
    }
}
