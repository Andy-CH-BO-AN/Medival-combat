using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// A weapon or shield let go by a dying hand: carries its rig down to the ground as a body of
    /// its own. It stays a child of the fighter, whose <see cref="Mannequin"/> takes it back when it
    /// stands up again. Blades and arrows pass it by (see <see cref="MeleeCombatant.IsEnvironment"/>).
    /// </summary>
    public sealed class DroppedGear : MonoBehaviour
    {
        private const float MinThickness = 0.02f; // metres: thinner boxes do not rest steadily

        /// <summary>Lets go of <paramref name="rig"/> where it is, moving at the given speeds.</summary>
        /// <param name="holder">The fighter: the gear stays under it.</param>
        /// <param name="slimness">Share of its thickness that is solid: too thick a box stays standing on its edge.</param>
        /// <param name="ignored">Bones that held it, and may be inside it as it falls.</param>
        public static DroppedGear Drop(Transform rig, Transform holder, float mass, float slimness, Vector3 velocity,
            Vector3 spin, params Rigidbody[] ignored)
        {
            var go = new GameObject("Dropped " + rig.name);
            go.transform.SetParent(holder, false);
            go.transform.SetPositionAndRotation(rig.position, rig.rotation);
            Bounds box = Measure(rig);
            rig.SetParent(go.transform, true);

            var collider = go.AddComponent<BoxCollider>();
            collider.center = box.center;
            Vector3 size = box.size;
            int thinnest = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            size[thinnest] *= slimness;
            collider.size = Vector3.Max(size, Vector3.one * MinThickness);
            foreach (Rigidbody bone in ignored)
            {
                foreach (Collider c in bone.GetComponents<Collider>())
                {
                    Physics.IgnoreCollision(collider, c, true);
                }
            }

            // Something to step over, not to trip on: nobody who walks meets what is on this layer, whoever he is
            // and whenever he comes. In a battle a list of who passes by what would grow with every man who falls.
            go.layer = LayerMask.NameToLayer(Mannequin.LimbsLayerName);
            foreach (Mount mount in Mount.All)
            {
                if (mount.TryGetComponent(out CharacterController walker))
                {
                    Physics.IgnoreCollision(collider, walker, true);
                }
            }

            var body = go.AddComponent<Rigidbody>();
            body.mass = mass;
            body.angularDamping = 0.8f;
            body.maxDepenetrationVelocity = 1.5f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.linearVelocity = velocity;
            body.angularVelocity = spin;
            return go.AddComponent<DroppedGear>();
        }

        /// <summary>The box round everything shown under the rig, in the rig's own space.</summary>
        private static Bounds Measure(Transform rig)
        {
            var box = new Bounds();
            bool any = false;
            foreach (MeshFilter filter in rig.GetComponentsInChildren<MeshFilter>())
            {
                // An arrow stuck in a shield, or on the string, does not hold it off the ground.
                if (filter.sharedMesh == null || filter.GetComponentInParent<Arrow>() != null || IsNocked(filter.transform))
                {
                    continue;
                }

                Bounds b = filter.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var local = new Vector3(
                        (corner & 1) == 0 ? b.min.x : b.max.x,
                        (corner & 2) == 0 ? b.min.y : b.max.y,
                        (corner & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 point = rig.InverseTransformPoint(filter.transform.TransformPoint(local));
                    if (any)
                    {
                        box.Encapsulate(point);
                    }
                    else
                    {
                        box = new Bounds(point, Vector3.zero);
                        any = true;
                    }
                }
            }

            return box;
        }

        private static bool IsNocked(Transform part)
        {
            Bow bow = part.GetComponentInParent<Bow>();
            return bow != null && bow.NockedArrow != null && part.IsChildOf(bow.NockedArrow);
        }
    }
}
