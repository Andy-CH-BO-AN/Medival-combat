using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Sieges
{
    /// <summary>
    /// A ram for places that do not have the <see cref="Fortress"/>'s workshop, to the same measures and out of the simple
    /// materials every place has: a tree trunk with an iron head, slung under a roof of boards and hides on four wheels of
    /// solid planks.
    /// </summary>
    public static class RamModel
    {
        private const float Length = Fortress.RamLength, Wheel = Fortress.RamWheel, Height = Fortress.RamHeight, Rope = Fortress.RamRope, Head = Fortress.RamHead;
        private const float Sill = 1.05f, Plate = 2.12f, Ridge = 2.98f, Eave = 1.4f, Low = 1.9f;
        private static readonly Color Hewn = new Color(0.46f, 0.36f, 0.25f), Bark = new Color(0.34f, 0.26f, 0.19f), Hemp = new Color(0.62f, 0.52f, 0.36f);
        private static readonly Color[] Hides = { new Color(0.42f, 0.30f, 0.20f), new Color(0.30f, 0.22f, 0.16f), new Color(0.50f, 0.38f, 0.26f) };

        public static Fortress.RamParts Build(Transform parent, PropMaterials stuff)
        {
            var root = new GameObject("Ram");
            root.transform.SetParent(parent, false);
            root.AddComponent<Rigidbody>().isKinematic = true; // carried along by hand; whoever works out the ground leaves it out
            var parts = new Fortress.RamParts { Root = root.transform, Wheels = new Transform[4], Ropes = new Transform[2] };
            Props.Piece(root.transform, "Frame", Frame(), stuff.Wood);
            Props.Piece(root.transform, "Hides", Skins(), stuff.Cloth);
            Solids(root.transform);
            for (int i = 0; i < 4; i++)
            {
                Transform wheel = parts.Wheels[i] = Part(root.transform, "Wheel", new Vector3(i % 2 == 0 ? -1.2f : 1.2f, Wheel, i < 2 ? -0.9f : -Length + 0.9f));
                Props.Piece(wheel, "Planks", WheelOf(i), stuff.Wood);
                Props.Piece(wheel, "Hub", Hub(), stuff.Iron);
            }

            for (int i = 0; i < 2; i++)
            {
                Transform rope = parts.Ropes[i] = Part(root.transform, "Rope", new Vector3(0f, Height + Rope, i == 0 ? -0.95f : -Length + 1.1f));
                var hemp = new MeshBuilder { Vary = new System.Random(8 + i), Tint = Hemp };
                foreach (float x in new[] { -0.1f, 0.1f })
                {
                    Vector3 from = new Vector3(x * 0.4f, 0f, 0f), to = new Vector3(x * 1.9f, -Rope, 0f);
                    hemp.Cylinder(from, to - from, 0.022f, 0.022f, Vector3.Distance(from, to), 6, caps: false);
                }

                Props.Piece(rope, "Hemp", hemp, stuff.Wood);
            }

            parts.Log = Part(root.transform, "Log", new Vector3(0f, Height, 0f));
            Props.Piece(parts.Log, "Trunk", Trunk(), stuff.Wood);
            Props.Piece(parts.Log, "Head", HeadOf(), stuff.Iron);
            return parts;
        }

        private static Transform Part(Transform root, string name, Vector3 at)
        {
            Transform part = new GameObject(name).transform;
            part.SetParent(root, false);
            part.localPosition = at;
            return part;
        }

        private static void Beam(MeshBuilder mesh, Vector3 a, Vector3 b, float wide, float high) =>
            mesh.Box((a + b) * 0.5f, new Vector3(wide, high, Vector3.Distance(a, b)), Quaternion.LookRotation(b - a, Mathf.Abs((b - a).normalized.y) > 0.9f ? Vector3.forward : Vector3.up));

        /// <summary>Sills on the axles, posts, and a steep roof of boards.</summary>
        private static MeshBuilder Frame()
        {
            const float back = -Length;
            var wood = new MeshBuilder { Vary = new System.Random(21), Spread = 0.2f, GrainAlong = true, Tint = Hewn };
            foreach (float x in new[] { -1f, 1f })
            {
                Beam(wood, new Vector3(x * Sill, 0.62f, back), new Vector3(x * Sill, 0.62f, 0f), 0.16f, 0.18f);
                Beam(wood, new Vector3(x * Sill, Plate, back - 0.1f), new Vector3(x * Sill, Plate, 0.1f), 0.14f, 0.14f);
                for (int i = 0; i < 4; i++)
                {
                    float z = Mathf.Lerp(-0.15f, back + 0.15f, i / 3f);
                    Beam(wood, new Vector3(x * Sill, 0.55f, z), new Vector3(x * Sill, Plate, z), 0.14f, 0.14f);
                    Beam(wood, new Vector3(x * Eave, Low, z), new Vector3(0f, Ridge, z), 0.1f, 0.12f);
                    if (i < 3)
                    {
                        Beam(wood, new Vector3(x * Sill, 0.72f, z), new Vector3(x * Sill, Plate - 0.08f, Mathf.Lerp(-0.15f, back + 0.15f, (i + 1f) / 3f)), 0.07f, 0.09f);
                    }
                }

                const int boards = 6;
                Quaternion lean = Quaternion.Euler(0f, 0f, -x * Mathf.Atan2(Ridge - Low, Eave) * Mathf.Rad2Deg);
                for (int i = 0; i < boards; i++)
                {
                    float t = (i + 0.5f) / boards;
                    wood.Box(new Vector3(x * Eave * (1f - t), Mathf.Lerp(Low, Ridge, t) + 0.08f, back * 0.5f + 0.06f + 0.04f * (i % 2)), new Vector3(0.28f, 0.035f, Length + 0.45f), lean);
                }
            }

            Beam(wood, new Vector3(0f, Ridge - 0.08f, back - 0.2f), new Vector3(0f, Ridge - 0.08f, 0.32f), 0.16f, 0.18f);
            foreach (float z in new[] { -0.1f, back + 0.1f })
            {
                Beam(wood, new Vector3(-Sill, 0.62f, z), new Vector3(Sill, 0.62f, z), 0.12f, 0.12f);
            }

            foreach (float z in new[] { -0.9f, back + 0.9f })
            {
                Beam(wood, new Vector3(-1.24f, Wheel, z), new Vector3(1.24f, Wheel, z), 0.11f, 0.11f);
            }

            return wood;
        }

        /// <summary>Raw hides thrown over it against fire, some longer than others.</summary>
        private static MeshBuilder Skins()
        {
            var rng = new System.Random(9);
            var hide = new MeshBuilder { Vary = rng, Spread = 0.2f };
            foreach (float x in new[] { -1f, 1f })
            {
                for (int i = 0; i < 4; i++)
                {
                    hide.Tint = Hides[rng.Next(Hides.Length)];
                    float from = -Length - 0.1f + i * 1.3f, wide = 1.32f + 0.18f * (float)rng.NextDouble(), hang = 0.05f + 0.18f * (float)rng.NextDouble(), lump = 9f * (float)rng.NextDouble();
                    const int columns = 6, rows = 7;
                    hide.Sheet(columns, rows, (c, r) =>
                    {
                        float u = c / (float)columns, v = r / (float)rows, t = 1.02f - v * (1.02f + hang) + 0.05f * Mathf.Sin(u * 11f + lump) * v;
                        return new Vector3(x * Eave * (1f - t), Mathf.LerpUnclamped(Low, Ridge, t) + 0.125f + 0.012f * Mathf.Sin(u * 7f + v * 5f + lump), from + u * wide);
                    }, new Vector3(x, 1f, 0f));
                }
            }

            return hide;
        }

        private static void Solids(Transform root)
        {
            foreach (float x in new[] { -1f, 1f })
            {
                Transform roof = Part(root, "Roof", new Vector3(x * Eave * 0.5f, (Low + Ridge) * 0.5f + 0.06f, -Length * 0.5f + 0.05f));
                roof.localRotation = Quaternion.Euler(0f, 0f, -x * Mathf.Atan2(Ridge - Low, Eave) * Mathf.Rad2Deg);
                Props.Solid(roof.gameObject, Vector3.zero, new Vector3(new Vector2(Ridge - Low, Eave).magnitude, 0.1f, Length + 0.4f), SurfaceKind.Wood);
                foreach (float z in new[] { -0.9f, -Length + 0.9f })
                {
                    Props.Solid(root.gameObject, new Vector3(x * 1.2f, Wheel, z), new Vector3(0.16f, Wheel * 2f - 0.04f, Wheel * 2f), SurfaceKind.Wood);
                }
            }
        }

        /// <summary>Three planks cut round and held by two battens; its axle is its X.</summary>
        private static MeshBuilder WheelOf(int number)
        {
            var wood = new MeshBuilder { Vary = new System.Random(40 + number), Spread = 0.2f, Tint = Hewn * 0.85f };
            wood.Cylinder(new Vector3(-0.065f, 0f, 0f), Vector3.right, Wheel, Wheel, 0.13f, 18);
            foreach (float side in new[] { -0.08f, 0.08f })
            {
                foreach (float z in new[] { -0.17f, 0.17f })
                {
                    wood.Box(new Vector3(side, 0f, z), new Vector3(0.05f, Wheel * 1.7f, 0.09f));
                }
            }

            return wood;
        }

        private static MeshBuilder Hub()
        {
            var iron = new MeshBuilder { Vary = new System.Random(3) };
            iron.Cylinder(new Vector3(-0.13f, 0f, 0f), Vector3.right, 0.075f, 0.075f, 0.26f, 10);
            return iron;
        }

        private static MeshBuilder Trunk()
        {
            var wood = new MeshBuilder { Vary = new System.Random(12), GrainAlong = true, Tint = Bark };
            wood.Cylinder(new Vector3(0f, 0f, -Length + 0.35f), Vector3.forward, 0.17f, 0.2f, Length - 0.25f, 12);
            wood.Tint = Hewn;
            for (int i = 0; i < Fortress.RamBars; i++)
            {
                wood.Cylinder(new Vector3(-0.92f, 0f, -Fortress.RamFirstBar - i * Fortress.RamBarApart), Vector3.right, 0.034f, 0.034f, 1.84f, 8);
            }

            return wood;
        }

        private static MeshBuilder HeadOf()
        {
            var iron = new MeshBuilder { Vary = new System.Random(14) };
            iron.Cylinder(Vector3.zero, Vector3.forward, 0.225f, 0.2f, Head - 0.12f, 12);
            iron.Cylinder(new Vector3(0f, 0f, Head - 0.12f), Vector3.forward, 0.2f, 0.09f, 0.12f, 12);
            foreach (float z in new[] { -0.95f, -Length + 1.1f })
            {
                iron.Cylinder(new Vector3(0f, 0f, z - 0.05f), Vector3.forward, 0.215f, 0.215f, 0.1f, 12);
            }

            return iron;
        }
    }
}
