using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Places the rope duel ring and the three instructors from <see cref="TrainingLayout"/>.
    /// </summary>
    public static class TrainingDuelBuilder
    {
        private static readonly string[] Instructors = { "百夫長", "瓦良格隊長", "英靈殿鬥士" };

        public static void Build(Scene scene)
        {
            Material wood = Load<Material>("Assets/_Project/Materials/M_Wood.mat");
            Material rope = RopeMaterial();
            SoldierRoster roster = SoldiersBuilder.LoadRoster();
            GameObject prefab = Load<GameObject>(M0ArenaBuilder.DuelistPrefabPath);

            var root = new GameObject("Duel").transform;
            BuildRing(root, wood, rope);
            BuildInstructors(root, scene, roster, prefab);
        }

        private static void BuildRing(Transform parent, Material wood, Material rope)
        {
            var ring = new GameObject("RopeRing").transform;
            ring.SetParent(parent, false);
            int count = TrainingLayout.DuelPosts;
            var posts = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                posts[i] = TrainingLayout.DuelPostAt(i, count);
                Solid(PrimitiveType.Cylinder, "Post", ring, posts[i] + Vector3.up * 0.7f, new Vector3(0.16f, 0.7f, 0.16f), wood);
            }

            Vector3 spawn = TrainingLayout.OnGround(TrainingLayout.Spawn.x, TrainingLayout.Spawn.z);
            int gap = 0;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                Vector3 mid = (posts[i] + posts[(i + 1) % count]) * 0.5f;
                float d = (mid - spawn).sqrMagnitude;
                if (d < nearest)
                {
                    nearest = d;
                    gap = i;
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (i == gap)
                {
                    continue;
                }

                Rope(ring, rope, posts[i], posts[(i + 1) % count], 0.55f);
                Rope(ring, rope, posts[i], posts[(i + 1) % count], 1.05f);
            }
        }

        private static void BuildInstructors(Transform parent, Scene scene, SoldierRoster roster, GameObject prefab)
        {
            var line = new GameObject("Instructors").transform;
            line.SetParent(parent, false);
            for (int i = 0; i < Instructors.Length; i++)
            {
                int look = IndexOf(roster, Instructors[i]);
                if (look < 0)
                {
                    throw new System.InvalidOperationException($"[TrainingDuelBuilder] roster has no {Instructors[i]}");
                }

                BodyStats stats = roster.Stats(look);
                if (stats.tier != SoldierTier.Elite && stats.tier != SoldierTier.Hero)
                {
                    throw new System.InvalidOperationException($"[TrainingDuelBuilder] {Instructors[i]} is {stats.TierName}, not elite or hero");
                }

                Vector3 stand = TrainingLayout.InstructorStandAt(i);
                float yaw = TrainingLayout.InstructorYaw(i);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.name = Instructors[i];
                go.transform.SetParent(line, true);
                go.transform.SetPositionAndRotation(stand, Quaternion.Euler(0f, yaw, 0f));
                var instructor = go.AddComponent<TrainingInstructor>();
                instructor.Configure(look, stand, yaw);
                if (go.TryGetComponent(out DuelistBrain brain))
                {
                    brain.enabled = false;
                }
            }
        }

        private static int IndexOf(SoldierRoster roster, string name)
        {
            for (int i = 0; i < roster.Count; i++)
            {
                if (roster.Name(i) == name)
                {
                    return i;
                }
            }

            return -1;
        }

        private static void Rope(Transform parent, Material material, Vector3 a, Vector3 b, float height)
        {
            Vector3 from = a + Vector3.up * height;
            Vector3 to = b + Vector3.up * height;
            Vector3 mid = (from + to) * 0.5f;
            Vector3 delta = to - from;
            float length = delta.magnitude;
            GameObject bit = Solid(PrimitiveType.Cylinder, "Rope", parent, mid, new Vector3(0.045f, length * 0.5f, 0.045f), material);
            bit.transform.rotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            Object.DestroyImmediate(bit.GetComponent<Collider>());
        }

        private static GameObject Solid(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(position, Quaternion.identity);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static Material RopeMaterial()
        {
            const string path = "Assets/_Project/Materials/Training/M_Rope.mat";
            M0ArenaBuilder.EnsureFolder("Assets/_Project/Materials/Training");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_Rope" };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", new Color(0.55f, 0.42f, 0.24f));
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.12f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new System.InvalidOperationException($"[TrainingDuelBuilder] missing {path}");
            }

            return asset;
        }
    }
}
