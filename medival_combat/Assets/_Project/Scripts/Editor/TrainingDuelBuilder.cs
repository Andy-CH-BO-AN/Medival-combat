using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Places the three instructors at the rope ring, from <see cref="TrainingLayout"/>.
    /// </summary>
    public static class TrainingDuelBuilder
    {
        private static readonly string[] Instructors = { "龍誓衛士", "瓦良格隊長", "英靈殿鬥士" };

        public static void Build(Scene scene)
        {
            SoldierRoster roster = SoldiersBuilder.LoadRoster();
            GameObject prefab = Load<GameObject>(M0ArenaBuilder.DuelistPrefabPath);

            var root = new GameObject("Duel").transform;
            BuildInstructors(root, scene, roster, prefab);
        }

        private static void BuildInstructors(Transform parent, Scene scene, SoldierRoster roster, GameObject prefab)
        {
            var line = new GameObject("Instructors").transform;
            line.SetParent(parent, false);
            for (int i = 0; i < Instructors.Length; i++)
            {
                int look = roster.IndexOf(Instructors[i]);
                if (roster.Name(look) != Instructors[i])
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
