using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Places visual-only copies of real weapon, shield and arrow prefabs in a generated arena:
    /// only meshes and materials, with no combat scripts, colliders or trails, safe in both Edit
    /// and Play mode and marked <see cref="HideFlags.DontSave"/> so scenes stay light.
    /// </summary>
    public static class PropDisplay
    {
        private static readonly Dictionary<GameObject, Bounds> BoundsCache = new Dictionary<GameObject, Bounds>();

        /// <summary>Bounding box of all visual meshes on <paramref name="prefab"/> in its root space.</summary>
        public static Bounds BoundsOf(GameObject prefab)
        {
            if (prefab == null)
            {
                return new Bounds(Vector3.zero, Vector3.one * 0.5f);
            }

            if (BoundsCache.TryGetValue(prefab, out Bounds cached))
            {
                return cached;
            }

            Transform root = prefab.transform;
            var bounds = new Bounds();
            bool any = false;
            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || !filter.gameObject.activeSelf)
                {
                    continue;
                }

                Bounds mesh = filter.sharedMesh.bounds;
                Matrix4x4 toRoot = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var side = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                    Vector3 at = toRoot.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, side));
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

            if (!any)
            {
                bounds = new Bounds(Vector3.zero, Vector3.one * 0.5f);
            }

            BoundsCache[prefab] = bounds;
            return bounds;
        }

        /// <summary>
        /// Spawns a visual-only copy of <paramref name="prefab"/> under <paramref name="parent"/> at
        /// local <paramref name="position"/>, <paramref name="rotation"/> and uniform <paramref name="scale"/>.
        /// When <paramref name="cullHeight"/> is positive, adds an <see cref="LODGroup"/> that culls
        /// the prop once it shrinks below that fraction of the screen height.
        /// </summary>
        public static GameObject Place(GameObject prefab, Transform parent, Vector3 position, Quaternion rotation,
            float scale = 1f, float cullHeight = 0f)
        {
            if (prefab == null || parent == null)
            {
                return null;
            }

            var go = new GameObject(prefab.name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            go.transform.localScale = Vector3.one * scale;

            Transform root = prefab.transform;
            var renderers = cullHeight > 0f ? new List<Renderer>() : null;
            foreach (MeshFilter source in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (source.sharedMesh == null || !source.gameObject.activeSelf)
                {
                    continue;
                }

                MeshRenderer sourceRenderer = source.GetComponent<MeshRenderer>();
                if (sourceRenderer == null)
                {
                    continue;
                }

                GameObject target;
                if (source.transform == root)
                {
                    target = go;
                }
                else
                {
                    target = new GameObject(source.name) { hideFlags = HideFlags.DontSave };
                    target.transform.SetParent(go.transform, false);
                    Matrix4x4 rel = root.worldToLocalMatrix * source.transform.localToWorldMatrix;
                    target.transform.localPosition = rel.GetPosition();
                    target.transform.localRotation = rel.rotation;
                    target.transform.localScale = rel.lossyScale;
                }

                target.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                MeshRenderer renderer = target.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = sourceRenderer.sharedMaterials;
                renderers?.Add(renderer);
            }

            if (renderers != null && renderers.Count > 0)
            {
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(cullHeight, renderers.ToArray()) });
                lod.RecalculateBounds();
            }

            return go;
        }

        /// <summary>
        /// Rotation that aligns a weapon prefab's long axis (+Z) with <paramref name="along"/> and its
        /// thin blade normal with <paramref name="flat"/>, so its broad face looks towards <paramref name="flat"/>.
        /// </summary>
        public static Quaternion WeaponRotation(GameObject prefab, Vector3 along, Vector3 flat)
        {
            along.Normalize();
            Vector3 side = Vector3.Cross(along, flat);
            if (side.sqrMagnitude < 1e-5f)
            {
                side = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right);
            }

            side.Normalize();
            Vector3 normal = Vector3.Cross(side, along).normalized;
            Bounds box = BoundsOf(prefab);
            bool broadOnY = box.size.y >= box.size.x;
            return Quaternion.LookRotation(along, broadOnY ? side : normal);
        }

        /// <summary>
        /// Places a real shield prefab in <paramref name="space"/> at <paramref name="at"/> facing
        /// local +Z (or <paramref name="facing"/>), scaled to match height <paramref name="height"/>
        /// with its back sitting flush on <paramref name="at"/>.
        /// </summary>
        public static GameObject PlaceShield(GameObject prefab, Transform parent, Matrix4x4 space,
            Vector3 at, Quaternion facing, float height, float clearance = 0.015f, float cullHeight = 0f)
        {
            if (prefab == null)
            {
                return null;
            }

            Bounds box = BoundsOf(prefab);
            float scale = height / Mathf.Max(0.1f, box.size.y);
            Vector3 localOffset = new Vector3(-box.center.x, -box.center.y, -box.min.z) * scale + Vector3.forward * clearance;
            Vector3 worldPos = space.MultiplyPoint3x4(at + facing * localOffset);
            Quaternion worldRot = space.rotation * facing;
            return Place(prefab, parent, worldPos, worldRot, scale * space.lossyScale.x, cullHeight);
        }

        /// <summary>
        /// Places a real weapon prefab in <paramref name="space"/> so its butt sits at <paramref name="butt"/>
        /// and its long axis runs along <paramref name="along"/> with its broad face towards <paramref name="flat"/>.
        /// </summary>
        public static GameObject PlaceWeaponFromButt(GameObject prefab, Transform parent, Matrix4x4 space,
            Vector3 butt, Vector3 along, Vector3 flat, float scale = 1f, float cullHeight = 0f)
        {
            if (prefab == null)
            {
                return null;
            }

            Bounds box = BoundsOf(prefab);
            Quaternion localRot = WeaponRotation(prefab, along, flat);
            Vector3 buttInPrefab = new Vector3(box.center.x, box.center.y, box.min.z) * scale;
            Vector3 localPos = butt - localRot * buttInPrefab;
            return Place(prefab, parent, space.MultiplyPoint3x4(localPos), space.rotation * localRot,
                scale * space.lossyScale.x, cullHeight);
        }

        /// <summary>
        /// Places a real weapon prefab in <paramref name="space"/> with its centre at <paramref name="center"/>,
        /// long axis along <paramref name="along"/> and broad face towards <paramref name="flat"/>, lifted by
        /// half its thickness along <paramref name="flat"/> when <paramref name="restOnSurface"/> is true.
        /// </summary>
        public static GameObject PlaceWeaponCentered(GameObject prefab, Transform parent, Matrix4x4 space,
            Vector3 center, Vector3 along, Vector3 flat, bool restOnSurface = false, float scale = 1f, float cullHeight = 0f)
        {
            if (prefab == null)
            {
                return null;
            }

            Bounds box = BoundsOf(prefab);
            Quaternion localRot = WeaponRotation(prefab, along, flat);
            float halfThick = Mathf.Min(box.size.x, box.size.y) * 0.5f * scale;
            Vector3 target = restOnSurface ? center + flat.normalized * halfThick : center;
            Vector3 localPos = target - localRot * (box.center * scale);
            return Place(prefab, parent, space.MultiplyPoint3x4(localPos), space.rotation * localRot,
                scale * space.lossyScale.x, cullHeight);
        }
    }
}
