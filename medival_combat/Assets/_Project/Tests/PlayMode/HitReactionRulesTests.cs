using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;

namespace MedievalCombat.Tests
{
    /// <summary>Pure rules: which reaction a blow earns, and which way it pushes.</summary>
    public class HitReactionRulesTests
    {
        [TestCase(10f, false, false, HitReactionTier.Flinch)]
        [TestCase(30f, false, false, HitReactionTier.Stagger)]
        [TestCase(50f, false, false, HitReactionTier.Knockdown)]
        [TestCase(30f, false, true, HitReactionTier.Knockdown)]
        [TestCase(10f, false, true, HitReactionTier.Flinch)]
        [TestCase(5f, true, false, HitReactionTier.Death)]
        public void Classify_PicksTheTier(float damage, bool lethal, bool staggered, HitReactionTier expected)
        {
            Assert.That(HitReactionRules.Classify(damage, lethal, staggered, 20f, 45f), Is.EqualTo(expected));
        }

        [TestCase(0f, 0f, -1f, StaggerDirection.Back)]
        [TestCase(0f, 1f, 0f, StaggerDirection.Right)]
        [TestCase(0f, 1f, 1f, StaggerDirection.ForwardRight)]
        [TestCase(0f, -1f, -1f, StaggerDirection.BackLeft)]
        [TestCase(90f, -1f, 0f, StaggerDirection.Back)] // facing +X, pushed towards -X
        [TestCase(90f, 0f, -1f, StaggerDirection.Right)]
        public void ToStagger_UsesTheVictimsOwnFacing(float yaw, float x, float z, StaggerDirection expected)
        {
            Assert.That(HitReactionRules.ToStagger(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f)), Is.EqualTo(expected));
        }

        [Test]
        public void PushDirection_FollowsTheBlade_AndNeverPullsTowardsTheAttacker()
        {
            // Attacker in front (+Z of the victim at the origin), cutting right to left (-X).
            Vector3 push = HitReactionRules.PushDirection(Vector3.left, new Vector3(0f, 0f, 1f), Vector3.zero, Vector3.forward);
            Assert.That(push.x, Is.LessThan(-0.3f), "along the cut");
            Assert.That(push.z, Is.LessThan(-0.3f), "away from the attacker");
            Assert.That(push.y, Is.EqualTo(0f));

            // A cut that travels straight at the attacker still pushes away from them.
            Vector3 back = HitReactionRules.PushDirection(Vector3.forward, new Vector3(0f, 0f, 1f), Vector3.zero, Vector3.forward);
            Assert.That(back.z, Is.LessThanOrEqualTo(0f));
        }
    }
}
