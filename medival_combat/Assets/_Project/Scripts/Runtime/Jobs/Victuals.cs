using System.Collections.Generic;
using MedievalCombat.Arena;
using MedievalCombat.Career;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Something to eat or to drink as it lies there or is in a hand: a loaf, a roast leg, a small cask of ale, a
    /// clay bottle of mead. It stands on its origin. Bread and meat get less with every bite.
    /// </summary>
    public sealed class Victuals : MonoBehaviour
    {
        private static readonly Color Crust = new Color(0.66f, 0.40f, 0.17f), Crumb = new Color(0.80f, 0.66f, 0.45f),
            Brown = new Color(0.40f, 0.19f, 0.10f), Pink = new Color(0.66f, 0.36f, 0.27f), Bone = new Color(0.78f, 0.70f, 0.56f),
            Oak = new Color(0.50f, 0.32f, 0.17f), Clay = new Color(0.60f, 0.36f, 0.22f), Cork = new Color(0.72f, 0.56f, 0.38f), Wax = new Color(0.86f, 0.62f, 0.16f);

        private readonly List<GameObject> _bites = new List<GameObject>(); // the first is the first to go

        public Food Kind { get; private set; }
        /// <summary>Where a hand closes on it, the way the fingers go round (its axis), and how thick it is there, in its own space.</summary>
        public Vector3 Grip { get; private set; }
        public Vector3 Bar { get; private set; }
        public float Radius { get; private set; }
        /// <summary>What goes to the mouth: the end he bites off, or the neck of a bottle.</summary>
        public Vector3 Mouth { get; private set; }

        public static Victuals Make(Food kind, Transform parent, PropMaterials materials)
        {
            var made = new GameObject(FoodRules.Id(kind)).AddComponent<Victuals>();
            made.transform.SetParent(parent, false);
            made.Kind = kind;
            switch (kind)
            {
                case Food.Bread:
                    made.Loaf(materials);
                    break;
                case Food.Roast:
                    made.Leg(materials);
                    break;
                case Food.Ale:
                    made.Cask(materials);
                    break;
                default:
                    made.Bottle(materials);
                    break;
            }

            return made;
        }

        /// <summary>So many bites have been taken out of it.</summary>
        public void Show(int bitten)
        {
            for (int i = 0; i < _bites.Count; i++)
            {
                _bites[i].SetActive(i >= bitten);
            }
        }

        private static MeshBuilder Stuff(int seed, Color tint) => new MeshBuilder { Vary = new System.Random(seed), Spread = 0.07f, Tint = tint };

        /// <summary>A round bar of this length along X, thick in the middle, from one end to the other in slices: each shows what it is like inside.</summary>
        private void Slices(PropMaterials materials, int count, float from, float to, System.Func<float, float> radius, float height, Color outside, Color inside)
        {
            const int Rings = 3, Round = 14;
            for (int i = 0; i < count; i++)
            {
                MeshBuilder slice = Stuff(40 + i, outside);
                float a = Mathf.Lerp(from, to, i / (float)count), b = Mathf.Lerp(from, to, (i + 1f) / count);
                for (int ring = 0; ring < Rings; ring++)
                {
                    float x0 = Mathf.Lerp(a, b, ring / (float)Rings), x1 = Mathf.Lerp(a, b, (ring + 1f) / Rings);
                    slice.Cylinder(new Vector3(x0, height, 0f), Vector3.right * Mathf.Sign(to - from), radius(x0), radius(x1), Mathf.Abs(x1 - x0), Round, caps: false);
                }

                slice.Tint = inside;
                Vector3 back = Vector3.right * Mathf.Sign(from - to);
                slice.Cylinder(new Vector3(a, height, 0f), back, radius(a) * 0.985f, radius(a) * 0.9f, 0.003f, Round);
                slice.Cylinder(new Vector3(b, height, 0f), -back, radius(b) * 0.985f, radius(b) * 0.9f, 0.003f, Round);
                _bites.Add(Props.Piece(transform, "Slice " + i, slice, materials.Painted));
            }
        }

        private void Loaf(PropMaterials materials)
        {
            const float Half = 0.125f, Thick = 0.052f;
            static float Round(float x) => Thick * Mathf.Sqrt(Mathf.Max(0.03f, 1f - Mathf.Pow(Mathf.Abs(x) / (Half + 0.004f), 2.6f)));
            Slices(materials, FoodRules.Bites(Food.Bread), Half, -Half, Round, Thick * 0.92f, Crust, Crumb);
            (Grip, Bar, Radius, Mouth) = (new Vector3(-0.055f, Thick * 0.92f, 0f), Vector3.right, 0.045f, new Vector3(Half, Thick, 0f));
        }

        private void Leg(PropMaterials materials)
        {
            const float High = 0.055f;
            MeshBuilder bone = Stuff(3, Bone);
            bone.Cylinder(new Vector3(-0.17f, High, 0f), Vector3.right, 0.011f, 0.011f, 0.27f, 10);
            bone.Ellipsoid(new Vector3(-0.172f, High, 0.009f), new Vector3(0.016f, 0.015f, 0.014f));
            bone.Ellipsoid(new Vector3(-0.172f, High, -0.009f), new Vector3(0.016f, 0.015f, 0.014f));
            Props.Piece(transform, "Bone", bone, materials.Painted);
            static float Meat(float x) => x > 0.03f ? 0.055f * Mathf.Sqrt(Mathf.Max(0.05f, 1f - Mathf.Pow((x - 0.03f) / 0.092f, 2f))) : Mathf.Lerp(0.017f, 0.055f, SwingUp((x + 0.07f) / 0.10f));
            Slices(materials, FoodRules.Bites(Food.Roast), 0.12f, -0.07f, Meat, High, Brown, Pink);
            (Grip, Bar, Radius, Mouth) = (new Vector3(-0.125f, High, 0f), Vector3.right, 0.016f, new Vector3(0.11f, High, 0f));
        }

        private static float SwingUp(float t) => Combat.SwingMath.SmoothStep01(Mathf.Clamp01(t));

        /// <summary>Staves and two hoops, with a spout to drink from.</summary>
        private void Cask(PropMaterials materials)
        {
            MeshBuilder wood = Stuff(5, Oak), iron = Stuff(6, Color.white);
            wood.Lathe(Vector3.zero, new[] { new Vector2(0f, 0f), new Vector2(0.040f, 0f), new Vector2(0.050f, 0.05f), new Vector2(0.050f, 0.10f), new Vector2(0.040f, 0.15f), new Vector2(0.016f, 0.152f), new Vector2(0.016f, 0.19f), new Vector2(0.019f, 0.192f), new Vector2(0.019f, 0.205f), new Vector2(0f, 0.205f) }, 16);
            foreach (float y in new[] { 0.022f, 0.118f })
            {
                iron.Cylinder(new Vector3(0f, y, 0f), Vector3.up, y < 0.05f ? 0.0462f : 0.0482f, y < 0.05f ? 0.0488f : 0.0455f, 0.014f, 16, caps: false);
            }

            Props.Piece(transform, "Staves", wood, materials.Painted);
            Props.Piece(transform, "Hoops", iron, materials.Iron);
            (Grip, Bar, Radius, Mouth) = (new Vector3(0f, 0.075f, 0f), Vector3.up, 0.050f, new Vector3(0f, 0.205f, 0f));
        }

        private void Bottle(PropMaterials materials)
        {
            MeshBuilder clay = Stuff(8, Clay);
            clay.Lathe(Vector3.zero, new[] { new Vector2(0f, 0f), new Vector2(0.034f, 0f), new Vector2(0.050f, 0.035f), new Vector2(0.048f, 0.075f), new Vector2(0.030f, 0.115f), new Vector2(0.016f, 0.14f), new Vector2(0.015f, 0.18f), new Vector2(0.021f, 0.19f), new Vector2(0.018f, 0.196f), new Vector2(0f, 0.196f) }, 18);
            clay.Tint = Wax; // honey-yellow, so that one sees what is in it
            clay.Cylinder(new Vector3(0f, 0.062f, 0f), Vector3.up, 0.0505f, 0.0495f, 0.012f, 18, caps: false);
            clay.Tint = Cork;
            clay.Cylinder(new Vector3(0f, 0.19f, 0f), Vector3.up, 0.012f, 0.014f, 0.022f, 10);
            Props.Piece(transform, "Clay", clay, materials.Painted);
            (Grip, Bar, Radius, Mouth) = (new Vector3(0f, 0.075f, 0f), Vector3.up, 0.046f, new Vector3(0f, 0.2f, 0f));
        }
    }
}
