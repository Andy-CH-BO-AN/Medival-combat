using MedievalCombat.Arena;
using MedievalCombat.Combat;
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
        /// <summary>SagaBurst civilian / commoner prefabs already imported in Prefabs/Soldiers.</summary>
        private static readonly string[] VillagerPrefabPaths =
        {
            SoldiersBuilder.PrefabsFolder + "/Soldier_NordicWarrior.prefab",   // SagaBurst viking-civilian (北地平民)
            SoldiersBuilder.PrefabsFolder + "/Soldier_RomanStatesman.prefab",  // SagaBurst roman-civilian (市民/元老)
            SoldiersBuilder.PrefabsFolder + "/Soldier_Bandit.prefab",          // SagaBurst bandit (布衣平民)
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

        // Shared CC0 sets from Textures/Colosseum
        private static readonly TextureSet Grass = new TextureSet(ColosseumTexturesFolder, "Grass", 2.51f, 1024);
        private static readonly TextureSet Linen = new TextureSet(ColosseumTexturesFolder, "Linen", 0.2707f, 1024);

        public static MedievalTown Build(Transform root)
        {
            EnsureFolder(MaterialsFolder);
            ConfigureTownTextureImporters();

            // Tints & smoothness scales calibrated from the textures' linear average albedo and
            // roughness maps (see unity-scene-realism) to match the warm sunlit countryside palette.
            var parts = new[]
            {
                Part(MedievalTown.Part.Grass, Lit("M_Town_Grass", new Color(0.95f, 1.18f, 0.92f), 0.75f, texture: Grass)),
                Part(MedievalTown.Part.Dirt, Lit("M_Town_Dirt", new Color(0.84f, 0.88f, 0.92f), 1.0f, texture: Dirt)),
                Part(MedievalTown.Part.DirtDark, Lit("M_Town_DirtDark", new Color(0.55f, 0.52f, 0.50f), 1.0f, texture: Dirt)),
                Part(MedievalTown.Part.WheatField, Lit("M_Town_WheatField", new Color(1.22f, 1.15f, 0.78f), 1.0f, texture: Thatch)),
                Part(MedievalTown.Part.CropGreen, Lit("M_Town_CropGreen", new Color(0.76f, 1.12f, 0.68f), 0.65f, texture: Grass)),

                Part(MedievalTown.Part.Plaster, Lit("M_Town_Plaster", new Color(1.30f, 1.38f, 1.36f), 0.26f, texture: Plaster)),
                Part(MedievalTown.Part.PlasterWarm, Lit("M_Town_PlasterWarm", new Color(1.34f, 1.32f, 1.18f), 0.26f, texture: Plaster)),
                Part(MedievalTown.Part.Timber, Lit("M_Town_Timber", new Color(0.72f, 0.68f, 0.63f), 0.35f, texture: Wood)),
                Part(MedievalTown.Part.WoodPlanks, Lit("M_Town_WoodPlanks", new Color(1.04f, 0.98f, 0.90f), 0.40f, texture: Wood)),
                Part(MedievalTown.Part.Bark, Lit("M_Town_Bark", new Color(0.92f, 0.86f, 0.80f), 0.90f, texture: Bark)),
                Part(MedievalTown.Part.StoneWall, Lit("M_Town_StoneWall", new Color(1.18f, 1.24f, 1.32f), 1.0f, texture: StoneWall)),

                Part(MedievalTown.Part.RoofTile, Lit("M_Town_RoofTile", new Color(1.04f, 1.06f, 1.10f), 1.0f, texture: RoofTile)),
                Part(MedievalTown.Part.RoofTileDark, Lit("M_Town_RoofTileDark", new Color(0.76f, 0.76f, 0.78f), 1.0f, texture: RoofTile)),
                Part(MedievalTown.Part.RoofThatch, Lit("M_Town_RoofThatch", new Color(1.06f, 1.03f, 0.90f), 1.0f, texture: Thatch)),
                Part(MedievalTown.Part.RoofSlate, Lit("M_Town_RoofSlate", new Color(1.02f, 1.04f, 1.08f), 1.0f, texture: RoofSlate)),

                Part(MedievalTown.Part.ClothCream, Lit("M_Town_ClothCream", new Color(1.26f, 1.16f, 0.96f), 0.35f, cull: CullMode.Off, texture: Linen)),
                Part(MedievalTown.Part.ClothRed, Lit("M_Town_ClothRed", new Color(0.86f, 0.30f, 0.22f), 0.35f, cull: CullMode.Off, texture: Linen)),
                Part(MedievalTown.Part.ClothOchre, Lit("M_Town_ClothOchre", new Color(1.12f, 0.82f, 0.40f), 0.35f, cull: CullMode.Off, texture: Linen)),
                Part(MedievalTown.Part.ClothBlue, Lit("M_Town_ClothBlue", new Color(0.32f, 0.44f, 0.58f), 0.35f, cull: CullMode.Off, texture: Linen)),

                Part(MedievalTown.Part.Water, WaterMaterial()),
                Part(MedievalTown.Part.Opening, Lit("M_Town_Opening", new Color(0.06f, 0.05f, 0.04f), 0.04f)),
                Part(MedievalTown.Part.Iron, Lit("M_Town_Iron", new Color(0.18f, 0.17f, 0.16f), 0.45f, metallic: 0.72f)),
                Part(MedievalTown.Part.Wool, Lit("M_Town_Wool", new Color(0.88f, 0.85f, 0.78f), 0.08f)),
                Part(MedievalTown.Part.Hide, Lit("M_Town_Hide", new Color(0.48f, 0.32f, 0.21f), 0.14f)),
            };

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

            var town = root.gameObject.AddComponent<MedievalTown>();
            town.Configure(parts, LeavesMaterial(), AssetDatabase.LoadAssetAtPath<Material>(SmokeMaterialPath), villagers.ToArray(), fists);
            AssetDatabase.SaveAssets();
            return town;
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
            RenderSettings.ambientIntensity = 0.78f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.67f, 0.70f, 0.71f);
            RenderSettings.fogDensity = 0.0017f;
            DynamicGI.UpdateEnvironment();
        }

        private static void ConfigureTownTextureImporters()
        {
            TextureSet[] sets = { Dirt, Wood, Bark, Plaster, RoofTile, Thatch, StoneWall, RoofSlate };
            foreach (TextureSet set in sets)
            {
                string folder = $"{set.Root}/{set.Name}";
                ConfigureImporter($"{folder}/T_{set.Name}_BaseColor.jpg", set.MaxSize, isNormal: false, sRGB: true, hasAlpha: false);
                ConfigureImporter($"{folder}/T_{set.Name}_Normal.jpg", set.MaxSize, isNormal: true, sRGB: false, hasAlpha: false);
                ConfigureImporter($"{folder}/T_{set.Name}_MetallicSmoothness.png", set.MaxSize, isNormal: false, sRGB: false, hasAlpha: true);
            }

            ConfigureImporter($"{TownTexturesFolder}/Water/T_Water_Normal.png", 512, isNormal: true, sRGB: false, hasAlpha: false);
            ConfigureLeavesImporter($"{TownTexturesFolder}/Foliage/T_Town_Leaves.png");
        }

        private static void ConfigureLeavesImporter(string path)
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
                && importer.maxTextureSize == 1024)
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
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }

        private static Material LeavesMaterial()
        {
            Shader shader = Shader.Find("MedievalCombat/Vegetation");
            if (shader == null)
            {
                throw new System.InvalidOperationException("[MedievalTownBuilder] missing shader MedievalCombat/Vegetation");
            }

            string path = $"{MaterialsFolder}/M_Town_Leaves.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetTexture("_BaseMap", LoadTexture($"{TownTexturesFolder}/Foliage/T_Town_Leaves.png"));
            material.SetColor("_BaseColor", new Color(0.84f, 0.95f, 0.78f, 1f));
            material.SetColor("_DryColor", new Color(0.98f, 0.92f, 0.58f, 1f));
            material.SetColor("_GroundColor", new Color(0.32f, 0.39f, 0.17f, 1f));
            material.SetFloat("_Cutoff", 0.45f);
            material.SetFloat("_Through", 0.35f);
            material.SetFloat("_Sway", 0.10f);
            material.SetFloat("_FieldGrass", 0f);
            material.SetFloat("_AlphaClip", 1f);
            SetKeyword(material, "_FIELD_GRASS", false);
            SetKeyword(material, "_ALPHATEST_ON", true);
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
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
            material.SetColor("_ShallowColor", new Color(0.28f, 0.37f, 0.28f, 1f));
            material.SetColor("_DeepColor", new Color(0.05f, 0.12f, 0.13f, 1f));
            material.SetColor("_FoamColor", new Color(0.88f, 0.91f, 0.90f, 1f));
            material.SetFloat("_RippleScale", 0.085f);
            material.SetFloat("_NormalStrength", 0.16f);
            material.SetFloat("_FlowSpeed", 0.42f);
            material.SetFloat("_WaveHeight", 0.015f);
            material.SetFloat("_DepthMax", 2.0f);
            material.SetFloat("_EdgeSoftness", 0.28f);
            material.SetFloat("_Refraction", 0.018f);
            material.SetFloat("_FoamDepth", 0.38f);
            material.SetFloat("_FoamStrength", 0.55f);
            material.SetFloat("_ReflectStrength", 1.0f);
            material.SetFloat("_SpecIntensity", 1.25f);
            material.SetFloat("_SpecPower", 340f);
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

        private static Material Lit(string name, Color color, float smoothness, float metallic = 0f,
            CullMode cull = CullMode.Back, TextureSet? texture = null)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Cull", (float)cull);
            material.doubleSidedGI = cull == CullMode.Off;
            material.enableInstancing = true;
            ApplyTextures(material, texture);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ApplyTextures(Material material, TextureSet? set)
        {
            Texture2D baseColor = null, normal = null, metallic = null;
            float tiling = 1f;
            if (set.HasValue)
            {
                string folder = $"{set.Value.Root}/{set.Value.Name}";
                baseColor = LoadTexture($"{folder}/T_{set.Value.Name}_BaseColor.jpg");
                normal = LoadTexture($"{folder}/T_{set.Value.Name}_Normal.jpg");
                metallic = LoadTexture($"{folder}/T_{set.Value.Name}_MetallicSmoothness.png");
                tiling = 1f / set.Value.TileMetres;
            }

            var scale = new Vector2(tiling, tiling);
            material.SetTexture("_BaseMap", baseColor);
            material.SetTextureScale("_BaseMap", scale);
            material.SetTexture("_MainTex", baseColor);
            material.SetTextureScale("_MainTex", scale);
            material.SetTexture("_BumpMap", normal);
            material.SetTexture("_MetallicGlossMap", metallic);
            SetKeyword(material, "_NORMALMAP", normal != null);
            SetKeyword(material, "_METALLICSPECGLOSSMAP", metallic != null);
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
