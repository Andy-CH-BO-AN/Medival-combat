using MedievalCombat.Lobby;
using NUnit.Framework;
using UnityEngine;

namespace MedievalCombat.Tests
{
    /// <summary>Which of the things in front of you is looked at (<see cref="Gaze"/>).</summary>
    public class GazeTests
    {
        private static readonly Vector3 Eye = new Vector3(0f, 1.66f, 0f);

        private static Gaze.Target At(float x, float z, float size = 0.2f, float reach = 4f) =>
            new Gaze.Target(new Vector3(x, Eye.y, z), size, reach);

        private static int Pick(int current, params Gaze.Target[] targets) => Gaze.Pick(Eye, Vector3.forward, targets, current);

        [Test]
        public void Nothing_WhenAllAreAsideTooFarOrBehind()
        {
            Assert.That(Pick(-1), Is.EqualTo(-1));
            Assert.That(Pick(-1, At(3f, 3f), At(0f, 6f), At(0f, -2f)), Is.EqualTo(-1));
        }

        [Test]
        public void TheCrosshairOnlyHasToBeNear()
        {
            Assert.That(Pick(-1, At(0.3f, 2f)), Is.EqualTo(0));
            Assert.That(Pick(-1, At(0.6f, 2f)), Is.EqualTo(-1));
        }

        [Test]
        public void TheNearerToTheMiddle_OfTwoOnARack()
        {
            Assert.That(Pick(-1, At(-0.3f, 2f), At(0.1f, 2f)), Is.EqualTo(1));
        }

        [Test]
        public void WhatIsLookedAt_IsKept_UntilAnotherIsClearlyNearer()
        {
            Assert.That(Pick(0, At(-0.17f, 2f), At(0.15f, 2f)), Is.EqualTo(0), "half a degree is no reason to change");
            Assert.That(Pick(0, At(-0.3f, 2f), At(0.1f, 2f)), Is.EqualTo(1));
        }

        [Test]
        public void SomethingSmallInFront_WinsOverAGateBehindIt()
        {
            Assert.That(Pick(-1, At(0f, 20f, 1.5f, 70f), At(0.05f, 2f)), Is.EqualTo(1));
        }
    }
}
