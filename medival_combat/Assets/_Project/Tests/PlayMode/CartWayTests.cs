using MedievalCombat.Jobs;
using NUnit.Framework;
using UnityEngine;

namespace MedievalCombat.Tests
{
    /// <summary>The line a cart follows.</summary>
    public class CartWayTests
    {
        private static readonly Vector3[] Corner = { Vector3.zero, new Vector3(0f, 0f, 40f), new Vector3(40f, 0f, 40f) };

        [Test]
        public void ItGoesRoundACornerInABend_FromOneEndToTheOther()
        {
            var way = new CartWay(Corner);
            Assert.That(way.Length, Is.EqualTo(80f).Within(3f));
            Assert.That(Vector3.Distance(way.At(0f), Corner[0]), Is.LessThan(0.01f));
            Assert.That(Vector3.Distance(way.At(way.Length), Corner[2]), Is.LessThan(0.01f));
            for (float far = 0f; far < way.Length - 1f; far += 1f)
            {
                Assert.That(Vector3.Distance(way.At(far), way.At(far + 1f)), Is.EqualTo(1f).Within(0.2f), $"it goes on evenly at {far} m");
                Assert.That(Vector3.Angle(way.Ahead(far), way.Ahead(far + 1f)), Is.LessThan(50f), $"it does not turn on the spot at {far} m");
            }
        }

        [Test]
        public void BeforeItsBeginning_ItIsAStraightLine() // the last wagons of a train start there
            => Assert.That(Vector3.Distance(new CartWay(Corner).At(-5f), new Vector3(0f, 0f, -5f)), Is.LessThan(0.01f));

        [Test]
        public void OverAHillBetweenTwoCorners_ItLiesOnTheGround_AndNotOnTheGateAboveIt()
        {
            static float Hill(Vector3 at) => 6f * Mathf.Sin(at.z / 60f * Mathf.PI);
            static float Nearest(Vector3 at) // over the top of the hill there is a floor as well, 4 m up
                => at.z > 25f && at.z < 35f && Mathf.Abs(at.y - Hill(at) - 4f) < Mathf.Abs(at.y - Hill(at)) ? Hill(at) + 4f : Hill(at);
            var way = new CartWay(new[] { Vector3.zero, new Vector3(0f, 0f, 60f) }, (_, _, most) => most, Nearest);
            for (float far = 0f; far <= way.Length; far += 1f)
            {
                Assert.That(way.At(far).y, Is.EqualTo(Hill(way.At(far))).Within(0.1f), $"at {far} m");
            }
        }

        [Test]
        public void APostBetweenTwoPlaces_IsGivenRoom()
        {
            // At (0.9, 31): right beside the line, and level with none of the places along it.
            static float Clear(Vector3 from, Vector3 way, float most) => Mathf.Abs(from.z - 31f) < 0.6f && way.x > 0.5f && from.x < 0.9f ? Mathf.Min(most, 0.9f - from.x) : most;
            var way = new CartWay(new[] { Vector3.zero, new Vector3(0f, 0f, 60f) }, Clear);
            Assert.That(way.At(way.Length * 31f / 60f).x, Is.LessThan(-0.6f));
        }

        [Test]
        public void WhereAWallIsNear_ItKeepsToTheMiddle()
        {
            // A lane from -1 to 3 in X: the line that has been found runs close to its left wall.
            static float Clear(Vector3 from, Vector3 way, float most) => Mathf.Min(most, way.x > 0.5f ? 3f - from.x : way.x < -0.5f ? from.x + 1f : most);
            var way = new CartWay(new[] { Vector3.zero, new Vector3(0f, 0f, 60f) }, Clear);
            Assert.That(way.At(way.Length * 0.5f).x, Is.EqualTo(1f).Within(0.1f));
        }
    }
}
