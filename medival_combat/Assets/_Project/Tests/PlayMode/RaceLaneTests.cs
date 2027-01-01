using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Jobs;
using NUnit.Framework;
using UnityEngine;

namespace MedievalCombat.Tests
{
    /// <summary>The road a race keeps to itself: where the soldiers stand, and what is closed to everybody else.</summary>
    public class RaceLaneTests
    {
        /// <summary>The gate of the town in these tests, and half the breadth of the street and of the gate (m).</summary>
        private static readonly Vector2 Gate = new Vector2(0f, 60f);
        private const float HalfStreet = 5f, HalfGate = 1.7f;

        /// <summary>Level in the town, and uphill from the gate on.</summary>
        private static float Ground(Vector3 at) => Mathf.Max(0f, at.z - Gate.y) * 0.3f;

        /// <summary>A street to the north with houses on both sides, and a narrow gate at its end. Up in the air there is nothing to stand on.</summary>
        private static float Clear(Vector3 from, Vector3 way, float far)
        {
            if (Mathf.Abs(from.y - Ground(from)) > 0.5f)
            {
                return 0f;
            }

            float half = from.z > 58f && from.z < 62f ? HalfGate : from.z < 62f ? HalfStreet : 100f;
            return way.x > 0.01f ? Mathf.Min(far, (half - from.x) / way.x) : way.x < -0.01f ? Mathf.Min(far, (-half - from.x) / way.x) : far;
        }

        [Test]
        public void SoldiersStandOnBothSides_AsFarAsOutsideTheGate_AndNobodyInTheMiddleOrInTheGate()
        {
            var lane = new RaceLane(Clear, Ground);
            Assert.That(lane.CloseThrough(new[] { new Vector3(1f, 0f, 0f), new Vector3(0f, 18f, 120f) }, new[] { Gate }), Is.True);
            lane.LineUp();

            foreach (float side in new[] { -1f, 1f })
            {
                List<float> line = lane.Line.Where(one => one.At.x * side > 0f).Select(one => one.At.z).OrderBy(z => z).ToList();
                Assert.That(line.Count, Is.GreaterThan(15), $"side {side}");
                Assert.That(line[line.Count - 1], Is.InRange(68f, 80f), "a little way outside, uphill too, and not all across the country");
                Assert.That(lane.Line.Where(one => one.At.x * side > 0f).All(one => one.Facing.x * side < 0f), Is.True, "they look across the road");
            }

            Assert.That(lane.Line.Any(one => Mathf.Abs(one.At.z - Gate.y) < 2f), Is.False, "whoever stood in the gate would bar it");
            Assert.That(lane.Line.Min(one => Mathf.Abs(one.At.x)), Is.GreaterThan(2f), "there is room for the race between them");
            Assert.That(lane.IsClosed(new Vector3(0.5f, 0f, 30f)) && lane.IsClosed(new Vector3(-2f, 0f, 30f)) && lane.IsClosed(new Vector3(0f, 12f, 100f)), Is.True);
            Assert.That(lane.IsClosed(new Vector3(0f, 6f, 60f)), Is.False, "up on the gate one may stand");
            Assert.That(lane.Line.Concat(lane.Watchers).Any(one => lane.IsClosed(one.At)), Is.False);
        }

        [Test]
        public void HeStepsBackFromWhoeverIsOnTheRoad_AndStaysForWhoeverIsBehindHim()
        {
            Vector3 home = new Vector3(3f, 0f, 10f), across = Vector3.left;
            Assert.That(RaceLane.StepBack(home, across, new Vector3(2.5f, 0f, 10f), 0.9f).x, Is.EqualTo(3.4f).Within(0.001f));
            Assert.That(RaceLane.StepBack(home, across, new Vector3(3.5f, 0f, 10f), 0.9f), Is.EqualTo(home));
            Assert.That(RaceLane.StepBack(home, across, new Vector3(1f, 0f, 10f), 0.9f), Is.EqualTo(home));
        }

        /// <summary>Near the square the way out and the way home run into each other.</summary>
        [Test]
        public void WhereTheWayOutAndTheWayHomeMeet_NobodyWhoLinesTheOneStandsOnTheOther()
        {
            var lane = new RaceLane((_, _, far) => far, _ => 0f);
            Vector3[] home = { Vector3.zero, new Vector3(25f, 0f, 60f) };
            Assert.That(lane.CloseThrough(new[] { Vector3.zero, new Vector3(0f, 0f, 60f) }, new[] { Gate }), Is.True);
            Assert.That(lane.CloseThrough(home, new[] { new Vector2(25f, 60f) }), Is.True);
            lane.LineUp();

            float OffTheWayHome(Vector3 at) => Vector3.Cross(at, home[1].normalized).magnitude;
            Assert.That(lane.Line.Count(one => one.At.x < -2f), Is.GreaterThan(10));
            Assert.That(lane.Line.Min(one => Mathf.Min(Mathf.Abs(one.At.x), OffTheWayHome(one.At))), Is.GreaterThan(2f));
        }
    }
}
