using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>What stands in rooms. Each piece is built at a spot of the present space and looks towards its own +Z.</summary>
    public abstract partial class MedievalPlace
    {
        private List<Vector3> _wicks = new List<Vector3>();
        private List<(Vector3 at, float radius, float reach, float power, bool flames, bool outside)> _fires =
            new List<(Vector3, float, float, float, bool, bool)>();
        private readonly List<Light> _torches = new List<Light>();
        private Transform _weaponProps;

        /// <summary>Additive, for flames; null: fires only shine.</summary>
        protected virtual Material FireMaterial => null;
        /// <summary>Real shields, swords and polearms for walls and racks; without them, plain ones are drawn.</summary>
        protected virtual GameObject[] WallShields => null;
        protected virtual GameObject[] RackSwords => null;
        protected virtual GameObject[] RackSpears => null;
        /// <summary>The fires out of doors.</summary>
        protected IReadOnlyList<Light> Torches => _torches;
        protected Transform WeaponProps => _weaponProps != null ? _weaponProps : (_weaponProps = Group("WeaponProps"));

        private void ForgetFires()
        {
            _wicks.Clear();
            _fires.Clear();
            _torches.Clear();
            _weaponProps = null;
        }

        protected void Piece(Vector3 at, float yaw, Action build) => Within(at, Quaternion.Euler(0f, yaw, 0f), build);

        // ------------------------------------------------------------------ light

        /// <summary>A fire in the present space: its flames (unless it is only a candle's light) and how far and strongly it shines.</summary>
        protected void Burn(Vector3 at, float radius, float reach, float power, bool flames = true, bool outside = false) =>
            _fires.Add((_place.MultiplyPoint3x4(at), radius, reach, power, flames, outside));

        protected void BuildFires(Transform parent = null)
        {
            Transform root = Group("Fires");
            root.SetParent(parent != null ? parent : _generated, false);
            foreach ((Vector3 at, float radius, float reach, float power, bool flames, bool outside) in _fires)
            {
                if (flames && FireMaterial != null)
                {
                    Thicken(Flames.Fire(root, at, radius, FireMaterial), radius);
                }

                Light light = Flames.Glow(root, at + Vector3.up * (flames ? radius * 2f : 0.05f), radius);
                light.range = reach;
                light.intensity = power;
                if (light.TryGetComponent(out FireFlicker flicker))
                {
                    // Reads the brightness it is given here as its own.
                    flicker.enabled = false;
                    DestroyImmediate(flicker);
                    light.gameObject.AddComponent<FireFlicker>();
                }

                if (outside)
                {
                    _torches.Add(light);
                }
            }

            MarkDontSave(root.gameObject);
        }

        /// <summary>
        /// Flames that hold together: these fires are small next to a brazier of the arena, and seen by
        /// day, where a few sparks this far apart would not show.
        /// </summary>
        private static void Thicken(ParticleSystem fire, float radius)
        {
            ParticleSystem.MainModule main = fire.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f + radius * 1.8f, 0.25f + radius * 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(radius * 1.6f, radius * 2.6f);
            ParticleSystem.EmissionModule emission = fire.emission;
            emission.rateOverTime = 75f;
        }

        /// <summary>A torch in an iron ring on a wall that faces +Z of the present space.</summary>
        protected void Torch(Vector3 at, float reach = 8f, float power = 2.4f, bool outside = false)
        {
            Fine(Part.Iron).Box(at + new Vector3(-0.05f, -0.16f, 0f), at + new Vector3(0.05f, 0.12f, 0.03f), Dye(Color.white));
            Fine(Part.Iron).Beam(at, at + new Vector3(0f, 0.02f, 0.2f), 0.03f, 0.03f, Vector3.up, Dye(Color.white));
            Fine(Part.Iron).Lathe(at + new Vector3(0f, 0f, 0.2f), new[] { new Vector2(0.045f, -0.02f), new Vector2(0.055f, 0f), new Vector2(0.045f, 0.02f) }, 8, Dye(Color.white));
            Fine(Part.Timber).Log(at + new Vector3(0f, -0.3f, 0.15f), at + new Vector3(0f, 0.2f, 0.22f), 0.022f, 0.035f, 7, Tone(1.1f), Next(0f, 9f));
            Fine(Part.Goods).Stone(at + new Vector3(0f, 0.22f, 0.22f), new Vector3(0.05f, 0.07f, 0.05f), Next(0f, 9f), Dye(new Color(0.16f, 0.1f, 0.07f)), 4);
            Burn(at + new Vector3(0f, 0.26f, 0.23f), 0.075f, reach, power, true, outside);
        }

        /// <summary>A wax candle; its flame is drawn with all the others by <see cref="BuildWicks"/>.</summary>
        protected void Candle(Vector3 at, float tall = 0.16f)
        {
            Fine(Part.Goods).Log(at, at + Vector3.up * tall, 0.018f, 0.016f, 7, Dye(new Color(2f, 1.9f, 1.55f)));
            _wicks.Add(_place.MultiplyPoint3x4(at + Vector3.up * (tall + 0.045f)));
        }

        /// <summary>A wheel of candles on a chain.</summary>
        protected void Chandelier(Vector3 at, float radius, float chain, float reach, float power)
        {
            const int candles = 8;
            for (int i = 0; i < candles; i++)
            {
                float a = i * Mathf.PI * 2f / candles, b = (i + 1) * Mathf.PI * 2f / candles;
                Vector3 p = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius, q = at + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * radius;
                Beam(p, q, 0.09f, 0.07f, Vector3.up, Tone(1.1f));
                Fine(Part.Iron).Beam(p, at + Vector3.up * 0.75f, 0.018f, 0.018f, Vector3.up, Dye(Color.white));
                Candle(p + Vector3.up * 0.04f, 0.13f);
            }

            foreach (float a in new[] { 0f, 90f })
            {
                Vector3 arm = Quaternion.Euler(0f, a, 0f) * Vector3.right * radius;
                Beam(at - arm, at + arm, 0.08f, 0.06f, Vector3.up, Tone(1f));
            }

            Fine(Part.Iron).Log(at + Vector3.up * 0.75f, at + Vector3.up * chain, 0.018f, 0.018f, 6, Dye(Color.white));
            Burn(at + Vector3.up * 0.2f, 0.1f, reach, power, false);
        }

        /// <summary>The flames of all candles: two crossed cards each, in one mesh.</summary>
        protected void BuildWicks(Transform parent = null)
        {
            if (_wicks.Count == 0 || FireMaterial == null)
            {
                return;
            }

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color32>();
            var triangles = new List<int>();
            foreach (Vector3 at in _wicks)
            {
                foreach (Vector3 side in new[] { Vector3.right * 0.03f, Vector3.forward * 0.03f })
                {
                    int i = vertices.Count;
                    Vector3 up = Vector3.up * 0.065f;
                    vertices.AddRange(new[] { at - side - up, at + side - up, at + side + up, at - side + up });
                    uvs.AddRange(new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
                    for (int k = 0; k < 4; k++)
                    {
                        colors.Add(new Color32(255, 190, 95, 255));
                    }

                    triangles.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2, i, i + 1, i + 2, i, i + 2, i + 3 });
                }
            }

            var mesh = new Mesh { name = "Town_Wicks", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            _ownedMeshes.Add(mesh);
            Plant("CandleFlames", mesh, FireMaterial, parent != null ? parent : _generated);
        }

        /// <summary>A fireplace whose back is on the wall at z = 0, its hood going up to <paramref name="ceiling"/>.</summary>
        protected void Hearth(Vector3 at, float yaw, float wide, float ceiling, float reach, float power, bool cauldron = false)
        {
            const float deep = 0.75f, mouth = 1.25f;
            Piece(at, yaw, () =>
            {
                TownMesh stone = Fine(Part.StoneWall);
                float half = wide * 0.5f, inner = half - 0.32f;
                foreach (float x in new[] { -1f, 1f })
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float w = i % 2 == 0 ? 0f : 0.05f, y = mouth * i / 4f;
                        stone.Box(new Vector3(x < 0f ? -half - w : inner, y, 0f), new Vector3(x < 0f ? -inner : half + w, y + mouth / 4f - 0.01f, deep + w * 0.5f), Tone(1.2f, 0.12f), Next(0f, 5f));
                    }
                }

                stone.Box(new Vector3(-half - 0.1f, mouth, 0f), new Vector3(half + 0.1f, mouth + 0.26f, deep + 0.1f), Tone(1.3f, 0.05f));
                stone.Beam(new Vector3(0f, mouth + 0.26f, deep * 0.5f), new Vector3(0f, ceiling, deep * 0.36f), wide, deep, Vector3.forward, Tone(1.05f), 0f, 0.72f);
                stone.Box(new Vector3(-half, -0.02f, 0f), new Vector3(half, 0.07f, deep + 0.45f), Tone(0.9f));
                Fine(Part.Rock).Quad(new Vector3(-inner, 0f, 0.06f), new Vector3(inner, 0f, 0.06f), new Vector3(inner, mouth, 0.06f), new Vector3(-inner, mouth, 0.06f), Tone(0.3f));
                foreach ((float x, float y, float turn) in new[] { (-0.1f, 0.15f, 8f), (0.12f, 0.16f, -12f), (0f, 0.27f, 3f) })
                {
                    Vector3 way = Quaternion.Euler(0f, turn, 0f) * Vector3.right * inner * 0.75f;
                    Fine(Part.Bark).Log(new Vector3(x, y, 0.36f) - way, new Vector3(x, y, 0.36f + turn * 0.008f) + way, 0.07f, 0.06f, 7, Tone(0.6f), Next(0f, 9f), 0f, Tone(1.3f));
                }

                if (cauldron)
                {
                    Cauldron(new Vector3(0f, 0.52f, 0.42f), 0.27f);
                    Fine(Part.Iron).Log(new Vector3(0f, 0.95f, 0.42f), new Vector3(0f, mouth, 0.42f), 0.014f, 0.014f, 6, Dye(Color.white));
                }

                Solid(_colStone, new Vector3(-half, 0f, 0f), new Vector3(half, ceiling, deep));
                Burn(new Vector3(0f, 0.16f, 0.38f), 0.3f, reach, power);
            });
        }

        protected void Cauldron(Vector3 at, float r) =>
            Fine(Part.Iron).Lathe(at, new[] { new Vector2(0.01f, 0f), new Vector2(r * 0.7f, r * 0.12f), new Vector2(r, r * 0.6f), new Vector2(r * 0.96f, r * 1.05f), new Vector2(r * 0.8f, r * 1.3f), new Vector2(r * 0.92f, r * 1.42f), new Vector2(r * 0.76f, r * 1.4f), new Vector2(r * 0.74f, r * 1.1f), new Vector2(0.01f, r * 1.1f) }, 16, Dye(Color.white));

        // ------------------------------------------------------------------ tables, chairs, chests, shelves

        /// <summary>A trestle table along X, with a bench on each side.</summary>
        protected void Table(Vector3 at, float yaw, float length, float wide = 0.9f, bool benches = true, bool laid = true)
        {
            Piece(at, yaw, () =>
            {
                float half = length * 0.5f;
                for (int i = 0; i < 4; i++)
                {
                    float z = wide * ((i + 0.5f) / 4f - 0.5f);
                    Fine(Part.WoodPlanks).Beam(new Vector3(-half, 0.77f, z), new Vector3(half, 0.77f, z), wide / 4f - 0.006f, 0.055f, Vector3.up, Tone(1.15f, 0.1f), Next(0f, 9f));
                }

                foreach (float x in new[] { -half + 0.4f, half - 0.4f })
                {
                    foreach (float z in new[] { -1f, 1f })
                    {
                        Beam(new Vector3(x, 0f, z * wide * 0.42f), new Vector3(x, 0.74f, z * wide * 0.2f), 0.09f, 0.08f, Vector3.right, Tone(1f));
                    }

                    Beam(new Vector3(x, 0.71f, -wide * 0.44f), new Vector3(x, 0.71f, wide * 0.44f), 0.08f, 0.07f, Vector3.up, Tone(1f));
                }

                Beam(new Vector3(-half + 0.4f, 0.32f, 0f), new Vector3(half - 0.4f, 0.32f, 0f), 0.1f, 0.05f, Vector3.forward, Tone(1f));
                Solid(_colWood, new Vector3(-half, 0f, -wide * 0.5f), new Vector3(half, 0.8f, wide * 0.5f));
                if (benches)
                {
                    Bench(new Vector3(0f, 0f, wide * 0.5f + 0.36f), 0f, length - 0.2f);
                    Bench(new Vector3(0f, 0f, -wide * 0.5f - 0.36f), 0f, length - 0.2f);
                }

                if (laid)
                {
                    int places = Mathf.Max(1, Mathf.RoundToInt(length / 0.85f));
                    for (int i = 0; i < places; i++)
                    {
                        float x = Mathf.Lerp(-half + 0.4f, half - 0.4f, places == 1 ? 0.5f : i / (places - 1f));
                        foreach (float z in new[] { -0.27f, 0.27f })
                        {
                            Fine(Part.Goods).Lathe(new Vector3(x + Next(-0.04f, 0.04f), 0.798f, z), new[] { new Vector2(0.001f, 0f), new Vector2(0.09f, 0f), new Vector2(0.115f, 0.022f), new Vector2(0.09f, 0.014f), new Vector2(0.001f, 0.01f) }, 14, Dye(new Color(0.95f, 0.72f, 0.5f)));
                            if (_detail.Next(3) > 0)
                            {
                                Mug(new Vector3(x + 0.17f, 0.798f, z * 0.8f));
                            }
                        }

                        switch (i % 3)
                        {
                            case 0: Loaf(new Vector3(x, 0.8f, 0f), Next(0f, 90f), 0.13f); break;
                            case 1: Candle(new Vector3(x, 0.798f, 0f), 0.2f); break;
                            default: Pot(new Vector3(x, 0.798f, 0f), 0.11f, 1); break;
                        }
                    }
                }
            });
        }

        protected void Mug(Vector3 at) => Fine(Part.Timber).Lathe(at, new[] { new Vector2(0.001f, 0f), new Vector2(0.045f, 0f), new Vector2(0.04f, 0.11f), new Vector2(0.032f, 0.11f), new Vector2(0.03f, 0.03f), new Vector2(0.001f, 0.03f) }, 9, Tone(1.6f));

        protected void Bench(Vector3 at, float yaw, float length)
        {
            Piece(at, yaw, () =>
            {
                float half = length * 0.5f;
                Beam(new Vector3(-half, 0.44f, 0f), new Vector3(half, 0.44f, 0f), 0.28f, 0.055f, Vector3.up, Tone(1.3f));
                foreach (float x in new[] { -half + 0.3f, half - 0.3f })
                {
                    Beam(new Vector3(x, 0f, 0f), new Vector3(x, 0.42f, 0f), 0.24f, 0.06f, Vector3.right, Tone(1.1f));
                }

                Solid(_colWood, new Vector3(-half, 0f, -0.14f), new Vector3(half, 0.47f, 0.14f));
            });
        }

        /// <summary>A chair with a tall back; a lord's one has arms, a cushion and a carved top.</summary>
        protected void Chair(Vector3 at, float yaw, bool lord = false)
        {
            Piece(at, yaw, () =>
            {
                float half = lord ? 0.38f : 0.23f, back = lord ? 1.75f : 1.0f, seat = lord ? 0.52f : 0.46f;
                foreach (float x in new[] { -half, half })
                {
                    Beam(new Vector3(x, 0f, half), new Vector3(x, lord ? seat + 0.28f : seat, half), 0.07f, 0.07f, Vector3.forward, Tone(1f));
                    Beam(new Vector3(x, 0f, -half), new Vector3(x, back, -half - 0.06f), 0.08f, 0.07f, Vector3.forward, Tone(1f));
                    if (lord)
                    {
                        Beam(new Vector3(x, seat + 0.3f, -half), new Vector3(x, seat + 0.3f, half + 0.06f), 0.11f, 0.05f, Vector3.up, Tone(1.1f));
                        Fine(Part.Goods).Stone(new Vector3(x, back + 0.05f, -half - 0.06f), Vector3.one * 0.065f, 1f, Dye(new Color(1.5f, 1.05f, 0.4f)), 5, 0f);
                    }
                }

                Fine(Part.WoodPlanks).Box(new Vector3(-half, seat - 0.05f, -half), new Vector3(half, seat, half + 0.03f), Tone(1.2f));
                Fine(Part.WoodPlanks).Beam(new Vector3(0f, seat + 0.12f, -half - 0.02f), new Vector3(0f, back - 0.04f, -half - 0.06f), half * 2f - 0.05f, 0.035f, Vector3.forward, Tone(1.05f), Next(0f, 9f));
                if (lord)
                {
                    Fine(Part.ClothRed).Box(new Vector3(-half + 0.05f, seat, -half + 0.03f), new Vector3(half - 0.05f, seat + 0.08f, half), Dye(Color.white * 1.2f));
                    Fine(Part.ClothRed).Beam(new Vector3(0f, seat + 0.25f, -half + 0.02f), new Vector3(0f, back - 0.2f, -half - 0.02f), half * 2f - 0.2f, 0.03f, Vector3.forward, Dye(Color.white * 1.2f));
                    Triangle(Fine(Part.WoodPlanks), new Vector3(-half, back - 0.02f, -half - 0.05f), new Vector3(half, back - 0.02f, -half - 0.05f), new Vector3(0f, back + 0.32f, -half - 0.05f), Tone(1.2f));
                }

                Solid(_colWood, new Vector3(-half, 0f, -half), new Vector3(half, seat, half));
                Solid(_colWood, new Vector3(-half, seat, -half - 0.08f), new Vector3(half, back, -half + 0.02f));
            });
        }

        protected void Chest(Vector3 at, float yaw, float wide = 1f)
        {
            Piece(at, yaw, () =>
            {
                float half = wide * 0.5f;
                const float deep = 0.27f, tall = 0.42f;
                Fine(Part.WoodPlanks).Box(new Vector3(-half, 0.04f, -deep), new Vector3(half, tall, deep), Tone(0.95f), Next(0f, 9f));
                Sheet(Fine(Part.WoodPlanks), 1, 8, (u, v) => new Vector3((u - 0.5f) * (wide + 0.04f), tall + Mathf.Sin(v * Mathf.PI) * 0.15f, (v - 0.5f) * (deep * 2f + 0.03f)), Tone(1.05f), Vector3.up);
                foreach (float x in new[] { -1f, 1f })
                {
                    Fine(Part.WoodPlanks).Surface(1, 8, (u, v) => new Vector3(x * half, tall + u * Mathf.Sin(v * Mathf.PI) * 0.15f, (v - 0.5f) * deep * 2f), (_, __) => Tone(0.9f), x > 0f);
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 On(float v) => new Vector3(x * half * 0.6f, tall + 0.006f + Mathf.Sin(v * Mathf.PI) * 0.15f, (v - 0.5f) * (deep * 2f + 0.04f));
                        Fine(Part.Iron).Beam(On(i / 6f), On((i + 1f) / 6f), 0.05f, 0.014f, Vector3.up, Dye(Color.white));
                    }

                    Fine(Part.Iron).Box(new Vector3(x * half * 0.6f - 0.025f, 0.04f, deep - 0.005f), new Vector3(x * half * 0.6f + 0.025f, tall, deep + 0.012f), Dye(Color.white));
                }

                Fine(Part.Iron).Box(new Vector3(-0.06f, tall - 0.13f, deep), new Vector3(0.06f, tall + 0.02f, deep + 0.025f), Dye(Color.white * 1.4f));
                Solid(_colWood, new Vector3(-half, 0f, -deep), new Vector3(half, tall + 0.12f, deep));
            });
        }

        /// <summary>Shelves against a wall, with pots and jars, or books and scrolls.</summary>
        protected void Shelves(Vector3 at, float yaw, float wide, bool books)
        {
            Piece(at, yaw, () =>
            {
                float half = wide * 0.5f;
                const float deep = 0.34f, tall = 1.95f;
                foreach (float x in new[] { -half, half })
                {
                    Fine(Part.WoodPlanks).Box(new Vector3(x - 0.025f, 0f, 0f), new Vector3(x + 0.025f, tall, deep), Tone(1f), Next(0f, 9f));
                }

                Fine(Part.WoodPlanks).Box(new Vector3(-half, 0.05f, 0f), new Vector3(half, tall, 0.02f), Tone(0.6f), Next(0f, 9f));
                foreach (float y in new[] { 0.1f, 0.56f, 1.02f, 1.48f, 1.93f })
                {
                    Fine(Part.WoodPlanks).Beam(new Vector3(-half, y, deep * 0.5f), new Vector3(half, y, deep * 0.5f), deep, 0.035f, Vector3.up, Tone(1.15f), Next(0f, 9f));
                    if (y > 1.9f)
                    {
                        continue;
                    }

                    for (float x = -half + 0.08f; x < half - 0.12f;)
                    {
                        if (books)
                        {
                            float w = Next(0.035f, 0.075f), h = Next(0.22f, 0.33f);
                            if (_detail.Next(6) > 0)
                            {
                                Color hide = _detail.Next(4) switch { 0 => new Color(0.5f, 0.16f, 0.12f), 1 => new Color(0.18f, 0.26f, 0.2f), 2 => new Color(0.5f, 0.36f, 0.2f), _ => new Color(0.26f, 0.18f, 0.13f) };
                                Fine(Part.Goods).Box(new Vector3(x, y + 0.02f, 0.05f), new Vector3(x + w, y + 0.02f + h, 0.27f), Dye(hide * Next(0.9f, 1.4f)));
                            }

                            x += w + 0.004f;
                        }
                        else
                        {
                            float r = Next(0.06f, 0.1f);
                            Pot(new Vector3(x + r, y + 0.02f, deep * 0.5f), r, _detail.Next(2));
                            x += r * 2f + Next(0.03f, 0.14f);
                        }
                    }
                }

                Solid(_colWood, new Vector3(-half, 0f, 0f), new Vector3(half, tall, deep));
            });
        }

        // ------------------------------------------------------------------ beds

        /// <summary>A soldier's bed two high, head at -X.</summary>
        protected void Bunk(Vector3 at, float yaw)
        {
            Piece(at, yaw, () =>
            {
                const float half = 1f, deep = 0.44f;
                foreach (float x in new[] { -half, half })
                {
                    foreach (float z in new[] { -deep, deep })
                    {
                        Beam(new Vector3(x, 0f, z), new Vector3(x, 1.75f, z), 0.09f, 0.09f, Vector3.forward, Tone(1.05f));
                    }
                }

                foreach (float y in new[] { 0.38f, 1.32f })
                {
                    foreach (float z in new[] { -deep, deep })
                    {
                        Beam(new Vector3(-half, y, z), new Vector3(half, y, z), 0.16f, 0.05f, Vector3.forward, Tone(1.1f));
                    }

                    foreach (float x in new[] { -half, half })
                    {
                        Beam(new Vector3(x, y, -deep), new Vector3(x, y, deep), 0.16f, 0.05f, Vector3.right, Tone(1.1f));
                    }

                    Mattress(new Vector3(0f, y + 0.02f, 0f), half - 0.04f, deep - 0.04f, 0.13f, _detail.Next(3) switch { 0 => Part.ClothRed, 1 => Part.ClothBlue, _ => Part.ClothOchre });
                }

                Beam(new Vector3(half * 0.55f, 0.55f, deep + 0.03f), new Vector3(half * 0.55f, 1.4f, deep + 0.03f), 0.06f, 0.04f, Vector3.forward, Tone(1.1f));
                Beam(new Vector3(half * 0.85f, 0.55f, deep + 0.03f), new Vector3(half * 0.85f, 1.4f, deep + 0.03f), 0.06f, 0.04f, Vector3.forward, Tone(1.1f));
                Beam(new Vector3(half * 0.5f, 0.85f, deep + 0.05f), new Vector3(half * 0.9f, 0.85f, deep + 0.05f), 0.05f, 0.04f, Vector3.forward, Tone(1.1f));
                Solid(_colWood, new Vector3(-half, 0f, -deep), new Vector3(half, 0.52f, deep));
                Solid(_colWood, new Vector3(-half, 1.22f, -deep), new Vector3(half, 1.5f, deep));
            });
        }

        /// <summary>A straw mattress with a pillow at -X and a blanket thrown over it.</summary>
        protected void Mattress(Vector3 at, float half, float deep, float thick, Part blanket)
        {
            float wave = Next(0f, 90f);
            Vector3 On(float x, float z, float up)
            {
                float edge = Mathf.Min(1f, 8f * Mathf.Min(half - Mathf.Abs(x), deep - Mathf.Abs(z)) + 0.15f);
                return at + new Vector3(x, thick * Mathf.Sqrt(Mathf.Max(0f, edge)) * (0.85f + 0.3f * Noise(x + wave, z, 0.35f)) + up, z);
            }

            Sheet(Fine(Part.ClothCream), 14, 8, (u, v) => On(Mathf.Lerp(-half, half, u), Mathf.Lerp(-deep, deep, v), 0f), Dye(new Color(0.85f, 0.8f, 0.7f)), Vector3.up);
            Sheet(Fine(blanket), 14, 10, (u, v) =>
            {
                float x = Mathf.Lerp(-half * 0.35f, half + 0.02f, u), z = Mathf.Lerp(-deep - 0.04f, deep + 0.04f, v), over = Mathf.Max(0f, Mathf.Abs(z) - deep + 0.02f);
                return On(Mathf.Min(x, half - 0.03f), Mathf.Clamp(z, -deep + 0.03f, deep - 0.03f), 0.03f - over * 2.5f + 0.02f * Noise(x * 2f + wave, z, 0.2f)) + new Vector3(0f, 0f, Mathf.Sign(z) * over);
            }, Dye(Color.white * Next(0.85f, 1.15f)), Vector3.up);
            Fine(Part.ClothCream).Stone(at + new Vector3(-half + 0.2f, thick + 0.05f, 0f), new Vector3(0.17f, 0.08f, deep * 0.72f), wave, Dye(new Color(1.05f, 1f, 0.92f)), 7, 0.15f);
        }

        /// <summary>A great bed with posts and curtains, head at -Z.</summary>
        protected void LordsBed(Vector3 at, float yaw, Part cloth)
        {
            Piece(at, yaw, () =>
            {
                const float half = 0.95f, deep = 1.1f, tall = 2.3f;
                foreach (float x in new[] { -half, half })
                {
                    foreach (float z in new[] { -deep, deep })
                    {
                        Beam(new Vector3(x, 0f, z), new Vector3(x, tall, z), 0.12f, 0.12f, Vector3.forward, Tone(0.95f));
                    }

                    Beam(new Vector3(x, 0.42f, -deep), new Vector3(x, 0.42f, deep), 0.26f, 0.07f, Vector3.right, Tone(1.05f));
                    Beam(new Vector3(x, tall, -deep - 0.06f), new Vector3(x, tall, deep + 0.06f), 0.12f, 0.1f, Vector3.right, Tone(0.95f));
                    // Curtains drawn back to the posts at the head.
                    float s = x;
                    Sheet(Fine(cloth), 14, 10, (u, v) => new Vector3(s + 0.05f * Mathf.Sin(u * 34f), tall - 0.05f - v * (tall - 0.2f), -deep + 0.08f + u * (0.42f + 0.18f * Mathf.Pow(1f - v, 3f))), Dye(Color.white * 0.9f), Vector3.right * x);
                }

                foreach (float z in new[] { -deep, deep })
                {
                    Beam(new Vector3(-half, 0.42f, z), new Vector3(half, 0.42f, z), 0.26f, 0.07f, Vector3.forward, Tone(1.05f));
                    Beam(new Vector3(-half - 0.06f, tall, z), new Vector3(half + 0.06f, tall, z), 0.12f, 0.1f, Vector3.forward, Tone(0.95f));
                }

                Fine(Part.WoodPlanks).Box(new Vector3(-half, 0.3f, -deep - 0.03f), new Vector3(half, 1.35f, -deep + 0.03f), Tone(1.05f));
                Sheet(Fine(cloth), 6, 6, (u, v) => new Vector3(Mathf.Lerp(-half, half, u), tall + 0.02f - 0.08f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(v * Mathf.PI), Mathf.Lerp(-deep, deep, v)), Dye(Color.white), Vector3.up);
                Within(new Vector3(0f, 0.5f, 0f), Quaternion.Euler(0f, -90f, 0f), () => Mattress(Vector3.zero, deep - 0.07f, half - 0.07f, 0.24f, cloth));
                Solid(_colWood, new Vector3(-half, 0f, -deep), new Vector3(half, 0.75f, deep));
                Solid(_colWood, new Vector3(-half, 0.75f, -deep - 0.05f), new Vector3(half, tall, -deep + 0.05f));
            });
        }

        // ------------------------------------------------------------------ arms

        private static readonly Part[] ShieldPaints = { Part.ClothRed, Part.ClothBlue, Part.ClothOchre, Part.ClothCream };

        /// <summary>A real shield hung on a wall towards +Z (falls back to a painted disc if no prefabs are wired).</summary>
        protected void Shield(Vector3 at, float r, int kind)
        {
            if (WallShields != null && WallShields.Length > 0)
            {
                GameObject prefab = WallShields[Mathf.Abs(kind) % WallShields.Length];
                if (prefab != null)
                {
                    PropDisplay.PlaceShield(prefab, WeaponProps, _place, at, Quaternion.identity, r * 2f, clearance: 0.018f, cullHeight: 0.01f);
                    return;
                }
            }

            Part paint = ShieldPaints[kind % 3], other = ShieldPaints[(kind + 3) % 4];
            const int slices = 24;
            for (int i = 0; i < slices; i++)
            {
                float a0 = i * Mathf.PI * 2f / slices, a1 = (i + 1f) * Mathf.PI * 2f / slices;
                bool first = kind % 2 == 0 ? i * 4 / slices % 2 == 0 : i * 8 / slices % 2 == 0;
                Vector3 P(float a, float d) => at + new Vector3(Mathf.Cos(a) * d * r, Mathf.Sin(a) * d * r, 0.03f + 0.09f * r * (1f - d * d) * 2f);
                TownMesh mesh = Fine(first ? paint : other);
                Color32 dye = Dye(Color.white * 1.1f, 0.4f);
                Sheet(mesh, 1, 3, (u, v) => P(Mathf.Lerp(a0, a1, u), v), dye, Vector3.forward);
                Vector3 p = P(a0, 1f), q = P(a1, 1f);
                Fine(Part.Iron).Beam(p, q, 0.045f, 0.03f, Vector3.forward, Dye(Color.white * 1.3f));
            }

            Fine(Part.Iron).Stone(at + new Vector3(0f, 0f, 0.05f + 0.16f * r), new Vector3(0.2f * r, 0.2f * r, 0.16f * r), 1f, Dye(Color.white * 1.6f), 7, 0f);
        }

        protected void Sword(Vector3 hilt, Vector3 way, Vector3 flat, float length = 0.95f)
        {
            way.Normalize();
            if (RackSwords != null && RackSwords.Length > 0 && RackSwords[0] != null)
            {
                GameObject prefab = RackSwords[0];
                Vector3 center = hilt + way * (length * 0.4f) - flat.normalized * 0.02f;
                PropDisplay.PlaceWeaponCentered(prefab, WeaponProps, _place, center, way, flat, restOnSurface: true, cullHeight: 0.01f);
                return;
            }

            Vector3 side = Vector3.Cross(way, flat).normalized;
            Fine(Part.Iron).Beam(hilt, hilt + way * length, 0.05f, 0.012f, flat, Dye(Color.white * 2f), 0f, 0.45f);
            Fine(Part.Iron).Beam(hilt - side * 0.11f, hilt + side * 0.11f, 0.03f, 0.03f, flat, Dye(Color.white * 1.5f));
            Fine(Part.Hide).Log(hilt, hilt - way * 0.15f, 0.017f, 0.017f, 7, Dye(new Color(0.35f, 0.2f, 0.12f)));
            Fine(Part.Iron).Stone(hilt - way * 0.17f, Vector3.one * 0.03f, 1f, Dye(Color.white * 1.6f), 5, 0f);
        }

        protected void Spear(Vector3 foot, Vector3 tip)
        {
            Vector3 way = (tip - foot).normalized;
            if (RackSpears != null && RackSpears.Length > 0)
            {
                GameObject prefab = RackSpears[_detail.Next(RackSpears.Length)];
                if (prefab != null)
                {
                    PropDisplay.PlaceWeaponFromButt(prefab, WeaponProps, _place, foot, way, Vector3.forward, cullHeight: 0.01f);
                    return;
                }
            }

            Fine(Part.Timber).Log(foot, tip, 0.017f, 0.015f, 7, Tone(1.7f), Next(0f, 9f));
            Fine(Part.Iron).Beam(tip - way * 0.03f, tip + way * 0.12f, 0.055f, 0.016f, Vector3.forward, Dye(Color.white * 1.9f));
            Fine(Part.Iron).Beam(tip + way * 0.12f, tip + way * 0.28f, 0.055f, 0.016f, Vector3.forward, Dye(Color.white * 1.9f), 0f, 0.1f);
        }

        /// <summary>A rack against a wall: real spears and partisans upright along it, or swords and axes hung in front.</summary>
        protected void ArmsRack(Vector3 at, float yaw, float wide, bool swords)
        {
            Piece(at, yaw, () =>
            {
                float half = wide * 0.5f;
                foreach (float x in new[] { -half, half })
                {
                    Beam(new Vector3(x, 0f, 0.16f), new Vector3(x, 1.5f, 0.16f), 0.09f, 0.09f, Vector3.forward, Tone(1f));
                    Beam(new Vector3(x, 0.04f, 0.02f), new Vector3(x, 0.04f, 0.5f), 0.1f, 0.08f, Vector3.up, Tone(1f));
                }

                foreach (float y in new[] { 0.3f, 1.35f })
                {
                    Beam(new Vector3(-half - 0.05f, y, 0.16f), new Vector3(half + 0.05f, y, 0.16f), 0.1f, 0.06f, Vector3.forward, Tone(1.1f));
                }

                bool realSwords = swords && RackSwords != null && RackSwords.Length > 0;
                bool realSpears = !swords && RackSpears != null && RackSpears.Length > 0;
                float step = realSwords ? 0.42f : realSpears ? 0.28f : swords ? 0.24f : 0.2f;
                int index = 0;
                for (float x = -half + (realSwords ? 0.26f : 0.18f); x < half - (realSwords ? 0.20f : 0.12f); x += step)
                {
                    if (swords)
                    {
                        if (realSwords)
                        {
                            GameObject prefab = RackSwords[index++ % RackSwords.Length];
                            if (prefab != null)
                            {
                                Bounds box = PropDisplay.BoundsOf(prefab);
                                float buttY = Mathf.Max(0.04f, 1.48f - box.size.z);
                                float depth = Mathf.Min(box.size.x, box.size.y) * 0.5f;
                                Vector3 butt = new Vector3(x, buttY, 0.23f + depth);
                                Vector3 along = new Vector3(Next(-0.02f, 0.02f), 1f, -0.02f).normalized;
                                PropDisplay.PlaceWeaponFromButt(prefab, WeaponProps, _place, butt, along, Vector3.forward, cullHeight: 0.01f);
                                foreach (float peg in new[] { -0.05f, 0.05f })
                                {
                                    Beam(new Vector3(x + peg, 1.35f, 0.16f), new Vector3(x + peg, 1.35f, 0.28f), 0.022f, 0.022f, Vector3.up, Tone(1.1f));
                                }
                            }
                        }
                        else
                        {
                            Sword(new Vector3(x, 1.27f, 0.215f), new Vector3(Next(-0.02f, 0.02f), -1f, 0f), Vector3.forward);
                        }
                    }
                    else
                    {
                        Spear(new Vector3(x, 0.02f, 0.3f), new Vector3(x + Next(-0.03f, 0.03f), Next(1.95f, 2.15f), 0.11f));
                    }
                }

                Solid(_colWood, new Vector3(-half, 0f, 0.05f), new Vector3(half, 1.5f, 0.36f));
            });
        }

        /// <summary>A shirt of mail and a helmet on a post.</summary>
        protected void ArmourStand(Vector3 at, float yaw)
        {
            Piece(at, yaw, () =>
            {
                Post(Vector3.zero, 1.62f, 0.08f);
                foreach (float a in new[] { 45f, 135f })
                {
                    Vector3 arm = Quaternion.Euler(0f, a, 0f) * Vector3.right * 0.28f;
                    Beam(-arm + Vector3.up * 0.04f, arm + Vector3.up * 0.04f, 0.08f, 0.07f, Vector3.up, Tone(1f));
                }

                Color32 mail = Dye(Color.white * 2.2f);
                Fine(Part.Iron).Surface(18, 9, (u, v) =>
                {
                    float a = -u * Mathf.PI * 2f, wide = Mathf.Lerp(0.3f, 0.19f, Mathf.Sin(Mathf.Min(1f, v * 1.6f) * Mathf.PI * 0.5f)) + (v < 0.12f ? -0.16f * (1f - v / 0.12f) : 0f) + 0.07f * Mathf.Max(0f, v - 0.6f);
                    return new Vector3(Mathf.Cos(a) * wide, 1.45f - v * 0.85f, Mathf.Sin(a) * wide * 0.62f + 0.012f * Mathf.Sin(a * 9f) * v);
                }, (_, __) => mail);
                Beam(new Vector3(-0.42f, 1.36f, 0f), new Vector3(0.42f, 1.36f, 0f), 0.06f, 0.06f, Vector3.up, Tone(1f));
                Fine(Part.Iron).Lathe(new Vector3(0f, 1.6f, 0f), new[] { new Vector2(0.115f, 0f), new Vector2(0.12f, 0.06f), new Vector2(0.105f, 0.15f), new Vector2(0.06f, 0.23f), new Vector2(0.01f, 0.27f) }, 14, Dye(Color.white * 1.9f));
                Fine(Part.Iron).Box(new Vector3(-0.014f, 1.52f, 0.108f), new Vector3(0.014f, 1.68f, 0.13f), Dye(Color.white * 1.9f));
                Solid(_colWood, new Vector3(-0.25f, 0f, -0.2f), new Vector3(0.25f, 1.8f, 0.2f));
            });
        }

        // ------------------------------------------------------------------ doors, rugs

        /// <summary>A boarded door leaf from its hinge along +X of its own turned space; nothing bumps into it.</summary>
        /// <param name="round">How much lower its far edge is, for a door in an arch; by its width.</param>
        protected void Leaf(Vector3 hinge, float yaw, float wide, float tall, float round = 0.42f)
        {
            Piece(hinge, yaw, () =>
            {
                const int boards = 5;
                float each = wide / boards;
                for (int i = 0; i < boards; i++)
                {
                    float x = each * (i + 0.5f), t = (i + 0.5f) / boards, top = tall - round * wide * t * t;
                    Fine(Part.WoodPlanks).Beam(new Vector3(x, 0.03f, 0f), new Vector3(x, top, 0f), each - 0.006f, 0.05f, Vector3.forward, Tone(1f, 0.12f), Next(0f, 9f));
                }

                foreach (float y in new[] { 0.4f, tall * 0.68f })
                {
                    foreach (float z in new[] { -0.034f, 0.034f })
                    {
                        Fine(Part.Iron).Beam(new Vector3(0f, y, z), new Vector3(wide * 0.86f, y, z), 0.07f, 0.014f, Vector3.forward, Dye(Color.white * 1.2f), 0f, 0.5f);
                    }
                }

                foreach (float z in new[] { -1f, 1f })
                {
                    Fine(Part.Iron).Log(new Vector3(wide * 0.86f, 1.05f, z * 0.02f), new Vector3(wide * 0.86f, 1.05f, z * 0.09f), 0.014f, 0.04f, 8, Dye(Color.white * 1.3f));
                }
            });
        }

        /// <summary>A woven rug with a border, flat on the floor.</summary>
        protected void Rug(Vector3 at, float yaw, float wide, float deep, Part cloth, Part border)
        {
            Piece(at, yaw, () =>
            {
                float wave = Next(0f, 90f);
                Vector3 On(float x, float z, float up) => new Vector3(x, 0.012f + up + 0.006f * Noise(x + wave, z, 0.5f), z);
                Sheet(Fine(border), 12, 16, (u, v) => On((u - 0.5f) * wide, (v - 0.5f) * deep, 0f), Dye(Color.white * 1.05f), Vector3.up);
                Sheet(Fine(cloth), 12, 16, (u, v) => On((u - 0.5f) * (wide - 0.3f), (v - 0.5f) * (deep - 0.3f), 0.006f), Dye(Color.white * 1.1f), Vector3.up);
            });
        }

        /// <summary>An iron grille in a window of a wall whose middle is at z = 0 of the present space.</summary>
        protected void Grille(Opening o)
        {
            for (float x = -o.Half + 0.17f; x < o.Half - 0.05f; x += 0.18f)
            {
                Fine(Part.Iron).Beam(new Vector3(o.X + x, o.Sill, 0f), new Vector3(o.X + x, o.Edge(x), 0f), 0.022f, 0.022f, Vector3.forward, Dye(Color.white));
            }

            for (float y = o.Sill + 0.3f; y < o.Top - o.Half * 0.4f; y += 0.36f)
            {
                Fine(Part.Iron).Beam(new Vector3(o.X - o.Half, y, 0f), new Vector3(o.X + o.Half, y, 0f), 0.026f, 0.026f, Vector3.forward, Dye(Color.white));
            }
        }

        // ------------------------------------------------------------------ on walls

        /// <summary>Hangs things on a wall that faces <paramref name="yaw"/>; x runs along it.</summary>
        protected void OnWall(Vector3 at, float yaw, Action build) => Within(at, Quaternion.Euler(0f, yaw, 0f), build);

        /// <summary>A long banner hung flat on a wall towards +Z, with a cross on it.</summary>
        protected void Banner(Vector3 top, float wide, float drop, Part cloth, Part mark = Part.ClothOchre)
        {
            Fine(Part.Timber).Log(top + new Vector3(-wide * 0.5f - 0.12f, 0f, 0.09f), top + new Vector3(wide * 0.5f + 0.12f, 0f, 0.09f), 0.03f, 0.03f, 7, Tone(1.1f), Next(0f, 9f));
            float wave = Next(0f, 9f);
            Vector3 On(float u, float v)
            {
                float x = (u - 0.5f) * wide, tail = v > 0.8f ? (v - 0.8f) / 0.2f * (0.5f - Mathf.Abs(u - 0.5f)) * wide * 0.7f : 0f;
                return top + new Vector3(x, -v * drop + tail, 0.09f + 0.025f * Mathf.Sin(u * 9f + wave) * (0.3f + v) + 0.03f * v);
            }

            Color32 dye = Dye(Color.white * Next(0.9f, 1.05f), 0.4f);
            Sheet(Fine(cloth), 14, 16, On, dye, Vector3.forward);
            Color32 gold = Dye(new Color(1.15f, 1.1f, 0.9f), 0.2f);
            Vector3 out1 = Vector3.forward * 0.012f;
            Sheet(Fine(mark), 2, 8, (u, v) => On(Mathf.Lerp(0.43f, 0.57f, u), Mathf.Lerp(0.14f, 0.66f, v)) + out1, gold, Vector3.forward);
            Sheet(Fine(mark), 8, 2, (u, v) => On(Mathf.Lerp(0.2f, 0.8f, u), Mathf.Lerp(0.29f, 0.29f + 0.14f * wide / drop, v)) + out1 * 1.2f, gold, Vector3.forward);
        }

        /// <summary>Posts, rails and braces on a wall towards +Z, clear of its openings, whose x runs the other way when <paramref name="hand"/> is -1.</summary>
        protected void LongFrame(float reach, float face, float hand, Opening[] openings, float timber, float low, float high)
        {
            bool Free(float a, float b)
            {
                foreach (Opening o in openings)
                {
                    float x = o.X * hand;
                    if (b > x - o.Half - 0.05f && a < x + o.Half + 0.05f)
                    {
                        return false;
                    }
                }

                return true;
            }

            int bays = Mathf.RoundToInt(reach * 2f / 1.45f);
            float bay = reach * 2f / bays;
            for (int i = 0; i <= bays; i++)
            {
                float x = -reach + bay * i, wide = i == 0 || i == bays ? 0.24f : 0.17f;
                if (Free(x - wide * 0.5f, x + wide * 0.5f))
                {
                    Beam(new Vector3(x + Next(-0.02f, 0.02f), low - 0.08f, face), new Vector3(x, high, face), wide, 0.12f, Vector3.forward, Tone(timber));
                }

                if (i < bays && Free(x, x + bay))
                {
                    if (i == 0 || i == bays - 1)
                    {
                        Beam(new Vector3(i == 0 ? x + bay * 0.95f : x + bay * 0.05f, low, face - 0.01f), new Vector3(i == 0 ? x + bay * 0.05f : x + bay * 0.95f, high, face - 0.01f), 0.15f, 0.1f, Vector3.forward, Tone(timber));
                    }
                    else
                    {
                        Beam(new Vector3(x, 1.72f, face - 0.006f), new Vector3(x + bay, 1.72f, face - 0.006f), 0.13f, 0.11f, Vector3.forward, Tone(timber));
                    }
                }
            }

            Beam(new Vector3(-reach - 0.05f, high, face + 0.012f), new Vector3(reach + 0.05f, high, face + 0.012f), 0.2f, 0.14f, Vector3.forward, Tone(timber));
            // The sill beam runs on both sides of a door.
            float from = -reach;
            foreach (Opening o in openings)
            {
                if (o.Sill < 0.5f)
                {
                    Beam(new Vector3(from, low, face + 0.012f), new Vector3(o.X * hand - o.Half, low, face + 0.012f), 0.18f, 0.14f, Vector3.forward, Tone(timber));
                    from = o.X * hand + o.Half;
                }

                foreach (float s in new[] { -1f, 1f })
                {
                    Beam(new Vector3(o.X * hand + s * (o.Half + 0.07f), Mathf.Max(o.Sill, 0.05f) - 0.05f, face), new Vector3(o.X * hand + s * (o.Half + 0.07f), o.Top + 0.06f, face), 0.15f, 0.15f, Vector3.forward, Tone(timber));
                }

                Beam(new Vector3(o.X * hand - o.Half - 0.2f, o.Top + 0.08f, face + 0.01f), new Vector3(o.X * hand + o.Half + 0.2f, o.Top + 0.08f, face + 0.01f), 0.16f, 0.17f, Vector3.forward, Tone(timber));
                if (o.Sill > 0.5f)
                {
                    Beam(new Vector3(o.X * hand - o.Half - 0.2f, o.Sill - 0.05f, face + 0.02f), new Vector3(o.X * hand + o.Half + 0.2f, o.Sill - 0.05f, face + 0.02f), 0.1f, 0.19f, Vector3.forward, Tone(timber));
                }
            }

            Beam(new Vector3(from, low, face + 0.012f), new Vector3(reach, low, face + 0.012f), 0.18f, 0.14f, Vector3.forward, Tone(timber));
        }

        /// <summary>An unglazed window: two bars across it, and shutters folded back outside.</summary>
        protected void Casement(Opening o, float line, float wall)
        {
            Beam(new Vector3(o.X, o.Sill, line), new Vector3(o.X, o.Top, line), 0.055f, 0.055f, Vector3.forward, Tone(0.8f));
            Beam(new Vector3(o.X - o.Half, (o.Sill + o.Top) * 0.5f, line), new Vector3(o.X + o.Half, (o.Sill + o.Top) * 0.5f, line), 0.05f, 0.05f, Vector3.forward, Tone(0.8f));
            foreach (float x in new[] { -1f, 1f })
            {
                Within(new Vector3(o.X + x * (o.Half + 0.14f), o.Sill, line + wall * 0.5f + 0.16f), Quaternion.Euler(0f, -x * Next(6f, 18f), 0f), () =>
                {
                    float wide = o.Half * 0.95f;
                    for (int i = 0; i < 3; i++)
                    {
                        float c = x * wide * (i + 0.5f) / 3f;
                        Beam(new Vector3(c, 0f, 0f), new Vector3(c, o.Height, 0f), wide / 3f - 0.006f, 0.03f, Vector3.forward, Tone(1.25f, 0.12f));
                    }

                    foreach (float y in new[] { 0.16f, o.Height - 0.16f })
                    {
                        Beam(new Vector3(0f, y, 0.025f), new Vector3(x * wide, y, 0.025f), 0.06f, 0.025f, Vector3.forward, Tone(1.1f));
                    }
                });
            }
        }
    }
}
