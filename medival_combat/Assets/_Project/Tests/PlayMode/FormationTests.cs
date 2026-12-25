using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>What a squad gains by closing up, and what breaks it open again.</summary>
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

        /// <summary>Ten with every shield there is, looking along +z, closed up and in their places.</summary>
        private IEnumerator Close(List<MeleeCombatant> men)
        {
            for (int i = 0; i < 10; i++)
            {
                men.Add(_world.Fighter(new Vector3(i % 5 - 2f, 0f, -i / 5), 0f, i % 2 == 0 ? "W_Spear_OneHand" : "W_ArmingSword", shield: 1 + i % _world.Weapons.Shields.Count, look: i));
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

        private static void Fell(MeleeCombatant man) =>
            man.Health.ApplyHit(new HitInfo(BodyZone.Torso, 10000f, true, man.transform.position + Vector3.up, Vector3.back, 5f, null, null));
    }
}
