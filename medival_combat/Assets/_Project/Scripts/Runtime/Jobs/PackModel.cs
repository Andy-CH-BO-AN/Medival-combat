using System.Collections.Generic;
using MedievalCombat.Arena;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// His pack on the ground before him, and the hide that he spreads out in front of it. Everything has its place on
    /// the hide, marked with a stitched ring: what is missing leaves an empty one. +Z goes away from him.
    /// </summary>
    public sealed class PackModel : MonoBehaviour
    {
        /// <summary>The pack behind the hide (m).</summary>
        private const float PackBack = 0.33f, Apart = 0.22f, Deep = 0.17f, HideThick = 0.012f;
        private static readonly Color Hide = new Color(0.58f, 0.42f, 0.27f), Dark = new Color(0.27f, 0.17f, 0.10f), Leather = new Color(0.42f, 0.25f, 0.13f),
            Strap = new Color(0.25f, 0.14f, 0.08f), Wool = new Color(0.46f, 0.47f, 0.40f);

        private readonly List<Victuals>[] _food = new List<Victuals>[FoodRules.Kinds];
        private Transform _pack, _flap, _hide;
        private GameObject _purse, _arrows;
        private PropMaterials _materials;

        /// <summary>The pack itself, the purse and the arrows: where they are looked at.</summary>
        public Vector3 Pack => _pack.TransformPoint(new Vector3(0f, 0.26f, 0f));
        public Vector3 Purse => transform.TransformPoint(PurseAt + Vector3.up * 0.05f);
        public Vector3 Arrows => transform.TransformPoint(ArrowsAt + Vector3.up * 0.03f);
        private static readonly Vector3 PurseAt = new Vector3(-0.44f, HideThick, 0.27f), ArrowsAt = new Vector3(0.42f, HideThick, 0.28f);

        /// <summary>His left hand holds the rim of the pack here, as it stands open (own space); the bar runs along X.</summary>
        public static readonly Vector3 Rim = new Vector3(-0.17f, 0.34f, PackBack - 0.12f);

        /// <summary>Or it holds down the edge of the hide here, out of the way of what lies on the left; the bar runs along Z.</summary>
        public static readonly Vector3 Edge = new Vector3(-0.475f, 0.035f, -0.10f);

        public static PackModel Make(PropMaterials materials)
        {
            var model = new GameObject("Backpack").AddComponent<PackModel>();
            model._materials = materials;
            model.Build();
            return model;
        }

        /// <summary>The place of this one on the hide (own space).</summary>
        public static Vector3 PlaceOf(Food food, int which) =>
            new Vector3(((int)food - (FoodRules.Kinds - 1) * 0.5f) * Apart, HideThick, which == 0 ? -Deep * 0.5f : Deep * 0.5f);

        /// <summary>Bread and meat lie across, a little askew.</summary>
        public static Quaternion TurnOf(Food food, int which) => FoodRules.IsDrink(food) ? Quaternion.identity : Quaternion.Euler(0f, which == 0 ? -18f : -32f, 0f);

        public IReadOnlyList<Victuals> Of(Food food) => _food[(int)food];

        /// <summary>Lays out what is in the pack.</summary>
        public void LayOut(PlayerCareer career)
        {
            for (int kind = 0; kind < FoodRules.Kinds; kind++)
            {
                List<Victuals> there = _food[kind] ??= new List<Victuals>();
                while (there.Count > career.InPack((Food)kind))
                {
                    Destroy(there[there.Count - 1].gameObject);
                    there.RemoveAt(there.Count - 1);
                }

                while (there.Count < career.InPack((Food)kind))
                {
                    there.Add(Victuals.Make((Food)kind, _hide, _materials));
                }

                for (int i = 0; i < there.Count; i++)
                {
                    PutBack(there[i], i);
                }
            }

            _purse.SetActive(career.Money > 0);
            _arrows.SetActive(career.Arrows(ArrowKind.Plain) + career.Arrows(ArrowKind.Bodkin) > 0);
        }

        public static void PutBack(Victuals one, int which)
        {
            one.Show(0);
            one.transform.SetLocalPositionAndRotation(PlaceOf(one.Kind, which), TurnOf(one.Kind, which));
        }

        /// <summary>0: closed, and on his back; 1: open, with everything in its place.</summary>
        /// <param name="from">Where his shoulder is (world), from which he swings it down.</param>
        public void Show(float open, Vector3 from)
        {
            float down = SwingMath.SmoothStep01(Mathf.InverseLerp(0.1f, 0.5f, open)), unrolls = SwingMath.SmoothStep01(Mathf.InverseLerp(0.5f, 0.8f, open));
            Vector3 stands = new Vector3(0f, 0f, PackBack), comes = transform.InverseTransformPoint(from);
            _pack.localPosition = Vector3.Lerp(comes, stands, down) + Vector3.up * (Mathf.Sin(down * Mathf.PI) * 0.12f);
            _pack.localRotation = Quaternion.Slerp(Quaternion.Euler(20f, -70f, 25f), Quaternion.Euler(0f, 4f, 0f), down);
            _pack.gameObject.SetActive(open > 0.1f);
            _flap.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 128f, unrolls), 0f, 0f);
            _hide.gameObject.SetActive(unrolls > 0f);
            _hide.localScale = new Vector3(1f, 1f, Mathf.Max(0.05f, unrolls)); // out of the pack towards him
            _hide.localPosition = new Vector3(0f, 0f, 0.2f * (1f - unrolls));
        }

        private MeshBuilder Stuff(int seed, Color tint) => new MeshBuilder { Vary = new System.Random(seed), Spread = 0.08f, Tint = tint };

        private void Build()
        {
            _hide = new GameObject("Hide").transform;
            _hide.SetParent(transform, false);
            MeshBuilder hide = Stuff(3, Hide);
            // Cut from a skin: no edge of it is straight.
            const int Across = 16, Along = 8;
            Vector3 Edge(int c, int r)
            {
                float u = c / (float)Across * 2f - 1f, v = r / (float)Along * 2f - 1f;
                float x = u * 0.60f * (1f - 0.06f * v * v + 0.02f * Mathf.Sin(r * 2.1f + Mathf.Sign(u))), z = 0.04f + v * 0.33f * (1f - 0.05f * u * u + 0.025f * Mathf.Sin(c * 1.7f));
                return new Vector3(x, HideThick + 0.004f * Mathf.Sin(c * 1.3f) * Mathf.Sin(r * 1.9f) - 0.004f, z);
            }

            hide.Sheet(Across, Along, Edge, Vector3.up);
            hide.Tint = Dark;
            for (int kind = 0; kind < FoodRules.Kinds; kind++)
            {
                for (int i = 0; i < FoodRules.Room; i++)
                {
                    Ring(hide, PlaceOf((Food)kind, i) + Vector3.up * 0.0035f, FoodRules.IsDrink((Food)kind) ? 0.068f : 0.092f);
                }
            }

            Props.Piece(_hide, "Skin", hide, _materials.Painted);

            _pack = new GameObject("Pack").transform;
            _pack.SetParent(transform, false);
            MeshBuilder body = Stuff(5, Leather);
            Sack(body);
            body.Tint = Strap;
            foreach (float side in new[] { -0.11f, 0.11f })
            {
                body.Box(new Vector3(side, 0.15f, -0.125f), new Vector3(0.03f, 0.27f, 0.012f)); // straps, and what they are buckled with
            }

            foreach (float side in new[] { -1f, 1f })
            {
                body.Box(new Vector3(side * 0.20f, 0.12f, -0.01f), new Vector3(0.06f, 0.15f, 0.13f)); // pockets
            }

            Props.Piece(_pack, "Sack", body, _materials.Painted);
            MeshBuilder buckles = Stuff(6, Color.white);
            foreach (float side in new[] { -0.11f, 0.11f })
            {
                buckles.Box(new Vector3(side, 0.21f, -0.134f), new Vector3(0.042f, 0.032f, 0.008f));
            }

            Props.Piece(_pack, "Buckles", buckles, _materials.Bronze);
            MeshBuilder roll = Stuff(7, Wool);
            roll.Cylinder(new Vector3(-0.23f, 0.40f, 0.10f), Vector3.right, 0.062f, 0.062f, 0.46f, 16);
            roll.Tint = Strap;
            foreach (float x in new[] { -0.13f, 0.11f })
            {
                roll.Cylinder(new Vector3(x, 0.40f, 0.10f), Vector3.right, 0.065f, 0.065f, 0.022f, 16, caps: false);
            }

            Props.Piece(_pack, "Blanket", roll, _materials.Painted);
            _flap = new GameObject("Flap").transform;
            _flap.SetParent(_pack, false);
            _flap.localPosition = new Vector3(0f, 0.345f, 0.09f);
            MeshBuilder flap = Stuff(8, Leather);
            flap.Box(new Vector3(0f, 0.008f, -0.115f), new Vector3(0.36f, 0.012f, 0.24f));
            flap.Box(new Vector3(0f, -0.05f, -0.237f), new Vector3(0.36f, 0.12f, 0.012f));
            Props.Piece(_flap, "Lid", flap, _materials.Painted);

            _purse = new GameObject("Purse");
            _purse.transform.SetParent(_hide, false);
            _purse.transform.localPosition = PurseAt;
            MeshBuilder bag = Stuff(9, new Color(0.50f, 0.20f, 0.14f));
            bag.Lathe(Vector3.zero, new[] { new Vector2(0f, 0f), new Vector2(0.042f, 0.002f), new Vector2(0.055f, 0.025f), new Vector2(0.046f, 0.055f), new Vector2(0.018f, 0.075f), new Vector2(0.017f, 0.082f), new Vector2(0.034f, 0.10f) }, 16);
            Props.Piece(_purse.transform, "Bag", bag, _materials.Painted);
            MeshBuilder coins = Stuff(10, new Color(1f, 0.85f, 0.45f));
            foreach ((float x, float z, float tilt) in new[] { (0.075f, -0.02f, 0f), (0.09f, 0.012f, 9f), (0.062f, -0.052f, 0f) })
            {
                coins.Cylinder(new Vector3(x, 0.001f, z), Quaternion.Euler(tilt, 0f, tilt) * Vector3.up, 0.014f, 0.014f, 0.003f, 14);
            }

            Props.Piece(_purse.transform, "Coins", coins, _materials.Bronze);

            _arrows = new GameObject("Arrows");
            _arrows.transform.SetParent(_hide, false);
            _arrows.transform.localPosition = ArrowsAt;
            _arrows.transform.localRotation = Quaternion.Euler(0f, 78f, 0f);
            Arrow prefab = null;
            for (int i = 0; i < Stock.Found.Weapons.Count && prefab == null; i++)
            {
                prefab = Stock.Found.Weapons.Get(i).ArrowPrefab;
            }

            for (int i = 0; prefab != null && i < 5; i++)
            {
                GameObject one = MedievalCombat.Lobby.Display.Copy(prefab.gameObject, _arrows.transform);
                foreach (TrailRenderer trail in one.GetComponentsInChildren<TrailRenderer>(true))
                {
                    trail.enabled = false;
                }

                Bounds box = MedievalCombat.Lobby.Display.BoundsOf(one);
                one.transform.localScale = Vector3.one * 0.6f; // broken down for the pack
                one.transform.localRotation = Quaternion.Euler(0f, (i - 2) * 1.5f, i * 60f);
                one.transform.localPosition = new Vector3((i % 3 - 1) * 0.022f, 0.014f + (i / 3) * 0.018f, 0f) - one.transform.localRotation * box.center * 0.6f;
            }
        }

        /// <summary>Broad at the foot, open at the top: one looks into the dark of it.</summary>
        private static void Sack(MeshBuilder body)
        {
            const float Foot = 0.01f, Top = 0.34f;
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            float fx = 0.19f, fz = 0.12f, tx = 0.17f, tz = 0.115f;
            Vector3[] low = { P(-fx, Foot, -fz), P(fx, Foot, -fz), P(fx, Foot, fz), P(-fx, Foot, fz) };
            Vector3[] middle = { P(-fx - 0.012f, 0.16f, -fz - 0.012f), P(fx + 0.012f, 0.16f, -fz - 0.012f), P(fx + 0.012f, 0.16f, fz + 0.012f), P(-fx - 0.012f, 0.16f, fz + 0.012f) };
            Vector3[] high = { P(-tx, Top, -tz), P(tx, Top, -tz), P(tx, Top, tz), P(-tx, Top, tz) };
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Vector3 outwards = Vector3.ProjectOnPlane((low[i] + low[j]) * 0.5f, Vector3.up).normalized;
                body.Quad(low[i], low[j], middle[j], middle[i], outwards);
                body.Quad(middle[i], middle[j], high[j], high[i], outwards);
            }

            body.Tint = new Color(0.06f, 0.045f, 0.035f);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Vector3 deep = Vector3.down * 0.2f, inwards = -Vector3.ProjectOnPlane((high[i] + high[j]) * 0.5f, Vector3.up).normalized;
                body.Quad(high[i] * 0.97f, high[j] * 0.97f, high[j] * 0.97f + deep, high[i] * 0.97f + deep, inwards);
            }

            body.Quad(high[0] + Vector3.down * 0.16f, high[1] + Vector3.down * 0.16f, high[2] + Vector3.down * 0.16f, high[3] + Vector3.down * 0.16f, Vector3.up);
        }

        /// <summary>Short stitches round a place.</summary>
        private static void Ring(MeshBuilder mesh, Vector3 middle, float radius)
        {
            const int Stitches = 18;
            for (int i = 0; i < Stitches; i++)
            {
                float a = i * Mathf.PI * 2f / Stitches, b = a + Mathf.PI * 1.2f / Stitches;
                Vector3 At(float angle, float r) => middle + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                mesh.Quad(At(a, radius), At(b, radius), At(b, radius + 0.005f), At(a, radius + 0.005f), Vector3.up);
            }
        }
    }
}
