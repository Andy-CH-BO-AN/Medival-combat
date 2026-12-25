using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Renders ~200 real 3D spectators with zero runtime <see cref="Animator"/> or
    /// <see cref="SkinnedMeshRenderer"/> cost. Each distinct character prefab is instantiated once,
    /// its single shared idle animation clip is sampled into <see cref="FrameCount"/> static baked
    /// meshes (<see cref="SkinnedMeshRenderer.BakeMesh"/>), and the temporary rig is destroyed.
    /// Every spectator then holds only a lightweight <see cref="MeshFilter"/> + <see cref="MeshRenderer"/>
    /// (with instancing enabled) and steps through the shared pose frames at a staggered phase.
    /// </summary>
    [ExecuteAlways]
    public sealed class ColosseumSpectatorPool : MonoBehaviour
    {
        public const int FrameCount = 16;
        private const float BaseFrameRate = 10f;

        public readonly struct Placement
        {
            public readonly GameObject Prefab;
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;
            public readonly float Scale;
            public readonly float Phase;
            public readonly float Speed;
            public readonly bool Collide;

            public Placement(GameObject prefab, Vector3 position, Quaternion rotation, float scale, float phase, float speed, bool collide)
            {
                Prefab = prefab;
                Position = position;
                Rotation = rotation;
                Scale = scale;
                Phase = phase;
                Speed = speed;
                Collide = collide;
            }
        }

        private sealed class BakedPart
        {
            public Mesh[] Frames;
            public Material[] Materials;
        }

        private sealed class BakedLook
        {
            public BakedPart[] Parts;
        }

        private struct Instance
        {
            public BakedLook Look;
            public MeshFilter[] Filters;
            public float Phase;
            public float Speed;
            public int CurrentFrame;
        }

        // Static cache keyed by prefab reference so rebuilds and scene loads reuse the baked meshes.
        private static readonly Dictionary<GameObject, BakedLook> Cache = new Dictionary<GameObject, BakedLook>();

        private readonly List<Instance> _instances = new List<Instance>();

        public int Count => _instances.Count;

        public void Populate(IReadOnlyList<Placement> placements, int layer)
        {
            _instances.Clear();
            if (placements == null || placements.Count == 0)
            {
                return;
            }

            for (int i = 0; i < placements.Count; i++)
            {
                Placement p = placements[i];
                if (p.Prefab == null)
                {
                    continue;
                }

                BakedLook look = GetOrBake(p.Prefab);
                if (look == null || look.Parts.Length == 0)
                {
                    continue;
                }

                var go = new GameObject($"Spectator_{i:000}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                go.transform.SetPositionAndRotation(p.Position, p.Rotation);
                go.transform.localScale = Vector3.one * p.Scale;
                if (layer >= 0)
                {
                    go.layer = layer;
                }

                int startFrame = Mathf.FloorToInt(Mathf.Repeat(p.Phase, 1f) * FrameCount) % FrameCount;
                var filters = new MeshFilter[look.Parts.Length];
                for (int k = 0; k < look.Parts.Length; k++)
                {
                    BakedPart part = look.Parts[k];
                    GameObject target = look.Parts.Length == 1 ? go : new GameObject($"Part_{k}") { hideFlags = HideFlags.DontSave };
                    if (target != go)
                    {
                        target.transform.SetParent(go.transform, false);
                        if (layer >= 0) target.layer = layer;
                    }

                    MeshFilter mf = target.AddComponent<MeshFilter>();
                    mf.sharedMesh = part.Frames[startFrame];
                    MeshRenderer mr = target.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = part.Materials;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                    mr.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                    filters[k] = mf;
                }

                if (p.Collide)
                {
                    var col = go.AddComponent<CapsuleCollider>();
                    col.radius = 0.28f;
                    col.height = 1.72f;
                    col.center = new Vector3(0f, 0.86f, 0f);
                    go.AddComponent<Surface>().Kind = SurfaceKind.Straw;
                }

                _instances.Add(new Instance
                {
                    Look = look,
                    Filters = filters,
                    Phase = p.Phase,
                    Speed = p.Speed,
                    CurrentFrame = startFrame,
                });
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || _instances.Count == 0)
            {
                return;
            }

            float t = Time.time * BaseFrameRate;
            for (int i = 0; i < _instances.Count; i++)
            {
                Instance inst = _instances[i];
                int frame = Mathf.FloorToInt(inst.Phase * FrameCount + t * inst.Speed) % FrameCount;
                if (frame < 0) frame += FrameCount;
                if (frame == inst.CurrentFrame)
                {
                    continue;
                }

                inst.CurrentFrame = frame;
                for (int k = 0; k < inst.Filters.Length; k++)
                {
                    if (inst.Filters[k] != null)
                    {
                        inst.Filters[k].sharedMesh = inst.Look.Parts[k].Frames[frame];
                    }
                }

                _instances[i] = inst;
            }
        }

        private static BakedLook GetOrBake(GameObject prefab)
        {
            if (Cache.TryGetValue(prefab, out BakedLook cached) && IsValid(cached))
            {
                return cached;
            }

            BakedLook baked = BakePrefab(prefab);
            if (baked != null)
            {
                Cache[prefab] = baked;
            }

            return baked;
        }

        private static bool IsValid(BakedLook look)
        {
            if (look == null || look.Parts == null || look.Parts.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < look.Parts.Length; i++)
            {
                if (look.Parts[i].Frames == null || look.Parts[i].Frames.Length != FrameCount || look.Parts[i].Frames[0] == null)
                {
                    return false;
                }
            }

            return true;
        }

        private static BakedLook BakePrefab(GameObject prefab)
        {
            GameObject temp = Instantiate(prefab, Vector3.zero, Quaternion.identity);
            temp.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                SkinnedMeshRenderer[] smrs = temp.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (smrs.Length == 0)
                {
                    return null;
                }

                Animator animator = temp.GetComponentInChildren<Animator>(true);
                AnimationClip clip = FindIdleClip(animator);
                Transform[] arms = animator != null ? CollectArms(animator) : null;

                var parts = new List<BakedPart>(smrs.Length);
                for (int s = 0; s < smrs.Length; s++)
                {
                    SkinnedMeshRenderer smr = smrs[s];
                    if (smr.sharedMesh == null || smr.sharedMaterials == null || smr.sharedMaterials.Length == 0)
                    {
                        continue;
                    }

                    // Ensure GPU instancing is enabled on the materials used by spectators.
                    Material[] mats = smr.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] != null && !mats[m].enableInstancing)
                        {
                            mats[m].enableInstancing = true;
                        }
                    }

                    parts.Add(new BakedPart { Frames = new Mesh[FrameCount], Materials = mats });
                }

                if (parts.Count == 0)
                {
                    return null;
                }

                Matrix4x4 rootInv = temp.transform.worldToLocalMatrix;
                for (int f = 0; f < FrameCount; f++)
                {
                    if (clip != null)
                    {
                        float time = clip.length > 0f ? clip.length * (f / (float)FrameCount) : 0f;
                        clip.SampleAnimation(temp, time);
                    }

                    if (arms != null)
                    {
                        LowerArms(temp.transform, arms);
                    }

                    int partIndex = 0;
                    for (int s = 0; s < smrs.Length; s++)
                    {
                        SkinnedMeshRenderer smr = smrs[s];
                        if (smr.sharedMesh == null || smr.sharedMaterials == null || smr.sharedMaterials.Length == 0)
                        {
                            continue;
                        }

                        var mesh = new Mesh { name = $"Spectator_{prefab.name}_{partIndex}_F{f}", hideFlags = HideFlags.DontSave };
                        smr.BakeMesh(mesh, false);

                        // Transform baked vertices from SkinnedMeshRenderer local space into prefab root space.
                        Matrix4x4 toRoot = rootInv * smr.transform.localToWorldMatrix;
                        Vector3[] verts = mesh.vertices;
                        Vector3[] norms = mesh.normals;
                        for (int v = 0; v < verts.Length; v++)
                        {
                            verts[v] = toRoot.MultiplyPoint3x4(verts[v]);
                        }

                        if (norms != null && norms.Length == verts.Length)
                        {
                            for (int v = 0; v < norms.Length; v++)
                            {
                                norms[v] = toRoot.MultiplyVector(norms[v]).normalized;
                            }

                            mesh.normals = norms;
                        }

                        mesh.vertices = verts;
                        mesh.RecalculateBounds();
                        parts[partIndex].Frames[f] = mesh;
                        partIndex++;
                    }
                }

                // Compute combined height on frame 0 and normalize if FBX unit scale differs from 1 m,
                // grounding feet at y = 0 so spectators stand cleanly on seats and floors.
                Bounds combined = parts[0].Frames[0].bounds;
                for (int p = 1; p < parts.Count; p++)
                {
                    combined.Encapsulate(parts[p].Frames[0].bounds);
                }

                float height = combined.size.y;
                float normScale = height > 0.01f && (height > 2.2f || height < 1.2f) ? 1.72f / height : 1f;
                float footOffset = combined.min.y;
                if (!Mathf.Approximately(normScale, 1f) || Mathf.Abs(footOffset) > 0.02f)
                {
                    for (int p = 0; p < parts.Count; p++)
                    {
                        for (int f = 0; f < FrameCount; f++)
                        {
                            Mesh m = parts[p].Frames[f];
                            Vector3[] verts = m.vertices;
                            for (int v = 0; v < verts.Length; v++)
                            {
                                verts[v] = (verts[v] - new Vector3(0f, footOffset, 0f)) * normScale;
                            }

                            m.vertices = verts;
                            m.RecalculateBounds();
                        }
                    }
                }

                return new BakedLook { Parts = parts.ToArray() };
            }
            finally
            {
                if (Application.isPlaying)
                {
                    Destroy(temp);
                }
                else
                {
                    DestroyImmediate(temp);
                }
            }
        }

        private static AnimationClip FindIdleClip(Animator animator)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return null;
            }

            AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
            if (clips == null || clips.Length == 0)
            {
                return null;
            }

            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && clips[i].name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return clips[i];
                }
            }

            return clips[0];
        }

        private static readonly HumanBodyBones[] ArmBones =
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
        };

        private static Transform[] CollectArms(Animator animator)
        {
            if (!animator.isHuman)
            {
                return null;
            }

            var bones = new Transform[ArmBones.Length];
            for (int i = 0; i < ArmBones.Length; i++)
            {
                bones[i] = animator.GetBoneTransform(ArmBones[i]);
            }

            return bones;
        }

        private static void LowerArms(Transform root, Transform[] arms)
        {
            for (int i = 0; i < arms.Length; i += 3)
            {
                float side = i == 0 ? -1f : 1f;
                Lower(root, arms[i], arms[i + 1], side * 0.24f);
                Lower(root, arms[i + 1], arms[i + 2], side * 0.05f);
            }
        }

        private static void Lower(Transform root, Transform bone, Transform next, float outwards)
        {
            if (bone == null || next == null)
            {
                return;
            }

            Vector3 way = (next.position - bone.position).normalized;
            Vector3 body = root.InverseTransformDirection(way);
            float swing = Mathf.Clamp(body.z, -0.45f, 0.6f);
            var hanging = new Vector3(outwards, -Mathf.Sqrt(Mathf.Max(0.05f, 1f - outwards * outwards - swing * swing)), swing);
            bone.rotation = Quaternion.FromToRotation(way, root.TransformDirection(hanging)) * bone.rotation;
        }
    }
}
