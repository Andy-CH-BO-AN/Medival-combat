using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>What a townsperson is busy with while the town is at peace.</summary>
    public enum Chore
    {
        None,
        Talk,
        Listen,
        Sell,
        Browse,
        /// <summary>Holds the hands over a fire.</summary>
        Warm,
        Chop,
        /// <summary>Mends a net that hangs before him.</summary>
        Mend,
        /// <summary>Takes fish from the ground and hangs them on a rack.</summary>
        Hang,
        Hammer,
        Stir,
        Sweep,
        Fork,
        Basket,
        Sack,
        Wait,
        /// <summary>Folds the hands and bows the head.</summary>
        Pray,
    }

    /// <summary>
    /// The poses of the <see cref="Chore"/>s as functions of time: where the arms point (in the body's axes: x to
    /// its right, y up, z ahead; the back's bend is added), how the back and head turn, and how a tool is held.
    /// The legs stay with the animator. Nothing here reaches further to a side than half a metre from the middle.
    /// </summary>
    public static class Chores
    {
        public struct Pose
        {
            public Vector3 LeftUpper, LeftLower, RightUpper, RightLower;
            /// <summary>Degrees: the back forwards and to the right, the head down and to the right.</summary>
            public float Bend, Twist, Nod, Turn;
            /// <summary>Where the far end of the tool in the right hand points; zero: it hangs or lies between both hands, upright.</summary>
            public Vector3 Tool;
            /// <summary>How far from the right hand towards that end the left one holds it too (m); zero: it does not.</summary>
            public float LeftGrip;
        }

        /// <summary>Done on the way as well; the others only where one stands.</summary>
        public static bool IsCarrying(Chore chore) => chore == Chore.Basket || chore == Chore.Sack;

        /// <summary>Makes no sense with bare hands.</summary>
        public static bool NeedsTool(Chore chore) => chore == Chore.Chop || chore == Chore.Hammer || chore == Chore.Stir || chore == Chore.Sweep || chore == Chore.Fork || IsCarrying(chore);

        public static Pose At(Chore chore, float t)
        {
            switch (chore)
            {
                case Chore.Talk:
                {
                    float g = Sin(t * 2.3f) * 0.5f + Sin(t * 3.7f + 1f) * 0.5f;
                    return Arms(V(-0.3f, -0.93f, -0.06f), V(0.62f, -0.18f, 0.62f), V(0.22f, -0.92f, 0.22f), V(0.05f, 0.1f + 0.3f * g, 0.95f),
                        2f, 4f * Sin(t * 0.7f), 3f * Sin(t * 2.1f), 8f * Sin(t * 0.5f));
                }

                case Chore.Listen:
                    return Arms(V(-0.26f, -0.9f, 0.2f), V(0.9f, 0.1f, 0.42f), V(0.26f, -0.9f, 0.2f), V(-0.9f, 0.02f, 0.44f),
                        0f, 3f * Sin(t * 0.4f), 5f * Mathf.Max(0f, Sin(t * 1.3f)), 6f * Sin(t * 0.6f));

                case Chore.Sell:
                    return Arms(V(-0.24f, -0.86f, 0.38f), V(-0.05f, -0.02f + 0.12f * Sin(t * 1.7f), 0.98f),
                        V(0.26f, -0.84f, 0.4f), V(0.3f * Sin(t * 0.9f), 0.18f + 0.25f * Sin(t * 2.3f), 0.92f),
                        5f, 10f * Sin(t * 0.45f), 0f, 14f * Sin(t * 0.45f));

                case Chore.Browse:
                {
                    float points = Smooth(0.1f, 0.4f, Sin(t * 0.8f));
                    return Arms(V(-0.24f, -0.95f, 0.12f), V(0.75f, -0.25f, 0.55f),
                        Vector3.Lerp(V(0.2f, -0.94f, 0.2f), V(0.1f, -0.6f, 0.78f), points), Vector3.Lerp(V(-0.1f, -0.45f, 0.85f), V(-0.05f, -0.25f, 0.96f), points),
                        6f + 10f * points, -6f * points, 14f, 8f * Sin(t * 0.6f));
                }

                case Chore.Warm:
                {
                    float rubs = 0.1f * Sin(t * 5f) * Smooth(-0.2f, 0.3f, Sin(t * 0.5f));
                    return Arms(V(-0.12f, -0.78f, 0.58f), V(0.16f + rubs, 0.18f, 0.95f), V(0.12f, -0.78f, 0.58f), V(-0.16f + rubs, 0.18f, 0.95f),
                        8f, 0f, 10f, 6f * Sin(t * 0.35f));
                }

                case Chore.Chop: // with one hand; the other keeps out of the way
                {
                    float c = Mathf.Repeat(t, 2.6f) / 2.6f;
                    float up = Smooth(0f, 0.42f, c) - Smooth(0.48f, 0.57f, c), down = Smooth(0.48f, 0.57f, c) - Smooth(0.8f, 1f, c);
                    return Arms(Between(V(-0.24f, -0.93f, 0.12f), V(-0.3f, -0.88f, 0.24f), V(-0.22f, -0.92f, -0.1f), up, down),
                        Between(V(0.55f, -0.52f, 0.62f), V(0.3f, -0.3f, 0.86f), V(0.42f, -0.72f, 0.4f), up, down),
                        Between(V(0.16f, -0.86f, 0.42f), V(0.42f, 0.3f, 0.72f), V(0.02f, -0.56f, 0.83f), up, down),
                        Between(V(-0.1f, 0.1f, 0.98f), V(-0.04f, 0.96f, 0.1f), V(-0.08f, -0.26f, 0.96f), up, down),
                        5f - 9f * up + 19f * down, 10f * up - 6f * down, 12f - 10f * up, 0f,
                        Between(V(0f, 0.62f, 0.78f), V(0f, 0.35f, -1f), V(-0.02f, -0.16f, 1f), up, down));
                }

                case Chore.Mend:
                {
                    float pulls = Sin(t * 2.2f);
                    return Arms(V(-0.14f, -0.88f, 0.44f), V(0.3f, 0.12f, 0.94f), V(0.16f + 0.1f * pulls, -0.86f, 0.44f), V(-0.3f + 0.4f * pulls, 0.18f + 0.16f * pulls, 0.92f),
                        6f, 3f * pulls, 20f, 0f);
                }

                case Chore.Hang:
                {
                    float c = Mathf.Repeat(t, 5.5f) / 5.5f, up = Smooth(0.3f, 0.45f, c) - Smooth(0.85f, 1f, c), ties = 0.1f * Sin(t * 5f) * up;
                    Vector3 upper = Vector3.Lerp(V(-0.1f, -0.8f, 0.58f), V(-0.16f, 0.42f, 0.88f), up);
                    Vector3 lower = Vector3.Lerp(V(0.14f, -0.62f, 0.78f), V(0.1f, 0.78f, 0.6f), up);
                    return Arms(upper, lower + V(ties, 0f, 0f), Mirrored(upper), Mirrored(lower) + V(ties, 0f, 0f), 26f - 30f * up, 0f, 14f - 26f * up, 0f);
                }

                case Chore.Hammer:
                {
                    float c = Mathf.Repeat(t, 1.15f) / 1.15f, up = Smooth(0f, 0.5f, c) - Smooth(0.56f, 0.7f, c);
                    return Arms(V(-0.12f, -0.86f, 0.48f), V(0.22f, -0.1f, 0.97f),
                        Vector3.Lerp(V(0.14f, -0.72f, 0.62f), V(0.3f, -0.3f, 0.72f), up), Vector3.Lerp(V(-0.14f, -0.14f, 0.98f), V(-0.02f, 0.94f, 0.3f), up),
                        9f - 3f * up, -5f * up, 18f, 0f, Vector3.Lerp(V(0f, 0.25f, 1f), V(0f, 0.95f, -0.35f), up));
                }

                case Chore.Stir:
                {
                    float a = t * 2.4f, x = Sin(a), z = Mathf.Cos(a);
                    return Arms(V(-0.18f, -0.92f, 0.34f), V(0.42f + 0.1f * x, -0.05f, 0.9f + 0.1f * z), V(0.18f, -0.84f, 0.5f), V(-0.34f + 0.16f * x, 0.04f, 0.92f + 0.16f * z),
                        9f, 4f * x, 18f, 0f, V(0.12f * Sin(a + 1f), -0.3f, 1f + 0.12f * Mathf.Cos(a + 1f)));
                }

                case Chore.Sweep:
                {
                    float s = Sin(t * 2.1f);
                    return Arms(V(-0.1f + 0.16f * s, -0.62f, 0.74f), V(0.34f + 0.22f * s, 0.1f, 0.92f), V(0.2f + 0.12f * s, -0.92f, 0.24f), V(-0.18f + 0.42f * s, -0.3f, 0.84f),
                        9f, 14f * s, 14f, -10f * s, V(0.1f + 0.55f * s, -1f, 0.72f), -0.26f);
                }

                case Chore.Fork:
                {
                    float c = Mathf.Repeat(t, 3.4f) / 3.4f, up = Smooth(0.3f, 0.55f, c) - Smooth(0.75f, 1f, c);
                    return Arms(V(-0.06f, -0.7f, 0.7f), V(0.2f, 0f, 0.95f), V(0.24f, -0.95f, 0.02f), Vector3.Lerp(V(-0.1f, -0.42f, 0.8f), V(-0.12f, -0.1f, 0.95f), up),
                        16f - 10f * up, 18f - 8f * up, 12f - 8f * up, -8f, Vector3.Lerp(V(-0.45f, -0.55f, 1f), V(-0.4f, 0.12f, 1f), up), 0.32f);
                }

                case Chore.Basket:
                    return Arms(V(-0.2f, -0.9f, 0.3f), V(0.2f, 0.02f, 0.98f), V(0.2f, -0.9f, 0.3f), V(-0.2f, 0.02f, 0.98f), -3f, 0f, 0f, 0f);

                case Chore.Sack: // over the right shoulder
                    return Arms(V(-0.24f, -0.96f, 0f), V(-0.05f, -0.98f, 0.12f), V(0.16f, -0.42f, 0.88f), V(-0.1f, 0.92f, -0.34f), 6f, 3f, 4f, -6f, V(-0.1f, -0.75f, -1f));

                case Chore.Wait:
                    return Arms(V(-0.46f, -0.86f, -0.2f), V(0.62f, -0.4f, 0.42f), V(0.46f, -0.86f, -0.2f), V(-0.62f, -0.4f, 0.42f), 0f, 0f, 0f, 18f * Sin(t * 0.3f));

                case Chore.Pray:
                    return Arms(V(-0.1f, -0.88f, 0.4f), V(0.62f, 0.5f, 0.68f), V(0.1f, -0.88f, 0.4f), V(-0.62f, 0.5f, 0.68f), 4f + 2f * Sin(t * 0.5f), 0f, 20f + 5f * Sin(t * 0.37f), 0f);

                default:
                    return Arms(Vector3.down, Vector3.down, Vector3.down, Vector3.down, 0f, 0f, 0f, 0f);
            }
        }

        private static Pose Arms(Vector3 leftUpper, Vector3 leftLower, Vector3 rightUpper, Vector3 rightLower, float bend, float twist, float nod, float turn, Vector3 tool = default, float leftGrip = 0f) =>
            new Pose
            {
                LeftUpper = leftUpper, LeftLower = leftLower, RightUpper = rightUpper, RightLower = rightLower,
                Bend = bend, Twist = twist, Nod = nod, Turn = turn, Tool = tool, LeftGrip = leftGrip,
            };

        private static Vector3 Between(Vector3 rest, Vector3 raised, Vector3 struck, float up, float down) => Vector3.Lerp(Vector3.Lerp(rest, raised, up), struck, down);

        private static Vector3 Mirrored(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private static float Sin(float x) => Mathf.Sin(x);

        private static float Smooth(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));
    }
}
