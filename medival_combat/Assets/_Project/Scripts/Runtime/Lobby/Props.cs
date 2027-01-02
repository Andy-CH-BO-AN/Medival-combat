using System;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>The materials of what stands in the arena before a fight.</summary>
    [Serializable]
    public struct PropMaterials
    {
        public Material Wood;
        public Material Bronze;
        public Material Iron;
        public Material Stone;
        public Material Cloth;
        /// <summary>Black: a man nobody knows.</summary>
        public Material Shadow;
        /// <summary>Additive, for flames.</summary>
        public Material Fire;
        /// <summary>Plain white: it takes the tint of the mesh as it is. The ones above have a colour of their own. Only the sellsword's things have it.</summary>
        public Material Painted;
        /// <summary>Boards with a grain, which take the tint of the mesh as well. Only the sellsword's things have it.</summary>
        public Material Planks;
    }

    /// <summary>Builds simple things from boxes and cylinders as the scene loads, like the arena itself.</summary>
    public static class Props
    {
        /// <summary>One mesh of one material under <paramref name="parent"/>.</summary>
        public static GameObject Piece(Transform parent, string name, MeshBuilder mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh("Lobby_" + name);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>Something to bump into and strike.</summary>
        public static BoxCollider Solid(GameObject go, Vector3 center, Vector3 size, SurfaceKind surface)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            if (!go.TryGetComponent(out Surface tag))
            {
                tag = go.AddComponent<Surface>();
            }

            tag.Kind = surface;
            return box;
        }
    }
}
