using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.FortressLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// What moves at the gates: the drawbridge on its chains, the portcullis and the two doors, each an object
    /// of its own that hangs open until somebody shuts it (<see cref="CastleGate"/>).
    /// </summary>
    public sealed partial class Fortress
    {
        private const int BoardsThatFly = 9;

        private readonly List<CastleGate> _gates = new List<CastleGate>();
        private Transform _stakesInTheWay;

        /// <summary>In the order of <see cref="FortressLayout.Gates"/>.</summary>
        public IReadOnlyList<CastleGate> Gates => _gates;

        /// <summary>
        /// Drawbridges up, gates shut, and nobody climbs through the ditch: whoever wants in has to lay
        /// something over it. The stakes before the breaches have been pulled out by night.
        /// </summary>
        public void MakeReadyForSiege()
        {
            foreach (CastleGate gate in _gates)
            {
                gate.Shut();
            }

            _generated.GetComponent<RidingLimits>().DitchBarsAll = true;
            _stakesInTheWay.gameObject.SetActive(false);
        }

        /// <summary>Hangs all three in the way through a gate, whose present space is that of the gate.</summary>
        /// <param name="front">The outer face of its towers.</param>
        private void HangGate(L.Gate gate, float front, float arch)
        {
            var go = new GameObject("CastleGate") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.transform.SetLocalPositionAndRotation(gate.Position, gate.Rotation);
            Transform root = go.transform;
            float clear = gate.ClearHalf, half = clear - 0.06f, wide = clear - 0.1f;

            Transform bridge = Apart("Drawbridge", root, new Vector3(0f, 0f, L.DrawFrom), Quaternion.identity, () => Drawbridge(half, L.DrawTo - L.DrawFrom));
            Transform portcullis = Apart("Portcullis", root, new Vector3(0f, 0f, front - 1.42f), Quaternion.identity, () => Portcullis(clear, arch + 0.1f));
            var doors = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                doors[i] = Apart("Door", root, new Vector3(side * (clear - 0.09f), 0f, front - 1.7f), Quaternion.identity, () => GateLeaf(side, wide, arch));
            }

            var chains = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                chains[i] = Apart("Chain", root, Vector3.zero, Quaternion.identity, Chain);
            }

            var boards = new Transform[BoardsThatFly];
            var bars = new Transform[BoardsThatFly];
            for (int i = 0; i < BoardsThatFly; i++)
            {
                float length = Mathf.Lerp(0.5f, 1.7f, i / (BoardsThatFly - 1f));
                boards[i] = Apart("Splinter", root, Vector3.zero, Quaternion.identity, () => Splinter(length));
                bars[i] = Apart("Bar", root, Vector3.zero, Quaternion.identity, () =>
                    Fine(Part.Iron).Beam(new Vector3(0f, 0f, -length * 0.5f), new Vector3(0f, 0.06f, length * 0.5f), 0.06f, 0.05f, Vector3.up, Dye(Color.white * 0.9f)));
            }

            var shut = go.AddComponent<CastleGate>();
            shut.Hang(bridge, portcullis, doors, chains, boards, bars, new CastleGate.Measures
            {
                PortcullisUp = arch - 0.88f, ChainFrom = new Vector3(half - 0.12f, 0.1f, L.DrawTo - L.DrawFrom - 0.35f), ChainTo = new Vector3(half - 0.12f, arch + 0.55f, front - 0.28f),
                HalfWide = half, High = arch,
            });
            _gates.Add(shut);
        }

        /// <summary>The leaf of a drawbridge lying flat, its hinge at the origin and its free end towards +Z.</summary>
        private void Drawbridge(float half, float length)
        {
            const float top = 0.07f;
            for (float z = 0.01f; z < length - 0.05f;)
            {
                float wide = Mathf.Min(Next(0.2f, 0.29f), length - z);
                Fine(Part.WoodPlanks).Beam(new Vector3(-half, top - 0.045f, z + wide * 0.5f), new Vector3(half, top - 0.045f, z + wide * 0.5f), wide - 0.012f, 0.09f, Vector3.up, Tone(1f, 0.16f), Next(0f, 9f));
                z += wide;
            }

            foreach (float x in new[] { -half + 0.15f, -half * 0.35f, half * 0.35f, half - 0.15f })
            {
                Beam(new Vector3(x, top - 0.2f, 0.02f), new Vector3(x, top - 0.2f, length - 0.05f), 0.2f, 0.22f, Vector3.up, Tone(0.95f));
            }

            foreach (float z in new[] { 0.5f, length * 0.5f, length - 0.35f })
            {
                Fine(Part.Iron).Beam(new Vector3(-half + 0.02f, top - 0.325f, z), new Vector3(half - 0.02f, top - 0.325f, z), 0.12f, 0.02f, Vector3.up, Dye(Color.white), 0f);
            }

            Solid(_colWood, new Vector3(-half, top - 0.3f, 0f), new Vector3(half, top, length));
        }

        /// <summary>The iron grating, let down: its points on the ground.</summary>
        private void Portcullis(float clear, float tall)
        {
            Color32 iron = Dye(Color.white * 0.9f);
            for (float x = -clear + 0.3f; x < clear - 0.2f; x += 0.3f)
            {
                Fine(Part.Iron).Beam(new Vector3(x, 0.16f, 0f), new Vector3(x, tall, 0f), 0.06f, 0.05f, Vector3.forward, iron);
                Fine(Part.Iron).Beam(new Vector3(x, 0.18f, 0f), new Vector3(x, 0f, 0f), 0.07f, 0.05f, Vector3.forward, iron, 0f, 0.1f);
            }

            for (float y = 0.43f; y < tall; y += 0.34f)
            {
                Fine(Part.Iron).Beam(new Vector3(-clear + 0.1f, y, 0f), new Vector3(clear - 0.1f, y, 0f), 0.06f, 0.06f, Vector3.forward, iron);
            }

            Solid(_colStone, new Vector3(-clear + 0.05f, 0.02f, -0.04f), new Vector3(clear - 0.05f, tall, 0.04f));
        }

        /// <summary>One of the two doors, its hinge at the origin: shut, it reaches along X to the middle of the way.</summary>
        /// <param name="side">Which side of the way it hangs on: -1 or 1; the braces are on its inner face.</param>
        private void GateLeaf(float side, float wide, float tall)
        {
            BoardWall(Vector3.zero, new Vector3(wide, 0f, 0f), 0.08f, tall - wide * 0.55f, 0.95f, 0.01f);
            BoardWall(Vector3.zero, new Vector3(wide * 0.55f, 0f, 0f), tall - wide * 0.55f, tall - 0.45f, 0.95f, 0.01f);
            foreach (float y in new[] { 0.5f, 1.5f, 2.5f })
            {
                foreach (float z in new[] { -0.05f, 0.05f })
                {
                    Fine(Part.Iron).Beam(new Vector3(0f, y, z * 0.75f), new Vector3(wide * 0.92f, y, z * 0.75f), 0.09f, 0.02f, Vector3.forward, Dye(Color.white), 0f, 0.6f);
                }

                Beam(new Vector3(0.05f, y + 0.12f, side * 0.06f), new Vector3(wide - 0.05f, y + 0.12f, side * 0.06f), 0.14f, 0.06f, Vector3.forward, Tone(0.9f));
            }

            Solid(_colWood, new Vector3(0f, 0.05f, -0.06f), new Vector3(wide, tall - 0.3f, 0.06f));
        }

        /// <summary>A metre of chain along +Z, to be drawn out to its length.</summary>
        private void Chain()
        {
            Color32 iron = Dye(Color.white * 0.85f);
            const int links = 12;
            for (int i = 0; i < links; i++)
            {
                bool flat = i % 2 == 0;
                Fine(Part.Iron).Box(new Vector3(flat ? -0.035f : -0.013f, flat ? -0.013f : -0.035f, i / (float)links - 0.005f), new Vector3(flat ? 0.035f : 0.013f, flat ? 0.013f : 0.035f, (i + 1f) / links + 0.005f), iron);
            }
        }

        private void Splinter(float length)
        {
            float wide = Next(0.09f, 0.22f), z = length * 0.5f;
            Fine(Part.WoodPlanks).Beam(new Vector3(0f, 0f, -z), new Vector3(0f, 0f, z * 0.4f), wide, 0.05f, Vector3.up, Tone(1.15f, 0.2f), Next(0f, 9f));
            Fine(Part.WoodPlanks).Beam(new Vector3(Next(-0.03f, 0.03f), 0f, z * 0.38f), new Vector3(Next(-0.06f, 0.06f), 0.02f, z), wide, 0.045f, Vector3.up, Tone(1.5f, 0.1f, 0.2f), Next(0f, 9f), 0.15f);
        }
    }
}
