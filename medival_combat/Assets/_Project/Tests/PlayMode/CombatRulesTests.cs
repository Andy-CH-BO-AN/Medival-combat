using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;

namespace MedievalCombat.Tests
{
    /// <summary>Pure rules: direction snapping, swing geometry and damage per zone.</summary>
    public class CombatRulesTests
    {
        [TestCase(0f, 1f, SwingDirection.Up)]
        [TestCase(1f, 1f, SwingDirection.UpRight)]
        [TestCase(1f, 0f, SwingDirection.Right)]
        [TestCase(1f, -1f, SwingDirection.DownRight)]
        [TestCase(0f, -1f, SwingDirection.Down)]
        [TestCase(-1f, -1f, SwingDirection.DownLeft)]
        [TestCase(-1f, 0f, SwingDirection.Left)]
        [TestCase(-1f, 1f, SwingDirection.UpLeft)]
        [TestCase(-10f, 3f, SwingDirection.Left)]   // 17° off horizontal still snaps to Left
        [TestCase(3f, -10f, SwingDirection.Down)]
        public void ScreenDelta_SnapsToNearestOfEightDirections(float x, float y, SwingDirection expected)
        {
            Assert.That(SwingDirections.TryFromScreenDelta(new Vector2(x, y) * 20f, 5f, out SwingDirection direction), Is.True);
            Assert.That(direction, Is.EqualTo(expected));
        }

        [Test]
        public void TinyScreenDelta_PicksNoDirection()
        {
            Assert.That(SwingDirections.TryFromScreenDelta(new Vector2(2f, 1f), 5f, out _), Is.False);
            Assert.That(SwingDirections.TryFromScreenDelta(Vector2.zero, 0f, out _), Is.False);
        }

        [Test]
        public void EveryDirection_RoundTripsThroughItsVector()
        {
            for (int i = 0; i < SwingDirections.Count; i++)
            {
                var direction = (SwingDirection)i;
                SwingDirections.TryFromScreenDelta(direction.ToVector(), 0.5f, out SwingDirection back);
                Assert.That(back, Is.EqualTo(direction));
            }
        }

        [TestCase(SwingDirection.Down)]
        [TestCase(SwingDirection.Left)]
        [TestCase(SwingDirection.UpRight)]
        public void Swing_PointsAheadAtZeroAndEdgeMovesInTheChosenDirection(SwingDirection direction)
        {
            Vector2 travel = direction.ToVector();
            Assert.That(Vector3.Distance(SwingMath.BladeDirection(travel, 0f), Vector3.forward), Is.LessThan(1e-4f));

            Vector3 edge = SwingMath.EdgeDirection(travel, 0f);
            Assert.That(Vector2.Distance(new Vector2(edge.x, edge.y), travel), Is.LessThan(1e-4f));

            // Wound back is behind the travel direction, the follow-through is past it.
            Vector3 woundBack = SwingMath.BladeDirection(travel, -60f);
            Vector3 followThrough = SwingMath.BladeDirection(travel, 60f);
            Assert.That(Vector2.Dot(new Vector2(woundBack.x, woundBack.y), travel), Is.LessThan(-0.5f));
            Assert.That(Vector2.Dot(new Vector2(followThrough.x, followThrough.y), travel), Is.GreaterThan(0.5f));
        }

        [Test]
        public void HeadHit_IsAlwaysLethal()
        {
            Assert.That(DamageRules.IsLethal(BodyZone.Head), Is.True);
            Assert.That(DamageRules.Damage(BodyZone.Head, 1f, 0.1f), Is.EqualTo(float.PositiveInfinity));
            Assert.That(DamageRules.IsLethal(BodyZone.Torso), Is.False);
        }

        [Test]
        public void Torso_HurtsMoreThanLegs_LegsMoreThanArms()
        {
            float torso = DamageRules.Damage(BodyZone.Torso, 40f, 1f);
            float leg = DamageRules.Damage(BodyZone.Leg, 40f, 1f);
            float arm = DamageRules.Damage(BodyZone.Arm, 40f, 1f);
            Assert.That(torso, Is.EqualTo(40f));
            Assert.That(leg, Is.LessThan(torso));
            Assert.That(arm, Is.LessThan(leg));
        }

        [Test]
        public void Health_HeadHitKillsFromFull_TorsoHitOnlyHurts()
        {
            var go = new GameObject("health");
            try
            {
                var health = go.AddComponent<Health>();
                int deaths = 0;
                health.Died += (_, _) => deaths++;

                health.ApplyHit(new HitInfo(BodyZone.Torso, 30f, false, Vector3.zero, Vector3.left, 10f, null, null));
                Assert.That(health.Current, Is.EqualTo(health.Max - 30f));
                Assert.That(health.IsDead, Is.False);

                health.ApplyHit(new HitInfo(BodyZone.Head, float.PositiveInfinity, true, Vector3.zero, Vector3.left, 1f, null, null));
                Assert.That(health.IsDead, Is.True);
                Assert.That(deaths, Is.EqualTo(1));

                health.ApplyHit(new HitInfo(BodyZone.Torso, 30f, false, Vector3.zero, Vector3.left, 10f, null, null));
                Assert.That(deaths, Is.EqualTo(1), "a dead target is not hit again");

                health.Revive();
                Assert.That(health.Current, Is.EqualTo(health.Max));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
