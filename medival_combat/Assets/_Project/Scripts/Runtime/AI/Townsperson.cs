using System;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// On the prefab of a civilian: the ways his clothes, hair and skin can be dyed, and the tools of his work.
    /// The dyes are finished materials, so that a crowd adds none while the game runs.
    /// </summary>
    public sealed class Townsperson : MonoBehaviour
    {
        [Tooltip("The same clothes in other colours; the first is on the prefab.")]
        [SerializeField] private Material[] outfits = Array.Empty<Material>();
        [SerializeField] private ToolSet tools;

        public ToolSet Tools => tools;

        public void Configure(Material[] dyed, ToolSet held)
        {
            outfits = dyed;
            tools = held;
        }

        /// <summary>Gives whoever wears such a body on <paramref name="go"/> one of its outfits; for the same number always the same.</summary>
        public static void Dress(GameObject go, int number)
        {
            Townsperson one = Of(go);
            if (one == null || one.outfits.Length == 0)
            {
                return;
            }

            Material outfit = one.outfits[(number & int.MaxValue) % one.outfits.Length];
            foreach (SkinnedMeshRenderer skin in one.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.sharedMaterial = outfit;
            }
        }

        /// <summary>Null where he is none.</summary>
        public static Townsperson Of(GameObject go) => go.GetComponentInChildren<Townsperson>(true);
    }
}
