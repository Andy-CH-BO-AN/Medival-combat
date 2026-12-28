using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>What the player owns as a sellsword, and that he still has it the next day.</summary>
    public class CareerTests
    {
        private SoldierRoster _soldiers;
        private WeaponCatalog _weapons;
        private MountRoster _mounts;
        private WeaponCatalog _reordered;
        private string _folder;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _soldiers = MountTestWorld.Load<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset");
            _weapons = MountTestWorld.Load<WeaponCatalog>("Assets/_Project/Data/Weapons/WeaponCatalog.asset");
            _mounts = MountTestWorld.Load<MountRoster>("Assets/_Project/Data/MountRoster.asset");
            _folder = Path.Combine(Application.temporaryCachePath, "CareerTests-" + Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_folder, "career.json");
        }

        [TearDown]
        public void TearDown()
        {
            PlayerCareer.OnDuty = false;
            PlayerCareer.Current = null; // the player's own is read again when it is needed
            if (_reordered != null)
            {
                UnityEngine.Object.DestroyImmediate(_reordered);
            }

            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        private PlayerCareer Open() => new PlayerCareer(new CareerFile(_path));

        [Test]
        public void TheBestAtAPost_IsKeptForEachNumberOnItsOwn()
        {
            PlayerCareer career = Open();
            Assert.That(career.BestAt("wall"), Is.Null);
            Assert.That(career.Remember("wall", 200, 60, 4), Is.True);
            Assert.That(career.Remember("wall", 150, 80, 9), Is.False, "not as long as before");
            career.Remember("temple", 30, 0, 1);
            HeldPost best = Open().BestAt("wall");
            Assert.That((best.seconds, best.senators, best.kills), Is.EqualTo((200, 80, 9)));
        }

        [Test]
        public void ArrowsHeBuys_AreInHisQuiverAtOnce_AndThereTheNextTime()
        {
            PlayerCareer career = Open();
            Quiver quiver = career.Quiver;
            career.Earn(100);
            Assert.That(career.TryBuyArrows(ArrowKind.Bodkin, 20, 101), Is.False, "too dear");
            Assert.That(quiver.Has(ArrowKind.Bodkin), Is.False);
            Assert.That(career.TryBuyArrows(ArrowKind.Bodkin, 20, 50), Is.True);
            Assert.That(quiver.Left(ArrowKind.Bodkin), Is.EqualTo(20));
            PlayerCareer later = Open();
            Assert.That((later.Money, later.Arrows(ArrowKind.Bodkin)), Is.EqualTo((50, 20)));
        }

        /// <summary>Saved by name: whoever sorts the weapons anew takes nobody's sword away.</summary>
        [Test]
        public void WhatHeBoughtAndTook_IsThereTheNextTime_EvenWhenTheWeaponsAreListedInAnotherOrder()
        {
            int sword = _weapons.Find("W_ArmingSword"), spear = _weapons.Find("W_Spear_OneHand"), otherGrip = _weapons.Find("W_Spear_TwoHand");
            var kit = new FighterPick { Look = _soldiers.Find(CareerData.FirstSoldier), Weapon = spear, Shield = 1 };
            PlayerCareer career = Open();
            career.Earn(100);
            Assert.That(career.TryTake(kit, sword, _soldiers, _weapons, _mounts), Is.False, "none of it is his yet");
            Assert.That(career.TryBuy(Goods.Weapon, _weapons.ItemId(spear), 101), Is.False, "too dear");
            Assert.That(career.TryBuy(Goods.Weapon, _weapons.ItemId(spear), 60), Is.True);
            Assert.That(career.TryBuy(Goods.Weapon, _weapons.ItemId(otherGrip), 10), Is.False, "the same spear, held in the other way");
            Assert.That(career.TryBuy(Goods.Shield, _weapons.ShieldId(1), 30), Is.True);
            Assert.That(career.TryTake(kit, sword, _soldiers, _weapons, _mounts), Is.True);

            _reordered = ScriptableObject.CreateInstance<WeaponCatalog>();
            _reordered.SetWeapons(_weapons.Weapons.Reverse().ToArray());
            _reordered.SetShields(_weapons.Shields.Reverse().ToArray());
            PlayerCareer later = Open();
            FighterPick taken = later.Pick(_soldiers, _reordered, _mounts);
            Assert.That(later.Money, Is.EqualTo(10));
            Assert.That(_reordered.Get(taken.Weapon), Is.SameAs(_weapons.Get(spear)));
            Assert.That(_reordered.Shield(taken.Shield), Is.SameAs(_weapons.Shield(1)));
            Assert.That(later.Carried(_reordered), Is.EqualTo(new[] { _weapons.Get(spear), _weapons.Get(sword) }));
        }

        /// <summary>Growth and body are kept apart: it must not matter which of them comes first, nor how often.</summary>
        [Test]
        public void AtTheTop_HeLastsAsLongAsHeShould_AlsoInAnotherBody()
        {
            PlayerCareer career = Open();
            career.Settle(0, null, new float[] { 0f, 0f, 30f * 29f * 29f, 0f, 0f });
            PlayerCareer.Current = career;
            PlayerCareer.OnDuty = true;
            bool usedSkills = DuelSettings.UseSkills;
            DuelSettings.UseSkills = false;
            var world = new MountTestWorld();
            try
            {
                MeleeCombatant man = world.Fighter(Vector3.zero, 0f);
                man.Health.SetMax(100f);
                PlayerKit.Train(man);
                man.Health.SetMax(120f);
                PlayerKit.Train(man);
                Assert.That(man.Health.Max, Is.EqualTo(120f * 2.45f).Within(0.1f), "his bow alone has made all of him stronger");
                Assert.That(man.Health.Current, Is.EqualTo(man.Health.Max).Within(0.1f));
                PlayerCareer.OnDuty = false;
                PlayerKit.Train(man);
                Assert.That(man.Health.Max, Is.EqualTo(120f).Within(0.1f), "in the arena he is a man like any other");
                PlayerKit.Train(man, strolls: true);
                Assert.That(man.Health.Max, Is.EqualTo(120f * 2.45f).Within(0.1f), "in the streets it counts without a job");
            }
            finally
            {
                DuelSettings.UseSkills = usedSkills;
                world.Clear();
            }
        }

        [Test]
        public void ABrokenFile_IsSetAside_AndTheOneBeforeItIsUsed()
        {
            PlayerCareer career = Open();
            career.Earn(50);
            career.Earn(5);
            File.WriteAllText(_path, "{ \"version\": 1, \"mon");

            LogAssert.Expect(LogType.Warning, new Regex("cannot be read"));
            PlayerCareer saved = Open();
            Assert.That(saved.Money, Is.EqualTo(50), "as it was one save before");
            Assert.That(File.ReadAllText(_path + ".unreadable"), Does.StartWith("{ \"version\""), "kept, to be looked at");
            saved.Earn(1);
            Assert.That(Open().Money, Is.EqualTo(51), "and it goes on from there");
        }

        [Test]
        public void OnAJob_HeComesWithWhatHeOwns_AndHisPicksForTheArenaStay()
        {
            FighterPick arena = PlayerKit.Pick(_soldiers, _weapons, _mounts);
            PlayerCareer.Current = Open();
            PlayerCareer.OnDuty = true;
            FighterPick job = PlayerKit.Pick(_soldiers, _weapons, _mounts);

            // These two assets are named in every saved game.
            Assert.That(_soldiers.Prefabs[job.Look].name, Is.EqualTo(CareerData.FirstSoldier));
            Assert.That(_weapons.Get(job.Weapon).name, Is.EqualTo(CareerData.FirstWeapon));
            Assert.That((job.Shield, job.Mount), Is.EqualTo((0, 0)));

            PlayerCareer.OnDuty = false;
            Assert.That(PlayerKit.Pick(_soldiers, _weapons, _mounts), Is.EqualTo(arena));
        }
    }
}
