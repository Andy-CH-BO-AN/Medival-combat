using MedievalCombat.Arena;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Puts the generated open field (<see cref="Grassland"/>) into the open scene and makes its
    /// ground layers and materials. The leaves, tufts and bark are drawn by
    /// scripts/gen-field-textures.py; the ground reuses the colosseum's CC0 grass and sand.
    /// </summary>
    public static class GrasslandBuilder
    {
        private const string MaterialsFolder = "Assets/_Project/Materials/Field";
        private const string TexturesFolder = "Assets/_Project/Textures/Field";
        private const string GroundTexturesFolder = "Assets/_Project/Textures/Colosseum";

        // The mean colour of the grass on the ground: distant blades fade into it.
        private static readonly Color GroundColor = new Color(0.32f, 0.39f, 0.17f);
        private static readonly Color Green = new Color(0.33f, 0.43f, 0.15f);
        private static readonly Color Dry = new Color(0.52f, 0.49f, 0.27f);

        public static Grassland Build(Transform root, bool training = false)
        {
            EnsureFolder(MaterialsFolder);
            ImportTextures();
            var field = root.gameObject.AddComponent<Grassland>();
            field.Configure(
                Ground(),
                new[]
                {
                    Layer("TL_Field_Green", "Grass", 2.51f, new Color(0.62f, 0.98f, 0.46f)),
                    Layer("TL_Field_Dry", "Grass", 3.7f, new Color(0.98f, 1.12f, 0.58f)),
                    Layer("TL_Field_Earth", "Sand", 2.3f, new Color(0.62f, 0.50f, 0.38f)),
                    Layer("TL_Field_Broad", "Grass", 9.1f, new Color(0.60f, 0.86f, 0.40f)),
                },
                Plant("M_Field_Blades", null, Green, Dry, grass: true, sway: 0.07f),
                Plant("M_Field_Tufts", $"{TexturesFolder}/T_Field_Tufts.png", Green, Dry, grass: true, sway: 0.05f),
                Plant("M_Field_Leaves", $"{TexturesFolder}/T_Field_Leaves.png", new Color(0.84f, 0.95f, 0.80f), new Color(1.0f, 0.95f, 0.6f), grass: false, sway: 0.12f),
                Bark(),
                training);
            AssetDatabase.SaveAssets();
            return field;
        }

        private static void ImportTextures()
        {
            foreach (string name in new[] { "T_Field_Leaves", "T_Field_Tufts", "T_Field_Bark_BaseColor", "T_Field_Bark_Normal" })
            {
                string path = $"{TexturesFolder}/{name}.png";
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                {
                    throw new System.InvalidOperationException($"[GrasslandBuilder] missing texture {path} (run git lfs pull)");
                }

                bool cutOut = !name.Contains("Bark");
                bool normal = name.EndsWith("Normal");
                TextureImporterType type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                TextureWrapMode wrap = cutOut ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (importer.textureType == type && importer.wrapMode == wrap && importer.mipMapsPreserveCoverage == cutOut && importer.anisoLevel == 4)
                {
                    continue;
                }

                importer.textureType = type;
                importer.wrapMode = wrap;
                importer.alphaIsTransparency = false; // the plant's colour is already drawn behind the cut
                importer.mipMapsPreserveCoverage = cutOut;
                importer.alphaTestReferenceValue = 0.45f;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }
        }

        private static TerrainLayer Layer(string name, string set, float metres, Color tint)
        {
            string path = $"{MaterialsFolder}/{name}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
            if (layer == null)
            {
                layer = new TerrainLayer();
                AssetDatabase.CreateAsset(layer, path);
            }

            layer.diffuseTexture = Load<Texture2D>($"{GroundTexturesFolder}/{set}/T_{set}_BaseColor.jpg");
            layer.normalMapTexture = Load<Texture2D>($"{GroundTexturesFolder}/{set}/T_{set}_Normal.jpg");
            layer.tileSize = Vector2.one * metres;
            layer.normalScale = 1f;
            layer.diffuseRemapMin = Vector4.zero;
            layer.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
            layer.metallic = 0f;
            layer.smoothness = 0f;
            layer.specular = Color.black;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        private static Material Ground() => Material("M_Field_Ground", "Universal Render Pipeline/Terrain/Lit");

        private static Material Plant(string name, string texture, Color fresh, Color dry, bool grass, float sway)
        {
            Material material = Material(name, "MedievalCombat/Vegetation");
            material.SetTexture("_BaseMap", texture != null ? Load<Texture2D>(texture) : null);
            material.SetColor("_BaseColor", fresh);
            material.SetColor("_DryColor", dry);
            material.SetColor("_GroundColor", GroundColor);
            material.SetFloat("_Cutoff", 0.45f);
            material.SetFloat("_Through", grass ? 0.7f : 0.35f);
            material.SetFloat("_Sway", sway);
            Switch(material, "_FieldGrass", "_FIELD_GRASS", grass);
            Switch(material, "_AlphaClip", "_ALPHATEST_ON", texture != null);
            material.renderQueue = (int)(texture != null ? RenderQueue.AlphaTest : RenderQueue.Geometry);
            material.enableInstancing = true;
            return material;
        }

        private static Material Bark()
        {
            Material material = Material("M_Field_Bark", "Universal Render Pipeline/Lit");
            material.SetTexture("_BaseMap", Load<Texture2D>($"{TexturesFolder}/T_Field_Bark_BaseColor.png"));
            material.SetTexture("_BumpMap", Load<Texture2D>($"{TexturesFolder}/T_Field_Bark_Normal.png"));
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_Smoothness", 0.05f);
            material.enableInstancing = true;
            return material;
        }

        private static void Switch(Material material, string property, string keyword, bool on)
        {
            material.SetFloat(property, on ? 1f : 0f);
            if (on)
            {
                material.EnableKeyword(keyword);
            }
            else
            {
                material.DisableKeyword(keyword);
            }
        }

        private static Material Material(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new System.InvalidOperationException($"[GrasslandBuilder] no shader {shaderName}");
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

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new System.InvalidOperationException($"[GrasslandBuilder] missing {path} (run git lfs pull)");
            }

            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'), System.IO.Path.GetFileName(path));
            }
        }
    }
}
