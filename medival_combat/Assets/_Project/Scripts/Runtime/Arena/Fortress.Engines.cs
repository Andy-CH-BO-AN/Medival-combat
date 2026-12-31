using MedievalCombat.Climbing;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The engines of war that storm the fortress, built with the tools it is built with itself. Each stands in
    /// its own space with its front at the origin, at the height of the ground, and goes towards +Z.
    /// </summary>
    public sealed partial class Fortress
    {
        /// <summary>A ram under its roof: what of it moves by itself.</summary>
        public struct RamParts
        {
            public Transform Root, Log;
            public Transform[] Wheels, Ropes;
        }

        /// <summary>A bridge on wheels: the boards, and the poles it is pushed by.</summary>
        public struct CartParts
        {
            public Transform Root, Poles;
            public Transform[] Wheels;
        }

        public const float RamLength = 5f, RamWheel = 0.42f;
        /// <summary>The log hangs this high, on ropes this long, and its head sticks out this far before the frame (m).</summary>
        public const float RamHeight = 1.12f, RamRope = 1.7f, RamHead = 0.42f;
        /// <summary>From bar to bar through the log, where those who swing it take hold; the first this far behind its front (m).</summary>
        public const float RamBarApart = 1f, RamFirstBar = 0.6f;
        public const int RamBars = 4;

        /// <summary>The boards of a bridge cart roll this high above the ground, on wheels a third of the way back (m).</summary>
        public const float CartTop = 0.92f, CartWheel = 0.34f, CartAxle = 1f / 3f;
        /// <summary>The bars it is pushed by: this high, the first so far behind the boards, and from one to the next (m).</summary>
        public const float CartBarHeight = 1f, CartFirstBar = 0.4f, CartBarApart = 1.05f;
        public const int CartBars = 2;

        private Transform Engine(string name)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            // Carried along by hand; and whoever works out the ground leaves it out as long as it has one.
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            return go.transform;
        }

        private Transform Wheel(Transform root, Vector3 at, float radius, float width) =>
            Apart("Wheel", root, at, Quaternion.identity, () => AddSpokedWheel(Vector3.zero, Vector3.right, radius, width, 8, Mesh(Part.Timber), Mesh(Part.Iron)));

        public RamParts BuildRam()
        {
            Transform root = Engine("Ram");
            Apart("Frame", root, Vector3.zero, Quaternion.identity, RamFrame);
            var parts = new RamParts { Root = root, Wheels = new Transform[4], Ropes = new Transform[2] };
            for (int i = 0; i < 4; i++)
            {
                parts.Wheels[i] = Wheel(root, new Vector3(i % 2 == 0 ? -1.2f : 1.2f, RamWheel, i < 2 ? -0.9f : -RamLength + 0.9f), RamWheel, 0.13f);
            }

            for (int i = 0; i < 2; i++)
            {
                parts.Ropes[i] = Apart("Rope", root, new Vector3(0f, RamHeight + RamRope, i == 0 ? -0.95f : -RamLength + 1.1f), Quaternion.identity, () =>
                {
                    foreach (float x in new[] { -0.1f, 0.1f })
                    {
                        Fine(Part.Bark).Log(new Vector3(x * 0.4f, 0f, 0f), new Vector3(x * 1.9f, -RamRope, 0f), 0.022f, 0.022f, 6, Tone(1.7f, 0.05f), Next(0f, 9f));
                    }
                });
            }

            parts.Log = Apart("Log", root, new Vector3(0f, RamHeight, 0f), Quaternion.identity, () =>
            {
                Fine(Part.Bark).Log(new Vector3(0f, 0f, -RamLength + 0.35f), new Vector3(0f, 0f, 0.1f), 0.17f, 0.2f, 12, Tone(1.1f, 0.1f), Next(0f, 9f));
                Fine(Part.Iron).Log(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, RamHead - 0.12f), 0.225f, 0.2f, 12, Dye(Color.white * 0.8f));
                Fine(Part.Iron).Stone(new Vector3(0f, 0f, RamHead - 0.14f), new Vector3(0.19f, 0.19f, 0.14f), 3f, Dye(Color.white * 0.75f), 7, 0.08f);
                foreach (float z in new[] { -0.95f, -RamLength + 1.1f })
                {
                    Fine(Part.Iron).Log(new Vector3(0f, 0f, z - 0.05f), new Vector3(0f, 0f, z + 0.05f), 0.215f, 0.215f, 12, Dye(Color.white * 0.8f));
                }

                for (int i = 0; i < RamBars; i++)
                {
                    float z = -RamFirstBar - i * RamBarApart;
                    Fine(Part.Timber).Log(new Vector3(-0.92f, 0f, z), new Vector3(0.92f, 0f, z), 0.034f, 0.034f, 8, Tone(1.2f), Next(0f, 9f));
                }
            });
            return parts;
        }

        /// <summary>Sills on the axles, posts, and a steep roof of boards under wet hides.</summary>
        private void RamFrame()
        {
            const float back = -RamLength, sill = 1.05f, plate = 2.12f, ridge = 2.98f, eave = 1.4f, low = 1.9f;
            foreach (float x in new[] { -1f, 1f })
            {
                Beam(new Vector3(x * sill, 0.62f, back), new Vector3(x * sill, 0.62f, 0f), 0.16f, 0.18f, Vector3.up, Tone(0.95f));
                Beam(new Vector3(x * sill, plate, back - 0.1f), new Vector3(x * sill, plate, 0.1f), 0.14f, 0.14f, Vector3.up, Tone(0.95f));
                for (int i = 0; i < 4; i++)
                {
                    float z = Mathf.Lerp(-0.15f, back + 0.15f, i / 3f);
                    Beam(new Vector3(x * sill, 0.55f, z), new Vector3(x * sill, plate, z), 0.14f, 0.14f, Vector3.forward, Tone(1f));
                    Beam(new Vector3(x * eave, low, z), new Vector3(0f, ridge, z), 0.1f, 0.12f, Vector3.forward, Tone(1f));
                    if (i < 3)
                    {
                        float next = Mathf.Lerp(-0.15f, back + 0.15f, (i + 1f) / 3f);
                        Beam(new Vector3(x * sill, 0.72f, z), new Vector3(x * sill, plate - 0.08f, next), 0.09f, 0.07f, Vector3.right, Tone(1.05f));
                    }
                }

                const int boards = 6;
                for (int i = 0; i < boards; i++)
                {
                    Vector3 On(float t) => Vector3.Lerp(new Vector3(x * eave, low + 0.07f, 0f), new Vector3(0f, ridge + 0.07f, 0f), t);
                    Vector3 middle = On((i + 0.5f) / boards), up = new Vector3(x * (ridge - low), eave, 0f).normalized;
                    Fine(Part.WoodPlanks).Beam(middle + Vector3.forward * (back - 0.18f + Next(-0.05f, 0.05f)), middle + Vector3.forward * (0.3f + Next(-0.05f, 0.05f)), 0.28f, 0.035f, up, Tone(1f, 0.15f), Next(0f, 9f));
                }

                // Hides, thrown over it against fire.
                for (int i = 0; i < 4; i++)
                {
                    float z0 = back - 0.1f + i * 1.32f + Next(-0.06f, 0.06f), wide = Next(1.32f, 1.5f), hang = Next(0.04f, 0.2f), lump = Next(0f, 9f);
                    Sheet(Fine(Part.Hide), 7, 8, (u, v) =>
                    {
                        float t = 1.02f - v * (1.02f + hang), ragged = 0.05f * Mathf.Sin(u * 11f + lump) * v;
                        Vector3 p = Vector3.LerpUnclamped(new Vector3(x * eave, low + 0.105f, 0f), new Vector3(0f, ridge + 0.105f, 0f), t + ragged);
                        return p + new Vector3(0f, 0.012f * Mathf.Sin(u * 7f + v * 5f + lump), z0 + u * wide);
                    }, Dye(new Color(0.75f, 0.62f, 0.5f) * Next(0.8f, 1.1f), 0.5f), new Vector3(x, 1f, 0f));
                }

                Vector3 slope = new Vector3(x * eave * 0.5f, (low + ridge) * 0.5f + 0.06f, (back + 0.1f) * 0.5f);
                float lean = Mathf.Atan2(ridge - low, eave) * Mathf.Rad2Deg, half = new Vector2(ridge - low, eave).magnitude * 0.5f;
                Within(slope, Quaternion.Euler(0f, 0f, -x * lean), () => Solid(_colWood, new Vector3(-half, -0.05f, back * 0.5f - 0.2f), new Vector3(half, 0.05f, -back * 0.5f + 0.2f)));
                // Side walls along the frame keep soldiers from walking through the ram while leaving the interior clear for the crew.
                Solid(_colWood, new Vector3(x * sill - 0.12f, 0.1f, back), new Vector3(x * sill + 0.12f, plate, 0.05f));
                foreach (float z in new[] { -0.9f, back + 0.9f })
                {
                    Solid(_colWood, new Vector3(x * 1.2f - 0.08f, 0.02f, z - RamWheel), new Vector3(x * 1.2f + 0.08f, RamWheel * 2f, z + RamWheel));
                }
            }

            Solid(_colWood, new Vector3(-sill, 0.35f, -0.18f), new Vector3(sill, 0.78f, 0.05f));

            Beam(new Vector3(0f, ridge - 0.08f, back - 0.2f), new Vector3(0f, ridge - 0.08f, 0.32f), 0.16f, 0.18f, Vector3.up, Tone(0.9f));
            foreach (float z in new[] { -0.9f, back + 0.9f })
            {
                Beam(new Vector3(-1.24f, RamWheel, z), new Vector3(1.24f, RamWheel, z), 0.11f, 0.11f, Vector3.up, Tone(0.95f));
            }

            foreach (float z in new[] { -0.1f, back + 0.1f })
            {
                Beam(new Vector3(-sill, 0.62f, z), new Vector3(sill, 0.62f, z), 0.12f, 0.12f, Vector3.up, Tone(0.95f));
            }
        }

        /// <summary>A long boarded crossing on two wheels, to be run out over a ditch and let down.</summary>
        /// <param name="half">Half its width.</param>
        public CartParts BuildBridgeCart(float length, float half)
        {
            Transform root = Engine("BridgeCart");
            Apart("Boards", root, Vector3.zero, Quaternion.identity, () =>
            {
                const float top = CartTop;
                for (float z = -length + 0.02f; z < -0.05f;)
                {
                    float wide = Mathf.Min(Next(0.2f, 0.29f), -z), over = Next(-0.04f, 0.02f);
                    Fine(Part.WoodPlanks).Beam(new Vector3(-half - over, top - 0.03f, z + wide * 0.5f), new Vector3(half + over, top - 0.03f, z + wide * 0.5f), wide - 0.015f, 0.06f, Vector3.up, Tone(1.1f, 0.2f), Next(0f, 9f));
                    z += wide;
                }

                // Three trunks under them, their ends cut to a wedge so that they slide.
                foreach (float x in new[] { -half + 0.12f, 0f, half - 0.12f })
                {
                    Fine(Part.Bark).Log(new Vector3(x, top - 0.16f, -length - 0.05f), new Vector3(x, top - 0.15f, 0.12f), 0.1f, 0.08f, 9, Tone(1.2f, 0.1f), Next(0f, 9f), 0.22f, Tone(1.8f, 0.1f, 0.4f));
                }

                Beam(new Vector3(-half + 0.1f, CartWheel, -length * CartAxle), new Vector3(half - 0.1f, CartWheel, -length * CartAxle), 0.12f, 0.12f, Vector3.up, Tone(0.95f));
                foreach (float x in new[] { -half + 0.12f, half - 0.12f })
                {
                    Beam(new Vector3(x, CartWheel, -length * CartAxle), new Vector3(x, top - 0.1f, -length * CartAxle), 0.12f, 0.16f, Vector3.right, Tone(0.95f));
                }

                Solid(_colWood, new Vector3(-half, top - 0.16f, -length), new Vector3(half, top, 0f));
            });
            Transform poles = Apart("Poles", root, Vector3.zero, Quaternion.identity, () =>
            {
                float back = -length - CartFirstBar - (CartBars - 1) * CartBarApart;
                foreach (float x in new[] { -half + 0.06f, half - 0.06f })
                {
                    Fine(Part.Bark).Log(new Vector3(x, CartBarHeight - 0.04f, back - 0.12f), new Vector3(x, CartTop + 0.05f, -length + 0.9f), 0.045f, 0.055f, 8, Tone(1.3f), Next(0f, 9f));
                }

                for (int i = 0; i < CartBars; i++)
                {
                    float z = -length - CartFirstBar - i * CartBarApart;
                    Fine(Part.Timber).Log(new Vector3(-half, CartBarHeight, z), new Vector3(half, CartBarHeight, z), 0.034f, 0.034f, 8, Tone(1.2f), Next(0f, 9f));
                }
            });
            var wheels = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                wheels[i] = Wheel(root, new Vector3((i == 0 ? -1f : 1f) * (half - 0.28f), CartWheel, -length * CartAxle), CartWheel, 0.13f);
            }

            return new CartParts { Root = root, Poles = poles, Wheels = wheels };
        }

        /// <summary>The breastwork of the curtain wall stands this high above its walk, and is this thick (m).</summary>
        private const float Breast = 0.95f, BreastThick = 0.5f;
        /// <summary>The foot of a ladder stands this far out from the wall (m).</summary>
        public const float LadderFoot = 1.5f;

        /// <summary>A ladder against the curtain wall, in the space of <see cref="Ladder"/>: the wall's outer face at z = 0.</summary>
        public static Ladder.Plan WallLadder => new Ladder.Plan
        {
            Deck = FortressLayout.WallTop + Breast, Walk = FortressLayout.WallTop, Breastwork = BreastThick, Foot = LadderFoot,
        };

        public Ladder.Plan LadderPlan => WallLadder;

        /// <summary>
        /// A long ladder to be carried up and set against the wall. It is drawn along +Y from its foot at the
        /// origin, as it stands once it leans there.
        /// </summary>
        public Transform MakeLadder(out Transform body)
        {
            Transform root = Engine("AssaultLadder");
            Ladder.Plan plan = WallLadder;
            Vector3 foot = plan.On(0f), up = (plan.On(1f) - foot).normalized;
            float Along(Vector3 at) => Vector3.Dot(at - foot, up);
            body = Apart("Ladder", root, Vector3.zero, Quaternion.identity, () =>
            {
                float top = Along(plan.On(plan.Top + 0.1f));
                foreach (float x in new[] { -1f, 1f })
                {
                    Fine(Part.Bark).Log(new Vector3(x * Ladder.HalfWidth, -0.1f, 0f), new Vector3(x * Ladder.HalfWidth, top, 0f), 0.048f, 0.04f, 8, Tone(1.3f), Next(0f, 9f), 0.08f, Tone(1.8f, 0.1f, 0.4f));
                    Fine(Part.Iron).Log(new Vector3(x * Ladder.HalfWidth, -0.16f, 0f), new Vector3(x * Ladder.HalfWidth, 0.02f, 0f), 0.02f, 0.054f, 8, Dye(Color.white * 0.85f));
                }

                for (int i = 0; i < plan.Rungs; i++)
                {
                    float y = Along(plan.Rung(i));
                    Fine(Part.Bark).Log(new Vector3(-Ladder.HalfWidth - 0.03f, y, 0f), new Vector3(Ladder.HalfWidth + 0.03f, y, 0f), Ladder.RungRadius, Ladder.RungRadius, 6, Tone(1.4f), Next(0f, 9f));
                }
            });
            return root;
        }

        /// <summary>Makes a ladder that stands against the wall one to climb, and to bump into.</summary>
        public Ladder RaiseLadder(Vector3 at, Quaternion facing)
        {
            Ladder.Plan plan = WallLadder;
            Apart("LadderSolid", null, at, facing, () =>
            {
                foreach (Ladder.Piece piece in Ladder.Solids(plan))
                {
                    _colWood.Box(piece.Middle, piece.Size, piece.Turned);
                }
            });
            return Ladder.Raise(_generated, at, facing, plan);
        }
    }
}
