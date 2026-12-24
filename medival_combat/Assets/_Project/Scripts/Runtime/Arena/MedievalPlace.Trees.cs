using System;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>Broadleaf trees and bushes, simpler with distance.</summary>
    public abstract partial class MedievalPlace
    {
        // ------------------------------------------------------------------ branching LOD broadleaf trees & bushes (after PR #54)

        protected const int TreeVariants = 3;
        protected const float TreeFirstPersonFov = 70f;
        protected const float TreeLodReferenceBias = 2f;

        private Mesh[,,] _woodMeshes, _leafMeshes;
        private Transform _trees;
        private int _nextTree;

        /// <summary>Seeded meshes of every kind of tree, shared by all of them. False without materials.</summary>
        protected bool GrowTrees()
        {
            if (MaterialFor(Part.Bark) == null || leavesMaterial == null)
            {
                return false;
            }

            int kinds = Enum.GetValues(typeof(TownTreeMesh.Kind)).Length;
            _woodMeshes = new Mesh[kinds, TreeVariants, TownTreeMesh.Levels];
            _leafMeshes = new Mesh[kinds, TreeVariants, TownTreeMesh.Levels];
            for (int k = 0; k < kinds; k++)
            {
                for (int v = 0; v < TreeVariants; v++)
                {
                    for (int level = 0; level < TownTreeMesh.Levels; level++)
                    {
                        TownTreeMesh.Build((TownTreeMesh.Kind)k, 200 * k + v + 1, level, out Mesh wood, out Mesh leaves);
                        _woodMeshes[k, v, level] = wood;
                        _leafMeshes[k, v, level] = leaves;
                        _ownedMeshes.Add(wood);
                        _ownedMeshes.Add(leaves);
                    }
                }
            }

            _trees = Group("Trees");
            _nextTree = 0;
            return true;
        }

        /// <summary>A tree or bush from <see cref="GrowTrees"/>, turned as chance has it.</summary>
        protected void PlacePlant(Vector3 pos, float scale, TownTreeMesh.Kind kind, bool collide)
        {
            int k = (int)kind, v = _nextTree++ % TreeVariants;
            bool bush = kind == TownTreeMesh.Kind.Bush;

            var go = new GameObject($"TownTree_{kind}") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_trees, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, (float)_detail.NextDouble() * 360f, 0f));
            go.transform.localScale = Vector3.one * scale;

            var renderers = new Renderer[TownTreeMesh.Levels][];
            for (int level = 0; level < TownTreeMesh.Levels; level++)
            {
                MeshRenderer leafy = MakeTreePart(go.transform, _leafMeshes[k, v, level], leavesMaterial);
                renderers[level] = bush && level > 0
                    ? new Renderer[] { leafy }
                    : new Renderer[] { leafy, MakeTreePart(go.transform, _woodMeshes[k, v, level], MaterialFor(Part.Bark)) };
            }

            float size = _leafMeshes[k, v, 0].bounds.size.y;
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

        protected static float Sq(float v) => v * v;

        protected static MeshRenderer MakeTreePart(Transform parent, Mesh mesh, Material material)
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

        protected static void AttachLod(GameObject go, Renderer[][] levels, float size, float middle, params float[] distances)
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
