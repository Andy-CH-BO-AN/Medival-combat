using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Places the five lesson boards by the milestone, and the melee posts and sparring
    /// partner the melee and lance drills need, from <see cref="TrainingLayout"/>.
    /// </summary>
    public static class TrainingLessonBuilder
    {
        public static void Build(Scene scene)
        {
            Material wood = Load<Material>("Assets/_Project/Materials/M_Wood.mat");
            Material mark = MarkMaterial();
            GameObject dummyPrefab = Load<GameObject>(M0ArenaBuilder.DummyPrefabPath);
            GameObject sparringPrefab = Load<GameObject>(M0ArenaBuilder.SparringPrefabPath);

            var root = new GameObject("Lessons").transform;
            BuildBoards(root, wood, mark);
            BuildMelee(root, scene, dummyPrefab, sparringPrefab);
        }

        private static void BuildBoards(Transform parent, Material wood, Material mark)
        {
            var boards = new GameObject("LessonBoards").transform;
            boards.SetParent(parent, false);
            Vector3 spawn = TrainingLayout.OnGround(TrainingLayout.Spawn.x, TrainingLayout.Spawn.z);
            for (int i = 0; i < TrainingLayout.LessonCount; i++)
            {
                Vector3 at = TrainingLayout.LessonBoardAt(i);
                var go = new GameObject(TrainingLessons.NameOf(i));
                go.transform.SetParent(boards, false);
                Vector3 look = spawn - at;
                look.y = 0f;
                go.transform.SetPositionAndRotation(at, TrainingLayout.FaceSpawn(at));

                Solid(PrimitiveType.Cube, "Post", go.transform, new Vector3(0f, 0.85f, 0f), new Vector3(0.1f, 1.7f, 0.1f), wood);
                Solid(PrimitiveType.Cube, "Board", go.transform, new Vector3(0f, 1.48f, 0.04f), new Vector3(1.15f, 0.55f, 0.06f), wood);
                GameObject next = Solid(PrimitiveType.Cube, "Next", go.transform, new Vector3(0f, 1.86f, 0.04f), new Vector3(0.22f, 0.12f, 0.08f), mark);
                next.SetActive(i == 0);

                var textGo = new GameObject("Face");
                textGo.transform.SetParent(go.transform, false);
                textGo.transform.localPosition = new Vector3(0f, 1.48f, 0.08f);
                textGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var face = textGo.AddComponent<TextMesh>();
                face.text = TrainingLessons.NameOf(i);
                face.anchor = TextAnchor.MiddleCenter;
                face.alignment = TextAlignment.Center;
                face.characterSize = 0.046f;
                face.fontSize = 64;
                face.color = new Color(0.93f, 0.86f, 0.68f);
                Font font = Font.CreateDynamicFontFromOSFont(new[] { "Songti TC", "Songti SC", "STSong" }, 64);
                if (font != null)
                {
                    face.font = font;
                    textGo.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                }

                var board = go.AddComponent<TrainingLessonBoard>();
                board.Configure(i, face, next);
                var box = go.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.95f, 0f);
                box.size = new Vector3(1.2f, 1.9f, 0.22f);
            }
        }

        private static void BuildMelee(Transform parent, Scene scene, GameObject dummyPrefab, GameObject sparringPrefab)
        {
            var melee = new GameObject("Melee").transform;
            melee.SetParent(parent, false);
            Vector3 look = TrainingLayout.OnGround(TrainingLayout.Spawn.x, TrainingLayout.Spawn.z);
            for (int i = 0; i < TrainingLayout.MeleePosts; i++)
            {
                var dummy = (GameObject)PrefabUtility.InstantiatePrefab(dummyPrefab, scene);
                dummy.name = $"MeleePost_{i + 1}";
                dummy.transform.SetParent(melee, true);
                dummy.transform.SetPositionAndRotation(TrainingLayout.MeleePostAt(i), Quaternion.identity);
                dummy.transform.LookAt(new Vector3(look.x, dummy.transform.position.y, look.z));
            }

            var sparring = (GameObject)PrefabUtility.InstantiatePrefab(sparringPrefab, scene);
            sparring.name = "SparringPartner";
            sparring.transform.SetParent(melee, true);
            Vector3 stand = TrainingLayout.SparringAt;
            sparring.transform.SetPositionAndRotation(stand, Quaternion.identity);
            sparring.transform.LookAt(new Vector3(look.x, stand.y, look.z));
        }

        private static GameObject Solid(PrimitiveType type, string name, Transform parent, Vector3 local, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static Material MarkMaterial()
        {
            const string path = "Assets/_Project/Materials/Training/M_LessonMark.mat";
            M0ArenaBuilder.EnsureFolder("Assets/_Project/Materials/Training");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "M_LessonMark" };
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", new Color(0.82f, 0.62f, 0.18f));
            material.SetFloat("_Metallic", 0.1f);
            material.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new System.InvalidOperationException($"[TrainingLessonBuilder] missing {path}");
            }

            return asset;
        }
    }
}
