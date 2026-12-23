using System;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    public sealed partial class MedievalTown
    {
        // ------------------------------------------------------------------ branching LOD broadleaf trees & bushes (after PR #54)

        private const int TreeVariants = 3;
        private const float TreeFirstPersonFov = 70f;
        private const float TreeLodReferenceBias = 2f;

        private void BuildTreesAndForests()
        {
            Material barkMat = MaterialFor(Part.Bark);
            Material leafMat = leavesMaterial;
            if (barkMat == null || leafMat == null)
            {
                return;
            }

            System.Random random = _detail;

            // Build 3 seeded mesh variants × 3 LODs for Oak, TallOak and Bush (shared across all instances via GPU instancing).
            int kinds = Enum.GetValues(typeof(TownTreeMesh.Kind)).Length;
            var woodMeshes = new Mesh[kinds, TreeVariants, TownTreeMesh.Levels];
            var leafMeshes = new Mesh[kinds, TreeVariants, TownTreeMesh.Levels];
            for (int k = 0; k < kinds; k++)
            {
                for (int v = 0; v < TreeVariants; v++)
                {
                    for (int level = 0; level < TownTreeMesh.Levels; level++)
                    {
                        TownTreeMesh.Build((TownTreeMesh.Kind)k, 200 * k + v + 1, level, out Mesh w, out Mesh l);
                        woodMeshes[k, v, level] = w;
                        leafMeshes[k, v, level] = l;
                        _ownedMeshes.Add(w);
                        _ownedMeshes.Add(l);
                    }
                }
            }

            var plantsRoot = new GameObject("Trees") { hideFlags = HideFlags.DontSave };
            plantsRoot.transform.SetParent(_generated, false);
            int nextVariant = 0;

            void PlacePlant(Vector3 pos, float scale, TownTreeMesh.Kind kind, bool collide)
            {
                int k = (int)kind;
                int v = nextVariant++ % TreeVariants;
                bool bush = kind == TownTreeMesh.Kind.Bush;

                var go = new GameObject($"TownTree_{kind}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(plantsRoot.transform, false);
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
                go.transform.localScale = Vector3.one * scale;

                var renderers = new Renderer[TownTreeMesh.Levels][];
                for (int level = 0; level < TownTreeMesh.Levels; level++)
                {
                    MeshRenderer leafy = MakeTreePart(go.transform, leafMeshes[k, v, level], leafMat);
                    renderers[level] = bush && level > 0
                        ? new Renderer[] { leafy }
                        : new Renderer[] { leafy, MakeTreePart(go.transform, woodMeshes[k, v, level], barkMat) };
                }

                float size = leafMeshes[k, v, 0].bounds.size.y;
                AttachLod(go, renderers, size, size * 0.5f, 32f, 85f, float.PositiveInfinity);

                if (collide && !bush)
                {
                    var trunk = go.AddComponent<CapsuleCollider>();
                    trunk.radius = 0.42f;
                    trunk.height = 4.6f;
                    trunk.center = Vector3.up * 2.0f;
                    go.AddComponent<MedievalCombat.Combat.Surface>().Kind = MedievalCombat.Combat.SurfaceKind.Wood;
                }
            }

            // ---- 1. Iconic village & riverside branching oaks (clear of buildings, roads & river water) ----
            var villageTrees = new (float x, float z, float scale, TownTreeMesh.Kind kind)[]
            {
                // Prominent spreading oak right beside the west churchyard gate (signature landmark of reference!)
                (  2.8f,  23.5f, 1.05f, TownTreeMesh.Kind.Oak),
                // Yard oaks tucked organically inside the village
                (-23.5f,   2.5f, 0.85f, TownTreeMesh.Kind.Oak),
                (-33.0f,  -4.5f, 0.90f, TownTreeMesh.Kind.TallOak),
                (-28.5f, -21.0f, 0.82f, TownTreeMesh.Kind.Oak),
                ( 29.5f, -15.5f, 0.88f, TownTreeMesh.Kind.Oak),
                ( 26.5f,  22.5f, 0.92f, TownTreeMesh.Kind.TallOak),
                ( 14.5f,  34.5f, 0.96f, TownTreeMesh.Kind.Oak),
                (-16.5f,  35.5f, 0.90f, TownTreeMesh.Kind.TallOak),
                // Riverside oaks lining dry banks near the bridge and watermill
                ( 56.5f,  44.5f, 1.00f, TownTreeMesh.Kind.Oak),
                ( 48.0f,  55.5f, 1.05f, TownTreeMesh.Kind.TallOak),
                ( 32.5f,  66.0f, 0.98f, TownTreeMesh.Kind.Oak),
                ( 68.0f,  35.5f, 1.00f, TownTreeMesh.Kind.Oak),
                ( 74.0f,  15.0f, 0.95f, TownTreeMesh.Kind.TallOak),
                ( 78.0f, -12.0f, 1.02f, TownTreeMesh.Kind.Oak),
                ( 48.0f, -24.0f, 0.88f, TownTreeMesh.Kind.Oak),
                (-48.0f,  16.0f, 0.98f, TownTreeMesh.Kind.TallOak),
                (-49.0f, -25.0f, 0.94f, TownTreeMesh.Kind.Oak),
            };

            foreach ((float x, float z, float s, TownTreeMesh.Kind kind) in villageTrees)
            {
                if (L.RiverDistance(x, z) < L.RiverHalfWidth + L.BankWidth + 1.0f)
                {
                    continue;
                }

                PlacePlant(new Vector3(x, Ground(x, z), z), s, kind, collide: true);
            }

            // ---- 2. Village & riverbank bushes for natural ground-level softening ----
            var bushes = new (float x, float z, float scale)[]
            {
                ( 1.2f,  21.5f, 1.1f), ( 5.5f,  28.5f, 1.0f), (23.5f,  24.8f, 1.15f),
                (-19.5f, -20.5f, 1.0f), (34.0f,  2.5f, 1.1f), (45.2f,  -4.5f, 1.2f),
                (46.8f,  14.2f, 1.15f), (68.5f,  -1.5f, 1.25f), (69.5f,  18.5f, 1.2f),
                (-46.5f, -12.0f, 1.2f), (-44.5f,  24.0f, 1.1f), ( 8.5f, -43.5f, 1.15f),
                (-14.5f, -44.2f, 1.1f), (36.5f, -34.0f, 1.2f),
            };
            foreach ((float x, float z, float s) in bushes)
            {
                if (L.RiverDistance(x, z) < L.RiverHalfWidth + 1.5f)
                {
                    continue;
                }

                PlacePlant(new Vector3(x, Ground(x, z), z), s, TownTreeMesh.Kind.Bush, collide: false);
            }

            // ---- 3. Lush hillside oak woodland groves framing the valley ----
            var groves = new (float cx, float cz, float radius, int count, float minScale, float maxScale)[]
            {
                (-105f,  95f, 46f, 40, 1.05f, 1.65f), // Top-left dense woodland
                ( -35f, 138f, 48f, 32, 1.15f, 1.75f), // Far northern ridge forest
                (  55f, 128f, 46f, 32, 1.15f, 1.75f), // North-east ridge woodland
                ( 118f,  72f, 44f, 40, 1.05f, 1.65f), // Top-right dense woodland (behind watermill)
                ( 128f,  -8f, 38f, 24, 1.00f, 1.55f), // Far east hillside woods
                (-115f,   5f, 38f, 22, 1.00f, 1.50f), // Far west woods
                ( -86f, -68f, 32f, 18, 0.95f, 1.45f), // Foreground SW corner woods
                (  96f, -66f, 32f, 16, 0.95f, 1.45f), // Far SE woods
            };

            foreach ((float cx, float cz, float rad, int count, float minS, float maxS) in groves)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = (float)(random.NextDouble() * Mathf.PI * 2f);
                    float r = rad * Mathf.Sqrt((float)random.NextDouble());
                    float tx = cx + Mathf.Cos(a) * r;
                    float tz = cz + Mathf.Sin(a) * r;
                    if (L.InsideTown(tx, tz, -6f) || L.RiverDistance(tx, tz) < L.RiverHalfWidth + 3.8f || L.IsDirtRoad(tx, tz))
                    {
                        continue;
                    }

                    float s = minS + (float)random.NextDouble() * (maxS - minS);
                    TownTreeMesh.Kind kind = random.NextDouble() < 0.55 ? TownTreeMesh.Kind.Oak : TownTreeMesh.Kind.TallOak;
                    PlacePlant(new Vector3(tx, Ground(tx, tz), tz), s, kind, collide: tx * tx + tz * tz < Sq(L.WorldWalkRadius + 2f));
                }
            }
        }

        private static float Sq(float v) => v * v;

        private static MeshRenderer MakeTreePart(Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(mesh.name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return renderer;
        }

        private static void AttachLod(GameObject go, Renderer[][] levels, float size, float middle, params float[] distances)
        {
            var group = go.AddComponent<LODGroup>();
            var lods = new LOD[levels.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                float h = float.IsPositiveInfinity(distances[i])
                    ? 0f
                    : Mathf.Min(0.999f, size * 0.5f * TreeLodReferenceBias / (distances[i] * Mathf.Tan(TreeFirstPersonFov * 0.5f * Mathf.Deg2Rad)));
                lods[i] = new LOD(h, levels[i]) { fadeTransitionWidth = i == 0 ? 0.3f : 0.2f };
            }

            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = false;
            group.SetLODs(lods);
            group.localReferencePoint = Vector3.up * middle;
            group.size = size;
        }
    }
}
