using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>What a soldier or a mount wears: what it stops, what it costs, and an opponent who sees it.</summary>
    public class ArmourTests
    {
        private MountTestWorld _world;
        private readonly List<(HitInfo hit, HitZone zone)> _hits = new List<(HitInfo, HitZone)>();

        [SetUp]
        public void SetUp()
        {
            _world = new MountTestWorld();
            MeleeCombatant.AnyHitLanded += OnHit;
        }

        [TearDown]
        public void TearDown()
        {
            MeleeCombatant.AnyHitLanded -= OnHit;
            _hits.Clear();
            _world.Clear();
        }

        private void OnHit(MeleeCombatant attacker, HitInfo hit, HitZone zone) => _hits.Add((hit, zone));

        private static WeaponDefinition Weapon(string name) => MountTestWorld.Load<WeaponDefinition>($"Assets/_Project/Data/Weapons/{name}.asset");

        /// <summary>A soldier of the roster by the name of his prefab.</summary>
        private MeleeCombatant Soldier(string name, Vector3 at, float yaw = 0f, string weapon = "W_ArmingSword") =>
            _world.Fighter(at, yaw, weapon, look: System.Array.FindIndex(_world.Soldiers.Prefabs, p => p.name == "Soldier_" + name));

        private static HitZone Zone(MeleeCombatant of, string bone) => of.GetComponentsInChildren<HitZone>().First(z => z.name == bone);

        private Mount NamedMount(string prefab, Vector3 at)
        {
            for (int i = 1; i <= _world.Mounts.Count; i++)
            {
                if (_world.Mounts.Prefab(i).name == prefab)
                {
                    return _world.Mount(i, at);
                }
            }

            Assert.Fail(prefab);
            return null;
        }

        private static HitZone MountZone(Mount of, string name) => of.GetComponentsInChildren<HitZone>().First(z => z.name == name);

        // ------------------------------------------------------------------ what it stops

        [UnityTest]
        public IEnumerator AHelmetTurnsDeathIntoAHardKnock_ButNotAPointInTheOpenFace()
        {
            MeleeCombatant bare = Soldier("RomanStatesman", Vector3.zero);
            MeleeCombatant open = Soldier("RomanInfantry", Vector3.right * 3f);
            MeleeCombatant masked = Soldier("MaskedRoman", Vector3.right * 6f);
            yield return null;
            yield return null;

            WeaponDefinition sword = Weapon("W_ArmingSword");
            HitZone.Verdict Blow(MeleeCombatant on, AttackKind kind, Vector3 from)
            {
                HitZone head = Zone(on, "Head");
                Vector3 way = on.transform.TransformDirection(from);
                return head.Judge(sword, kind, head.GetComponent<Collider>().bounds.center + way * 0.12f, -way);
            }

            Assert.That(Blow(bare, AttackKind.Swing, Vector3.right).Lethal, Is.True, "nothing on his head");
            HitZone.Verdict cut = Blow(open, AttackKind.Swing, Vector3.right);
            Assert.That(cut.Lethal, Is.False, "the helmet holds");
            Assert.That(cut.Multiplier, Is.GreaterThan(ArmourRules.Factor(cut.Armour, sword, AttackKind.Swing)),
                "but it hurts more than the same cut on the same plate elsewhere");
            Assert.That(Blow(open, AttackKind.Swing, Vector3.forward).Lethal, Is.False, "a cut does not get past the rim");
            Assert.That(Blow(open, AttackKind.Shot, Vector3.forward).Lethal, Is.True, "an arrow in the bare face");
            Assert.That(Blow(open, AttackKind.Shot, Vector3.back).Lethal, Is.False, "from behind it meets the helmet");
            Assert.That(Blow(masked, AttackKind.Shot, Vector3.forward).Lethal, Is.False, "the mask covers his face");
        }

        [Test]
        public void AnArcherWithBothKinds_KeepsHisBodkinsForArmour()
        {
            Quiver both = Quiver.WithoutEnd(allKinds: true), plain = Quiver.WithoutEnd();
            Assert.That(ArrowRules.BestAgainst(ArmourMaterial.None, both), Is.EqualTo(ArrowKind.Plain));
            Assert.That(ArrowRules.BestAgainst(ArmourMaterial.Mail, both), Is.EqualTo(ArrowKind.Bodkin));
            Assert.That(ArrowRules.BestAgainst(ArmourMaterial.Mail, plain), Is.EqualTo(ArrowKind.Plain), "he has no others");
        }

        [UnityTest]
        public IEnumerator OnlyLongShaftsGreatAxesAndMacesRockTheHeavyHorseman()
        {
            MeleeCombatant heavy = Soldier("ByzantineCataphract", Vector3.zero);
            yield return null;
            yield return null;

            float Force(string name, AttackKind kind)
            {
                WeaponDefinition weapon = Weapon(name);
                float full = kind == AttackKind.Shot ? weapon.ArrowDamage : kind == AttackKind.Thrust ? weapon.ThrustDamage : weapon.CutDamage;
                return full * Zone(heavy, "Chest").Judge(weapon, kind, Vector3.zero, Vector3.back).Multiplier;
            }

            float rocks = heavy.GetComponent<HitReactions>().FlinchBelow;
            Assert.That(Force("W_ArmingSword", AttackKind.Swing), Is.LessThan(rocks), "a sword's cut");
            Assert.That(Force("W_ArmingSword", AttackKind.Thrust), Is.LessThan(rocks), "a sword's point");
            Assert.That(Force("W_Bow", AttackKind.Shot), Is.LessThan(rocks), "an arrow");
            Assert.That(Force("W_HandAxe", AttackKind.Swing), Is.LessThan(rocks), "a hand axe glances off");
            Assert.That(Force("W_GreatAxe", AttackKind.Swing), Is.GreaterThan(rocks), "a great axe");
            Assert.That(Force("W_Spear_TwoHand", AttackKind.Thrust), Is.GreaterThan(rocks), "a spear");
            Assert.That(Force("W_Mace", AttackKind.Swing), Is.GreaterThan(rocks), "a mace");
        }

        [UnityTest]
        public IEnumerator PlateTakesMostOfACut_AndWhatIsBareTakesAllOfIt()
        {
            MeleeCombatant plated = Soldier("RomanInfantry", new Vector3(0f, 0f, 1.35f), 180f);
            MeleeCombatant clothed = Soldier("RomanStatesman", new Vector3(5f, 0f, 1.35f), 180f);
            MeleeCombatant[] attackers = { Soldier("Bandit", Vector3.zero), Soldier("Bandit", new Vector3(5f, 0f, 0f)) };
            yield return new WaitForSeconds(0.3f);
            foreach (MeleeCombatant attacker in attackers)
            {
                attacker.GetComponent<FirstPersonMotor>().AddLook(new Vector2(0f, -20f)); // at the chest
                Assert.That(attacker.TryStartThrust(), Is.True);
            }

            float end = Time.time + 1.5f;
            while (_hits.Count < 2)
            {
                Assert.That(Time.time, Is.LessThan(end), "both thrusts should land");
                yield return null;
            }

            HitInfo On(MeleeCombatant who) => _hits.First(h => h.zone.Owner.gameObject == who.gameObject).hit;
            Assert.That(On(plated).Zone, Is.EqualTo(BodyZone.Torso));
            Assert.That(On(clothed).Zone, Is.EqualTo(BodyZone.Torso));
            Assert.That(On(plated).Damage, Is.LessThan(On(clothed).Damage * 0.7f));
            Assert.That(On(plated).SurfaceOn(null), Is.EqualTo(SurfaceKind.Metal), "it rings");
            Assert.That(On(clothed).SurfaceOn(null), Is.EqualTo(SurfaceKind.Flesh));
        }

        [Test]
        public void TheSnowLeopardsPlatesTakePartOfACut_AndABareCatTakesAllOfIt()
        {
            Mount plated = NamedMount("SnowLeopard", Vector3.zero);
            Mount bare = NamedMount("BlackCat", Vector3.right * 4f);
            WeaponDefinition sword = Weapon("W_ArmingSword");
            HitZone.Verdict Cut(Mount on) =>
                MountZone(on, "Zone_Trunk").Judge(sword, AttackKind.Swing, MountZone(on, "Zone_Trunk").transform.position, Vector3.back);

            HitZone.Verdict onPlate = Cut(plated);
            HitZone.Verdict onBare = Cut(bare);
            Assert.That(onPlate.Multiplier, Is.LessThan(onBare.Multiplier * 0.7f), "the plates take their share");
            Assert.That(onPlate.Armour.IsMetal(), Is.True, "it rings");
            Assert.That(MountZone(bare, "Zone_Trunk").Armour, Is.EqualTo(ArmourMaterial.None));
            Assert.That(MountZone(plated, "Zone_Head").Armour.IsMetal(), Is.True, "the helmet is plate too");
            Assert.That(MountZone(plated, "Zone_ForeLegL").Armour, Is.EqualTo(ArmourMaterial.None), "its legs are the way to bring it down");
        }

        [UnityTest]
        public IEnumerator AnArrowGlancesOffPlate_AndSticksInMail()
        {
            MeleeCombatant plated = Soldier("MaskedRoman", new Vector3(0f, 0f, 8f), 180f);
            MeleeCombatant mailed = Soldier("RomanSoldierB", new Vector3(5f, 0f, 8f), 180f);
            yield return new WaitForSeconds(0.3f);
            WeaponDefinition bow = Weapon("W_Bow");
            Arrow Shoot(MeleeCombatant at)
            {
                Vector3 to = Zone(at, "Chest").GetComponent<Collider>().bounds.center;
                Vector3 from = to + Vector3.back * 4f;
                Arrow arrow = Object.Instantiate(bow.ArrowPrefab);
                arrow.Launch(null, bow, from, (to - from).normalized * 55f);
                return arrow;
            }

            Arrow glanced = Shoot(plated), stuck = Shoot(mailed);
            float end = Time.time + 3f;
            while (glanced.StuckIn == null || stuck.StuckIn == null)
            {
                Assert.That(Time.time, Is.LessThan(end), "both arrows should come to rest");
                yield return null;
            }

            Assert.That(plated.Health.Current, Is.LessThan(plated.Health.Max), "he felt it");
            Assert.That(glanced.StuckIn.GetComponent<HitZone>(), Is.Null, "off the plate and onto the ground");
            Assert.That(Mathf.Abs(glanced.transform.position.y), Is.LessThan(0.1f));
            Assert.That(stuck.StuckIn.GetComponent<HitZone>(), Is.Not.Null);
            Object.Destroy(glanced.gameObject);
        }

        // ------------------------------------------------------------------ what it costs

        [UnityTest]
        public IEnumerator HeavyArmourIsSlowerOnFoot()
        {
            var plated = Soldier("ByzantineCataphract", Vector3.zero).GetComponent<FirstPersonMotor>();
            var clothed = Soldier("RomanSoldierA", Vector3.right * 4f).GetComponent<FirstPersonMotor>();
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                plated.SetMoveInput(Vector2.up, true);
                clothed.SetMoveInput(Vector2.up, true);
                yield return null;
            }

            Assert.That(clothed.Velocity.z, Is.EqualTo(clothed.SprintSpeed).Within(0.05f), "nothing weighs on him");
            Assert.That(plated.IsSprinting, Is.True);
            Assert.That(plated.Velocity.z, Is.LessThan(clothed.Velocity.z - 0.2f));
        }

        // ------------------------------------------------------------------ the opponent

        [UnityTest]
        public IEnumerator ADuelistGoesForTheLegsOfAManInPlate()
        {
            MeleeCombatant plated = Soldier("MaskedRoman", new Vector3(0f, 0f, 1.5f), 180f, "W_Fists");
            MeleeCombatant duelist = Soldier("Bandit", Vector3.zero);
            yield return null;
            var brain = duelist.GetComponent<DuelistBrain>();
            brain.Opponent = plated;
            DuelistProfile profile = DuelistProfile.Hard;
            profile.armourSense = 1f;
            profile.feintChance = 0f;
            profile.attackInterval = Vector2.one * 0.1f;
            brain.Profile = profile;
            brain.Seed = 5;
            brain.enabled = true;

            // The man in plate stands and takes it; he is healed so that the fight goes on.
            float end = Time.time + 12f;
            while (!_hits.Any(h => h.hit.Zone == BodyZone.Leg))
            {
                Assert.That(Time.time, Is.LessThan(end),
                    $"no blow landed on a leg: {brain.LowAttacksStarted} of {brain.AttacksStarted} went low, landed {string.Join(", ", _hits.Select(h => h.zone.name))}");
                if (plated.Health.Current < 50f)
                {
                    plated.Health.Revive();
                }

                yield return null;
            }
        }
    }
}
