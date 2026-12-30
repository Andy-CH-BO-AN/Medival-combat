using MedievalCombat.Arena;
using NUnit.Framework;
using UnityEngine;

namespace MedievalCombat.Tests
{
    /// <summary>The plans of the places as plain numbers, without building them. Those with rolling ground (Perlin noise) are tested in their own suites.</summary>
    public class LayoutTests
    {
        [Test]
        public void Colosseum_MatchesTheReferenceSection()
        {
            Assert.That(ColosseumLayout.GalleryY, Is.EqualTo(2.6f + 34 * 0.45f).Within(1e-3f), "34 rows of 0.45 m over the podium");
            Assert.That(ColosseumLayout.OuterD, Is.EqualTo(38f).Within(1e-3f));
            Assert.That(ColosseumLayout.ParapetTopY, Is.EqualTo(19f).Within(1e-3f));
            float previous = 0f;
            for (float d = 0f; d < ColosseumLayout.GalleryEndD; d += 0.4f)
            {
                float h = ColosseumLayout.StandHeight(d);
                Assert.That(h, Is.GreaterThanOrEqualTo(previous), $"stands climb outward (d = {d})");
                previous = h;
            }

            Vector3 p = ColosseumLayout.Point(Mathf.PI * 0.5f, 2f);
            Assert.That(p.z, Is.EqualTo(22f).Within(1e-3f), "d is measured along the normal");
            float[] even = ColosseumLayout.ArcParameters(0f, 64, 0f);
            float first = Vector3.Distance(ColosseumLayout.Point(even[0], 0f), ColosseumLayout.Point(even[1], 0f));
            float second = Vector3.Distance(ColosseumLayout.Point(even[1], 0f), ColosseumLayout.Point(even[2], 0f));
            Assert.That(first, Is.EqualTo(second).Within(0.02f), "equal arc steps");
        }

        [Test]
        public void MedievalTown_PalisadeRiverAndTerrainAreValid()
        {
            // Market square is level ground for duels.
            Assert.That(MedievalTownLayout.TerrainHeight(0f, 0f), Is.EqualTo(0f).Within(1e-3f));
            Assert.That(MedievalTownLayout.TerrainHeight(0f, -8.2f), Is.EqualTo(0f).Within(1e-3f));
            Assert.That(MedievalTownLayout.TerrainHeight(0f, 8.2f), Is.EqualTo(0f).Within(1e-3f));

            // River carves below the water surface under the stone bridge.
            Vector3 bridge = MedievalTownLayout.BridgeCenter;
            Assert.That(MedievalTownLayout.TerrainHeight(bridge.x, bridge.z), Is.LessThan(MedievalTownLayout.WaterSurfaceY));

            // Countryside hills rise beyond the village.
            Assert.That(MedievalTownLayout.TerrainHeight(0f, 140f), Is.GreaterThan(4f));

            // Four gate openings on the palisade oval.
            Assert.That(MedievalTownLayout.Gates.Length, Is.EqualTo(4));
            foreach (MedievalTownLayout.GateSpec gate in MedievalTownLayout.Gates)
            {
                Assert.That(MedievalTownLayout.InGateGap(gate.AngleDeg * Mathf.Deg2Rad), Is.True, gate.Name);
            }
        }
    }
}
