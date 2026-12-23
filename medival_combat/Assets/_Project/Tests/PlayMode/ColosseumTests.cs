using System.Collections;
using System.Linq;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>The generated Roman colosseum: plan numbers, statues, fire, and that it holds the duel in.</summary>
    public class ColosseumTests
    {
        private const string DuelPath = "Assets/_Project/Scenes/Duel_Colosseum.unity";

        [Test]
        public void Layout_MatchesTheReferenceSection()
        {
            Assert.That(ColosseumLayout.GalleryY, Is.EqualTo(2.6f + 34 * 0.45f).Within(1e-3f), "34 rows of 0.45 m over the podium");
            Assert.That(ColosseumLayout.OuterD, Is.EqualTo(38f).Within(1e-3f));
            Assert.That(ColosseumLayout.ParapetTopY, Is.EqualTo(19f).Within(1e-3f));
            float previous = 0f;
            for (float d = 0f; d < ColosseumLayout.GalleryEndD; d += 0.4f)
            {
                float h = ColosseumLayout.StandHeight(d);
                Assert.That(h, Is.GreaterThanOrEqualTo(previous), $"stands climb outward (d = {d})");
                previous = h;
            }

            Vector3 p = ColosseumLayout.Point(Mathf.PI * 0.5f, 2f);
            Assert.That(p.z, Is.EqualTo(22f).Within(1e-3f), "d is measured along the normal");
            float[] even = ColosseumLayout.ArcParameters(0f, 64, 0f);
            float first = Vector3.Distance(ColosseumLayout.Point(even[0], 0f), ColosseumLayout.Point(even[1], 0f));
            float second = Vector3.Distance(ColosseumLayout.Point(even[1], 0f), ColosseumLayout.Point(even[2], 0f));
            Assert.That(first, Is.EqualTo(second).Within(0.02f), "equal arc steps");
        }

        [UnityTest]
        public IEnumerator Duel_ColosseumHasMarbleStatuesFireAndHoldsTheFightIn()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(DuelPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            Colosseum colosseum = Object.FindAnyObjectByType<Colosseum>();
            Assert.That(colosseum, Is.Not.Null);

            Assert.That(colosseum.Statues.Count, Is.EqualTo(4), "two by the Imperial box, two at the main gate");
            foreach (Transform statue in colosseum.Statues)
            {
                Mesh mesh = statue.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh, Is.Not.Null);
                Assert.That(mesh.vertexCount, Is.GreaterThan(1000), "the reference figures, not a placeholder");
                Assert.That(statue.GetComponent<MeshRenderer>().sharedMaterial.name, Is.EqualTo("M_Marble"));
                Assert.That(statue.GetComponent<MeshRenderer>().bounds.size.y, Is.GreaterThan(2.2f), "heroic size");
            }

            Assert.That(colosseum.BrazierLights.Count, Is.EqualTo(6));
            Assert.That(colosseum.GetComponentsInChildren<ParticleSystem>().Count(p => p.name == "Fire"), Is.EqualTo(10), "eight braziers and two gate bowls");
            Assert.That(colosseum.Generated.childCount, Is.GreaterThan(15));

            // A seated crowd in one mesh, and dust over the sand.
            Transform crowd = colosseum.Generated.Find("Crowd");
            Assert.That(crowd, Is.Not.Null, "the crowd");
            int spectators = crowd.GetComponent<MeshFilter>().sharedMesh.vertexCount / 4;
            Assert.That(spectators, Is.InRange(3000, 15000), "thousands of spectators");
            Assert.That(crowd.GetComponent<MeshRenderer>().sharedMaterial.name, Is.EqualTo("M_Col_Crowd"));
            Assert.That(crowd.GetComponent<MeshRenderer>().bounds.min.y, Is.GreaterThan(ColosseumLayout.PodiumHeight), "on the stands, not the sand");
            ParticleSystem dust = colosseum.GetComponentsInChildren<ParticleSystem>().FirstOrDefault(p => p.name == "Dust");
            Assert.That(dust, Is.Not.Null, "dust over the sand");
            Assert.That(dust.isPlaying, Is.True);

            // Sand underfoot, a wall all round.
            Assert.That(Physics.Raycast(new Vector3(3f, 5f, 2f), Vector3.down, out RaycastHit floor, 10f), Is.True);
            Assert.That(floor.point.y, Is.EqualTo(0f).Within(0.01f));
            Assert.That(Surface.Of(floor.collider), Is.EqualTo(SurfaceKind.Dirt));
            for (int i = 0; i < 24; i++)
            {
                float angle = i * Mathf.PI * 2f / 24f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                // Nearest colosseum surface along the ray (the fighters stand in the way along Z).
                float nearest = Physics.RaycastAll(new Vector3(0f, 1.2f, 0f), direction, 40f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.collider.transform.IsChildOf(colosseum.transform))
                    .Select(h => h.distance).DefaultIfEmpty(float.PositiveInfinity).Min();
                Assert.That(nearest, Is.LessThan(ColosseumLayout.ArenaA + 0.5f), $"wall at {i * 15}°");
                Assert.That(nearest, Is.GreaterThan(ColosseumLayout.ArenaB - 0.5f), $"wall at {i * 15}°");
            }

            // Rebuilding replaces, never stacks.
            colosseum.Rebuild();
            yield return null;
            Assert.That(colosseum.transform.childCount, Is.EqualTo(1));
            Assert.That(colosseum.Statues.Count, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator Duel_HasTheVisualBaseline()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(DuelPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            // RenderSettings (fog) are the active scene's.
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(DuelPath));

            // Post-processing and TAA on the camera that renders the duel.
            Camera camera = Camera.main;
            Assert.That(camera, Is.Not.Null);
            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            Assert.That(cameraData.renderPostProcessing, Is.True);
            Assert.That(cameraData.antialiasing, Is.EqualTo(AntialiasingMode.TemporalAntiAliasing));

            // A low, warm sun and a haze that starts inside the colosseum.
            Light sun = Object.FindObjectsByType<Light>().First(l => l.type == LightType.Directional);
            Assert.That(sun.transform.eulerAngles.x, Is.InRange(25f, 30f), "sun elevation");
            Assert.That(sun.shadows, Is.EqualTo(LightShadows.Soft));
            Assert.That(RenderSettings.fog, Is.True);
            Assert.That(RenderSettings.fogMode, Is.EqualTo(FogMode.Exponential));
            Assert.That(Mathf.Exp(-RenderSettings.fogDensity * 80f), Is.InRange(0.75f, 0.95f), "some haze on the far stands");

            // The HDRI sky, which also lights the scene.
            Material sky = RenderSettings.skybox;
            Assert.That(sky, Is.Not.Null);
            Assert.That(sky.shader.name, Is.EqualTo("Skybox/Panoramic"));
            Assert.That(sky.GetTexture("_MainTex"), Is.Not.Null, "the HDRI");
            Assert.That(RenderSettings.ambientMode, Is.EqualTo(UnityEngine.Rendering.AmbientMode.Skybox));
            Assert.That(RenderSettings.ambientIntensity, Is.EqualTo(0.7f).Within(0.01f));

            // Shadows reach the far stands.
            var pipeline = (UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            Assert.That(pipeline.shadowDistance, Is.GreaterThanOrEqualTo(100f));

            // Rendered at 75 % and upscaled with STP (temporal, so it also anti-aliases). In URP for
            // Unity 6.3+ the upscaler is the scaling mode plus the first entry of the priority list;
            // the older upscalingFilter field is obsolete and no longer read, so the serialized
            // fields are checked directly.
            Assert.That(pipeline.renderScale, Is.EqualTo(0.75f).Within(0.001f));
#if UNITY_EDITOR
            var settings = new UnityEditor.SerializedObject(pipeline);
            UnityEditor.SerializedProperty scalingMode = settings.FindProperty("m_ScalingMode");
            UnityEditor.SerializedProperty priority = settings.FindProperty("m_UpscalerPriority");
            Assert.That(scalingMode, Is.Not.Null, "URP asset field m_ScalingMode");
            Assert.That(priority, Is.Not.Null, "URP asset field m_UpscalerPriority");
            Assert.That(scalingMode.intValue, Is.EqualTo(1), "scaling mode: Upscaling");
            Assert.That(priority.arraySize, Is.GreaterThan(0));
            Assert.That(priority.GetArrayElementAtIndex(0).FindPropertyRelative("upscalerId").stringValue, Is.EqualTo("unity.stp"));
#endif

            // A reflection probe over the sand, rendered once.
            Colosseum colosseum = Object.FindAnyObjectByType<Colosseum>();
            ReflectionProbe probe = colosseum.ReflectionProbe;
            Assert.That(probe, Is.Not.Null);
            Assert.That(probe.mode, Is.EqualTo(UnityEngine.Rendering.ReflectionProbeMode.Realtime));
            Assert.That(probe.boxProjection, Is.True);
            Assert.That(probe.bounds.Contains(new Vector3(0f, 1.7f, 0f)), Is.True);
            int arenaLayer = LayerMask.NameToLayer(Colosseum.ArenaLayerName);
            Assert.That(arenaLayer, Is.GreaterThanOrEqualTo(0), "the Arena layer exists");
            Assert.That(probe.cullingMask, Is.EqualTo(1 << arenaLayer), "the probe sees the colosseum, not the fighters");
        }

        [UnityTest]
        public IEnumerator Duel_SandStoneClothAndGrassAreTextured()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(DuelPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            Colosseum colosseum = Object.FindAnyObjectByType<Colosseum>();
            Assert.That(colosseum, Is.Not.Null);

            // Part name, material and metres per texture tile (the meshes' UVs are in metres).
            var textured = new (Colosseum.Part part, string material, float tile)[]
            {
                (Colosseum.Part.Sand, "M_Col_Sand", 1.8f),
                (Colosseum.Part.Tread, "M_Col_Tread", 1.23f),
                (Colosseum.Part.Riser, "M_Col_Riser", 1.23f),
                (Colosseum.Part.Walkway, "M_Col_Walkway", 1.23f),
                (Colosseum.Part.Facade, "M_Col_Facade", 1.23f),
                (Colosseum.Part.Trim, "M_Col_Trim", 1.23f),
                (Colosseum.Part.Paving, "M_Col_Paving", 1.23f),
                (Colosseum.Part.Cloth, "M_Col_RedCloth", 0.2707f),
                (Colosseum.Part.ClothLight, "M_Col_CreamCloth", 0.2707f),
                (Colosseum.Part.Grass, "M_Col_Grass", 2.51f),
                (Colosseum.Part.Marble, "M_Col_Marble", 1.5f),
            };
            foreach ((Colosseum.Part part, string name, float tile) in textured)
            {
                Transform child = colosseum.Generated.Find(part.ToString());
                Assert.That(child, Is.Not.Null, $"{part} mesh");
                Material material = child.GetComponent<MeshRenderer>().sharedMaterial;
                Assert.That(material.name, Is.EqualTo(name));
                Assert.That(material.GetTexture("_BaseMap"), Is.Not.Null, $"{name} base colour");
                Assert.That(material.GetTexture("_BumpMap"), Is.Not.Null, $"{name} normal map");
                Assert.That(material.GetTexture("_MetallicGlossMap"), Is.Not.Null, $"{name} smoothness map");
                Assert.That(material.IsKeywordEnabled("_NORMALMAP"), Is.True, $"{name} uses its normal map");
                Assert.That(material.IsKeywordEnabled("_METALLICSPECGLOSSMAP"), Is.True, $"{name} uses its smoothness map");
                Assert.That(material.GetTextureScale("_BaseMap").x, Is.EqualTo(1f / tile).Within(0.01f), $"{name} tiling");
                Assert.That(child.GetComponent<MeshFilter>().sharedMesh.tangents.Length, Is.GreaterThan(0), $"{part} has tangents");
            }
        }

        [UnityTearDown]
        public IEnumerator UnloadScene()
        {
            Scene scene = SceneManager.GetSceneByPath(DuelPath);
            if (scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }
    }
}
