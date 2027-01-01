using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The Imperial box (pulvinar): a marble temple front on a faced platform, with curtains drawn aside,
    /// a coffered ceiling, the emperor's seat on its steps and the standards of the guard.
    /// </summary>
    public sealed partial class Colosseum
    {
        private const float BoxHalf = 5.3f, BoxFront = L.ArenaB + 0.4f, BoxBack = L.ArenaB + 6.6f, BoxFloor = 4.5f, BoxCeiling = 8.15f;

        /// <summary>The middle of the Imperial box, on its floor.</summary>
        public static Vector3 ImperialBox => new Vector3(0f, BoxFloor, (BoxFront + BoxBack) * 0.5f);
        /// <summary>Behind its railing, where somebody stands who speaks to the arena.</summary>
        public static Vector3 Rostrum => new Vector3(0f, BoxFloor, BoxFront + 0.75f);

        private void BuildPulvinar()
        {
            // "Out" of this bay is away from the sand; depth 0 is the front of the platform.
            var bay = new Bay(new Vector3(0f, 0f, BoxFront), Vector3.right, Vector3.forward);
            const float deep = BoxBack - BoxFront;
            BoxPlatform(bay, deep);
            BoxRailing(bay);

            float[] columns = { -4.75f, -1.75f, 1.75f, 4.75f };
            foreach (float x in columns)
            {
                Column(bay.At(x, BoxFloor, 0.62f), 0.235f, BoxCeiling - BoxFloor, 2, YellowMarble, Quaternion.identity);
                _collision.Box(bay.At(x, BoxFloor + 1.5f, 0.62f), new Vector3(0.5f, 3f, 0.5f));
            }

            // Side walls with a walkable 1.6 m doorway at the back for the stairs, and the wall behind.
            MeshBuilder white = Mesh(Part.Marble), trim = Mesh(Part.Trim);
            white.Tint = WhiteMarble;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (BoxHalf - 0.15f);
                white.Box(bay.At(x, (BoxFloor + BoxCeiling) * 0.5f, (0.95f + deep - 2.1f) * 0.5f), new Vector3(0.3f, BoxCeiling - BoxFloor, deep - 2.1f - 0.95f));
                white.Box(bay.At(x, (BoxFloor + 2.4f + BoxCeiling) * 0.5f, deep - 1.2f), new Vector3(0.3f, BoxCeiling - BoxFloor - 2.4f, 1.8f));
                trim.Box(bay.At(x, BoxFloor + 2.46f, deep - 1.2f), new Vector3(0.44f, 0.16f, 1.95f));
                trim.Box(bay.At(x, (BoxFloor + BoxCeiling) * 0.5f, 0.95f), new Vector3(0.44f, BoxCeiling - BoxFloor, 0.3f)); // the pilaster behind the corner column
                _collision.BoxBetween(new Vector3(s > 0f ? BoxHalf - 0.3f : -BoxHalf, BoxFloor, BoxFront + 0.3f), new Vector3(s > 0f ? BoxHalf : -BoxHalf + 0.3f, BoxCeiling + 0.7f, BoxBack - 2.1f));
            }

            white.Tint = PurpleMarble * 0.62f; // in the shade of the roof
            white.Box(bay.At(0f, (BoxFloor + BoxCeiling) * 0.5f, deep - 0.15f), new Vector3(BoxHalf * 2f, BoxCeiling - BoxFloor, 0.3f));
            white.Tint = Color.white;
            _collision.BoxBetween(new Vector3(-BoxHalf, BoxFloor, BoxBack - 0.3f), new Vector3(BoxHalf, BoxCeiling + 0.7f, BoxBack));
            // Front railing collision so the player stays safely inside the box.
            _collision.BoxBetween(new Vector3(-BoxHalf + 0.2f, BoxFloor, BoxFront), new Vector3(BoxHalf - 0.2f, BoxFloor + 1.03f, BoxFront + 0.28f));

            float top = Entablature(bay, BoxHalf - 0.12f, BoxCeiling, 0.3f, deep, 0.78f, PurpleMarble);
            Pediment(bay, BoxHalf + 0.05f, top, 1.5f, 0.12f, deep + 0.1f, 0.4f);
            BoxCoffers(bay, deep);
            BoxHangings(bay, columns, deep);
            BoxThrone(bay, deep);
            foreach (float x in new[] { -3.95f, 3.95f })
            {
                Standard(bay.At(x, BoxFloor, 1.35f), true);
            }

            foreach (float x in new[] { -2.55f, 2.55f })
            {
                Standard(bay.At(x, BoxFloor, 1.35f), false);
            }
        }

        /// <summary>The platform: a moulded foot and top, and slabs of coloured marble set in white between flat pilasters.</summary>
        private void BoxPlatform(Bay bay, float deep)
        {
            MeshBuilder white = Mesh(Part.Marble), trim = Mesh(Part.Trim);
            float foot = L.PodiumHeight, tall = BoxFloor - foot;
            white.Box(bay.At(0f, foot + tall * 0.5f, deep * 0.5f + 0.06f), new Vector3(BoxHalf * 2f - 0.12f, tall, deep - 0.12f));
            _collision.BoxBetween(new Vector3(-BoxHalf, foot, BoxFront), new Vector3(BoxHalf, BoxFloor, BoxBack));
            trim.Box(bay.At(0f, foot + 0.12f, deep * 0.5f), new Vector3(BoxHalf * 2f + 0.16f, 0.24f, deep + 0.16f));
            trim.Box(bay.At(0f, foot + 0.29f, deep * 0.5f), new Vector3(BoxHalf * 2f + 0.06f, 0.1f, deep + 0.06f));
            trim.Box(bay.At(0f, BoxFloor - 0.27f, deep * 0.5f), new Vector3(BoxHalf * 2f + 0.06f, 0.08f, deep + 0.06f));
            trim.Box(bay.At(0f, BoxFloor - 0.16f, deep * 0.5f), new Vector3(BoxHalf * 2f + 0.2f, 0.14f, deep + 0.2f));
            trim.Box(bay.At(0f, BoxFloor - 0.045f, deep * 0.5f), new Vector3(BoxHalf * 2f + 0.34f, 0.09f, deep + 0.34f));

            const int panels = 5;
            Color[] kinds = { YellowMarble, Porphyry, GreenMarble, Porphyry, YellowMarble };
            float wide = BoxHalf * 2f / panels, low = foot + 0.42f, high = BoxFloor - 0.4f;
            for (int i = 0; i <= panels; i++)
            {
                trim.Box(bay.At(Mathf.Clamp(-BoxHalf + i * wide, -BoxHalf + 0.17f, BoxHalf - 0.17f), (low + high) * 0.5f, 0.04f), new Vector3(0.32f, high - low + 0.14f, 0.12f));
            }

            for (int i = 0; i < panels; i++)
            {
                float x = -BoxHalf + (i + 0.5f) * wide;
                white.Tint = kinds[i];
                white.Box(bay.At(x, (low + high) * 0.5f, 0.05f), new Vector3(wide - 0.62f, high - low - 0.12f, 0.06f));
                if (i % 2 == 0)
                {
                    // A disc of porphyry in the yellow and green slabs.
                    white.Tint = Porphyry;
                    white.Cylinder(bay.At(x, (low + high) * 0.5f, 0.05f), -bay.Out, 0.36f, 0.36f, 0.05f, 24);
                    white.Tint = WhiteMarble;
                    for (int k = 0; k < 24; k++)
                    {
                        float a0 = k * Mathf.PI / 12f, a1 = (k + 1) * Mathf.PI / 12f;
                        Vector3 P(float a, float r, float d) => bay.At(x + Mathf.Cos(a) * r, (low + high) * 0.5f + Mathf.Sin(a) * r, d);
                        white.Block(P(a0, 0.36f, -0.01f), P(a1, 0.36f, -0.01f), P(a1, 0.42f, -0.01f), P(a0, 0.42f, -0.01f), P(a0, 0.36f, 0.05f), P(a1, 0.36f, 0.05f), P(a1, 0.42f, 0.05f), P(a0, 0.42f, 0.05f));
                    }
                }
            }

            white.Tint = Color.white;
        }

        /// <summary>A railing of marble lattice between posts: from the sand one sees through it to who sits there.</summary>
        private void BoxRailing(Bay bay)
        {
            MeshBuilder white = Mesh(Part.Marble), trim = Mesh(Part.Trim);
            const int bays = 8;
            const float half = BoxHalf - 0.2f, tall = 0.95f, depth = 0.13f;
            float y = BoxFloor, wide = half * 2f / bays;
            trim.Box(bay.At(0f, y + 0.05f, depth), new Vector3(half * 2f, 0.1f, 0.24f));
            trim.Box(bay.At(0f, y + tall + 0.02f, depth), new Vector3(half * 2f + 0.08f, 0.1f, 0.28f));
            for (int i = 0; i <= bays; i++)
            {
                white.Box(bay.At(-half + i * wide, y + tall * 0.5f, depth), new Vector3(0.16f, tall, 0.2f));
            }

            for (int i = 0; i < bays; i++)
            {
                float x = -half + (i + 0.5f) * wide, w = wide - 0.16f, h = tall - 0.15f, middle = y + 0.1f + h * 0.5f;
                float turn = Mathf.Atan2(h, w) * Mathf.Rad2Deg, length = Mathf.Sqrt(w * w + h * h);
                white.Box(bay.At(x, middle, depth), new Vector3(length, 0.065f, 0.07f), Quaternion.Euler(0f, 0f, turn));
                white.Box(bay.At(x, middle, depth), new Vector3(length, 0.065f, 0.068f), Quaternion.Euler(0f, 0f, -turn));
                white.Box(bay.At(x, middle, depth), new Vector3(0.06f, h, 0.066f));
                white.Box(bay.At(x, middle, depth), new Vector3(w, 0.06f, 0.064f));
                Mesh(Part.Gold).Cylinder(bay.At(x, middle, depth - 0.02f), -bay.Out, 0.085f, 0.06f, 0.05f, 10);
            }
        }

        private void BoxCoffers(Bay bay, float deep)
        {
            MeshBuilder white = Mesh(Part.Marble), trim = Mesh(Part.Trim);
            float y = BoxCeiling, half = BoxHalf - 0.3f;
            white.Tint = Color.white * 0.45f;
            white.Box(bay.At(0f, y - 0.01f, deep * 0.5f + 0.3f), new Vector3(half * 2f, 0.05f, deep - 0.8f));
            white.Tint = Color.white * 0.66f;
            for (int i = 0; i <= 8; i++)
            {
                white.Box(bay.At(Mathf.Lerp(-half, half, i / 8f), y - 0.1f, deep * 0.5f + 0.3f), new Vector3(0.2f, 0.16f, deep - 0.8f));
            }

            for (int i = 0; i <= 4; i++)
            {
                white.Box(bay.At(0f, y - 0.09f, Mathf.Lerp(0.95f, deep - 0.4f, i / 4f)), new Vector3(half * 2f, 0.14f, 0.2f));
            }

            white.Tint = Color.white;
            for (int i = 0; i < 8; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    Mesh(Part.Gold).Cylinder(bay.At(Mathf.Lerp(-half, half, (i + 0.5f) / 8f), y - 0.03f, Mathf.Lerp(0.95f, deep - 0.4f, (k + 0.5f) / 4f)), Vector3.down, 0.15f, 0.06f, 0.05f, 8);
                }
            }
        }

        private void BoxHangings(Bay bay, float[] columns, float deep)
        {
            float rail = BoxCeiling - 0.28f, drop = rail - BoxFloor - 0.06f;
            for (int i = 0; i < columns.Length - 1; i++)
            {
                float a = columns[i] + 0.3f, b = columns[i + 1] - 0.3f, wide = (b - a) * 0.46f;
                Swag(bay, a - 0.1f, b + 0.1f, BoxCeiling - 0.03f, 0.72f, 0.72f, Purple);
                // A curtain drawn to each column and tied there.
                HangCloth(bay, a + wide * 0.5f, rail, 0.98f, wide, drop, 4, Purple * 0.85f, pole: false, tied: 0.6f, side: -1f);
                HangCloth(bay, b - wide * 0.5f, rail, 0.98f, wide, drop, 4, Purple * 0.85f, pole: false, tied: 0.6f, side: 1f);
            }

            // A hanging behind the seat, and a carpet from it to the railing.
            HangCloth(bay, 0f, BoxCeiling - 0.35f, deep - 0.5f, 3.0f, BoxCeiling - BoxFloor - 0.45f, 9, Purple * 0.7f);
            foreach (float x in new[] { -3.4f, 3.4f })
            {
                HangCloth(bay, x, BoxCeiling - 0.35f, deep - 0.42f, 1.9f, BoxCeiling - BoxFloor - 0.45f, 6, Madder * 0.6f);
            }

            MeshBuilder cloth = Mesh(Part.Cloth);
            cloth.Tint = Purple * 0.8f;
            cloth.Box(bay.At(0f, BoxFloor + 0.012f, 2.0f), new Vector3(1.5f, 0.02f, 3.1f));
            // The emperor's colours over the middle of the railing.
            cloth.Tint = Color.white;
            foreach (float x in new[] { -3.72f, 3.72f })
            {
                HangCloth(bay, x, BoxFloor + 0.9f, -0.12f, 0.8f, 1.75f, 3, Purple, pole: true);
            }
        }

        /// <summary>A broad seat of marble with a cushion, on two steps, a footstool before it.</summary>
        private void BoxThrone(Bay bay, float deep)
        {
            MeshBuilder white = Mesh(Part.Marble), gold = Mesh(Part.Gold), cloth = Mesh(Part.Cloth);
            float z = deep - 1.55f, y = BoxFloor;
            white.Tint = WhiteMarble * 0.9f;
            white.Box(bay.At(0f, y + 0.08f, z + 0.1f), new Vector3(3.0f, 0.16f, 2.0f));
            white.Box(bay.At(0f, y + 0.24f, z + 0.25f), new Vector3(2.2f, 0.16f, 1.5f));
            _collision.Box(bay.At(0f, y + 0.08f, z + 0.1f), new Vector3(3.0f, 0.16f, 2.0f));
            _collision.Box(bay.At(0f, y + 0.24f, z + 0.25f), new Vector3(2.2f, 0.16f, 1.5f));
            y += 0.32f;
            _collision.Box(bay.At(0f, y + 0.75f, z + 0.25f), new Vector3(1.25f, 1.5f, 0.75f));
            white.Box(bay.At(0f, y + 0.2f, z + 0.22f), new Vector3(0.95f, 0.4f, 0.62f));
            white.Box(bay.At(0f, y + 0.75f, z + 0.52f), new Vector3(1.05f, 1.5f, 0.14f));
            foreach (float s in new[] { -1f, 1f })
            {
                white.Box(bay.At(s * 0.53f, y + 0.36f, z + 0.2f), new Vector3(0.13f, 0.72f, 0.72f));
                white.Cylinder(bay.At(s * 0.53f - 0.075f, y + 0.72f, z - 0.12f), bay.Along, 0.085f, 0.085f, 0.15f, 12);
                gold.Lathe(bay.At(s * 0.47f, y + 1.5f, z + 0.52f), new[] { new Vector2(0.05f, 0f), new Vector2(0.03f, 0.05f), new Vector2(0.07f, 0.12f), new Vector2(0.05f, 0.19f), new Vector2(0f, 0.22f) }, 10);
            }

            white.Tint = Color.white;
            cloth.Tint = Purple;
            cloth.Box(bay.At(0f, y + 0.45f, z + 0.18f), new Vector3(0.88f, 0.1f, 0.6f));
            cloth.Box(bay.At(0f, y + 0.95f, z + 0.43f), new Vector3(0.78f, 0.8f, 0.05f));
            cloth.Tint = Color.white;
        }

        /// <summary>A standard of the guard: a shaft with wreaths and discs, an eagle on top or a cross-bar with a small flag.</summary>
        private void Standard(Vector3 foot, bool eagle)
        {
            MeshBuilder wood = Mesh(Part.Wood), gold = Mesh(Part.Gold);
            Vector3 front = Vector3.back, right = Vector3.right;
            const float tall = 2.75f;
            Mesh(Part.Marble).Box(foot + Vector3.up * 0.09f, new Vector3(0.42f, 0.18f, 0.42f));
            wood.Tint = OldOak * 0.8f;
            wood.Cylinder(foot, Vector3.up, 0.028f, 0.022f, tall, 8);
            wood.Tint = Color.white;
            for (int i = 0; i < (eagle ? 2 : 4); i++)
            {
                Vector3 at = foot + Vector3.up * (tall - 0.75f - i * 0.27f);
                gold.Cylinder(at + front * 0.02f, front, 0.105f, 0.085f, 0.04f, 14);
                gold.Cylinder(at + front * 0.055f, front, 0.045f, 0.02f, 0.03f, 10);
            }

            Wreath(gold, foot + Vector3.up * (tall - 0.4f), right, front, 0.13f);
            if (!eagle)
            {
                gold.Box(foot + Vector3.up * tall, new Vector3(0.62f, 0.05f, 0.05f));
                gold.Lathe(foot + Vector3.up * tall, new[] { new Vector2(0.03f, 0f), new Vector2(0.06f, 0.08f), new Vector2(0.02f, 0.2f), new Vector2(0f, 0.34f) }, 8);
                HangCloth(new Bay(foot, right, -front), 0f, tall - 0.03f, -0.05f, 0.52f, 0.5f, 2, Madder, pole: false);
                return;
            }

            // The eagle: a body leaning forward, a head turned aside, a tail, and wings raised.
            Vector3 perch = foot + Vector3.up * (tall + 0.05f);
            gold.Box(perch - Vector3.up * 0.03f, new Vector3(0.26f, 0.06f, 0.12f));
            gold.Ellipsoid(perch + Vector3.up * 0.17f, new Vector3(0.075f, 0.14f, 0.085f), 6, 10);
            gold.Ellipsoid(perch + Vector3.up * 0.335f + right * 0.015f + front * 0.03f, new Vector3(0.042f, 0.05f, 0.048f), 5, 8);
            gold.Block(perch + new Vector3(0.05f, 0.35f, -0.05f), perch + new Vector3(0.05f, 0.32f, -0.05f), perch + new Vector3(0.05f, 0.32f, -0.02f), perch + new Vector3(0.05f, 0.35f, -0.02f),
                perch + new Vector3(0.115f, 0.315f, -0.04f), perch + new Vector3(0.115f, 0.31f, -0.04f), perch + new Vector3(0.115f, 0.31f, -0.035f), perch + new Vector3(0.115f, 0.315f, -0.035f));
            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 5; i++)
                {
                    // Feathers fan from the shoulder: the first almost upright, the last pointing down.
                    float a = Mathf.Lerp(28f, 112f, i / 4f) * Mathf.Deg2Rad, length = Mathf.Lerp(0.46f, 0.24f, i / 4f);
                    Vector3 way = right * (Mathf.Sin(a) * s) + Vector3.up * Mathf.Cos(a), wide = Vector3.Cross(front, way) * 0.036f;
                    Vector3 root = perch + Vector3.up * 0.23f + right * (0.05f * s) + front * (0.012f * i), tip = root + way * length;
                    Vector3 thick = front * 0.012f;
                    gold.Block(root - wide + thick, root + wide + thick, tip + wide * 0.6f + thick, tip - wide * 0.6f + thick, root - wide - thick, root + wide - thick, tip + wide * 0.6f - thick, tip - wide * 0.6f - thick);
                }
            }
        }
    }
}
