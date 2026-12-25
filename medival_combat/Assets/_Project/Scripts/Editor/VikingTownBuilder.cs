using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Raids;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Makes what the generated Viking town (<see cref="VikingTown"/>) is drawn with, the snow, wood
    /// and roof materials, the ground's layers and the villagers' prefabs, and puts the town into the
    /// open scene. Textures: Textures/VikingTown, villagers: Models/Characters/Villagers (see the
    /// ATTRIBUTION.md of each).
    /// </summary>
    public static class VikingTownBuilder
    {
        private const string MaterialsFolder = "Assets/_Project/Materials/VikingTown";
        private const string TexturesFolder = "Assets/_Project/Textures/VikingTown";
        private const string VillagersFolder = "Assets/_Project/Models/Characters/Villagers";
        private const string PrefabsFolder = "Assets/_Project/Prefabs/Villagers";
        private const string Linen = "Assets/_Project/Textures/Colosseum/Linen/T_Linen";
        private const string WeaponsAt = "Assets/_Project/Data/Weapons/";
        private const string WeaponPrefabsAt = "Assets/_Project/Prefabs/Weapons/";
        private const string HorsePath = "Assets/_Project/Prefabs/Mounts/Horse.prefab";
        private const float SnowTile = 2f;

        private static readonly string[] Villagers = { "VillagerMan", "VillagerWoman" };
        private static readonly string[] PlainFolk = { "NordicWarrior" };
        private static readonly string[] Guards = { "VikingSoldierA", "VikingInfantry", "VikingSoldierB" };
        private static readonly string[] RoundShieldPrefabs = { "SM_DragonShield", "SM_BerserkerShield" };
        private static readonly string[] SmithyWeaponPrefabs = { "WM_HandAxe", "WM_ArmingSword", "WM_Longsword", "WM_GreatAxe", "WM_Spear" };

        /// <summary>Imports the textures and villagers and (re)builds their materials and prefabs.</summary>
        public static void Prepare()
        {
            foreach (string folder in new[] { MaterialsFolder, PrefabsFolder })
            {
                M0ArenaBuilder.EnsureFolder(folder);
            }

            ImportTextures();
            BuildVillagers();
        }

        public static VikingTown Build(Transform root, bool ring)
        {
            var town = root.gameObject.AddComponent<VikingTown>();
            town.Configure(Parts(), GroundMaterial(), Layers(), WaterMaterial(), Load<Material>("Assets/_Project/Materials/M_FX_Additive.mat"),
                Load<Material>("Assets/_Project/Materials/M_FX_Alpha.mat"), ring,
                RoundShieldPrefabs.Select(n => Load<GameObject>($"{WeaponPrefabsAt}{n}.prefab")).ToArray(),
                SmithyWeaponPrefabs.Select(n => Load<GameObject>($"{WeaponPrefabsAt}{n}.prefab")).ToArray());
            root.gameObject.AddComponent<TownFolk>().Configure(Folk(), Walkers(), SoldierPrefabs(Guards),
                Load<WeaponDefinition>(WeaponsAt + "W_Fists.asset"),
                new[]
                {
                    Arm("W_HandAxe", "S_DragonShield"),
                    Arm("W_ArmingSword", "S_BerserkerShield"),
                    Arm("W_Spear_OneHand", "S_BerserkerShield"),
                },
                bows: new[]
                {
                    Load<WeaponDefinition>(WeaponsAt + "W_HuntingBow.asset"),
                    Load<WeaponDefinition>(WeaponsAt + "W_Bow.asset"),
                },
                mount: Load<GameObject>(HorsePath),
                riders: new[]
                {
                    Arm("W_Spear_OneHand", "S_DragonShield"),
                    Arm("W_HandAxe", "S_BerserkerShield"),
                    Arm("W_ArmingSword", "S_DragonShield"),
                },
                huscarls: new[]
                {
                    Arm("W_GreatAxe", null),
                    Arm("W_HandAxe", "S_DragonShield"),
                    Arm("W_ArmingSword", "S_BerserkerShield"),
                });
            if (!ring)
            {
                root.gameObject.AddComponent<TownRaids>().Settings = Load<RaidSettings>(MedievalTownBuilder.RaidPath);
            }

            EditorUtility.SetDirty(town);
            return town;
        }

        private static TownFolk.Arms Arm(string weapon, string shield) => new TownFolk.Arms
        {
            weapon = Load<WeaponDefinition>($"{WeaponsAt}{weapon}.asset"),
            shield = shield != null ? Load<ShieldDefinition>($"{WeaponsAt}{shield}.asset") : null,
        };

        // ------------------------------------------------------------------ materials

        private static VikingTown.PartMaterial[] Parts() => new[]
        {
            Part(VikingTown.Part.Wood, Snowy("M_Town_Wood", "Wood", 1.5f, new Color(1.25f, 1.12f, 0.98f), 0.5f)),
            Part(VikingTown.Part.Planks, Snowy("M_Town_Planks", "Planks", 2f, new Color(1.3f, 1.16f, 1f), 0.55f)),
            Part(VikingTown.Part.Bark, Snowy("M_Town_Bark", "Bark", 2f, new Color(0.85f, 0.8f, 0.76f), 0.5f)),
            Part(VikingTown.Part.Shingle, Snowy("M_Town_Shingle", "Shingle", 0.54f, new Color(1f, 0.92f, 0.86f), 0.35f)),
            Part(VikingTown.Part.Thatch, Snowy("M_Town_Thatch", "Thatch", 2.5f, new Color(0.86f, 0.83f, 0.8f), 0.4f)),
            Part(VikingTown.Part.Snow, Snowy("M_Town_Snow", "Snow", SnowTile, Color.white, 0f, 0.35f)),
            Part(VikingTown.Part.Rock, Snowy("M_Town_Rock", "Rock", 2.7f, new Color(0.8f, 0.82f, 0.86f), 0.75f)),
            Part(VikingTown.Part.Mountain, Mountain()),
            Part(VikingTown.Part.Iron, Snowy("M_Town_Iron", null, 1f, new Color(0.17f, 0.165f, 0.16f), 0.3f, 0.45f, 0.7f)),
            Part(VikingTown.Part.Wool, Wool()),
            Part(VikingTown.Part.Branches, Branches()),
            Part(VikingTown.Part.Ice, Snowy("M_Town_Ice", null, 1f, new Color(0.66f, 0.8f, 0.88f), 0.8f, 0.7f)),
        };

        private static VikingTown.PartMaterial Part(VikingTown.Part part, Material material) => new VikingTown.PartMaterial { part = part, material = material };

        private static Material Snowy(string name, string set, float tile, Color color, float snow, float smoothness = 1f, float metallic = 0f)
        {
            Material material = Make(name, "MedievalCombat/SnowLit");
            Texture2D gloss = null;
            if (set != null)
            {
                string at = $"{TexturesFolder}/{set}/T_{set}";
                material.SetTexture("_BaseMap", Load<Texture2D>(at + "_BaseColor.jpg"));
                material.SetTexture("_BumpMap", Load<Texture2D>(at + "_Normal.jpg"));
                gloss = AssetDatabase.LoadAssetAtPath<Texture2D>(at + "_MetallicSmoothness.png");
                material.SetTextureScale("_BaseMap", Vector2.one / tile);
            }

            material.SetTexture("_MetallicGlossMap", gloss);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            Snow(material, snow);
            return material;
        }

        private static void Snow(Material material, float amount)
        {
            material.SetTexture("_SnowMap", Load<Texture2D>($"{TexturesFolder}/Snow/T_Snow_BaseColor.jpg"));
            material.SetTextureScale("_SnowMap", Vector2.one / SnowTile);
            material.SetFloat("_SnowAmount", amount);
        }

        /// <summary>The same rock forty times as large, for walls a kilometre off.</summary>
        private static Material Mountain()
        {
            Material material = Snowy("M_Town_Mountain", "Rock", 110f, new Color(0.8f, 0.82f, 0.86f), 0.85f);
            material.SetFloat("_BumpScale", 1.8f);
            return material;
        }

        private static Material Wool()
        {
            Material material = Snowy("M_Town_Wool", null, 1f, new Color(1.15f, 1.15f, 1.15f), 0.35f, 0.15f);
            material.SetTexture("_BaseMap", Load<Texture2D>(Linen + "_BaseColor.jpg"));
            material.SetTexture("_BumpMap", Load<Texture2D>(Linen + "_Normal.jpg"));
            material.SetTextureScale("_BaseMap", Vector2.one / 0.27f);
            return material;
        }

        private static Material Branches()
        {
            Material material = Snowy("M_Town_Branches", null, 1f, Color.white, 0.6f, 0.15f);
            material.SetTexture("_BaseMap", Load<Texture2D>($"{TexturesFolder}/Conifer/T_Conifer_Branch.png"));
            material.SetFloat("_AlphaClip", 1f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cutoff", 0.35f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_Through", 0.35f);
            material.SetFloat("_Sway", 0.05f);
            material.renderQueue = (int)RenderQueue.AlphaTest;
            return material;
        }

        private static Material WaterMaterial()
        {
            Material material = Make("M_Town_Water", "MedievalCombat/ColdWater");
            material.SetColor("_DeepColor", new Color(0.055f, 0.115f, 0.125f));
            material.SetFloat("_Smoothness", 0.86f);
            return material;
        }

        private static Material GroundMaterial() => Make("M_Town_Ground", "Universal Render Pipeline/Terrain/Lit");

        private static Material Make(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new System.InvalidOperationException($"[VikingTownBuilder] no shader {shaderName}");
            }

            string path = $"{MaterialsFolder}/{name}.mat";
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

        /// <summary>In the order of the ground's weights: snow, trodden track, pebbles, rock.</summary>
        private static TerrainLayer[] Layers() => new[]
        {
            Layer("Snow", 4.5f, 0.3f, Color.white),
            Layer("Track", 2.2f, 0.35f, Color.white),
            Layer("Pebbles", 2.16f, 0.45f, new Color(0.8f, 0.82f, 0.86f)),
            Layer("Rock", 5f, 0.25f, new Color(0.8f, 0.82f, 0.86f)),
        };

        private static TerrainLayer Layer(string set, float tile, float smoothness, Color tint)
        {
            string path = $"{MaterialsFolder}/TL_Town_{set}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }

            layer.diffuseTexture = Load<Texture2D>($"{TexturesFolder}/{set}/T_{set}_BaseColor.jpg");
            layer.normalMapTexture = Load<Texture2D>($"{TexturesFolder}/{set}/T_{set}_Normal.jpg");
            layer.tileSize = Vector2.one * tile;
            layer.smoothness = smoothness;
            layer.metallic = 0f;
            layer.diffuseRemapMax = tint;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static void ImportTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexturesFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                bool normal = path.Contains("_Normal"), colour = path.Contains("_BaseColor") || path.Contains("_Branch"), branch = path.Contains("_Branch");
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType == type && importer.sRGBTexture == colour && importer.anisoLevel == 8 && importer.mipMapsPreserveCoverage == branch)
                {
                    continue;
                }

                importer.textureType = type;
                importer.sRGBTexture = colour;
                importer.anisoLevel = 8;
                importer.maxTextureSize = 2048;
                importer.alphaIsTransparency = branch;
                importer.mipMapsPreserveCoverage = branch; // far boughs keep their fullness
                importer.alphaTestReferenceValue = 0.35f;
                importer.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------------ people

        private static GameObject[] Folk()
        {
            var made = new List<GameObject>();
            foreach (string name in Villagers)
            {
                made.Add(Load<GameObject>($"{PrefabsFolder}/{name}.prefab"));
                made.Add(Load<GameObject>($"{PrefabsFolder}/{name}_B.prefab"));
            }

            // Man, woman, the other man, the other woman, then the northerner.
            return new[] { made[0], made[2], made[1], made[3] }.Concat(SoldierPrefabs(PlainFolk)).ToArray();
        }

        private static GameObject[] Walkers() => new[] { Load<GameObject>($"{PrefabsFolder}/VillagerMan.prefab"), Load<GameObject>($"{PrefabsFolder}/VillagerMan_B.prefab") }
            .Concat(SoldierPrefabs(PlainFolk)).ToArray();

        private static GameObject[] SoldierPrefabs(string[] names) => names.Select(n => Load<GameObject>($"{SoldiersBuilder.PrefabsFolder}/Soldier_{n}.prefab")).ToArray();

        private static void BuildVillagers()
        {
            var controller = Load<RuntimeAnimatorController>(SoldierAnimationBuilder.ControllerPath);
            foreach (string name in Villagers)
            {
                string at = $"{VillagersFolder}/{name}/{name}";
                SoldiersBuilder.ConfigureImporter(at + ".fbx");
                var importer = (ModelImporter)AssetImporter.GetAtPath(at + ".fbx");
                if (!importer.generateMeshLods)
                {
                    importer.generateMeshLods = true; // dozens of them stand about
                    importer.SaveAndReimport();
                }

                foreach (string variant in new[] { "", "_B" })
                {
                    BuildVillager(at, name + variant, SoldiersBuilder.ImportTexture($"{at}_BaseColor{variant.TrimStart('_')}.png", true, 2048), controller);
                }
            }
        }

        private static void BuildVillager(string at, string name, Texture2D colour, RuntimeAnimatorController controller)
        {
            Material material = Make("M_" + name, "Universal Render Pipeline/Lit");
            material.SetTexture("_BaseMap", colour);
            material.SetTexture("_MetallicGlossMap", SoldiersBuilder.ImportTexture(at + "_MetallicSmoothness.png", false, 1024));
            material.SetTexture("_BumpMap", SoldiersBuilder.ImportTexture(at + "_Normal.png", false, 1024, TextureImporterType.NormalMap));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_ALPHATEST_ON"); // hair and beard
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.4f);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;

            var root = new GameObject(name);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(at + ".fbx"), root.transform);
                model.name = "Model";
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = material;
                }

                Animator animator = model.TryGetComponent(out Animator found) ? found : model.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(at + ".fbx").OfType<Avatar>().FirstOrDefault();
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = controller;
                SoldiersBuilder.Face(model.transform, animator);
                PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsFolder}/{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new System.InvalidOperationException($"[VikingTownBuilder] missing {path} (git lfs pull, or Build All Scenes first)");
        }
    }
}
