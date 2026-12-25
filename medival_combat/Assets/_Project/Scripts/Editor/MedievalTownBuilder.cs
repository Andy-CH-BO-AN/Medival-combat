using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Raids;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Places the procedural medieval town (<see cref="MedievalTown"/>) into the open scene, creates
    /// and configures all its URP PBR materials from Poly Haven CC0 textures, ensures correct texture
    /// import settings, and applies warm sunlit countryside atmosphere lighting.
    /// </summary>
    public static class MedievalTownBuilder
    {
        private const string MaterialsFolder = "Assets/_Project/Materials/MedievalTown";
        private const string TownTexturesFolder = "Assets/_Project/Textures/MedievalTown";
        private const string ColosseumTexturesFolder = "Assets/_Project/Textures/Colosseum";
        private const string SmokeMaterialPath = "Assets/_Project/Materials/M_FX_Alpha.mat";
        private const string SkyTexturePath = "Assets/_Project/Textures/Sky/HDRI_Kloofendal38d.hdr";
        private const string FistsWeaponPath = "Assets/_Project/Data/Weapons/W_Fists.asset";
        private const string WeaponsFolder = "Assets/_Project/Data/Weapons";
        /// <summary>When bandits come, how many and with what; kept by hand, for both towns.</summary>
        internal const string RaidPath = "Assets/_Project/Data/Raid.asset";
        private const string HorsePath = "Assets/_Project/Prefabs/Mounts/Horse.prefab";
        private const string VillagersFolder = "Assets/_Project/Prefabs/Villagers";
        private static readonly string[] GuardSoldierNames = { "NordicWarrior", "DragonOathguard", "VarangianCaptain", "VikingInfantry" };
        private static readonly (string weapon, string shield)[] GuardArms =
        {
            ("W_Partisan", null), ("W_ArmingSword", "S_Shield"), ("W_Spear_OneHand", "S_Shield"), ("W_ArmingSword", "S_PaladinShield"),
        };
        private static readonly (string weapon, string shield)[] CavalryArms =
        {
            ("W_Spear_OneHand", "S_Shield"), ("W_ArmingSword", "S_PaladinShield"),
        };
        /// <summary>The people of the town, by turns. None looks like the bandits who raid it.</summary>
        private static readonly string[] VillagerPrefabPaths =
        {
            VillagersFolder + "/VillagerMan.prefab",
            VillagersFolder + "/VillagerWoman.prefab",
            SoldiersBuilder.PrefabsFolder + "/Soldier_NordicWarrior.prefab",
            VillagersFolder + "/VillagerWoman_B.prefab",
            VillagersFolder + "/VillagerMan_B.prefab",
        };

        /// <summary>
        /// Aligns the HDRI sun azimuth (u = 0.5999 → -36°) with the town's directional light
        /// (yaw -38° → sun azimuth -52°): _Rotation = -52 - (-36) = -16 → 344°.
        /// </summary>
        private const float SkyRotation = 344f;

        private readonly struct TextureSet
        {
            public readonly string Root;
            public readonly string Name;
            public readonly float TileMetres;
            public readonly int MaxSize;

            public TextureSet(string root, string name, float tileMetres, int maxSize = 2048)
            {
                Root = root;
                Name = name;
                TileMetres = tileMetres;
                MaxSize = maxSize;
            }
        }

        // Poly Haven CC0 sets in Textures/MedievalTown (see ATTRIBUTION.md)
        private static readonly TextureSet Dirt = new TextureSet(TownTexturesFolder, "Dirt", 2.07f, 2048);
        private static readonly TextureSet Wood = new TextureSet(TownTexturesFolder, "Wood", 1.80f, 2048);
        private static readonly TextureSet Bark = new TextureSet(TownTexturesFolder, "Bark", 1.00f, 1024);
        private static readonly TextureSet Plaster = new TextureSet(TownTexturesFolder, "Plaster", 3.00f, 2048);
        private static readonly TextureSet RoofTile = new TextureSet(TownTexturesFolder, "RoofTile", 2.50f, 2048);
        private static readonly TextureSet Thatch = new TextureSet(TownTexturesFolder, "Thatch", 2.50f, 2048);
        private static readonly TextureSet StoneWall = new TextureSet(TownTexturesFolder, "StoneWall", 2.00f, 2048);
        private static readonly TextureSet RoofSlate = new TextureSet(TownTexturesFolder, "RoofSlate", 3.00f, 1024);
        private static readonly TextureSet Beam = new TextureSet(TownTexturesFolder, "Beam", 1.60f, 1024);
        private static readonly TextureSet Rock = new TextureSet(TownTexturesFolder, "Rock", 2.20f, 1024);

        // Shared CC0 sets from Textures/Colosseum
        private static readonly TextureSet Grass = new TextureSet(ColosseumTexturesFolder, "Grass", 2.51f, 1024);
        private static readonly TextureSet Linen = new TextureSet(ColosseumTexturesFolder, "Linen", 0.2707f, 1024);

        public static MedievalTown Build(Transform root, bool forDuels = false)
        {
            var villagers = new System.Collections.Generic.List<GameObject>();
            foreach (string path in VillagerPrefabPaths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null)
                {
                    villagers.Add(prefab);
                }
                else
                {
                    Debug.LogWarning($"[MedievalTownBuilder] missing villager prefab {path}");
                }
            }

            WeaponDefinition fists = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(FistsWeaponPath);
            if (fists == null)
            {
                Debug.LogWarning($"[MedievalTownBuilder] missing fists weapon {FistsWeaponPath}");
            }

            LivestockBuilder.Build(out GameObject cow, out GameObject sheep);
            var guards = new System.Collections.Generic.List<GameObject>();
            foreach (string name in GuardSoldierNames)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldiersBuilder.PrefabsFolder}/Soldier_{name}.prefab");
                if (prefab != null)
                {
                    guards.Add(prefab);
                }
            }

            var guardKit = new MedievalTown.GuardKit
            {
                soldiers = guards.ToArray(),
                arms = System.Array.ConvertAll(GuardArms, pair => new MedievalTown.Arms
                {
                    weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>($"{WeaponsFolder}/{pair.weapon}.asset"),
                    shield = pair.shield != null ? AssetDatabase.LoadAssetAtPath<ShieldDefinition>($"{WeaponsFolder}/{pair.shield}.asset") : null,
                }),
                bows = new[]
                {
                    AssetDatabase.LoadAssetAtPath<WeaponDefinition>($"{WeaponsFolder}/W_HuntingBow.asset"),
                    AssetDatabase.LoadAssetAtPath<WeaponDefinition>($"{WeaponsFolder}/W_Bow.asset"),
                },
                horse = AssetDatabase.LoadAssetAtPath<GameObject>(HorsePath),
                cavalryArms = System.Array.ConvertAll(CavalryArms, pair => new MedievalTown.Arms
                {
                    weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>($"{WeaponsFolder}/{pair.weapon}.asset"),
                    shield = pair.shield != null ? AssetDatabase.LoadAssetAtPath<ShieldDefinition>($"{WeaponsFolder}/{pair.shield}.asset") : null,
                }),
            };

            var town = root.gameObject.AddComponent<MedievalTown>();
            town.Configure(Parts(), PlantMaterials(), Smoke(), villagers.ToArray(), fists, cow, sheep, forDuels, guardKit);
            if (!forDuels)
            {
                root.gameObject.AddComponent<TownRaids>().Settings = AssetDatabase.LoadAssetAtPath<RaidSettings>(RaidPath);
            }

            AssetDatabase.SaveAssets();
            return town;
        }

        /// <summary>The material of every part, for the town and for what else is built in its manner.</summary>
        internal static MedievalPlace.PartMaterial[] Parts()
        {
            EnsureFolder(MaterialsFolder);
            ConfigureTownTextureImporters();

            // Tints bring each texture's average to the colour of the real thing; see Weathering for the ageing.
            var limewash = new Weathering { Splash = 0.85f, Streaks = 0.5f, Moss = 0.1f, Drift = 0.55f };
            var timber = new Weathering { Splash = 0.4f, Streaks = 0.35f, Moss = 0.12f, Drift = 0.35f };
            var masonry = new Weathering { Splash = 0.5f, Streaks = 0.6f, Moss = 0.42f, Drift = 0.4f };
            var roofing = new Weathering { Moss = 0.42f, Drift = 0.5f };
            var cloth = new Weathering { Streaks = 0.12f, Drift = 0.28f, Through = 0.42f };
            var plain = new Weathering { Drift = 0.2f };
            return new[]
            {
                Part(MedievalTown.Part.Grass, GroundMaterial()),
                Part(MedievalTown.Part.Dirt, Lit("M_Town_Dirt", new Color(0.6f, 0.6f, 0.6f), 0.4f, Dirt, new Weathering { Drift = 0.4f }, saturation: 0.62f)),
                Part(MedievalTown.Part.DirtDark, Lit("M_Town_DirtDark", new Color(0.42f, 0.41f, 0.4f), 0.3f, Dirt, new Weathering { Drift = 0.4f }, saturation: 0.55f, bump: 1.8f)),

                Part(MedievalTown.Part.Plaster, Lit("M_Town_Plaster", new Color(1.16f, 1.19f, 1.15f), 0.2f, Plaster, limewash, bump: 1.8f)),
                Part(MedievalTown.Part.PlasterWarm, Lit("M_Town_PlasterWarm", new Color(1.14f, 1.07f, 0.94f), 0.2f, Plaster, limewash, bump: 1.8f)),
                Part(MedievalTown.Part.Timber, Lit("M_Town_Timber", new Color(1.5f, 1.22f, 0.98f), 0.45f, Beam, timber)),
                Part(MedievalTown.Part.WoodPlanks, Lit("M_Town_WoodPlanks", new Color(1.12f, 1.1f, 1.04f), 0.4f, Wood, timber, saturation: 0.62f)),
                Part(MedievalTown.Part.Bark, Lit("M_Town_Bark", new Color(0.86f, 0.8f, 0.74f), 0.6f, Bark, timber, saturation: 0.62f)),
                Part(MedievalTown.Part.StoneWall, Lit("M_Town_StoneWall", new Color(1.12f, 1.14f, 1.14f), 0.7f, StoneWall, masonry, saturation: 0.75f)),
                Part(MedievalTown.Part.Rock, Lit("M_Town_Rock", new Color(1.1f, 1.08f, 1.02f), 0.6f, Rock, masonry)),

                Part(MedievalTown.Part.RoofTile, Lit("M_Town_RoofTile", new Color(0.88f, 0.92f, 0.96f), 0.7f, RoofTile, roofing, saturation: 0.72f)),
                Part(MedievalTown.Part.RoofTileDark, Lit("M_Town_RoofTileDark", new Color(0.68f, 0.68f, 0.7f), 0.7f, RoofTile, roofing, saturation: 0.55f)),
                Part(MedievalTown.Part.RoofThatch, Lit("M_Town_RoofThatch", new Color(0.86f, 0.84f, 0.8f), 0.6f, Thatch, roofing, saturation: 0.8f)),
                Part(MedievalTown.Part.RoofSlate, Lit("M_Town_RoofSlate", new Color(0.86f, 0.88f, 0.92f), 0.9f, RoofSlate, roofing)),

                Part(MedievalTown.Part.ClothCream, Lit("M_Town_ClothCream", new Color(1.02f, 0.94f, 0.78f), 0.2f, Linen, cloth, CullMode.Off)),
                Part(MedievalTown.Part.ClothRed, Lit("M_Town_ClothRed", new Color(0.62f, 0.27f, 0.2f), 0.2f, Linen, cloth, CullMode.Off)),
                Part(MedievalTown.Part.ClothOchre, Lit("M_Town_ClothOchre", new Color(0.86f, 0.64f, 0.34f), 0.2f, Linen, cloth, CullMode.Off)),
                Part(MedievalTown.Part.ClothBlue, Lit("M_Town_ClothBlue", new Color(0.36f, 0.45f, 0.54f), 0.2f, Linen, cloth, CullMode.Off)),

                Part(MedievalTown.Part.Water, WaterMaterial()),
                Part(MedievalTown.Part.Opening, Lit("M_Town_Opening", new Color(0.05f, 0.045f, 0.04f), 0.05f, null, default)),
                Part(MedievalTown.Part.Glass, Lit("M_Town_Glass", new Color(0.09f, 0.11f, 0.1f), 0.86f, null, default)),
                Part(MedievalTown.Part.Iron, Lit("M_Town_Iron", new Color(0.2f, 0.18f, 0.17f), 0.42f, null, plain, metallic: 0.6f)),
                Part(MedievalTown.Part.Goods, Lit("M_Town_Goods", new Color(0.86f, 0.86f, 0.86f), 0.2f, null, plain)),
                Part(MedievalTown.Part.Wool, Lit("M_Town_Wool", new Color(0.7f, 0.68f, 0.62f), 0.05f, null, new Weathering { Splash = 0.4f, Drift = 0.35f })),
                Part(MedievalTown.Part.Hide, Lit("M_Town_Hide", new Color(0.72f, 0.72f, 0.72f), 0.25f, null, new Weathering { Splash = 0.3f, Drift = 0.2f })),
            };
        }

        internal static Material Smoke() => AssetDatabase.LoadAssetAtPath<Material>(SmokeMaterialPath);

        /// <summary>Spruce boughs in the green, for hills with woods on them.</summary>
        internal static Material SpruceBoughs()
        {
            string boughs = $"{TownTexturesFolder}/Foliage/T_Town_Spruce.png";
            ConfigureLeavesImporter(boughs, 1024);
            return Vegetation("M_Town_Spruce", boughs, new Color(0.5f, 0.43f, 0.33f), new Color(0.6f, 0.47f, 0.3f), new Color(0.27f, 0.29f, 0.15f), 0.3f, 0.08f, false);
        }

        /// <summary>
        /// Warm European late-morning / afternoon sun (32° elevation so roofs, palisades and oaks
        /// cast crisp dimensional shadows across the square), CC0 HDRI skybox ambient, and gentle
        /// horizon haze that softens the distant wooded hills into the sky.
        /// </summary>
        public static void ApplyAtmosphere(Light sun)
        {
            sun.transform.rotation = Quaternion.Euler(32f, -38f, 0f);
            sun.color = new Color(1f, 0.93f, 0.83f);
            sun.intensity = 1.75f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.skybox = SkyMaterial();
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.4f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.67f, 0.70f, 0.71f);
            RenderSettings.fogDensity = 0.0024f;
            DynamicGI.UpdateEnvironment();
        }

        private static void ConfigureTownTextureImporters()
        {
            TextureSet[] sets = { Dirt, Wood, Bark, Plaster, RoofTile, Thatch, StoneWall, RoofSlate, Beam, Rock };
            foreach (TextureSet set in sets)
            {
                string folder = $"{set.Root}/{set.Name}";
                ConfigureImporter($"{folder}/T_{set.Name}_BaseColor.jpg", set.MaxSize, isNormal: false, sRGB: true, hasAlpha: false);
                ConfigureImporter($"{folder}/T_{set.Name}_Normal.jpg", set.MaxSize, isNormal: true, sRGB: false, hasAlpha: false);
                ConfigureImporter($"{folder}/T_{set.Name}_MetallicSmoothness.png", set.MaxSize, isNormal: false, sRGB: false, hasAlpha: true);
            }

            ConfigureImporter($"{TownTexturesFolder}/Water/T_Water_Normal.png", 512, isNormal: true, sRGB: false, hasAlpha: false);
            ConfigureLeavesImporter($"{TownTexturesFolder}/Foliage/T_Town_Leaves.png", 2048);
            ConfigureLeavesImporter($"{TownTexturesFolder}/Foliage/T_Town_Tufts.png", 1024);
        }

        private static void ConfigureLeavesImporter(string path, int maxSize)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            if (importer.textureType == TextureImporterType.Default
                && importer.wrapMode == TextureWrapMode.Clamp
                && !importer.alphaIsTransparency
                && importer.mipMapsPreserveCoverage
                && Mathf.Approximately(importer.alphaTestReferenceValue, 0.45f)
                && importer.anisoLevel == 4
                && importer.maxTextureSize == maxSize)
            {
                return;
            }

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false; // foliage colour is painted behind cut-out alpha to avoid dark mip rims
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = 0.45f;
            importer.anisoLevel = 4;
            importer.maxTextureSize = maxSize;
            importer.SaveAndReimport();
        }

        internal static MedievalTown.PlantMaterials PlantMaterials()
        {
            string leaves = $"{TownTexturesFolder}/Foliage/T_Town_Leaves.png", tufts = $"{TownTexturesFolder}/Foliage/T_Town_Tufts.png";
            Color meadow = new Color(0.24f, 0.33f, 0.13f), hay = new Color(0.45f, 0.41f, 0.25f), sod = new Color(0.27f, 0.29f, 0.15f);
            Color straw = new Color(0.62f, 0.48f, 0.23f), ripe = new Color(0.72f, 0.56f, 0.28f), stubble = new Color(0.56f, 0.45f, 0.24f);
            return new MedievalTown.PlantMaterials
            {
                Leaves = Vegetation("M_Town_Leaves", leaves, new Color(0.78f, 0.78f, 0.74f), new Color(0.98f, 0.88f, 0.64f), sod, 0.4f, 0.1f, false),
                Grass = Vegetation("M_Town_GrassBlades", null, meadow, hay, sod, 0.55f, 0.07f, true),
                Tufts = Vegetation("M_Town_GrassTufts", tufts, meadow, hay, sod, 0.45f, 0.05f, true),
                Wheat = Vegetation("M_Town_Wheat", null, straw, ripe, stubble, 0.6f, 0.12f, true, 130f, 230f),
                WheatTufts = Vegetation("M_Town_WheatTufts", tufts, straw, ripe, stubble, 0.5f, 0.1f, true, 130f, 230f),
                Crop = Vegetation("M_Town_Crop", null, new Color(0.2f, 0.34f, 0.13f), new Color(0.36f, 0.44f, 0.2f), new Color(0.24f, 0.33f, 0.14f), 0.4f, 0.04f, true, 130f, 230f),
                Reeds = Vegetation("M_Town_Reeds", null, new Color(0.27f, 0.36f, 0.14f), new Color(0.5f, 0.45f, 0.25f), sod, 0.5f, 0.1f, false),
            };
        }

        private static Material Vegetation(string name, string cutOut, Color color, Color dry, Color ground, float through, float sway, bool onField,
            float fadeStart = 85f, float fadeEnd = 115f)
        {
            Material material = LoadMaterial(name, "MedievalCombat/Vegetation");
            material.SetTexture("_BaseMap", cutOut != null ? LoadTexture(cutOut) : null);
            material.SetColor("_BaseColor", color);
            material.SetColor("_DryColor", dry);
            material.SetColor("_GroundColor", ground);
            material.SetFloat("_Cutoff", 0.45f);
            material.SetFloat("_Through", through);
            material.SetFloat("_Sway", sway);
            material.SetFloat("_FadeStart", fadeStart);
            material.SetFloat("_FadeEnd", fadeEnd);
            material.SetFloat("_FieldGrass", onField ? 1f : 0f);
            material.SetFloat("_AlphaClip", cutOut != null ? 1f : 0f);
            SetKeyword(material, "_FIELD_GRASS", onField);
            SetKeyword(material, "_ALPHATEST_ON", cutOut != null);
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material GroundMaterial()
        {
            Material material = LoadMaterial("M_Town_Grass", "MedievalCombat/TownGround");
            string grass = $"{Grass.Root}/{Grass.Name}/T_{Grass.Name}", earth = $"{Dirt.Root}/{Dirt.Name}/T_{Dirt.Name}";
            material.SetTexture("_BaseMap", LoadTexture($"{grass}_BaseColor.jpg"));
            material.SetTextureScale("_BaseMap", Vector2.one / Grass.TileMetres);
            material.SetTexture("_BumpMap", LoadTexture($"{grass}_Normal.jpg"));
            material.SetTexture("_EarthMap", LoadTexture($"{earth}_BaseColor.jpg"));
            material.SetTextureScale("_EarthMap", Vector2.one / Dirt.TileMetres);
            material.SetTexture("_EarthBumpMap", LoadTexture($"{earth}_Normal.jpg"));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0f);
            material.SetColor("_GrassColor", new Color(0.66f, 0.88f, 0.56f));
            material.SetColor("_DryColor", new Color(0.98f, 0.94f, 0.72f));
            material.SetColor("_EarthColor", new Color(0.62f, 0.62f, 0.62f));
            material.SetColor("_SoilColor", new Color(0.4f, 0.35f, 0.31f));
            material.SetColor("_MudColor", new Color(0.36f, 0.33f, 0.3f));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LoadMaterial(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new System.InvalidOperationException($"[MedievalTownBuilder] missing shader {shaderName}");
            }

            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                // Start clean: the properties of the old shader would stay in the file for ever.
                EditorUtility.CopySerialized(new Material(shader) { name = name }, material);
            }

            return material;
        }

        private static void ConfigureImporter(string path, int maxSize, bool isNormal, bool sRGB, bool hasAlpha)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return;
            }

            bool dirty = false;
            TextureImporterType targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != targetType)
            {
                importer.textureType = targetType;
                dirty = true;
            }

            if (importer.sRGBTexture != sRGB)
            {
                importer.sRGBTexture = sRGB;
                dirty = true;
            }

            if (importer.maxTextureSize != maxSize)
            {
                importer.maxTextureSize = maxSize;
                dirty = true;
            }

            TextureImporterAlphaSource alphaSrc = hasAlpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            if (importer.alphaSource != alphaSrc)
            {
                importer.alphaSource = alphaSrc;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static Material WaterMaterial()
        {
            Shader shader = Shader.Find("MedievalCombat/RiverWater");
            if (shader == null)
            {
                throw new System.InvalidOperationException("[MedievalTownBuilder] missing shader MedievalCombat/RiverWater");
            }

            string path = $"{MaterialsFolder}/M_Town_Water.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            Texture2D normal = LoadTexture($"{TownTexturesFolder}/Water/T_Water_Normal.png");
            material.shader = shader;
            material.SetTexture("_BumpMap", normal);
            material.SetColor("_ShallowColor", new Color(0.27f, 0.28f, 0.17f, 1f));
            material.SetColor("_DeepColor", new Color(0.1f, 0.12f, 0.08f, 1f));
            material.SetColor("_FoamColor", new Color(0.7f, 0.7f, 0.64f, 1f));
            material.SetFloat("_RippleScale", 0.24f);
            material.SetFloat("_NormalStrength", 0.16f);
            material.SetFloat("_FlowSpeed", 0.42f);
            material.SetFloat("_WaveHeight", 0.015f);
            material.SetFloat("_DepthMax", 1.5f);
            material.SetFloat("_EdgeSoftness", 0.4f);
            material.SetFloat("_Refraction", 0.018f);
            material.SetFloat("_FoamDepth", 0.38f);
            material.SetFloat("_FoamStrength", 0.22f);
            material.SetFloat("_ReflectStrength", 0.8f);
            material.SetFloat("_SpecIntensity", 1.2f);
            material.SetFloat("_SpecPower", 1400f);
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material SkyMaterial()
        {
            EnsureFolder(MaterialsFolder);
            var hdri = AssetDatabase.LoadAssetAtPath<Texture2D>(SkyTexturePath);
            if (hdri == null)
            {
                throw new System.InvalidOperationException($"[MedievalTownBuilder] missing sky {SkyTexturePath} (run git lfs pull)");
            }

            string path = $"{MaterialsFolder}/M_Town_Sky.mat";
            Shader panoramic = Shader.Find("Skybox/Panoramic");
            if (panoramic == null)
            {
                throw new System.InvalidOperationException("[MedievalTownBuilder] no Skybox/Panoramic shader");
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(panoramic);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = panoramic;
            material.SetTexture("_MainTex", hdri);
            material.SetFloat("_Mapping", 1f);
            material.SetFloat("_ImageType", 0f);
            material.SetFloat("_MirrorOnBack", 0f);
            material.SetFloat("_Layout", 0f);
            material.SetFloat("_Exposure", 1f);
            material.SetFloat("_Rotation", SkyRotation);
            material.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static MedievalTown.PartMaterial Part(MedievalTown.Part part, Material material) =>
            new MedievalTown.PartMaterial { part = part, material = material };

        /// <summary>How time shows on a surface (see TownLit.shader).</summary>
        private struct Weathering
        {
            public float Splash, Streaks, Moss, Drift, Through;
        }

        private static Material Lit(string name, Color color, float smoothness, TextureSet? texture, Weathering age, CullMode cull = CullMode.Back,
            float metallic = 0f, float saturation = 1f, float bump = 1f)
        {
            Material material = LoadMaterial(name, "MedievalCombat/TownLit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Saturation", saturation);
            material.SetFloat("_BumpScale", bump);
            material.SetFloat("_Splash", age.Splash);
            material.SetFloat("_Streaks", age.Streaks);
            material.SetFloat("_Moss", age.Moss);
            material.SetFloat("_Drift", age.Drift);
            material.SetFloat("_Through", age.Through);
            material.SetFloat("_Cull", (float)cull);
            material.doubleSidedGI = cull == CullMode.Off;
            material.enableInstancing = true;
            if (texture is TextureSet set)
            {
                string path = $"{set.Root}/{set.Name}/T_{set.Name}";
                material.SetTexture("_BaseMap", LoadTexture($"{path}_BaseColor.jpg"));
                material.SetTextureScale("_BaseMap", Vector2.one / set.TileMetres);
                material.SetTexture("_BumpMap", LoadTexture($"{path}_Normal.jpg"));
                material.SetTexture("_MetallicGlossMap", LoadTexture($"{path}_MetallicSmoothness.png"));
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D LoadTexture(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                throw new System.InvalidOperationException($"[MedievalTownBuilder] missing texture {path}");
            }

            return texture;
        }

        private static void SetKeyword(Material material, string keyword, bool on)
        {
            if (on) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
