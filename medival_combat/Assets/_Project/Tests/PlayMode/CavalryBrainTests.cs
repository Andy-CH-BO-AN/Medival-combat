using System.Collections;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>The duelist in the saddle and against riders, on the real prefabs in a walled field.</summary>
    public class CavalryBrainTests
    {
        private const float Half = 60f;
        private MountTestWorld _world;
        private GameObject _host;

        [SetUp]
        public void SetUp()
        {
            _world = new MountTestWorld();
            for (int i = 0; i < 4; i++)
            {
                bool ns = i < 2;
                float at = i % 2 == 0 ? Half : -Half;
                _world.Box("Wall", ns ? new Vector3(0f, 2f, at) : new Vector3(at, 2f, 0f),
                    ns ? new Vector3(Half * 2f, 4f, 1f) : new Vector3(1f, 4f, Half * 2f));
            }
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_host);
            _world.Clear();
        }

        private static Health HealthOf(MeleeCombatant man) => man.GetComponent<Health>();

        private static DuelistBrain Wake(MeleeCombatant man, MeleeCombatant opponent, int seed)
        {
            var brain = man.GetComponent<DuelistBrain>();
            brain.Opponent = opponent;
            brain.Seed = seed;
            var so = new UnityEditor.SerializedObject(brain);
            so.FindProperty("awarenessRange").floatValue = 400f;
            so.ApplyModifiedPropertiesWithoutUndo();
            brain.enabled = true;
            return brain;
        }

        [UnityTest]
        public IEnumerator ARiderChargesPast_StrikesAndTurnsRound()
        {
            MeleeCombatant rider = _world.Fighter(new Vector3(0f, 0f, -35f), 0f, mount: 1);
            MeleeCombatant target = _world.Fighter(Vector3.zero, 180f);
            HealthOf(target).ApplyHit(new HitInfo(BodyZone.Torso, 0f, false, Vector3.zero, Vector3.forward, 0f, null, null));
            DuelistBrain brain = Wake(rider, target, 7);
            Mount mount = rider.Ride;
            float farthest = 0f, fastest = 0f;
            int passes = 0;
            bool near = false;
            for (float t = 0f; t < 24f && passes < 3; t += Time.deltaTime)
            {
                float d = Vector3.Distance(mount.transform.position, target.transform.position);
                if (d < 4f && !near)
                {
                    near = true;
                    passes++;
                }
                else if (d > 10f)
                {
                    near = false;
                }

                farthest = passes > 0 ? Mathf.Max(farthest, d) : farthest;
                fastest = Mathf.Max(fastest, mount.Motor.Speed);
                HealthOf(target).Revive(); // a post that is struck again and again
                yield return null;
            }

            Assert.That(passes, Is.EqualTo(3), "comes back for more");
            Assert.That(brain.AttacksStarted, Is.GreaterThan(0));
            Assert.That(farthest, Is.GreaterThan(14f), "rides out before he turns");
            Assert.That(fastest, Is.GreaterThan(9f));
        }

        [UnityTest]
        public IEnumerator HeLevelsHisLanceForTheCharge()
        {
            MeleeCombatant rider = _world.Fighter(new Vector3(0f, 0f, -40f), 0f, "W_BannerLance", 1);
            MeleeCombatant target = _world.Fighter(Vector3.zero, 180f);
            int struck = 0;
            rider.HitLanded += (hit, _) => struck += hit.Kind == AttackKind.Lance ? 1 : 0;
            DuelistBrain brain = Wake(rider, target, 3);
            for (float t = 0f; t < 25f && struck == 0; t += Time.deltaTime)
            {
                yield return null;
            }

            Assert.That(brain.LancesLevelled, Is.GreaterThan(0));
            Assert.That(struck, Is.GreaterThan(0), "and it finds its mark within a few charges");
        }

        [UnityTest]
        public IEnumerator AMountedArcherKeepsMovingAtADistance()
        {
            MeleeCombatant rider = _world.Fighter(new Vector3(0f, 0f, -25f), 0f, "W_Bow", 1);
            MeleeCombatant target = _world.Fighter(Vector3.zero, 180f);
            DuelistBrain brain = Wake(rider, target, 5);
            float nearest = float.PositiveInfinity, moved = 0f;
            Vector3 was = rider.transform.position;
            for (float t = 0f; t < 12f; t += Time.deltaTime)
            {
                yield return null;
                HealthOf(target).Revive();
                nearest = Mathf.Min(nearest, Vector3.Distance(rider.transform.position, target.transform.position));
                moved += Vector3.Distance(rider.transform.position, was);
                was = rider.transform.position;
            }

            Assert.That(brain.ShotsLoosed, Is.GreaterThan(1));
            Assert.That(nearest, Is.GreaterThan(8f));
            Assert.That(moved, Is.GreaterThan(45f));
        }

        /// <summary>At a gallop a horse turns in a circle some ten metres wide or more: without reining in he would ride round and round his place.</summary>
        [UnityTest]
        public IEnumerator SentAtAGallopToAPlaceBesideHim_HeGetsThereAndStays()
        {
            MeleeCombatant rider = _world.Fighter(new Vector3(0f, 0f, -50f), 0f, mount: 1);
            yield return null;
            _host = new GameObject("Host");
            _host.AddComponent<Host>().Enlist(Sides.First, new[] { rider });
            MountMotor motor = rider.Ride.Motor;
            float end = Time.time + 8f;
            while (motor.Speed < 10f)
            {
                Assert.That(Time.time, Is.LessThan(end), "it does not gallop");
                motor.Steer(1f, 0f, true);
                yield return null;
            }

            Transform horse = rider.Ride.transform;
            Vector3 place = horse.position + horse.right * 5f;
            var brain = rider.GetComponent<DuelistBrain>();
            brain.enabled = true;
            brain.Hold(new Station { Place = place });
            end = Time.time + 12f;
            for (float stood = 0f; stood < 2f; stood = Vector3.Distance(horse.position, place) < 3.5f && Mathf.Abs(motor.Speed) < 1f ? stood + Time.deltaTime : 0f)
            {
                Assert.That(Time.time, Is.LessThan(end), $"he is {Vector3.Distance(horse.position, place):0.0} m from his place, at {motor.Speed:0.0} m/s");
                yield return null;
            }
        }

        /// <summary>The first stands at the back of a narrow court that no horse gets into, the other behind it in the open.
        /// He rides 28 m to the first, leaves him, and goes 30 m round the court to the next: that may take over 10 s.</summary>
        [UnityTest]
        public IEnumerator OnHisOwn_HeStaysInTheSaddle_AndLeavesOneWhomNoHorseGetsTo_ForTheNext()
        {
            foreach (float side in new[] { -1f, 1f })
            {
                _world.Box("Court", new Vector3(side * 2.6f, 2f, -10f), new Vector3(4f, 4f, 9f));
            }

            _world.Box("Court", new Vector3(0f, 2f, -5f), new Vector3(9.2f, 4f, 1f));
            MeleeCombatant rider = _world.Fighter(new Vector3(0f, 0f, -35f), 0f, mount: 1);
            MeleeCombatant first = _world.Fighter(new Vector3(0f, 0f, -6.5f), 180f), next = _world.Fighter(new Vector3(9f, 0f, 14f), 180f);
            first.Side = next.Side = Sides.Second;
            HealthOf(next).SetMax(10000f);
            yield return null;
            NavGround.Build(new Bounds(Vector3.zero, new Vector3(Half * 2f, 20f, Half * 2f)));
            try
            {
                _host = new GameObject("Host");
                _host.AddComponent<Host>().Enlist(Sides.First, new[] { rider });
                var brain = rider.GetComponent<DuelistBrain>();
                brain.Seed = 7;
                brain.enabled = true;
                brain.Errand = new Errand { Before = new Vector3(9f, 0f, 45f), Place = new Vector3(9f, 0f, 45f) };
                float end = Time.time + 25f;
                while (HealthOf(next).Current >= HealthOf(next).Max)
                {
                    Assert.That(rider.Ride, Is.Not.Null, "he got off");
                    Assert.That(Time.time, Is.LessThan(end), $"he never got to the next; he is at {rider.transform.position}, after {(brain.Opponent != null ? brain.Opponent.transform.position.ToString() : "nobody")}");
                    yield return null;
                }
            }
            finally
            {
                NavGround.Clear();
            }
        }

        [UnityTest]
        public IEnumerator OnFoot_HeStepsOutOfTheWayOfACharge()
        {
            int trampled = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                MeleeCombatant rider = _world.Fighter(new Vector3(-20f + seed * 10f, 0f, -35f), 0f, mount: 1);
                MeleeCombatant footman = _world.Fighter(new Vector3(-20f + seed * 10f, 0f, 0f), 180f);
                HealthOf(footman).Damaged += (_, hit) => trampled += hit.Kind == AttackKind.Trample ? 1 : 0;
                Wake(footman, rider, seed);
                for (float t = 0f; t < 6f && rider.Ride != null && rider.Ride.transform.position.z < 10f; t += Time.deltaTime)
                {
                    rider.Ride.Motor.Steer(1f, 0f, true);
                    yield return null;
                }

                footman.gameObject.SetActive(false);
                rider.gameObject.SetActive(false);
            }

            Assert.That(trampled, Is.LessThan(2));
        }

        /// <summary>In a duel among houses: he rides round what stands between them.</summary>
        [UnityTest]
        public IEnumerator BehindAHouse_HeFindsTheWayRound()
        {
            _world.Box("House", new Vector3(-14f, 2f, 0f), new Vector3(60f, 4f, 6f));
            MeleeCombatant rider = _world.Fighter(new Vector3(0f, 0f, -14f), 0f, mount: 1);
            MeleeCombatant target = _world.Fighter(new Vector3(0f, 0f, 14f), 180f);
            NavGround.Build(new Bounds(Vector3.zero, new Vector3(Half * 2f, 20f, Half * 2f)));
            try
            {
                Wake(rider, target, 7);
                float end = Time.time + 15f;
                while (Vector3.Distance(rider.transform.position, target.transform.position) > 5f)
                {
                    Assert.That(Time.time, Is.LessThan(end), $"he never came round; he is at {rider.transform.position}");
                    yield return null;
                }
            }
            finally
            {
                NavGround.Clear();
            }
        }

        /// <summary>Two brains, both riding or one on foot: someone wins in time and nobody is left stuck at the edge.</summary>
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator EveryPairingIsDecided(
            [Values("rider-rider", "rider-foot")] string pairing)
        {
            string[] sides = pairing.Split('-');
            MeleeCombatant Side(string what, Vector3 at, float yaw) => what switch
            {
                "rider" => _world.Fighter(at, yaw, "W_ArmingSword", 1),
                _ => _world.Fighter(at, yaw, "W_ArmingSword"),
            };
            MeleeCombatant a = Side(sides[0], new Vector3(0f, 0f, -30f), 0f);
            MeleeCombatant b = Side(sides[1], new Vector3(0f, 0f, 30f), 180f);
            DuelistBrain first = Wake(a, b, 11), second = Wake(b, a, 23);
            int blocked = 0, parried = 0;
            string hits = "";
            void Contact(CombatContact c)
            {
                blocked += c.Type == ContactType.Blocked ? 1 : 0;
                parried += c.Type == ContactType.Parried ? 1 : 0;
            }

            void Hit(MeleeCombatant who, HitInfo hit, HitZone zone) => hits += $" {(who == a ? "a" : "b")}:{hit.Damage:0}{(zone != null && zone.GetComponentInParent<Mount>() != null ? "m" : "")}";
            MeleeCombatant.AnyContact += Contact;
            MeleeCombatant.AnyHitLanded += Hit;
            float still = 0f, longestStill = 0f, clock = 0f;
            while (clock < 150f && !a.IsDead && !b.IsDead)
            {
                clock += Time.deltaTime;
                foreach (MeleeCombatant man in new[] { a, b })
                {
                    if (man.Ride != null && man.Ride.Motor.Speed < 0.5f)
                    {
                        still += Time.deltaTime;
                        longestStill = Mathf.Max(longestStill, still);
                    }
                    else if (man.Ride != null)
                    {
                        still = 0f;
                    }
                }

                yield return null;
            }

            MeleeCombatant.AnyContact -= Contact;
            MeleeCombatant.AnyHitLanded -= Hit;
            string told = $"{pairing}: {clock:0} s, {(a.IsDead ? sides[1] : b.IsDead ? sides[0] : "nobody")} wins; attacks {first.AttacksStarted}/{second.AttacksStarted}, lances {first.LancesLevelled}/{second.LancesLevelled}, shots {first.ShotsLoosed}/{second.ShotsLoosed}, health {HealthOf(a).Current:0}/{HealthOf(b).Current:0}, riding {a.Ride != null}/{b.Ride != null}, stood {longestStill:0.0} s, blocked {blocked}, parried {parried}, hits{hits}";
            Assert.That(a.IsDead || b.IsDead, Is.True, "nobody has won: " + told);
            Assert.That(longestStill, Is.LessThan(6f), "a mount stood stuck: " + told);
        }
    }
}
