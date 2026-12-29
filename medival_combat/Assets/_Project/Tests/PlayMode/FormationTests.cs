using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>What a squad gains by closing up, and what breaks it open again; and riders who charge together.</summary>
    public class FormationTests
    {
        private MountTestWorld _world;
        private GameObject _host;
        private readonly List<GameObject> _arrows = new List<GameObject>();

        [SetUp]
        public void SetUp() => _world = new MountTestWorld();

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_host);
            _arrows.Where(o => o != null).ToList().ForEach(Object.Destroy);
            _arrows.Clear();
            NavGround.Clear();
            _world.Clear();
        }

        /// <summary>Ten with every shield there is, and spears and swords or this weapon, looking along +z, closed up and in their places.</summary>
        private IEnumerator Close(List<MeleeCombatant> men, string weapon = null)
        {
            for (int i = 0; i < 10; i++)
            {
                men.Add(_world.Fighter(new Vector3(i % 5 - 2f, 0f, -i / 5), 0f, weapon ?? (i % 2 == 0 ? "W_Spear_OneHand" : "W_ArmingSword"), shield: 1 + i % _world.Weapons.Shields.Count, look: i));
            }

            yield return null;
            NavGround.Build(new Bounds(Vector3.zero, new Vector3(120f, 20f, 80f)));
            _host = new GameObject("Host");
            var host = _host.AddComponent<Host>();
            host.Enlist(Sides.First, men);
            foreach (MeleeCombatant man in men)
            {
                man.GetComponent<DuelistBrain>().Seed = men.IndexOf(man) + 1;
                man.GetComponent<DuelistBrain>().enabled = true;
            }

            yield return null;
            Squad squad = host.Squads[0];
            Assert.That(squad.CloseUp(Vector3.forward), Is.True, "they have shields enough");
            float end = Time.time + 6f;
            while (men.Any(m => Off(squad, m) > 0.15f || m.ShieldHold == ShieldHold.AtHisSide))
            {
                Assert.That(Time.time, Is.LessThan(end), "they are not in their places under their shields");
                yield return null;
            }
        }

        private static float Off(Squad squad, MeleeCombatant man)
        {
            Vector3 to = squad.Shell.At(squad.Shell.PlaceOf(man.GetComponent<DuelistBrain>())) - man.transform.position;
            return new Vector2(to.x, to.z).magnitude;
        }

        [UnityTest]
        public IEnumerator ATestudo_StopsMostArrowsFromTheFront_AndFewFromBehind()
        {
            var men = new List<MeleeCombatant>();
            yield return Close(men);
            MeleeCombatant archer = _world.Fighter(new Vector3(0f, 0f, 60f), 180f, "W_Bow");
            archer.Side = Sides.Second;
            var stopped = new[] { 0, 0 };
            int volley = 0;
            void Seen(CombatContact c) => stopped[volley] += c.ByArrow && c.Defender != null ? 1 : 0;
            MeleeCombatant.AnyContact += Seen;
            const int each = 20;
            for (volley = 0; volley < 2; volley++)
            {
                Vector3 way = volley == 0 ? Vector3.back : Vector3.forward;
                for (int i = 0; i < each; i++)
                {
                    // At the chest of each of them in turn, a little higher every time round.
                    MeleeCombatant target = men[i % men.Count];
                    Arrow arrow = Object.Instantiate(archer.Weapon.ArrowPrefab);
                    _arrows.Add(arrow.gameObject);
                    arrow.Launch(archer, archer.Weapon, target.transform.position + Vector3.up * (1.2f + 0.2f * (i / men.Count)) - way * 6f, way * 50f);
                }

                yield return new WaitForSeconds(0.4f);
                foreach (MeleeCombatant man in men)
                {
                    man.GetComponent<Stamina>().Refill();
                }
            }

            MeleeCombatant.AnyContact -= Seen;
            Assert.That(stopped[0], Is.GreaterThan(each * 2 / 3), "stopped from the front");
            Assert.That(stopped[1], Is.LessThan(each / 2), "stopped from behind");
        }

        [UnityTest]
        public IEnumerator WhoFallsInTheFrontRank_IsReplacedFromBehind_ButTwoAtOnceBreakIt()
        {
            var men = new List<MeleeCombatant>();
            yield return Close(men);
            Squad squad = men[0].GetComponent<DuelistBrain>().Squad;
            MeleeCombatant At(int place) => men.Find(m => squad.Shell.PlaceOf(m.GetComponent<DuelistBrain>()) == place);
            MeleeCombatant first = At(1);
            Fell(first);
            float end = Time.time + 4f;
            while (At(1) == null || At(1) == first || Off(squad, At(1)) > 0.2f)
            {
                Assert.That(Time.time, Is.LessThan(end), $"nobody stepped up: {string.Join(" ", men.Where(m => !m.IsDead).Select(m => $"{squad.Shell?.PlaceOf(m.GetComponent<DuelistBrain>())}:{(squad.Shell == null ? -1f : Off(squad, m)):0.00}"))}");
                yield return null;
            }

            yield return new WaitForSeconds(4f); // that gap is forgotten
            Assert.That(squad.Shell, Is.Not.Null, "one gap does not break it");
            Fell(At(0));
            Fell(At(2));
            yield return null;
            yield return null;
            Assert.That(squad.Shell, Is.Null, "two gaps at once do");
            yield return new WaitForSeconds(0.5f);
            Assert.That(men.Where(m => !m.IsDead).Select(m => m.ShieldHold), Is.All.EqualTo(ShieldHold.AtHisSide), "their shields are their own again");
        }

        [UnityTest]
        public IEnumerator WhoLosesHisShieldInTheFrontRank_ChangesPlacesWithOneWhoHasHis()
        {
            var men = new List<MeleeCombatant>();
            yield return Close(men);
            Squad squad = men[0].GetComponent<DuelistBrain>().Squad;
            int PlaceOf(MeleeCombatant man) => squad.Shell.PlaceOf(man.GetComponent<DuelistBrain>());
            MeleeCombatant bare = men.Find(m => PlaceOf(m) == 1);
            MeleeCombatant enemy = _world.Fighter(new Vector3(0f, 0f, 40f), 180f, "W_GreatAxe");
            enemy.Side = Sides.Second;
            for (int blows = 0; bare.ShieldActive; blows++)
            {
                Assert.That(blows, Is.LessThan(200), "his shield never breaks");
                bare.ResolveShieldContact(enemy);
            }

            float end = Time.time + 4f;
            MeleeCombatant now = bare;
            while (now == null || now == bare || Off(squad, now) > 0.2f || now.ShieldHold != ShieldHold.High)
            {
                Assert.That(Time.time, Is.LessThan(end), "nobody took his place with a shield");
                yield return null;
                Assert.That(squad.Shell, Is.Not.Null, "one broken shield does not break the ranks");
                now = men.Find(m => PlaceOf(m) == 1);
            }

            Assert.That(PlaceOf(bare), Is.GreaterThanOrEqualTo(0), "he is still one of them");
            Assert.That(squad.Shell.HoldOf(PlaceOf(bare)), Is.EqualTo(ShieldHold.Overhead), "in the middle, under the others' shields");
        }

        /// <summary>They stand 60 m apart, in the open: the riders go through them side by side and gather again beyond.</summary>
        [UnityTest]
        public IEnumerator AWedge_ChargesTogetherWithoutCrowding_AndGathersAgainBeyondThem()
        {
            List<MeleeCombatant> riders = Riders(6, -60f);
            var men = new List<MeleeCombatant>();
            for (int i = 0; i < 6; i++)
            {
                men.Add(_world.Fighter(new Vector3((i - 2.5f) * 1.7f, 0f, 0f), 180f));
                men[i].Side = Sides.Second;
                men[i].Health.SetMax(10000f); // so that there is somebody left to come back for
            }

            yield return null;
            NavGround.Build(new Bounds(Vector3.zero, new Vector3(80f, 20f, 160f)));
            _host = new GameObject("Host");
            var host = _host.AddComponent<Host>();
            host.Enlist(Sides.First, riders);
            host.Enlist(Sides.Second, men);
            foreach (MeleeCombatant man in riders.Concat(men))
            {
                man.GetComponent<DuelistBrain>().Seed = riders.IndexOf(man) + men.IndexOf(man) + 3;
                man.GetComponent<DuelistBrain>().enabled = riders.Contains(man);
            }

            yield return null;
            Squad squad = riders[0].GetComponent<DuelistBrain>().Squad;
            Assert.That(squad.ChargeInWedge(men[0].GetComponent<DuelistBrain>().Squad, once: false), Is.True);
            Wedge wedge = squad.Wedge;
            var ranThem = new HashSet<Health>();
            men.ForEach(m => m.Health.Damaged += (h, hit) => ranThem.Add(h));
            float nearest = float.PositiveInfinity, fastest = 0f, end = Time.time + 25f;
            while (wedge.Now != Wedge.Phase.Rally)
            {
                Assert.That(Time.time, Is.LessThan(end), $"they never got through: {wedge.Now}");
                if (wedge.Now == Wedge.Phase.Charge)
                {
                    fastest = Mathf.Max(fastest, riders.Min(r => r.Ride.Motor.Speed));
                    nearest = Mathf.Min(nearest, riders.SelectMany(a => riders.Where(b => a != b), (a, b) => Vector3.Distance(a.Ride.transform.position, b.Ride.transform.position)).Min());
                }

                yield return null;
            }

            Assert.That(fastest, Is.GreaterThan(riders[0].Ride.Definition.CruiseSpeed), "nobody hangs back");
            Assert.That(nearest, Is.GreaterThan(riders[0].Ride.Definition.Width * 2f), "they keep out of each other's way");
            Assert.That(ranThem.Count, Is.GreaterThan(1), "of those before them");
            end = Time.time + 12f;
            while (!wedge.NeedsTarget)
            {
                Assert.That(Time.time, Is.LessThan(end), "they do not gather");
                yield return null;
            }

            Assert.That(riders.Count(r => r.Ride != null && r.transform.position.z > 12f), Is.GreaterThanOrEqualTo(4), "on the far side");
        }

        [UnityTest]
        public IEnumerator AShieldWall_IsRiddenDown_LikeAnybodyElse()
        {
            var men = new List<MeleeCombatant>();
            yield return Close(men);
            men.ForEach(m => m.Health.SetMax(10000f));
            int run = 0;
            men.ForEach(m => m.Health.Damaged += (_, hit) => run += hit.Kind == AttackKind.Trample ? 1 : 0);
            Mount mount = Riders(1, 25f, 180f)[0].Ride;
            mount.Rider.GetComponent<MeleeCombatant>().Side = Sides.Second;
            mount.Health.SetMax(10000f); // their points do not bring it down first
            float end = Time.time + 5f;
            while (run == 0)
            {
                Assert.That(Time.time, Is.LessThan(end), "the horse ran nobody down");
                mount.Motor.Steer(1f, 0f, true);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator TwoSquadsOfRiders_BothChargeATestudoOfSpears_RatherThanArchersFurtherOff()
        {
            var men = new List<MeleeCombatant>();
            yield return Close(men, "W_Spear_OneHand");
            var host = _host.GetComponent<Host>();
            Squad testudo = host.Squads[0];
            testudo.Formed = Forming.Close;
            var archers = new List<MeleeCombatant>();
            for (int i = 0; i < 6; i++)
            {
                archers.Add(_world.Fighter(new Vector3((i - 2.5f) * 1.7f, 0f, -25f), 0f, "W_Bow"));
            }

            List<MeleeCombatant> riders = Riders(8, 36f, 180f);
            host.Enlist(Sides.First, archers);
            host.Enlist(Sides.Second, riders, size: 4);
            yield return null;
            List<Squad> squads = host.Squads.Where(s => s.Side == Sides.Second).ToList();
            Assert.That(squads.Count, Is.EqualTo(2));
            _host.AddComponent<Tactics>().Take(host, DuelField.Grassland, null, men[0]);
            float end = Time.time + 2f;
            while (squads.Any(s => s.Wedge == null))
            {
                Assert.That(Time.time, Is.LessThan(end), "they do not charge");
                yield return null;
            }

            Assert.That(testudo.Shell, Is.Not.Null, "it is still closed up");
            Assert.That(squads.Select(s => s.Wedge.Target == testudo), Is.All.True, "the nearest, whoever they are and whoever else charges them");
        }

        [UnityTest]
        public IEnumerator WithAHandAxe_HeChopsFromTheFrontRank_BehindHisShield()
        {
            var men = new List<MeleeCombatant>();
            yield return Close(men, "W_HandAxe");
            Squad squad = men[0].GetComponent<DuelistBrain>().Squad;
            MeleeCombatant front = men.Find(m => squad.Shell.PlaceOf(m.GetComponent<DuelistBrain>()) == 1);
            MeleeCombatant enemy = _world.Fighter(front.transform.position + Vector3.forward * 1.1f, 180f);
            enemy.Side = Sides.Second;
            enemy.Health.SetMax(10000f);
            int landed = 0;
            enemy.Health.Damaged += (_, hit) => landed += hit.Kind == AttackKind.Swing ? 1 : 0;
            float end = Time.time + 5f;
            while (landed == 0)
            {
                Assert.That(Time.time, Is.LessThan(end), "no axe reached him");
                Assert.That(front.ShieldHold, Is.EqualTo(ShieldHold.High), "the shield stays up");
                yield return null;
            }
        }

        private List<MeleeCombatant> Riders(int count, float z, float yaw = 0f, float apart = 3f, string mount = "Horse")
        {
            var riders = new List<MeleeCombatant>();
            int number = Enumerable.Range(1, _world.Mounts.Count).First(i => _world.Mounts.Prefab(i).GetComponent<MountMotor>().Definition.name == mount);
            for (int i = 0; i < count; i++)
            {
                riders.Add(_world.Fighter(new Vector3((i - (count - 1) * 0.5f) * apart, 0f, z), yaw, "W_ArmingSword", mount: number, look: i));
            }

            return riders;
        }

        private static void Fell(MeleeCombatant man) =>
            man.Health.ApplyHit(new HitInfo(BodyZone.Torso, 10000f, true, man.transform.position + Vector3.up, Vector3.back, 5f, null, null));
    }
}
