using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Places what is struck and shot at on the training ground: the 10–100 m targets, the melee posts and
    /// the sparring partner. Then what stands round them, which <see cref="TrainingGround"/> builds of the
    /// medieval town's own materials. Reads every point from <see cref="TrainingLayout"/>.
    /// </summary>
    public static class TrainingRangeBuilder
    {
        public static void Build(Scene scene)
        {
            GameObject dummyPrefab = Load<GameObject>(M0ArenaBuilder.DummyPrefabPath);
            BuildTargets(new GameObject("Range").transform, scene, dummyPrefab);
            BuildMelee(new GameObject("Melee").transform, scene, dummyPrefab, Load<GameObject>(M0ArenaBuilder.SparringPrefabPath));
        }

        /// <summary>After the racks: it reads their places and sizes from the scene.</summary>
        public static void BuildGround()
        {
            new GameObject("TrainingGround").AddComponent<TrainingGround>().Configure(MedievalTownBuilder.Parts(),
                MedievalTownBuilder.PlantMaterials(), MedievalTownBuilder.Smoke(), Load<Material>("Assets/_Project/Materials/M_FX_Additive.mat"),
                Load<GameObject>(M0ArenaBuilder.DummyPrefabPath));
        }

        private static void BuildTargets(Transform parent, Scene scene, GameObject dummyPrefab)
        {
            var rows = new GameObject("Targets").transform;
            rows.SetParent(parent, false);
            for (int metres = (int)TrainingLayout.TargetFirst; metres <= (int)TrainingLayout.TargetLast; metres += (int)TrainingLayout.TargetStep)
            {
                var row = new GameObject($"Row_{metres}m").transform;
                row.SetParent(rows, false);
                Vector3[] spots = TrainingLayout.TargetsAt(metres);
                string[] names = { "Left", "Centre", "Right" };
                for (int i = 0; i < spots.Length; i++)
                {
                    GameObject dummy = FacingSpawn(dummyPrefab, scene, row, $"Target_{metres}m_{names[i]}", spots[i]);
                    if (dummy.GetComponent<TrainingDummy>() == null)
                    {
                        throw new System.InvalidOperationException("[TrainingRangeBuilder] TrainingDummy prefab has no TrainingDummy");
                    }
                }
            }
        }

        private static void BuildMelee(Transform parent, Scene scene, GameObject dummyPrefab, GameObject sparringPrefab)
        {
            for (int i = 0; i < TrainingLayout.MeleePosts; i++)
            {
                FacingSpawn(dummyPrefab, scene, parent, $"MeleePost_{i + 1}", TrainingLayout.MeleePostAt(i));
            }

            FacingSpawn(sparringPrefab, scene, parent, "SparringPartner", TrainingLayout.SparringAt);
        }

        private static GameObject FacingSpawn(GameObject prefab, Scene scene, Transform parent, string name, Vector3 at)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(at, TrainingLayout.FaceSpawn(at));
            return go;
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
