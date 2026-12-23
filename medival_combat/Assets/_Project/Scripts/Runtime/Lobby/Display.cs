using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>Copies of the models fighters use, only to be looked at: nothing on them collides or runs.</summary>
    public static class Display
    {
        /// <summary>A copy of the model under <paramref name="parent"/>, at its origin.</summary>
        public static GameObject Copy(GameObject model, Transform parent)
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
            Object.Destroy(holder);
            return copy;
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
