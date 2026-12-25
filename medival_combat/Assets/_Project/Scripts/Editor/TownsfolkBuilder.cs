using System;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Makes the prefabs of the people who live in the towns and the castle: one model each, dyed several ways
    /// (<see cref="Townsperson"/>), and the tools they work with. Models and textures:
    /// Models/Characters/Townsfolk and Models/Props/TownTools, made by scripts/townsfolk (see the ATTRIBUTION.md of each).
    /// </summary>
    public static class TownsfolkBuilder
    {
        private const string ModelsFolder = "Assets/_Project/Models/Characters/Townsfolk";
        private const string MaterialsFolder = "Assets/_Project/Materials/Townsfolk";
        private const string PrefabsFolder = "Assets/_Project/Prefabs/Townsfolk";
        private const string ToolsModel = "Assets/_Project/Models/Props/TownTools/TownTools.fbx";
        private const string ToolsColour = "Assets/_Project/Models/Props/TownTools/TownTools_BaseColor.jpg";
        private const string ToolSetPath = PrefabsFolder + "/ToolSet.asset";

        /// <summary>The people of the market town, as they are first met.</summary>
        public static readonly string[] Townspeople = { "Goodwife", "Farmer", "Maid", "Burgher", "Widow", "Smith", "Marketer", "Elder" };
        /// <summary>Those of the castle: smith, cook, groom and maid at their work, then the rest who live there.</summary>
        public static readonly string[] Servants = { "Smith", "Goodwife", "Farmer", "Maid", "Elder", "Marketer", "Burgher", "Widow" };
        /// <summary>The people of the Viking town.</summary>
        public static readonly string[] Northerners = { "Weaver", "Herder", "Housewife", "Greybeard", "Fisher", "Seafarer", "Hunter" };

        private static readonly (Chore chore, string tool)[] Tools =
        {
            (Chore.Chop, "Axe"), (Chore.Hammer, "Hammer"), (Chore.Sweep, "Broom"), (Chore.Fork, "Fork"),
            (Chore.Stir, "Paddle"), (Chore.Basket, "Basket"), (Chore.Sack, "Sack"),
        };

        private readonly struct Outfit
        {
            public readonly Color First, Second, Hair, Skin;

            public Outfit(Color first, Color second, Color hair, Color skin)
            {
                First = first;
                Second = second;
                Hair = hair;
                Skin = skin;
            }
        }

        /// <summary>No fur and no loose hair: nothing on them is cut out.</summary>
        private static readonly string[] Solid = { "Burgher", "Elder", "Farmer", "Goodwife", "Marketer", "Smith", "Widow" };

        private static readonly Color Fair = Color.white, Tanned = C(0.9f, 0.84f, 0.8f), Pale = C(1.04f, 1f, 0.98f);

        // What the undyed cloth and hair of the textures are multiplied with.
        private static readonly Dictionary<string, Outfit[]> Outfits = new Dictionary<string, Outfit[]>
        {
            ["Goodwife"] = new[]
            {
                new Outfit(C(0.62f, 0.3f, 0.24f), C(0.95f, 0.91f, 0.82f), C(0.75f, 0.5f, 0.3f), Fair),
                new Outfit(C(0.42f, 0.46f, 0.3f), C(0.9f, 0.86f, 0.78f), C(0.45f, 0.32f, 0.24f), Tanned),
                new Outfit(C(0.36f, 0.42f, 0.52f), C(0.84f, 0.76f, 0.62f), C(0.9f, 0.62f, 0.36f), Fair),
            },
            ["Farmer"] = new[]
            {
                new Outfit(C(0.62f, 0.62f, 0.44f), C(0.62f, 0.5f, 0.38f), C(0.9f, 0.6f, 0.4f), Fair),
                new Outfit(C(0.52f, 0.4f, 0.3f), C(0.36f, 0.4f, 0.45f), C(0.55f, 0.42f, 0.32f), Tanned),
                new Outfit(C(0.66f, 0.6f, 0.52f), C(0.4f, 0.28f, 0.2f), C(1f, 0.78f, 0.5f), Pale),
            },
            ["Maid"] = new[]
            {
                new Outfit(C(0.4f, 0.52f, 0.62f), C(0.92f, 0.89f, 0.81f), C(0.95f, 0.72f, 0.42f), Fair),
                new Outfit(C(0.7f, 0.5f, 0.34f), C(0.92f, 0.89f, 0.81f), C(0.55f, 0.36f, 0.24f), Pale),
                new Outfit(C(0.48f, 0.56f, 0.4f), C(0.86f, 0.8f, 0.68f), C(0.8f, 0.42f, 0.24f), Fair),
            },
            ["Burgher"] = new[]
            {
                new Outfit(C(0.5f, 0.26f, 0.22f), C(0.42f, 0.46f, 0.52f), C(0.9f, 0.6f, 0.4f), Fair),
                new Outfit(C(0.26f, 0.36f, 0.34f), C(0.6f, 0.44f, 0.26f), C(0.6f, 0.45f, 0.35f), Tanned),
                new Outfit(C(0.34f, 0.3f, 0.44f), C(0.52f, 0.24f, 0.2f), C(1f, 0.85f, 0.6f), Pale),
            },
            ["Widow"] = new[]
            {
                new Outfit(C(0.34f, 0.32f, 0.34f), C(0.9f, 0.88f, 0.83f), C(1f, 0.99f, 0.98f), Fair),
                new Outfit(C(0.4f, 0.33f, 0.27f), C(0.88f, 0.84f, 0.76f), C(1f, 0.99f, 0.98f), Tanned),
            },
            ["Smith"] = new[]
            {
                new Outfit(C(0.78f, 0.74f, 0.66f), C(0.4f, 0.36f, 0.33f), C(0.9f, 0.6f, 0.4f), Fair),
                new Outfit(C(0.56f, 0.44f, 0.34f), C(0.34f, 0.3f, 0.28f), C(0.5f, 0.38f, 0.3f), Tanned),
            },
            ["Marketer"] = new[]
            {
                new Outfit(C(0.66f, 0.52f, 0.26f), C(0.8f, 0.56f, 0.46f), C(0.5f, 0.35f, 0.25f), Fair),
                new Outfit(C(0.36f, 0.44f, 0.4f), C(0.78f, 0.7f, 0.54f), C(0.8f, 0.5f, 0.3f), Pale),
                new Outfit(C(0.56f, 0.3f, 0.32f), C(0.52f, 0.56f, 0.6f), C(0.6f, 0.45f, 0.32f), Tanned),
            },
            ["Elder"] = new[]
            {
                new Outfit(C(0.44f, 0.4f, 0.36f), C(0.55f, 0.42f, 0.3f), C(1.02f, 1.01f, 0.99f), Fair),
                new Outfit(C(0.34f, 0.38f, 0.44f), C(0.42f, 0.36f, 0.32f), C(0.92f, 0.9f, 0.88f), Pale),
            },
            ["Weaver"] = new[]
            {
                new Outfit(C(0.96f, 0.94f, 0.9f), C(0.27f, 0.24f, 0.22f), C(1f, 0.8f, 0.52f), Fair),
                new Outfit(C(0.4f, 0.44f, 0.5f), C(0.36f, 0.28f, 0.22f), C(0.62f, 0.4f, 0.25f), Pale),
                new Outfit(C(0.62f, 0.48f, 0.32f), C(0.22f, 0.22f, 0.24f), C(0.92f, 0.56f, 0.32f), Fair),
            },
            ["Herder"] = new[]
            {
                new Outfit(C(0.34f, 0.33f, 0.31f), C(0.3f, 0.27f, 0.25f), C(0.8f, 0.62f, 0.42f), Fair),
                new Outfit(C(0.46f, 0.36f, 0.26f), C(0.24f, 0.27f, 0.3f), C(0.55f, 0.42f, 0.32f), Tanned),
                new Outfit(C(0.3f, 0.36f, 0.34f), C(0.36f, 0.26f, 0.22f), C(1f, 0.84f, 0.58f), Pale),
            },
            ["Housewife"] = new[]
            {
                new Outfit(C(0.44f, 0.22f, 0.17f), C(0.84f, 0.8f, 0.76f), C(0.72f, 0.5f, 0.32f), Fair),
                new Outfit(C(0.3f, 0.34f, 0.3f), C(0.6f, 0.56f, 0.54f), C(0.95f, 0.78f, 0.5f), Pale),
                new Outfit(C(0.28f, 0.32f, 0.42f), C(0.72f, 0.6f, 0.5f), C(0.85f, 0.46f, 0.26f), Fair),
            },
            ["Greybeard"] = new[]
            {
                new Outfit(C(0.36f, 0.3f, 0.25f), C(0.21f, 0.22f, 0.24f), C(1.12f, 1.1f, 1.06f), Fair),
                new Outfit(C(0.42f, 0.4f, 0.36f), C(0.3f, 0.2f, 0.17f), C(0.98f, 0.92f, 0.84f), Tanned),
            },
            ["Fisher"] = new[]
            {
                new Outfit(C(0.52f, 0.36f, 0.17f), C(0.27f, 0.25f, 0.24f), C(0.6f, 0.45f, 0.3f), Fair),
                new Outfit(C(0.36f, 0.18f, 0.15f), C(0.42f, 0.36f, 0.28f), C(0.9f, 0.66f, 0.4f), Pale),
                new Outfit(C(0.34f, 0.4f, 0.4f), C(0.32f, 0.28f, 0.26f), C(0.5f, 0.4f, 0.32f), Tanned),
            },
            ["Seafarer"] = new[]
            {
                new Outfit(C(0.24f, 0.3f, 0.36f), C(0.24f, 0.21f, 0.19f), C(0.94f, 0.88f, 0.78f), Fair),
                new Outfit(C(0.44f, 0.3f, 0.2f), C(0.28f, 0.28f, 0.3f), C(0.7f, 0.46f, 0.28f), Tanned),
                new Outfit(C(0.4f, 0.42f, 0.34f), C(0.26f, 0.2f, 0.18f), C(1f, 0.76f, 0.46f), Pale),
            },
            ["Hunter"] = new[]
            {
                new Outfit(C(0.2f, 0.19f, 0.19f), C(0.86f, 0.78f, 0.7f), C(0.66f, 0.46f, 0.28f), Fair),
                new Outfit(C(0.34f, 0.26f, 0.2f), C(0.62f, 0.56f, 0.52f), C(0.95f, 0.72f, 0.44f), Pale),
                new Outfit(C(0.24f, 0.28f, 0.26f), C(0.74f, 0.6f, 0.46f), C(0.48f, 0.36f, 0.28f), Tanned),
            },
        };

        private static Color C(float r, float g, float b) => new Color(r, g, b);

        /// <summary>(Re)builds the prefabs of these people, in this order.</summary>
        public static GameObject[] Build(string[] names)
        {
            M0ArenaBuilder.EnsureFolder(MaterialsFolder);
            M0ArenaBuilder.EnsureFolder(PrefabsFolder);
            ToolSet tools = BuildTools();
            var controller = Load<RuntimeAnimatorController>(SoldierAnimationBuilder.ControllerPath);
            return Array.ConvertAll(names, name => BuildOne(name, tools, controller));
        }

        private static GameObject BuildOne(string name, ToolSet tools, RuntimeAnimatorController controller)
        {
            string at = $"{ModelsFolder}/{name}/{name}", model = at + ".fbx";
            SoldiersBuilder.ConfigureImporter(model);
            var importer = (ModelImporter)AssetImporter.GetAtPath(model);
            if (!importer.generateMeshLods)
            {
                importer.generateMeshLods = true; // dozens of them stand about
                importer.SaveAndReimport();
            }

            Texture2D colour = SoldiersBuilder.ImportTexture(at + "_BaseColor.jpg", true, 2048);
            Texture2D normal = SoldiersBuilder.ImportTexture(at + "_Normal.png", false, 1024, TextureImporterType.NormalMap);
            Texture2D mask = SoldiersBuilder.ImportTexture(at + "_Mask.png", false, 1024);
            Outfit[] worn = Outfits[name];
            var dyed = new Material[worn.Length];
            for (int i = 0; i < worn.Length; i++)
            {
                Material material = Make($"{name}_{i + 1}", "MedievalCombat/FolkLit");
                material.SetTexture("_BaseMap", colour);
                material.SetTexture("_BumpMap", normal);
                material.SetTexture("_MaskMap", mask);
                material.SetColor("_Dye1", worn[i].First);
                material.SetColor("_Dye2", worn[i].Second);
                material.SetColor("_Hair", worn[i].Hair);
                material.SetColor("_Skin", worn[i].Skin);
                bool fur = !Solid.Contains(name);
                material.SetFloat("_Fur", fur ? 1f : 0f);
                if (fur)
                {
                    material.EnableKeyword("_FUR");
                }
                else
                {
                    material.DisableKeyword("_FUR");
                }

                material.renderQueue = (int)(fur ? RenderQueue.AlphaTest : RenderQueue.Geometry);
                dyed[i] = material;
            }

            var root = new GameObject(name);
            try
            {
                var body = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(model), root.transform);
                body.name = "Model";
                foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = dyed[0];
                }

                Animator animator = body.TryGetComponent(out Animator found) ? found : body.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(model).OfType<Avatar>().FirstOrDefault();
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = controller;
                SoldiersBuilder.Face(body.transform, animator);
                root.AddComponent<Townsperson>().Configure(dyed, tools);
                return PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsFolder}/{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static ToolSet BuildTools()
        {
            Material material = Make("TownTools", "Universal Render Pipeline/Lit");
            material.SetTexture("_BaseMap", SoldiersBuilder.ImportTexture(ToolsColour, true, 1024));
            material.SetFloat("_Smoothness", 0.25f);
            var held = new ToolSet.Tool[Tools.Length];
            var all = (GameObject)Object.Instantiate(Load<GameObject>(ToolsModel));
            try
            {
                for (int i = 0; i < Tools.Length; i++)
                {
                    Transform shape = all.transform.Find(Tools[i].tool);
                    if (shape == null)
                    {
                        throw new InvalidOperationException($"[TownsfolkBuilder] no {Tools[i].tool} in {ToolsModel}");
                    }

                    var tool = new GameObject(Tools[i].tool);
                    shape.SetParent(tool.transform, false); // its turn and size are the model's own
                    shape.localPosition = Vector3.zero;
                    shape.GetComponent<MeshRenderer>().sharedMaterial = material;
                    held[i] = new ToolSet.Tool { chore = Tools[i].chore, prefab = PrefabUtility.SaveAsPrefabAsset(tool, $"{PrefabsFolder}/Tool_{Tools[i].tool}.prefab") };
                    Object.DestroyImmediate(tool);
                }
            }
            finally
            {
                Object.DestroyImmediate(all);
            }

            var set = AssetDatabase.LoadAssetAtPath<ToolSet>(ToolSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<ToolSet>();
                AssetDatabase.CreateAsset(set, ToolSetPath);
            }

            set.Configure(held);
            EditorUtility.SetDirty(set);
            return set;
        }

        private static Material Make(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new InvalidOperationException($"[TownsfolkBuilder] no shader {shaderName}");
            }

            string path = $"{MaterialsFolder}/M_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new InvalidOperationException($"[TownsfolkBuilder] missing {path} (git lfs pull, or Build All Scenes first)");
        }
    }
}
