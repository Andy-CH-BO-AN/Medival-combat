using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;
using L = MedievalCombat.Arena.TrainingLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The straw men and butts. A <see cref="TrainingDummy"/> is a post dummy put together from capsules
    /// and boxes: these stay as what a blade or an arrow meets, unseen, and what is seen is straw, sacking
    /// and rope of the same shape, which falls over with it.
    /// </summary>
    public sealed partial class TrainingGround
    {
        private enum Figure
        {
            Red,
            Blue,
            Plain,
            /// <summary>Set up to be hacked at: a stouter post, bound with rope.</summary>
            Pell,
            /// <summary>A round straw butt on three legs.</summary>
            Butt,
        }

        private const float ButtRadius = 0.6f;
        private static readonly Vector3 ButtAt = new Vector3(0f, 1.2f, 0.06f);
        private static readonly Quaternion ButtLean = Quaternion.Euler(-8f, 0f, 0f);

        private readonly Dictionary<Figure, List<(Part part, Mesh mesh)>> _figures = new Dictionary<Figure, List<(Part, Mesh)>>();
        private readonly List<GameObject> _worn = new List<GameObject>();
        private Mesh _buttSolid;

        protected override void Populate()
        {
            if (!Application.isPlaying)
            {
                return; // the dummies are the scene's own: nothing is put on them in the editor
            }

            for (int i = 0; dummy != null && i < L.QuintainCount; i++)
            {
                GameObject man = Instantiate(dummy, L.QuintainAt(i), Quaternion.Euler(0f, 180f, 0f), _generated);
                man.name = $"Quintain_{i + 1}";
            }

            foreach (TrainingDummy target in FindObjectsByType<TrainingDummy>(FindObjectsInactive.Exclude))
            {
                if (!target.TryGetComponent(out Mannequin _)) // a sparring partner is a man already
                {
                    Dress(target);
                }
            }

            Name(L.OnGround(L.Milestone.x, L.Milestone.z), "箭道起點", 0.7f, 9f, 1.35f);
            for (int paces = (int)L.TargetFirst; paces <= (int)L.TargetLast; paces += (int)L.TargetStep)
            {
                Name(L.DistancePostAt(paces), Paces(paces), 0.55f, 18f, 1.2f);
            }
        }

        private void Name(Vector3 at, string title, float size, float reach, float height)
        {
            var go = new GameObject("Mark") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.transform.localPosition = at;
            go.AddComponent<LookSpot>().Configure(title, size, reach, height);
        }

        /// <summary>十步, 二十步 ... 百步.</summary>
        internal static string Paces(int paces)
        {
            const string digits = "一二三四五六七八九";
            int tens = paces / 10;
            return tens >= 10 ? "百步" : tens <= 1 ? "十步" : digits[tens - 1] + "十步";
        }

        // ------------------------------------------------------------------ putting them on

        private void Dress(TrainingDummy target)
        {
            Figure figure = FigureOf(target.name);
            foreach (MeshRenderer shape in target.GetComponentsInChildren<MeshRenderer>())
            {
                shape.enabled = false;
            }

            var look = new GameObject("Straw");
            look.transform.SetParent(target.transform, false);
            _worn.Add(look);
            if (!_figures.TryGetValue(figure, out List<(Part part, Mesh mesh)> meshes))
            {
                _figures[figure] = meshes = Apart(figure.ToString(), () => Make(figure));
            }

            foreach ((Part part, Mesh mesh) in meshes)
            {
                var go = new GameObject(part.ToString());
                go.transform.SetParent(look.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(part);
            }

            if (figure == Figure.Butt)
            {
                MakeRound(target, look.transform);
            }
        }

        private static Figure FigureOf(string name)
        {
            if (name.StartsWith("MeleePost", StringComparison.Ordinal))
            {
                return Figure.Pell;
            }

            if (name.EndsWith("_Centre", StringComparison.Ordinal))
            {
                return Figure.Butt;
            }

            return name.EndsWith("_Left", StringComparison.Ordinal) ? Figure.Blue : name.EndsWith("_Right", StringComparison.Ordinal) ? Figure.Red : Figure.Plain;
        }

        /// <summary>What an arrow meets on a butt is the straw disc, not the man inside it.</summary>
        private void MakeRound(TrainingDummy target, Transform look)
        {
            foreach (HitZone zone in target.GetComponentsInChildren<HitZone>())
            {
                zone.GetComponent<Collider>().enabled = false;
            }

            if (_buttSolid == null)
            {
                var disc = new TownMesh();
                disc.Log(Vector3.back * 0.1f, Vector3.forward * 0.1f, ButtRadius, ButtRadius, 20, new Color32(255, 255, 255, 255));
                _ownedMeshes.Add(_buttSolid = disc.ToCollisionMesh("Town_ButtSolid"));
            }

            var go = new GameObject("Butt");
            go.transform.SetParent(look, false);
            go.transform.SetLocalPositionAndRotation(ButtAt, ButtLean);
            var solid = go.AddComponent<MeshCollider>();
            solid.convex = true;
            solid.sharedMesh = _buttSolid;
            go.AddComponent<HitZone>().Configure(BodyZone.Torso, SurfaceKind.Straw);
        }

        private void Undress()
        {
            foreach (GameObject look in _worn)
            {
                if (look != null)
                {
                    DestroyAsset(look);
                }
            }

            _worn.Clear();
            _figures.Clear();
            _buttSolid = null; // with the rest of what this owns
        }

        // ------------------------------------------------------------------ making them, facing +Z

        private void Make(Figure figure)
        {
            switch (figure)
            {
                case Figure.Butt:
                    Butt();
                    break;
                case Figure.Pell:
                    StrawMan(Part.ClothCream, new Color(0.7f, 0.6f, 0.46f), stout: true, mark: false);
                    break;
                case Figure.Blue:
                    StrawMan(Part.ClothBlue, Color.white, stout: false, mark: true);
                    break;
                case Figure.Red:
                    StrawMan(Part.ClothRed, Color.white, stout: false, mark: true);
                    break;
                default:
                    StrawMan(Part.ClothOchre, Color.white * 0.9f, stout: false, mark: true);
                    break;
            }
        }

        private void Butt()
        {
            foreach (float x in new[] { -0.52f, 0.52f })
            {
                Beam(new Vector3(x, -0.15f, 0.2f), new Vector3(x * 0.4f, 2.02f, -0.1f), 0.085f, 0.085f, Vector3.forward, Tone(1f));
            }

            Beam(new Vector3(0f, -0.15f, -0.85f), new Vector3(0f, 1.95f, -0.12f), 0.085f, 0.085f, Vector3.right, Tone(1f));
            Beam(new Vector3(-0.44f, 0.58f, 0.13f), new Vector3(0.44f, 0.58f, 0.13f), 0.08f, 0.08f, Vector3.forward, Tone(1.05f));
            Within(ButtAt, ButtLean, () =>
            {
                Fine(Part.RoofThatch).Log(Vector3.back * 0.095f, Vector3.forward * 0.095f, ButtRadius, ButtRadius, 28, Tone(1.4f), 0f, 0f, Tone(1.5f));
                // Coils of straw rope stitched one round the other show as ridges.
                for (float r = 0.13f; r < ButtRadius; r += 0.075f)
                {
                    Fine(Part.RoofThatch).Lathe(Vector3.zero, new[] { new Vector2(r, 0.1f), new Vector2(r + 0.035f, 0.112f), new Vector2(r + 0.07f, 0.1f) }, 28, Tone(1.35f, 0.12f));
                }

                float z = 0.112f;
                foreach ((float r, Part paint) in new[] { (0.5f, Part.ClothCream), (0.36f, Part.ClothRed), (0.23f, Part.ClothCream), (0.11f, Part.ClothRed) })
                {
                    Disc(paint, new Vector3(0f, 0f, z += 0.003f), r);
                }
            });
        }

        private void Disc(Part paint, Vector3 middle, float radius) =>
            Sheet(Fine(paint), 26, 1, (u, v) => middle + new Vector3(Mathf.Cos(u * Mathf.PI * 2f), Mathf.Sin(u * Mathf.PI * 2f), 0f) * (radius * v), Dye(Color.white * 1.1f, 0.5f), Vector3.forward);

        /// <summary>A post with a crossbar, stuffed sacking tied over it and an old tunic: as tall and as wide as the dummy it covers.</summary>
        private void StrawMan(Part cloth, Color dye, bool stout, bool mark)
        {
            float thick = stout ? 0.085f : 0.055f, wave = Next(0f, 90f);
            Fine(Part.Bark).Log(Vector3.down * 0.3f, Vector3.up * 1.78f, thick, thick * 0.9f, 9, Tone(1.05f), Next(0f, 9f), 0f, Tone(1.8f));
            Fine(Part.Bark).Log(new Vector3(-0.58f, 1.5f, 0f), new Vector3(0.58f, 1.51f, 0f), 0.04f, 0.036f, 7, Tone(1.1f), Next(0f, 9f), 0f, Tone(1.8f));
            foreach (float side in new[] { -1f, 1f })
            {
                // Sleeves of the tunic, straw sticking out of them.
                Vector3 shoulder = new Vector3(side * 0.12f, 1.51f, 0f), cuff = new Vector3(side * 0.42f, 1.49f, 0f);
                Fine(cloth).Log(shoulder, cuff, 0.1f, 0.085f, 10, Dye(dye * 0.95f, 0.8f), Next(0f, 3f));
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 0.7f;
                    var off = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a));
                    Fine(Part.RoofThatch).Beam(cuff + off * 0.045f, cuff + off * Next(0.06f, 0.09f) + Vector3.right * (side * Next(0.09f, 0.17f)), 0.014f, 0.006f, off, Tone(1.5f, 0.15f), Next(0f, 5f), 0.3f);
                }
            }

            // Shoulders, chest, the waist where it is tied, and the skirts.
            (float y, float wide, float deep)[] shape = { (1.62f, 0.07f, 0.06f), (1.57f, 0.17f, 0.12f), (1.38f, 0.225f, 0.175f), (1.2f, 0.215f, 0.17f), (1.05f, 0.18f, 0.145f), (0.88f, 0.225f, 0.18f), (0.62f, 0.265f, 0.21f) };
            Vector3 Skin(float u, float v)
            {
                float s = v * (shape.Length - 1);
                int i = Mathf.Min((int)s, shape.Length - 2);
                float f = s - i, a = u * Mathf.PI * 2f;
                float y = Mathf.Lerp(shape[i].y, shape[i + 1].y, f), wide = Mathf.Lerp(shape[i].wide, shape[i + 1].wide, f), deep = Mathf.Lerp(shape[i].deep, shape[i + 1].deep, f);
                float skirt = Step(1.05f, 0.7f, y), fold = 1f + 0.1f * (Noise(Mathf.Cos(a) * 3f + wave, Mathf.Sin(a) * 3f + y * 2f + wave, 0.7f) - 0.5f) + 0.07f * Mathf.Sin(a * 8f + wave) * skirt;
                return new Vector3(Mathf.Cos(a) * wide * fold, y - 0.09f * Noise(a * 2f + wave, 0f, 0.6f) * skirt * f, Mathf.Sin(a) * deep * fold);
            }

            Sheet(Fine(cloth), 26, 18, Skin, Dye(dye, 0.8f), Skin(0.5f, 0.5f) - Vector3.up * 1.2f);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a) * 0.8f);
                Fine(Part.RoofThatch).Beam(way * 0.15f + Vector3.up * 0.85f, way * Next(0.17f, 0.27f) + Vector3.up * Next(0.38f, 0.56f), 0.02f, 0.008f, way, Tone(1.45f, 0.15f), Next(0f, 5f), 0.4f);
            }

            foreach (float y in stout ? new[] { 1.05f, 1.2f, 1.36f } : new[] { 1.05f })
            {
                float at = Mathf.InverseLerp(1.05f, 1.36f, y);
                Tie(y, Mathf.Lerp(0.185f, 0.232f, at), Mathf.Lerp(0.15f, 0.182f, at));
            }

            // A sack for a head, tied at the neck.
            Color sacking = new Color(0.72f, 0.6f, 0.43f);
            Fine(Part.ClothCream).Stone(new Vector3(0f, 1.85f, 0f), new Vector3(0.125f, 0.145f, 0.125f), wave, Dye(sacking, 0.8f), 9, 0.14f);
            Fine(Part.ClothCream).Lathe(new Vector3(0f, 1.62f, 0f), new[] { new Vector2(0.1f, 0f), new Vector2(0.066f, 0.06f), new Vector2(0.095f, 0.13f) }, 12, Dye(sacking * 0.92f, 0.8f));
            Tie(1.69f, 0.078f, 0.078f);
            if (mark)
            {
                Disc(Part.ClothCream, new Vector3(0f, 1.32f, 0.19f), 0.125f);
                Disc(cloth == Part.ClothRed ? Part.ClothBlue : Part.ClothRed, new Vector3(0f, 1.32f, 0.194f), 0.06f);
            }

            void Tie(float y, float wide, float deep)
            {
                const int pieces = 16;
                Vector3 P(int k) => new Vector3(Mathf.Cos(k * Mathf.PI * 2f / pieces) * wide, y, Mathf.Sin(k * Mathf.PI * 2f / pieces) * deep);
                for (int k = 0; k < pieces; k++)
                {
                    Fine(Part.Goods).Log(P(k), P(k + 1), 0.013f, 0.013f, 6, Dye(RopeColor));
                }
            }
        }
    }
}
