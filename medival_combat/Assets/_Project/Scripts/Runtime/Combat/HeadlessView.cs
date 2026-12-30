using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Keeps a soldier's head out of his own eyes, which sit inside it, and out of nobody else's. What is
    /// drawn is split in two: the body without its head, and the head alone. The head is always there,
    /// except while a camera draws that looks out of his eyes; so whatever other camera looks at him, now
    /// or in a scene still to be made, sees a whole man without having to ask for it. That goes for
    /// another player's eyes too: every body only knows its own.
    /// Knocked down or dead, his own eyes are not shown the rest of him either: a limp body folds up
    /// round them, and they would look into his collar or the inside of an arm across his face.
    /// A second copy of the whole body only casts its shadow, the same for every camera.
    /// Soldiers are drawn from the front only, and from up there one looks into the open neck and
    /// sleeves: the body gets an inside of its own.
    /// </summary>
    public sealed class HeadlessView : MonoBehaviour
    {
        /// <summary>
        /// A camera this near to his eyes (m) looks out of them. A blow shakes it a little way off (no further
        /// than <see cref="Feedback.EyeShake.Most"/>), and a picture taken before it has moved up is a frame behind him.
        /// </summary>
        public const float AtHisEyes = 0.3f;

        /// <summary>A corner that hangs on the head by at least this much is part of it.</summary>
        private const float HeadShare = 0.35f;

        private static readonly int s_cull = Shader.PropertyToID("_Cull");
        private static readonly Dictionary<Mesh, (Mesh body, Mesh head)> s_split = new Dictionary<Mesh, (Mesh, Mesh)>();
        private static readonly Dictionary<Material, Material> s_shadow = new Dictionary<Material, Material>();

        /// <summary>He has gone over once his eyes are tipped this far (their upward axis's height, about 25 degrees).</summary>
        private const float GoneOver = 0.9f;

        private readonly List<Renderer> _heads = new List<Renderer>();
        private readonly List<Renderer> _bodies = new List<Renderer>();
        private Transform _eyes;
        private Mannequin _doll;

        /// <summary>Splits the soldier <paramref name="animator"/> moves, whose wearer looks out of <paramref name="eyes"/>.</summary>
        public static HeadlessView Apply(Animator animator, Transform eyes)
        {
            Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            Transform top = neck != null ? neck : animator.GetBoneTransform(HumanBodyBones.Head);
            if (top == null)
            {
                return null;
            }

            var view = animator.gameObject.AddComponent<HeadlessView>();
            view._eyes = eyes;
            view._doll = animator.GetComponentInParent<Mannequin>();
            foreach (SkinnedMeshRenderer body in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!body.sharedMesh.isReadable)
                {
                    Debug.LogWarning($"{body.sharedMesh.name} is not readable: its head cannot be hidden from its own eyes.", body);
                    continue;
                }

                body.updateWhenOffscreen = true; // the eyes are inside its bounds, wherever they look
                SkinnedMeshRenderer shadow = Instantiate(body, body.transform.parent, false);
                shadow.name = body.name + "_Shadow";
                shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                shadow.sharedMaterial = TwoSided(body.sharedMaterial); // "shadows only" has no two-sided mode of its own

                body.shadowCastingMode = ShadowCastingMode.Off;
                SkinnedMeshRenderer head = Instantiate(body, body.transform.parent, false);
                head.name = body.name + "_Head";
                (body.sharedMesh, head.sharedMesh) = Split(body.sharedMesh, body.bones, top);
                view._heads.Add(head);
                view._bodies.Add(body);
            }

            return view;
        }

        /// <summary>Whether this camera looks out of his own eyes, and so is not shown his head.</summary>
        public bool IsHisOwn(Camera camera) =>
            _eyes != null && (camera.transform.position - _eyes.position).sqrMagnitude < AtHisEyes * AtHisEyes;

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnCameraBegins;
            RenderPipelineManager.endCameraRendering += OnCameraEnds;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnCameraBegins;
            RenderPipelineManager.endCameraRendering -= OnCameraEnds;
            Show(ownEyes: false);
        }

        private void OnCameraBegins(ScriptableRenderContext context, Camera camera) => Show(IsHisOwn(camera));

        private void OnCameraEnds(ScriptableRenderContext context, Camera camera) => Show(ownEyes: false);

        private void Show(bool ownEyes)
        {
            Draw(_heads, !ownEyes);
            Draw(_bodies, !ownEyes || !LiesDown);
        }

        private bool LiesDown => _doll != null && (_doll.IsLimp || _doll.IsGettingUp) && _eyes.up.y < GoneOver;

        private static void Draw(List<Renderer> parts, bool drawn)
        {
            foreach (Renderer part in parts)
            {
                if (part != null)
                {
                    part.forceRenderingOff = !drawn;
                }
            }
        }

        private static Material TwoSided(Material material)
        {
            if (!s_shadow.TryGetValue(material, out Material made) || made == null)
            {
                made = new Material(material) { name = material.name + "_Shadow" };
                made.SetFloat(s_cull, (float)CullMode.Off);
                s_shadow[material] = made;
            }

            return made;
        }

        /// <summary>
        /// The mesh without the triangles that hang on <paramref name="head"/> or anything below it, and
        /// those triangles alone.
        /// </summary>
        private static (Mesh body, Mesh head) Split(Mesh mesh, Transform[] bones, Transform head)
        {
            if (s_split.TryGetValue(mesh, out (Mesh body, Mesh head) made) && made.body != null && made.head != null)
            {
                return made;
            }

            var onHead = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                onHead[i] = bones[i] != null && bones[i].IsChildOf(head);
            }

            BoneWeight[] weights = mesh.boneWeights;
            var hidden = new bool[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                float share = (onHead[w.boneIndex0] ? w.weight0 : 0f) + (onHead[w.boneIndex1] ? w.weight1 : 0f)
                    + (onHead[w.boneIndex2] ? w.weight2 : 0f) + (onHead[w.boneIndex3] ? w.weight3 : 0f);
                hidden[i] = share >= HeadShare;
            }

            made = (Instantiate(mesh), Instantiate(mesh));
            made.body.name = mesh.name + "_Headless";
            made.head.name = mesh.name + "_Head";
            made.body.lodCount = made.head.lodCount = 1; // the simpler ones are not split
            int corners = AddInsideCorners(made.body);
            var kept = new List<int>();
            var cut = new List<int>();
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int[] triangles = mesh.GetTriangles(sub);
                kept.Clear();
                cut.Clear();
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    List<int> part = hidden[triangles[t]] || hidden[triangles[t + 1]] || hidden[triangles[t + 2]] ? cut : kept;
                    part.Add(triangles[t]);
                    part.Add(triangles[t + 1]);
                    part.Add(triangles[t + 2]);
                }

                for (int t = 0, outside = kept.Count; t < outside; t += 3)
                {
                    kept.Add(corners + kept[t]);
                    kept.Add(corners + kept[t + 2]);
                    kept.Add(corners + kept[t + 1]);
                }

                made.body.SetTriangles(kept, sub, false);
                made.head.SetTriangles(cut, sub, false);
            }

            s_split[mesh] = made;
            return made;
        }

        /// <summary>Adds a second set of corners that face the other way. Returns where it starts.</summary>
        private static int AddInsideCorners(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            Vector2[] uv = mesh.uv;
            BoneWeight[] weights = mesh.boneWeights;
            if (vertices.Length * 2 > ushort.MaxValue)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.vertices = Twice(vertices);
            mesh.normals = Twice(normals, n => -n);
            mesh.tangents = Twice(tangents, t => new Vector4(t.x, t.y, t.z, -t.w));
            mesh.uv = Twice(uv);
            mesh.boneWeights = Twice(weights);
            return vertices.Length;
        }

        private static T[] Twice<T>(T[] list, System.Func<T, T> second = null)
        {
            var both = new T[list.Length * 2];
            list.CopyTo(both, 0);
            for (int i = 0; i < list.Length; i++)
            {
                both[list.Length + i] = second != null ? second(list[i]) : list[i];
            }

            return both;
        }
    }
}
