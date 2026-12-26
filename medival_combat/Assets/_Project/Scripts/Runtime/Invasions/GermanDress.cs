using System.Collections.Generic;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// Puts on the Germans what makes them Germans, over bodies, a shield and a horse that others have too: every
    /// combination is one material, shared by all who wear it. The pictures are in Resources/Germans.
    /// </summary>
    public sealed class GermanDress : MonoBehaviour
    {
        private const string Folder = "Germans/";
        /// <summary>The gloss of a shield whose face is bare wood and paint.</summary>
        public const string BareShield = "ShieldBare_MetallicSmoothness";
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap"), BaseColor = Shader.PropertyToID("_BaseColor"), Gloss = Shader.PropertyToID("_MetallicGlossMap");

        /// <summary>The horse is a grey: how much of each colour is left of it, on its body and its mane (linear). The first is as it is.</summary>
        private static readonly (Color body, Color mane)[] CoatColours =
        {
            (Color.white, Color.white),
            (new Color(0.13f, 0.115f, 0.105f), new Color(0.13f, 0.12f, 0.11f)), // black
            (new Color(0.34f, 0.225f, 0.155f), new Color(0.10f, 0.08f, 0.07f)), // bay
            (new Color(0.47f, 0.30f, 0.20f), new Color(0.46f, 0.31f, 0.21f)), // chestnut
            (new Color(0.72f, 0.58f, 0.38f), new Color(0.30f, 0.24f, 0.18f)), // dun
        };

        public const int Black = 1;
        public static int Coats => CoatColours.Length;

        private readonly Dictionary<(Material, string), Material> _made = new Dictionary<(Material, string), Material>();
        private PropMaterials _stuff;
        private readonly Dictionary<string, Mesh> _shapes = new Dictionary<string, Mesh>();

        public PropMaterials Stuff => _stuff;

        public GermanDress Take(PropMaterials stuff)
        {
            _stuff = new PropMaterials { Wood = Carried(stuff.Wood), Iron = Carried(stuff.Iron), Cloth = Carried(stuff.Cloth) };
            return this;
        }

        /// <summary>The city's materials age by where they stand, which would crawl over a thing that is carried about.</summary>
        private Material Carried(Material standing)
        {
            var carried = new Material(standing) { name = standing.name + " carried" };
            foreach (string age in new[] { "_Drift", "_Splash", "_Streaks", "_Moss" })
            {
                carried.SetFloat(age, 0f);
            }

            _made.Add((standing, "carried"), carried);
            return carried;
        }

        private void OnDestroy()
        {
            foreach (Material material in _made.Values)
            {
                Destroy(material);
            }

            foreach (Mesh shape in _shapes.Values)
            {
                Destroy(shape);
            }
        }

        /// <summary>He has just been stood there, in the saddle already, and nobody has looked at what he is made of.</summary>
        public void Put(MeleeCombatant man, Germans.Look look)
        {
            if (look.Clothes != null)
            {
                foreach (SkinnedMeshRenderer skin in man.GetComponent<SoldierBody>().Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    skin.sharedMaterial = Dyed(skin.sharedMaterial, look.Clothes);
                }
            }

            if (look.Paint != null && man.ShieldModel != null)
            {
                foreach (MeshRenderer face in man.ShieldModel.GetComponentsInChildren<MeshRenderer>(true))
                {
                    face.sharedMaterial = Dyed(face.sharedMaterial, look.Paint, BareShield);
                }
            }

            GiveAsh(man);
            man.WeaponChanged += _ => GiveAsh(man); // in the saddle he may take it in the other grip, and gets it anew

            if (man.Ride != null)
            {
                Groom(man.Ride.gameObject, look.Coat);
            }
        }

        private Material Dyed(Material plain, string picture, string gloss = null)
        {
            if (_made.TryGetValue((plain, picture), out Material dyed))
            {
                return dyed;
            }

            var texture = Resources.Load<Texture2D>(Folder + picture);
            if (texture == null)
            {
                Debug.LogWarning($"[GermanDress] no {picture}");
                return plain;
            }

            dyed = new Material(plain) { name = plain.name + " " + picture };
            dyed.SetTexture(BaseMap, texture);
            if (gloss != null)
            {
                dyed.SetTexture(Gloss, Resources.Load<Texture2D>(Folder + gloss));
            }

            _made.Add((plain, picture), dyed);
            return dyed;
        }

        private void Groom(GameObject horse, int coat)
        {
            if (coat == 0)
            {
                return;
            }

            foreach (SkinnedMeshRenderer skin in horse.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Material[] parts = skin.sharedMaterials; // its body, its mane and tail, its saddle
                for (int i = 0; i < Mathf.Min(2, parts.Length); i++)
                {
                    parts[i] = Tinted(parts[i], "coat " + coat, i == 0 ? CoatColours[coat].body : CoatColours[coat].mane);
                }

                skin.sharedMaterials = parts;
            }
        }

        private Material Tinted(Material plain, string name, Color linear)
        {
            if (!_made.TryGetValue((plain, name), out Material tinted))
            {
                tinted = new Material(plain) { name = plain.name + " " + name };
                tinted.SetColor(BaseColor, linear.gamma);
                _made.Add((plain, name), tinted);
            }

            return tinted;
        }

        /// <summary>A spear of theirs is a plain ash pole with a small iron leaf, as long as the other and held like it.</summary>
        private void GiveAsh(MeleeCombatant man)
        {
            if (man.Weapon == null || !man.Weapon.name.StartsWith("W_Spear", System.StringComparison.Ordinal) || man.WeaponModel == null)
            {
                return;
            }

            var mesh = man.WeaponModel.GetComponentInChildren<MeshFilter>(true);
            if (mesh != null && mesh.TryGetComponent(out MeshRenderer look))
            {
                mesh.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                mesh.sharedMesh = Shape("spear", () => Ash(2.2f));
                look.sharedMaterials = new[] { _stuff.Wood, _stuff.Iron };
            }
        }

        /// <summary>Made once, for all who carry one.</summary>
        internal Mesh Shape(string name, System.Func<Mesh> make)
        {
            if (!_shapes.TryGetValue(name, out Mesh shape))
            {
                _shapes[name] = shape = make();
            }

            return shape;
        }

        /// <summary>From its butt along +Z.</summary>
        internal static Mesh Ash(float length)
        {
            Vector3 z = Vector3.forward;
            var wood = new MeshBuilder { Vary = new System.Random(3), GrainAlong = true, Tint = new Color(0.62f, 0.50f, 0.36f) };
            wood.Cylinder(Vector3.zero, z, 0.011f, 0.0135f, 0.7f, 8);
            wood.Cylinder(z * 0.7f, z, 0.0135f, 0.0135f, 0.6f, 8, caps: false);
            wood.Cylinder(z * 1.3f, z, 0.0135f, 0.011f, length - 1.57f, 8);
            var iron = new MeshBuilder { Vary = new System.Random(4) };
            iron.Cylinder(z * (length - 0.34f), z, 0.0145f, 0.011f, 0.13f, 8);
            Vector3[] At(float from, float half, float thick) => new[]
            {
                z * (length - from) + Vector3.left * half, z * (length - from) + Vector3.down * thick, z * (length - from) + Vector3.right * half, z * (length - from) + Vector3.up * thick,
            };
            Vector3[] neck = At(0.23f, 0.011f, 0.008f), broad = At(0.15f, 0.027f, 0.006f), point = At(0f, 0.001f, 0.001f);
            iron.Block(neck[0], neck[1], neck[2], neck[3], broad[0], broad[1], broad[2], broad[3]);
            iron.Block(broad[0], broad[1], broad[2], broad[3], point[0], point[1], point[2], point[3]);
            return Join("Ash spear", wood, iron);
        }

        /// <summary>Several materials on one mesh.</summary>
        private static Mesh Join(string name, params MeshBuilder[] parts)
        {
            var pieces = new CombineInstance[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                pieces[i].mesh = parts[i].ToMesh(name + i);
            }

            var joined = new Mesh { name = name };
            joined.CombineMeshes(pieces, mergeSubMeshes: false, useMatrices: false);
            foreach (CombineInstance piece in pieces)
            {
                Destroy(piece.mesh);
            }

            return joined;
        }
    }
}
