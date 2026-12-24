using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Places the 0 m milestone, the shooting rail, the 10–100 m straw targets and their
    /// distance posts, and marks the riding path beside the lane. Reads every point from
    /// <see cref="TrainingLayout"/>.
    /// </summary>
    public static class TrainingRangeBuilder
    {
        private const string MaterialsFolder = "Assets/_Project/Materials/Training";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public static void Build(Scene scene)
        {
            M0ArenaBuilder.EnsureFolder(MaterialsFolder);
            Material stone = WeatheredStone();
            Material wood = Load<Material>("Assets/_Project/Materials/M_Wood.mat");
            Material iron = Load<Material>("Assets/_Project/Materials/Colosseum/M_Iron.mat");
            Material earth = PackedEarth();
            Material carve = CarveInk();
            GameObject dummyPrefab = Load<GameObject>(M0ArenaBuilder.DummyPrefabPath);

            var root = new GameObject("Range").transform;
            BuildMilestone(root, stone, iron, carve);
            BuildRail(root, wood);
            BuildHorsePath(root, earth);
            BuildTargets(root, scene, dummyPrefab, wood, carve);
            AssetDatabase.SaveAssets();
        }

        private static void BuildMilestone(Transform parent, Material stone, Material iron, Material carve)
        {
            Vector3 at = TrainingLayout.OnGround(TrainingLayout.Milestone.x, TrainingLayout.Milestone.z);
            var go = new GameObject("Milestone");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.identity);

            Solid(PrimitiveType.Cube, "Base", go.transform, new Vector3(0f, 0.11f, 0f), new Vector3(0.78f, 0.22f, 0.62f), stone);
            Solid(PrimitiveType.Cube, "Shaft", go.transform, new Vector3(0f, 0.78f, 0f), new Vector3(0.42f, 1.12f, 0.32f), stone);
            Ring(go.transform, iron);
            Digits(go.transform, "0", new Vector3(0f, 0.86f, -0.175f), 0.38f, carve);

            var spot = go.AddComponent<LookSpot>();
            spot.Configure("零尺", 0.7f, 16f, 1.35f);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.7f, 0f);
            box.size = new Vector3(0.8f, 1.5f, 0.64f);
        }

        private static void Ring(Transform parent, Material iron)
        {
            const int n = 18;
            const float radius = 0.22f;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 p = new Vector3(Mathf.Cos(a) * radius, 1.46f, Mathf.Sin(a) * radius);
                GameObject bit = Solid(PrimitiveType.Cube, "Ring", parent, p, new Vector3(0.11f, 0.06f, 0.11f), iron);
                bit.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                Object.DestroyImmediate(bit.GetComponent<Collider>());
            }
        }

        private static void BuildRail(Transform parent, Material wood)
        {
            var rail = new GameObject("ShootingRail").transform;
            rail.SetParent(parent, false);
            float z = TrainingLayout.RailZ;
            for (float x = TrainingLayout.RailFromX; x <= TrainingLayout.RailToX + 0.01f; x += 2.5f)
            {
                Vector3 at = TrainingLayout.OnGround(x, z);
                Solid(PrimitiveType.Cube, "Post", rail, at + Vector3.up * 0.55f, new Vector3(0.12f, 1.1f, 0.12f), wood);
            }

            float width = TrainingLayout.RailToX - TrainingLayout.RailFromX;
            float midX = (TrainingLayout.RailFromX + TrainingLayout.RailToX) * 0.5f;
            Vector3 mid = TrainingLayout.OnGround(midX, z);
            Solid(PrimitiveType.Cube, "BarLow", rail, mid + Vector3.up * 0.42f, new Vector3(width + 0.12f, 0.08f, 0.08f), wood);
            Solid(PrimitiveType.Cube, "BarHigh", rail, mid + Vector3.up * 0.92f, new Vector3(width + 0.12f, 0.08f, 0.08f), wood);
        }

        private static void BuildHorsePath(Transform parent, Material earth)
        {
            var path = new GameObject("HorsePath").transform;
            path.SetParent(parent, false);
            float x = TrainingLayout.HorseLaneCentre;
            float length = TrainingLayout.LaneTo - TrainingLayout.LaneFrom;
            float z = (TrainingLayout.LaneFrom + TrainingLayout.LaneTo) * 0.5f;
            Vector3 at = TrainingLayout.OnGround(x, z);
            GameObject strip = Solid(PrimitiveType.Cube, "PackedEarth", path, at + Vector3.up * 0.02f,
                new Vector3(TrainingLayout.HorseLaneTo - TrainingLayout.HorseLaneFrom, 0.04f, length), earth);
            Object.DestroyImmediate(strip.GetComponent<Collider>());
        }

        private static void BuildTargets(Transform parent, Scene scene, GameObject dummyPrefab, Material wood, Material carve)
        {
            var rows = new GameObject("Targets").transform;
            rows.SetParent(parent, false);
            Vector3 look = TrainingLayout.OnGround(TrainingLayout.Spawn.x, TrainingLayout.Spawn.z);

            for (int metres = (int)TrainingLayout.TargetFirst; metres <= (int)TrainingLayout.TargetLast; metres += (int)TrainingLayout.TargetStep)
            {
                var row = new GameObject($"Row_{metres}m").transform;
                row.SetParent(rows, false);
                Vector3[] spots = TrainingLayout.TargetsAt(metres);
                string[] names = { "Left", "Centre", "Right" };
                for (int i = 0; i < spots.Length; i++)
                {
                    var dummy = (GameObject)PrefabUtility.InstantiatePrefab(dummyPrefab, scene);
                    dummy.name = $"Target_{metres}m_{names[i]}";
                    dummy.transform.SetParent(row, true);
                    dummy.transform.SetPositionAndRotation(spots[i], Quaternion.identity);
                    dummy.transform.LookAt(new Vector3(look.x, spots[i].y, look.z));
                    if (dummy.GetComponent<TrainingDummy>() == null)
                    {
                        throw new System.InvalidOperationException("[TrainingRangeBuilder] TrainingDummy prefab has no TrainingDummy");
                    }
                }

                BuildDistancePost(row, metres, wood, carve);
            }
        }

        private static void BuildDistancePost(Transform parent, int metres, Material wood, Material carve)
        {
            Vector3 at = TrainingLayout.DistancePostAt(metres);
            var go = new GameObject($"Post_{metres}m");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(at, Quaternion.identity);

            Solid(PrimitiveType.Cube, "Shaft", go.transform, new Vector3(0f, 0.85f, 0f), new Vector3(0.12f, 1.7f, 0.12f), wood);
            Solid(PrimitiveType.Cube, "Board", go.transform, new Vector3(0f, 1.55f, -0.04f), new Vector3(0.72f, 0.42f, 0.06f), wood);
            Digits(go.transform, metres.ToString(), new Vector3(0f, 1.55f, -0.08f), 0.30f, carve);

            var spot = go.AddComponent<LookSpot>();
            spot.Configure(metres + " 公尺", 0.55f, 18f, 1.7f);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.9f, 0f);
            box.size = new Vector3(0.74f, 1.8f, 0.2f);
        }

        /// <summary>Block digits standing on the −Z face, as if carved or painted on.</summary>
        private static void Digits(Transform parent, string text, Vector3 origin, float height, Material ink)
        {
            float width = height * 0.62f;
            float gap = height * 0.16f;
            float total = text.Length * width + (text.Length - 1) * gap;
            float x = -total * 0.5f + width * 0.5f;
            foreach (char c in text)
            {
                Digit(parent, c, origin + new Vector3(x, 0f, 0f), width, height, ink);
                x += width + gap;
            }
        }

        private static void Digit(Transform parent, char c, Vector3 center, float width, float height, Material ink)
        {
            // Seven segments: top, upper-left, upper-right, middle, lower-left, lower-right, bottom.
            bool[] on = c switch
            {
                '0' => new[] { true, true, true, false, true, true, true },
                '1' => new[] { false, false, true, false, false, true, false },
                '2' => new[] { true, false, true, true, true, false, true },
                '3' => new[] { true, false, true, true, false, true, true },
                '4' => new[] { false, true, true, true, false, true, false },
                '5' => new[] { true, true, false, true, false, true, true },
                '6' => new[] { true, true, false, true, true, true, true },
                '7' => new[] { true, false, true, false, false, true, false },
                '8' => new[] { true, true, true, true, true, true, true },
                '9' => new[] { true, true, true, true, false, true, true },
                _ => new[] { false, false, false, false, false, false, false },
            };

            float t = height * 0.10f;
            float hw = width * 0.5f;
            float hh = height * 0.5f;
            void Seg(bool draw, Vector3 local, Vector3 scale)
            {
                if (!draw)
                {
                    return;
                }

                GameObject bit = Solid(PrimitiveType.Cube, "Digit", parent, center + local, scale, ink);
                Object.DestroyImmediate(bit.GetComponent<Collider>());
            }

            Seg(on[0], new Vector3(0f, hh - t * 0.5f, 0f), new Vector3(width, t, t));
            Seg(on[1], new Vector3(-hw + t * 0.5f, hh * 0.5f, 0f), new Vector3(t, hh, t));
            Seg(on[2], new Vector3(hw - t * 0.5f, hh * 0.5f, 0f), new Vector3(t, hh, t));
            Seg(on[3], new Vector3(0f, 0f, 0f), new Vector3(width, t, t));
            Seg(on[4], new Vector3(-hw + t * 0.5f, -hh * 0.5f, 0f), new Vector3(t, hh, t));
            Seg(on[5], new Vector3(hw - t * 0.5f, -hh * 0.5f, 0f), new Vector3(t, hh, t));
            Seg(on[6], new Vector3(0f, -hh + t * 0.5f, 0f), new Vector3(width, t, t));
        }

        private static GameObject Solid(PrimitiveType type, string name, Transform parent, Vector3 localPosition,
            Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static Material WeatheredStone() =>
            Lit("M_Training_Stone", new Color(0.50f, 0.49f, 0.44f), 0.08f, 0.18f);

        private static Material PackedEarth() =>
            Lit("M_Training_Earth", new Color(0.42f, 0.34f, 0.22f), 0.02f, 0.12f);

        private static Material CarveInk() =>
            Lit("M_Training_Carve", new Color(0.16f, 0.14f, 0.12f), 0.04f, 0.2f);

        private static Material Lit(string name, Color color, float metallic, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor(BaseColorId, color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new System.InvalidOperationException($"[TrainingRangeBuilder] missing {path}");
            }

            return asset;
        }
    }
}
