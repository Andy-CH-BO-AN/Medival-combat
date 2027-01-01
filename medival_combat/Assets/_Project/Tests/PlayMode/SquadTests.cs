using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>Fighters with a side: who can be hurt by whom, and squads that find their way to the enemy.</summary>
    public class SquadTests
    {
        private MountTestWorld _world;
        private GameObject _host;
        private bool _hardcore;
        private readonly List<GameObject> _made = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _world = new MountTestWorld();
            _hardcore = BattleSettings.Hardcore;
            BattleSettings.Hardcore = false;
        }

        [TearDown]
        public void TearDown()
        {
            BattleSettings.Hardcore = _hardcore;
            if (_host != null)
            {
                Object.Destroy(_host);
            }

            foreach (GameObject arrow in _made.Where(o => o != null))
            {
                Object.Destroy(arrow);
            }

            _made.Clear();
            NavGround.Clear();
            _world.Clear();
        }

        private MeleeCombatant Fighter(int side, Vector3 at, float yaw, string weapon = "W_ArmingSword", int mount = 0)
        {
            MeleeCombatant one = _world.Fighter(at, yaw, weapon, mount);
            one.Side = side;
            return one;
        }

        private static bool Hurt(MeleeCombatant one) => one.Health.Current < one.Health.Max;

        /// <summary>
        /// The same blow, arrow and horse for a friend and for an enemy, each in a lane of his own. In a crowd those whom
        /// nothing comes near have their limbs out of the physics: nothing may go through them for that.
        /// </summary>
        [UnityTest]
        public IEnumerator BladeArrowAndHorse_HurtAnEnemy_AndNotAFriend([Values(false, true)] bool limbsAway)
        {
            MeleeCombatant[] Pair(float x, float z) => new[]
            {
                Fighter(Sides.First, new Vector3(x, 0f, z), 180f), Fighter(Sides.Second, new Vector3(x + 5f, 0f, z), 180f),
            };
            MeleeCombatant[] cut = Pair(-20f, 1.2f), shot = Pair(0f, 0f), ridden = Pair(20f, 0f);
            var swords = new List<MeleeCombatant>();
            var riders = new List<MeleeCombatant>();
            for (int i = 0; i < 2; i++)
            {
                swords.Add(Fighter(Sides.First, new Vector3(-20f + i * 5f, 0f, 0f), 0f));
                riders.Add(Fighter(Sides.First, new Vector3(20f + i * 5f, 0f, -12f), 0f, mount: 1));
            }

            MeleeCombatant archer = Fighter(Sides.First, new Vector3(0f, 0f, -20f), 0f, "W_Bow");
            yield return null;
            yield return null;
            float standsBy = Time.time + 2f;
            while (limbsAway && !cut.Concat(shot).Concat(ridden).Append(archer).All(m => m.GetComponent<Mannequin>().PutLimbsAway()))
            {
                Assert.That(Time.time, Is.LessThan(standsBy), "somebody who only stands there keeps his limbs");
                yield return null;
            }

            Assert.That(archer.GetComponentsInChildren<Renderer>().Any(r => r.name.StartsWith("Quiver")), Is.True, "his quiver is gone with his limbs");

            // Straight from in front of the chest: no bow and no aim in it.
            var arrows = new List<Arrow>();
            foreach (MeleeCombatant target in shot)
            {
                Arrow arrow = Object.Instantiate(archer.Weapon.ArrowPrefab);
                _made.Add(arrow.gameObject);
                arrow.Launch(archer, archer.Weapon, target.transform.position + new Vector3(0f, 1.25f, -1f), Vector3.forward * 50f);
                arrows.Add(arrow);
            }

            foreach (MeleeCombatant sword in swords)
            {
                Assert.That(sword.TryStartThrust(), Is.True, "the thrust did not start");
            }

            float end = Time.time + 4f;
            while (swords.Any(m => m.IsAttacking) || riders.Any(m => m.Ride.transform.position.z < 3f))
            {
                Assert.That(Time.time, Is.LessThan(end), "the thrusts are not over, or the horses have not gone by");
                foreach (MeleeCombatant rider in riders)
                {
                    rider.Ride.Motor.Steer(1f, 0f, true);
                }

                yield return null;
            }

            Assert.That(new[] { Hurt(cut[0]), Hurt(shot[0]), Hurt(ridden[0]) }, Is.All.False, "a friend was hurt (blade, arrow, horse)");
            Assert.That(new[] { Hurt(cut[1]), Hurt(shot[1]), Hurt(ridden[1]) }, Is.All.True, "an enemy was not hurt (blade, arrow, horse)");
        }

        /// <summary>Whoever looks for an enemy passes over the ground where none stands: he must not pass over one who does.</summary>
        [UnityTest]
        public IEnumerator LookingForEnemies_FindsThemAll_AndNobodyElse()
        {
            yield return null; // nobody has asked in this frame yet
            var dice = new System.Random(3);
            var men = new List<MeleeCombatant>();
            for (int i = 0; i < 80; i++)
            {
                var one = new GameObject("Man " + i).AddComponent<MeleeCombatant>();
                _made.Add(one.gameObject);
                one.Side = dice.Next(3); // some are on no side at all
                one.transform.position = new Vector3(dice.Next(-60, 60), dice.Next(0, 9), dice.Next(-60, 60));
                men.Add(one);
            }

            var found = new List<MeleeCombatant>();
            foreach (MeleeCombatant one in men.Take(20))
            {
                foreach (float far in new[] { 3f, 14f, 45f })
                {
                    Vector3 at = one.transform.position;
                    Crowd.Foes(one, at, far, found);
                    Assert.That(found, Is.EquivalentTo(men.Where(m => Sides.AreEnemies(one, m) && new Vector2(m.transform.position.x - at.x, m.transform.position.z - at.z).magnitude <= far)),
                        $"side {one.Side} at {at}, within {far} m");
                }
            }
        }

        /// <summary>Blue and orange go by how each stands to the player at the moment, also for those who come later.</summary>
        [UnityTest]
        public IEnumerator TheLight_ShowsWhoIsWithYou_AndWhoIsAgainstYou_ButNobodyWhoKeepsOutOfIt()
        {
            var eyes = new GameObject("Eyes", typeof(Camera)) { tag = "MainCamera" };
            _made.Add(eyes);
            eyes.transform.position = new Vector3(0f, 1.7f, -3f);
            MeleeCombatant you = Fighter(Sides.Townsfolk, Vector3.zero, 0f), mate = Fighter(Sides.Townsfolk, new Vector3(2f, 0f, 0f), 0f);
            MeleeCombatant guard = Fighter(Sides.Townsfolk, new Vector3(4f, 0f, 0f), 0f), raider = Fighter(Sides.Raiders, new Vector3(-2f, 0f, 0f), 0f);
            var peace = guard.gameObject.AddComponent<TownVillagerBrain>();
            AllegianceLight light = AllegianceLight.OnAll(eyes, you, _world.Soldiers.AllegianceLight);
            yield return null;
            yield return null;
            Assert.That((light.IsLit(mate, friend: true), light.IsLit(raider, friend: false)), Is.EqualTo((true, true)), "your mate and the raider");
            Assert.That((light.IsLit(you), light.IsLit(guard)), Is.EqualTo((false, false)), "you, and a townsman about his own business");

            peace.enabled = false; // the bell has rung: he fights now
            MeleeCombatant late = Fighter(Sides.Raiders, new Vector3(-4f, 0f, 0f), 0f);
            for (float end = Time.time + 1f; !light.IsLit(guard, friend: true) || !light.IsLit(late, friend: false);)
            {
                Assert.That(Time.time, Is.LessThan(end), "the guard who has taken up arms, or the raider who came later, stays dark");
                yield return null;
            }

            you.Side = Sides.None;
            yield return null;
            yield return null;
            Assert.That(new[] { mate, guard, raider, late }.Any(light.IsLit), Is.False, "it is over for you: nobody is with you or against you");
        }

        /// <summary>More of them behind the wall than he looks at in one go: he used to give up after the nearest four.</summary>
        [UnityTest]
        public IEnumerator AnArcherAtHisPost_WhoCannotHitTheNearest_ShootsAtOneFurtherOff()
        {
            MeleeCombatant archer = Fighter(Sides.First, Vector3.zero, 0f, "W_Bow");
            _world.Box("Wall", new Vector3(0f, 2f, 10f), new Vector3(16f, 4f, 1f));
            var enemies = new List<MeleeCombatant>();
            for (int i = 0; i < 10; i++)
            {
                enemies.Add(Fighter(Sides.Second, new Vector3((i % 5 - 2) * 1.5f, 0f, 12f + i / 5 * 2f), 180f));
            }

            MeleeCombatant inSight = Fighter(Sides.Second, new Vector3(28f, 0f, 20f), 180f);
            enemies.Add(inSight);
            yield return null;
            yield return null;
            NavGround.Build(new Bounds(new Vector3(0f, 2f, 0f), new Vector3(100f, 20f, 100f)));
            var host = new GameObject("Host").AddComponent<Host>();
            _host = host.gameObject;
            host.Enlist(Sides.First, new[] { archer });
            host.Enlist(Sides.Second, enemies);
            var brain = archer.GetComponent<DuelistBrain>();
            brain.Seed = 7;
            brain.Hold(new Station { Place = archer.transform.position, Facing = Vector3.forward, Rooted = true });
            bool shot = false;
            archer.ShotFired += arrow =>
            {
                shot = true;
                _made.Add(arrow.gameObject);
            };
            brain.enabled = true;
            float end = Time.time + 6f;
            while (!shot)
            {
                Assert.That(Time.time, Is.LessThan(end), "he shot at nobody");
                yield return null;
            }

            Assert.That(brain.Opponent, Is.EqualTo(inSight));
        }

        /// <summary>The arrow leaves for what the line of sight meets; a friend in it does not count.</summary>
        [UnityTest]
        public IEnumerator AFriendInFront_DoesNotChangeWhereTheArrowIsAimed()
        {
            var archers = new[] { Fighter(Sides.First, Vector3.zero, 0f, "W_Bow"), Fighter(Sides.First, new Vector3(5f, 0f, 0f), 0f, "W_Bow") };
            MeleeCombatant friend = Fighter(Sides.First, new Vector3(5f, 0f, 4f), 0f);
            _world.Box("Wall", new Vector3(0f, 2f, 20f), new Vector3(20f, 4f, 1f));
            var ways = new Vector3[2];
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                archers[i].SwayScale = 0f;
                archers[i].ShotFired += arrow =>
                {
                    ways[index] = arrow.Velocity.normalized;
                    _made.Add(arrow.gameObject);
                };
            }

            yield return null;
            yield return null;
            Assert.That(archers[1].AimedAt(), Is.EqualTo(friend.Health), "the crosshair is on him all the same");
            foreach (MeleeCombatant archer in archers)
            {
                Assert.That(archer.TryStartDraw(), Is.True, "the draw did not start");
            }

            float end = Time.time + 3f;
            while (archers.Any(a => a.Draw < 1f))
            {
                Assert.That(Time.time, Is.LessThan(end), "a bow was not drawn");
                yield return null;
            }

            foreach (MeleeCombatant archer in archers)
            {
                Assert.That(archer.ReleaseShot(), Is.True, "no arrow left the bow");
            }

            Assert.That(Vector3.Angle(ways[0], ways[1]), Is.LessThan(0.1f), "his friend drew the aim to himself (degrees)");
        }

        /// <summary>
        /// Longer than the usual five seconds: they walk 40 m. A wall with one gate stands between a squad and
        /// its enemy, and all of them get through.
        /// </summary>
        [UnityTest]
        public IEnumerator ASquadGoesThroughTheOnlyGate_AndNobodyIsLeftBehind()
        {
            // A wall from side to side, open for 3 m at x = 16.
            _world.Box("Wall", new Vector3(-22.75f, 2f, 0f), new Vector3(74.5f, 4f, 1f));
            _world.Box("Wall", new Vector3(38.75f, 2f, 0f), new Vector3(42.5f, 4f, 1f));
            var squad = new List<MeleeCombatant>();
            for (int i = 0; i < 10; i++)
            {
                squad.Add(_world.Fighter(new Vector3(i % 5 * 1.7f - 3.4f, 0f, -12f - i / 5 * 1.7f), 0f, look: i));
            }

            MeleeCombatant enemy = _world.Fighter(new Vector3(0f, 0f, 14f), 180f);
            yield return null;
            enemy.Health.SetMax(100000f);
            NavGround.Build(new Bounds(Vector3.zero, new Vector3(120f, 20f, 80f)));
            _host = new GameObject("Host");
            var host = _host.AddComponent<Host>();
            host.Enlist(Sides.First, squad);
            host.Enlist(Sides.Second, new[] { enemy });
            foreach (MeleeCombatant man in squad)
            {
                var brain = man.GetComponent<DuelistBrain>();
                brain.Seed = squad.IndexOf(man) + 1;
                brain.enabled = true;
            }

            float end = Time.time + 25f;
            while (squad.Any(m => m.transform.position.z < 2f))
            {
                Assert.That(Time.time, Is.LessThan(end),
                    "still before the wall: " + string.Join(", ", squad.Where(m => m.transform.position.z < 2f).Select(m => m.transform.position)));
                yield return null;
            }
        }

        /// <summary>Longer than the usual five seconds: they walk away from the enemy, and back again.</summary>
        [UnityTest]
        public IEnumerator ASquadToldToHoldAPlace_LeavesTheEnemyAlone_UntilItMayAttack()
        {
            (Squad squad, MeleeCombatant enemy) = Facing(6, new Vector3(0f, 0f, 14f), "W_ArmingSword");
            yield return null;
            var post = new Vector3(0f, 0f, -14f);
            squad.Obey(SquadOrder.Hold, post, Vector3.forward);
            float end = Time.time + 12f;
            while (squad.Members.Any(m => Vector3.Distance(m.transform.position, post) > 7f))
            {
                Assert.That(Time.time, Is.LessThan(end), "they are not where they were sent");
                yield return null;
            }

            yield return new WaitForSeconds(1.5f);
            Assert.That(squad.Members.Select(m => Vector3.Distance(m.transform.position, post)), Is.All.LessThan(7f), "somebody left the place");
            Assert.That(Hurt(enemy), Is.False);

            squad.Release();
            end = Time.time + 15f;
            while (!Hurt(enemy))
            {
                Assert.That(Time.time, Is.LessThan(end), "they do not go for him again");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ArchersUnderOrders_ShootFromTheirPlace_ButNotWhileTheyHoldTheirFire()
        {
            (Squad squad, _) = Facing(4, new Vector3(0f, 0f, 26f), "W_Bow");
            yield return null;
            Vector3 post = squad.Centre;
            squad.Obey(SquadOrder.Hold, post, Vector3.forward);
            squad.HoldsFire = true;
            yield return new WaitForSeconds(3f); // nothing is to happen
            Assert.That(squad.Members.Sum(m => m.ShotsLoosed), Is.Zero, "they shot all the same");

            squad.HoldsFire = false;
            float end = Time.time + 6f;
            while (squad.Members.Sum(m => m.ShotsLoosed) < 3)
            {
                Assert.That(Time.time, Is.LessThan(end), "they do not shoot again");
                yield return null;
            }

            Assert.That(squad.Members.Select(m => Vector3.Distance(m.transform.position, post)), Is.All.LessThan(6f), "somebody went after him");
        }

        /// <summary>A squad round the middle of an open field, and an enemy there who only stands and does not fall.</summary>
        private (Squad squad, MeleeCombatant enemy) Facing(int count, Vector3 there, string weapon)
        {
            var men = new List<MeleeCombatant>();
            for (int i = 0; i < count; i++)
            {
                men.Add(_world.Fighter(new Vector3(i * 1.7f - (count - 1) * 0.85f, 0f, 0f), 0f, weapon, look: i));
            }

            MeleeCombatant enemy = _world.Fighter(there, 180f);
            enemy.Health.SetMax(100000f);
            NavGround.Build(new Bounds(Vector3.zero, new Vector3(120f, 20f, 80f)));
            _host = new GameObject("Host");
            var host = _host.AddComponent<Host>();
            host.Enlist(Sides.First, men);
            host.Enlist(Sides.Second, new[] { enemy });
            foreach (MeleeCombatant man in men)
            {
                var brain = man.GetComponent<DuelistBrain>();
                brain.Seed = men.IndexOf(man) + 1;
                brain.enabled = true;
            }

            return (host.Squads[0], enemy);
        }

        /// <summary>On a stair with room for one, those going up and those coming down used to stand face to face for good; so did all behind a mount without a rider.</summary>
        [UnityTest]
        public IEnumerator WhereThereIsRoomForOne_FriendsGetPastEachOther_AndPastALooseMount([Values] bool mount)
        {
            const float far = 6f;
            foreach (float side in new[] { -1f, 1f })
            {
                _world.Box("Wall", new Vector3(side * 10.55f, 1.5f, 0f), new Vector3(20f, 3f, 6f)); // 1.1 m between them, as on a stair between its rails
            }

            if (mount)
            {
                _world.Mount(1, Vector3.zero);
            }

            (Squad squad, MeleeCombatant enemy) = Facing(6, new Vector3(0f, 0f, 38f), "W_ArmingSword");
            enemy.GetComponent<DuelistBrain>().enabled = false;
            yield return null;
            DuelistBrain[] men = squad.Members.ToArray();
            for (int i = 0; i < men.Length; i++)
            {
                float from = mount || i % 2 == 0 ? -1f : 1f;
                men[i].GetComponent<FirstPersonMotor>().Teleport(new Vector3(0f, 0.05f, from * (4f + i * 0.8f)), 0f);
                men[i].Hold(new Station { Place = new Vector3(i * 1.2f - 3f, 0f, -from * far), Leash = 0f });
            }

            float end = Time.time + 20f;
            while (!men.All(m => m.AtStation))
            {
                Assert.That(Time.time, Is.LessThan(end), "still on their way: " + string.Join(", ", men.Where(m => !m.AtStation).Select(m => m.transform.position)));
                yield return null;
            }
        }

        /// <summary>Only three at a time used to strike; the rest stood by, even where those three could not get at him.</summary>
        [UnityTest]
        public IEnumerator WhoeverCanReachAnEnemy_Strikes_HoweverManyTheyAre()
        {
            (Squad squad, MeleeCombatant enemy) = Facing(6, new Vector3(0f, 0f, 5f), "W_ArmingSword");
            enemy.GetComponent<DuelistBrain>().enabled = false;
            var struck = new HashSet<DuelistBrain>();
            float end = Time.time + 12f;
            while (struck.Count < 5 && Time.time < end)
            {
                struck.UnionWith(squad.Members.Where(m => m.GetComponent<MeleeCombatant>().IsAttacking));
                yield return null;
            }

            Assert.That(struck.Count, Is.GreaterThanOrEqualTo(5));
        }

        /// <summary>A house stands between them, so that they have to find each other round its corners first. Nobody falls, so that it does not end before the time is up.</summary>
        [UnityTest]
        public IEnumerator WithAnEnemyRoundTheCorner_NobodyStandsIdle()
        {
            const int each = 8;
            const float idleAtMost = 3f;
            _world.Box("House", new Vector3(0f, 2f, 9f), new Vector3(16f, 4f, 5f));
            var men = new List<MeleeCombatant>();
            for (int i = 0; i < each * 2; i++)
            {
                bool first = i < each;
                men.Add(Fighter(first ? Sides.First : Sides.Second, new Vector3(i % each * 1.7f - 6f, 0f, first ? 0f : 18f), first ? 0f : 180f));
                men[i].Health.SetMax(100000f);
            }

            NavGround.Build(new Bounds(Vector3.zero, new Vector3(120f, 20f, 80f)));
            _host = new GameObject("Host");
            var host = _host.AddComponent<Host>();
            host.Enlist(Sides.First, men.Take(each).ToList());
            host.Enlist(Sides.Second, men.Skip(each).ToList());
            foreach (MeleeCombatant man in men)
            {
                var brain = man.GetComponent<DuelistBrain>();
                brain.Seed = men.IndexOf(man) + 1;
                brain.enabled = true;
            }

            yield return null;
            var since = men.ToDictionary(m => m, m => (at: m.transform.position, from: Time.time));
            var fought = new HashSet<MeleeCombatant>();
            for (float end = Time.time + 10f; Time.time < end;)
            {
                foreach (MeleeCombatant man in men)
                {
                    Vector3 at = man.transform.position;
                    bool fights = man.GetComponent<DuelistBrain>().Opponent != null;
                    if (fights)
                    {
                        fought.Add(man);
                    }

                    if (fights || man.GetComponent<HitReactions>().IsDown || (since[man].at - at).sqrMagnitude > 0.25f)
                    {
                        since[man] = (at, Time.time);
                    }

                    Assert.That(Time.time - since[man].from, Is.LessThan(idleAtMost), $"man {men.IndexOf(man)} stands about at {at}");
                }

                yield return null;
            }

            Assert.That(fought.Count, Is.EqualTo(men.Count), "somebody never found an enemy");
        }

        /// <summary>He was pushed up on a table in a room: his way leads over the floor of it, not down from the roof over his head.</summary>
        [Test]
        public void FromATableTop_TheWayLeadsAcrossTheRoom_NotFromTheRoof()
        {
            const float table = 0.8f, roof = 4.6f;
            var goal = new Vector3(0f, 0f, 8f);
            _world.Box("Table", new Vector3(0f, table * 0.5f, 0f), new Vector3(1.6f, table, 1f));
            _world.Box("Roof", new Vector3(0f, roof - 0.1f, 0f), new Vector3(20f, 0.2f, 20f));
            NavGround ground = NavGround.Build(new Bounds(Vector3.zero, new Vector3(30f, 20f, 30f)));

            var from = new Vector3(0f, table, 0f);
            var way = new List<Vector3>();
            Assert.That(ground.TryFindWay(from, goal, false, way), Is.True, "no way at all");
            Assert.That(way.Select(corner => corner.y), Is.All.LessThan(table), "it leads over the roof");
            Assert.That(Vector3.Distance(way[^1], goal), Is.LessThan(0.5f), "it does not get there");
        }

        /// <summary>He stands right over their heads: they go up to him where there are stairs, and otherwise leave him alone.</summary>
        [UnityTest]
        public IEnumerator AnEnemyUpOnAWall_IsGoneForByTheStairs_AndNotStruckAtFromBelow([Values] bool stairs)
        {
            const float top = 4.2f;
            _world.Box("Wall", new Vector3(0f, top * 0.5f, 3f), new Vector3(16f, top, 3f));
            if (stairs)
            {
                GameObject ramp = _world.Box("Stairs", new Vector3(12f, top * 0.5f - 0.15f, 3f), new Vector3(9.4f, 0.3f, 2.4f));
                ramp.transform.rotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(top, 8f) * Mathf.Rad2Deg);
            }

            (Squad squad, MeleeCombatant enemy) = Facing(4, new Vector3(0f, top + 0.05f, 2.2f), "W_ArmingSword");
            float end = Time.time + (stairs ? 15f : 4f);
            while (Time.time < end && !Hurt(enemy))
            {
                Assert.That(squad.Members.Where(m => m.transform.position.y < top - 2.5f).Select(m => m.GetComponent<MeleeCombatant>().CurrentPhase),
                    Has.None.EqualTo(MeleeCombatant.Phase.Windup), "he strikes at the wall");
                yield return null;
            }

            Assert.That(Hurt(enemy), Is.EqualTo(stairs));
        }

        /// <summary>All of them press to the same place, striking as they go: the arm of one is always in another.</summary>
        [UnityTest]
        public IEnumerator ACrowdPressedTogether_StaysOnTheGround()
        {
            const int count = 24;
            var men = new List<MeleeCombatant>();
            for (int i = 0; i < count; i++)
            {
                float angle = i * 360f / count * 2f;
                Vector3 at = Quaternion.Euler(0f, angle, 0f) * Vector3.back * (i < count / 2 ? 2f : 3f);
                men.Add(_world.Fighter(at, angle, look: i % 10));
            }

            yield return null;
            int blows = 0;
            float end = Time.time + 4f;
            while (Time.time < end)
            {
                foreach (MeleeCombatant man in men)
                {
                    Vector3 way = man.transform.InverseTransformDirection(-man.transform.position);
                    man.GetComponent<FirstPersonMotor>().SetMoveInput(new Vector2(way.x, way.z).normalized, false);
                    blows += !man.IsAttacking && man.TryStartThrust() ? 1 : 0;
                }

                yield return null;
                foreach (MeleeCombatant man in men)
                {
                    Assert.That(man.transform.position.y, Is.GreaterThan(-0.1f), $"man {men.IndexOf(man)} was put down through the ground");
                }
            }

            Assert.That(blows, Is.GreaterThan(count), "they did not strike");
        }

        [UnityTest]
        public IEnumerator WhoComesDownOnSomeonesHead_SlidesToTheGround()
        {
            MeleeCombatant under = _world.Fighter(Vector3.zero, 0f);
            MeleeCombatant over = _world.Fighter(new Vector3(0.05f, 2.2f, 0f), 0f);
            float end = Time.time + 2f;
            yield return null;
            while (over.transform.position.y > 0.1f)
            {
                Assert.That(Time.time, Is.LessThan(end), $"he still stands {over.transform.position.y:0.0} m up");
                yield return null;
            }

            Assert.That(under.transform.position.y, Is.LessThan(0.1f));
        }
    }
}
