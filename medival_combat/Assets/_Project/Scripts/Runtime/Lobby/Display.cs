using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>Copies of the models fighters use, only to be looked at: nothing on them collides or runs.</summary>
    public static class Display
    {
        /// <summary>A copy of the model under <paramref name="parent"/>, at its origin.</summary>
        /// <param name="still">It never moves: of somebody who stands there it keeps the pose he has this moment.</param>
        public static GameObject Copy(GameObject model, Transform parent, bool still = false)
        {
            // Stripped before anything on it wakes: under an object that is switched off.
            var holder = new GameObject("Copying");
            holder.SetActive(false);
            GameObject copy = Object.Instantiate(model, holder.transform);
            copy.name = model.name;
            if (copy.TryGetComponent(out Bow bow) && bow.NockedArrow != null)
            {
                bow.NockedArrow.gameObject.SetActive(false);
            }

            foreach (MonoBehaviour script in copy.GetComponentsInChildren<MonoBehaviour>(true))
            {
                Object.DestroyImmediate(script); // first, since some of them need their collider
            }

            foreach (Animator animator in still ? copy.GetComponentsInChildren<Animator>(true) : System.Array.Empty<Animator>())
            {
                Object.DestroyImmediate(animator); // before it wakes, or it would begin with its first pose
            }

            foreach (Collider collider in copy.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }

            foreach (Rigidbody body in copy.GetComponentsInChildren<Rigidbody>(true))
            {
                Object.DestroyImmediate(body);
            }

            copy.transform.SetParent(parent, false);
            copy.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (Application.isPlaying)
            {
                Object.Destroy(holder);
            }
            else
            {
                Object.DestroyImmediate(holder);
            }

            return copy;
        }

        /// <summary>
        /// Gives a copy the levels of detail of the prefab it was taken from, whose group stands above
        /// the part that was copied. Without one, all its levels would be drawn at once.
        /// </summary>
        /// <param name="part">What was copied, in the prefab.</param>
        /// <param name="to">Gets the group: an object above the copy.</param>
        public static void CopyLevels(LODGroup from, Transform part, GameObject copy, GameObject to)
        {
            if (from == null)
            {
                return;
            }

            // The same tree, so the same renderers in the same order.
            Renderer[] theirs = part.GetComponentsInChildren<Renderer>(true), ours = copy.GetComponentsInChildren<Renderer>(true);
            LOD[] levels = from.GetLODs();
            for (int i = 0; i < levels.Length; i++)
            {
                var renderers = new List<Renderer>();
                foreach (Renderer renderer in levels[i].renderers)
                {
                    int at = System.Array.IndexOf(theirs, renderer);
                    if (at >= 0 && at < ours.Length)
                    {
                        renderers.Add(ours[at]);
                    }
                }

                levels[i].renderers = renderers.ToArray();
            }

            var group = to.AddComponent<LODGroup>();
            group.fadeMode = from.fadeMode;
            group.animateCrossFading = from.animateCrossFading;
            group.SetLODs(levels);
            group.RecalculateBounds();
        }

        /// <summary>The box round its meshes, in its own space. What is switched off does not count.</summary>
        public static Bounds BoundsOf(GameObject model)
        {
            Transform root = model.transform;
            var bounds = new Bounds();
            bool any = false;
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null)
                {
                    continue;
                }

                Bounds mesh = filter.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var side = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                    Vector3 at = root.InverseTransformPoint(filter.transform.TransformPoint(mesh.center + Vector3.Scale(mesh.extents, side)));
                    if (any)
                    {
                        bounds.Encapsulate(at);
                    }
                    else
                    {
                        bounds = new Bounds(at, Vector3.zero);
                        any = true;
                    }
                }
            }

            return bounds;
        }
    }
}
