using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Invasions;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>What a sellsword is paid for, and that jobs and shops name only what there is.</summary>
    public class JobTests
    {
        private MountTestWorld _world;
        private GameObject _tally;
        private GameObject _guide;

        [TearDown]
        public void TearDown()
        {
            NavGround.Clear();
            if (_guide != null)
            {
                Object.Destroy(_guide);
            }

            if (_tally != null)
            {
                Object.Destroy(_tally);
            }

            _world?.Clear();
            _world = null;
        }

        /// <summary>A name that is not there would only show as a bare rack, or as another man to fight.</summary>
        [Test]
        public void EverythingNamedInTheBooks_IsInTheCatalogs()
        {
            var missing = new List<string>();
            void Check(Goods kind, string id)
            {
                if (!string.IsNullOrEmpty(id) && (kind is Goods.Shield or Goods.Mount ? Outfit.Number(kind, id) < 1 : Outfit.Number(kind, id) < 0))
                {
                    missing.Add($"{kind} {id}");
                }
            }

            void CheckMan(Foe man)
            {
                Check(Goods.Soldier, man.Look);
                Check(Goods.Weapon, man.Weapon);
                Check(Goods.Shield, man.Shield);
                Check(Goods.Mount, man.Mount);
            }

            foreach (Shop shop in TownBook.Shops)
            {
                Check(Goods.Soldier, shop.Keeper);
                foreach (string id in shop.Ids)
                {
                    Check(shop.KindOf(id), id);
                }
            }

            foreach (Giver.Person person in TownBook.People)
            {
                CheckMan(person.Body);
            }

            foreach (Foe man in Germans.Each().Concat(Romans.Each()).Concat(Bouts.Each()).Concat(RaceRun.Each()).Concat(Cavalry.Each()).Concat(EscortRun.Each()).Concat(BowDuelRun.Each()).Concat(ButtsRun.Each()).Concat(Company.Kinds.Select(kind => kind.Body)))
            {
                CheckMan(man);
            }

            missing.AddRange(Germans.Clothes.Concat(Germans.Paints).Append(GermanDress.BareShield).Where(picture => Resources.Load<Texture2D>("Germans/" + picture) == null));

            foreach (Job job in JobBook.All)
            {
                foreach (Foe foe in (job.Rounds ?? new Foe[0]).Concat(job.Party ?? new Foe[0]).Append(job.Foe).Where(foe => foe != null))
                {
                    CheckMan(foe);
                }

                if (TownBook.People.All(person => person.Id != job.Giver))
                {
                    missing.Add("who gives " + job.Id);
                }
            }

            Assert.That(missing, Is.Empty);
        }

        /// <summary>The watch goes straight on and does not look: a stand on its round stops it for good.</summary>
        [Test]
        public void AStand_IsPutBesideTheRoundOfTheWatch_NotOnIt()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                floor.transform.position = new Vector3(0f, -0.5f, 0f);
                floor.transform.localScale = new Vector3(40f, 1f, 40f);
                var rounds = new Rounds();
                rounds.Add(new[] { new Vector3(-15f, 0f, -1f), new Vector3(15f, 0f, 1f) }, false, false);
                var half = new Vector3(2f, 0.8f, 0.5f);
                Assert.That(rounds.Cross(Vector3.zero, Quaternion.identity, half), Is.True, "where it was wanted they walk");
                Assert.That(FreeSpot.Find(Vector3.zero, Quaternion.identity, half, out Vector3 at, rounds), Is.True);
                Assert.That(rounds.Cross(at, Quaternion.identity, half), Is.False);
                Assert.That(at.magnitude, Is.LessThan(4f), "as near as it can be");
            }
            finally
            {
                Object.DestroyImmediate(floor);
            }
        }

        [UnityTest]
        public IEnumerator AHiredMan_StaysUntilHeFalls_AndCostsLessOnceOneLikeHimWasBeaten()
        {
            _world = new MountTestWorld();
            MeleeCombatant lives = _world.Fighter(Vector3.zero, 0f), falls = _world.Fighter(new Vector3(6f, 0f, 0f), 0f);
            yield return null;
            PlayerCareer career = PlayerCareer.Current;
            foreach (HiredMan man in career.Hired.ToArray())
            {
                career.Part(man);
            }

            Company.Kind kind = Company.Kinds[0];
            int fee = Company.Fee(kind, career);
            career.Earn(2 * fee);
            int before = career.Money;
            Assert.That(career.TryHire(kind.Id, "A", fee) && career.TryHire(kind.Id, "B", fee), Is.True);
            Assert.That(career.Money, Is.EqualTo(before - 2 * fee));
            Company.Came(career.Hired[0], lives);
            Company.Came(career.Hired[1], falls);
            falls.Health.ApplyHit(Blow(lives, float.PositiveInfinity, true));
            Assert.That(Company.CountTheFallen(), Does.Contain("B"));
            Assert.That(career.Hired.Select(man => man.name), Is.EqualTo(new[] { "A" }));
            career.Beat(new[] { kind.Body.Look });
            Assert.That(Company.Fee(kind, career), Is.LessThan(fee));
        }

        /// <summary>A blow that kills has no end of damage in it; only what the enemy had left is paid. His horse counts, but not as a kill.</summary>
        [UnityTest]
        public IEnumerator ADeadlyBlow_PaysForWhatTheEnemyHadLeft_AndSoDoesHisHorse_ButTheMissionOnlyWhenDone()
        {
            _world = new MountTestWorld();
            MeleeCombatant player = _world.Fighter(Vector3.zero, 0f), enemy = _world.Fighter(new Vector3(0f, 0f, 6f), 180f, mount: 1), other = _world.Fighter(new Vector3(6f, 0f, 0f), 180f);
            _tally = new GameObject("Tally");
            var score = new Score();
            _tally.AddComponent<Tally>().Keep(score, player, man => man == enemy);
            yield return null;

            Health horse = enemy.Ride.Health, man = enemy.Health;
            float before = horse.Current;
            horse.ApplyHit(Blow(player, 20f, false));
            other.Health.ApplyHit(Blow(player, 30f, false));
            Assert.That(score.Damage, Is.EqualTo(before - horse.Current).Within(0.01f), "the horse of an enemy, and no stranger");
            float left = man.Current;
            man.ApplyHit(Blow(player, float.PositiveInfinity, true));
            Assert.That(score.Damage, Is.EqualTo(before - horse.Current + left).Within(0.01f));
            Assert.That(score.Kills, Is.EqualTo(1));
            Assert.That(score.Practice[(int)Skill.OneHanded], Is.EqualTo(score.Damage).Within(0.01f), "what he did with the sword he has learnt with it");

            Job job = JobBook.All[0];
            Payslip done = Payslip.For(job, score, true, true), failed = Payslip.For(job, score, false, false);
            Assert.That(failed.Total, Is.EqualTo(done.Damage + done.Kills).And.GreaterThan(0), "who fails is paid for his blows");
            Assert.That(done.Total - failed.Total, Is.EqualTo(job.Completion + job.Survival));
            score.Senators = 45;
            Assert.That(Payslip.For(job, score, false, false).Total - failed.Total, Is.EqualTo(score.Senators * Payslip.PerSenator), "coins a minute for every senator alive");
        }

        /// <summary>Those who went with him are paid for when the job is done, and he has not only looked on; a stranger's blows are nobody's.</summary>
        [UnityTest]
        public IEnumerator WhatHisMatesDo_AndHowManyComeBack_IsPaidForOnTop_ButOnlyWhenDone()
        {
            _world = new MountTestWorld();
            MeleeCombatant player = _world.Fighter(Vector3.zero, 0f), enemy = _world.Fighter(new Vector3(0f, 0f, 6f), 180f), mate = _world.Fighter(new Vector3(3f, 0f, 0f), 0f),
                other = _world.Fighter(new Vector3(6f, 0f, 0f), 0f), stranger = _world.Fighter(new Vector3(9f, 0f, 0f), 0f);
            _tally = new GameObject("Tally");
            var score = new Score();
            _tally.AddComponent<Tally>().Keep(score, player, man => man == enemy).With(() => new[] { player, mate, other });
            yield return null;
            yield return null;
            Assert.That(score.Mates, Is.EquivalentTo(new[] { mate, other }), "he is not his own mate");

            Health man = enemy.Health;
            float all = man.Current;
            man.ApplyHit(Blow(stranger, 5f, false));
            float left = man.Current;
            man.ApplyHit(Blow(mate, float.PositiveInfinity, true));
            Assert.That(left, Is.LessThan(all));
            Assert.That((score.MatesKills, score.Kills, score.Damage), Is.EqualTo((1, 0, 0f)), "none of it is his");
            Assert.That(score.MatesDamage, Is.EqualTo(left).Within(0.01f), "and the stranger's is not theirs");

            Job job = JobBook.Find("field_battle");
            Assert.That(Payslip.For(job, score, true, true).Total, Is.EqualTo(job.Completion), "he has only looked on");
            score.Damage = 10f;
            other.Health.ApplyHit(Blow(enemy, float.PositiveInfinity, true));
            Payslip done = Payslip.For(job, score, true, true), failed = Payslip.For(job, score, false, true);
            Assert.That(done.MatesAlive, Is.EqualTo(job.Completion / 4), "half of them, half of the half");
            Assert.That(failed.MatesAlive + failed.MatesKills + failed.MatesDamage, Is.Zero);
            Assert.That(Payslip.ForMates(180, 14, 10, 10, 1000f), Is.EqualTo((64, 30, 20)));
            (int _, int kills, int damage) = Payslip.ForMates(180, 14, 10, 50, 5000f);
            Assert.That(kills + damage, Is.EqualTo(180), "never more than the job itself");
        }

        /// <summary>A stake is no way to lose what one has not got, and who has beaten a man once earns less with him.</summary>
        [Test]
        public void BoxingForMoney_OnlyPaysWhoWins_AndNobodyIsPaidForWoundsAmongFriends()
        {
            Job job = Bouts.Brawl("MedievalTown", Bouts.Boxers[3], 60, false), again = Bouts.Brawl("MedievalTown", Bouts.Boxers[3], 60, true);
            var score = new Score { Damage = 500f, Kills = 3 };
            Assert.That(Payslip.For(job, score, false, false).Total, Is.Zero, "his stake is gone");
            Assert.That(Payslip.For(job, score, true, true).Total, Is.EqualTo(60 + Bouts.Winnings(60, Bouts.Boxers[3].Odds, false)));
            Assert.That(again.Completion, Is.LessThan(job.Completion).And.GreaterThan(60));
            Job spar = Bouts.Spar(DuelField.Grassland, 3, null, null, new[] { "Soldier_Bandit" }, new Foe("Soldier_RomanInfantry", "W_Gladius"), new System.Random(1));
            Assert.That((spar.Bout.Mates.Length, spar.Bout.Rivals.Length, spar.Bout.Rivals[0].Look), Is.EqualTo((2, 3, "Soldier_RomanInfantry")));
        }

        /// <summary>Straight through the wall is what he would have tried himself.</summary>
        [UnityTest]
        public IEnumerator TheFootprints_LeadRoundAWall_ToWhomHeAskedFor()
        {
            _world = new MountTestWorld();
            MeleeCombatant player = _world.Fighter(Vector3.zero, 0f);
            Bounds wall = _world.Box("Wall", new Vector3(0f, 1.5f, 6f), new Vector3(12f, 3f, 0.6f)).GetComponent<Collider>().bounds;
            var goal = new Vector3(0f, 0f, 14f);
            NavGround.Build(new Bounds(Vector3.zero, new Vector3(60f, 20f, 60f)));
            _guide = new GameObject("Guide");
            var guide = _guide.AddComponent<Wayfinder>();
            guide.Begin(() => player);
            guide.Lead(new Wayfinder.Goal { What = "", Name = "", At = () => goal });
            for (float end = Time.time + 2f; guide.Steps.Count == 0;)
            {
                Assert.That(Time.time, Is.LessThan(end), "no footprints");
                yield return null;
            }

            Assert.That(guide.Steps.Any(step => wall.Contains(step + Vector3.up)), Is.False, "none in the wall");
            Assert.That(guide.Steps.Any(step => Mathf.Abs(step.x) > 6f), Is.True, "they go round its end");
            Assert.That(Vector3.Distance(guide.Steps[guide.Steps.Count - 1], goal), Is.LessThan(1.5f));
        }

        /// <summary>The land round both towns is hills: the camp has to be level, and one has to get there on foot.</summary>
        [Test]
        public void TheBanditsCamps_LieFarFromTheTowns_OnLevelGround_WithWaysToWalkThere()
        {
            foreach (bool viking in new[] { false, true })
            {
                CampSite camp = viking ? CampSite.Viking : CampSite.Medieval;
                float High(Vector2 p) => viking ? TownLayout.Height(p.x, p.y) : MedievalTownLayout.TerrainHeight(p.x, p.y);
                float Room(Vector2 p) => viking ? TownLayout.Walkable(p.x, p.y) : MedievalTownLayout.Walkable(p.x, p.y);
                float nearest = viking ? TownLayout.Gates.Min(gate => Vector2.Distance(gate, camp.Centre))
                    : MedievalTownLayout.Gates.Min(gate => camp.Distance(MedievalTownLayout.PalisadePoint(gate.AngleDeg * Mathf.Deg2Rad).x, MedievalTownLayout.PalisadePoint(gate.AngleDeg * Mathf.Deg2Rad).z));
                Assert.That(nearest, Is.GreaterThan(150f), "far from every gate");
                foreach ((Vector2 at, Vector2 _) in CampSite.Posts)
                {
                    Vector2 p = camp.World(at);
                    Assert.That(High(p), Is.EqualTo(camp.Level).Within(0.1f), $"level at {at}, viking {viking}");
                    Assert.That(Room(p), Is.GreaterThan(2f), $"within the walls of the world at {at}, viking {viking}");
                }

                foreach (Vector2[] way in camp.Ways)
                {
                    for (int i = 1; i < way.Length; i++)
                    {
                        for (float t = 0f; t < 1f; t += 0.05f)
                        {
                            Vector2 a = Vector2.Lerp(way[i - 1], way[i], t), b = Vector2.Lerp(way[i - 1], way[i], t + 0.05f);
                            Assert.That(Mathf.Abs(High(a) - High(b)), Is.LessThan(0.6f * Vector2.Distance(a, b)), $"too steep at {a}, viking {viking}");
                            Assert.That(Room(a), Is.GreaterThan(2f), $"no way at {a}, viking {viking}");
                        }
                    }
                }
            }
        }

        private static HitInfo Blow(MeleeCombatant by, float damage, bool lethal) =>
            new HitInfo(BodyZone.Torso, damage, lethal, Vector3.up, Vector3.forward, 5f, by.gameObject, by.Weapon, AttackKind.Swing);
    }
}
