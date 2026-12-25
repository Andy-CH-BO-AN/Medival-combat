using System;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// What is held at each <see cref="Chore"/>. A tool's grip is at its origin and its far end along +Y;
    /// a basket stands on its origin.
    /// </summary>
    public sealed class ToolSet : ScriptableObject
    {
        [Serializable]
        public struct Tool
        {
            public Chore chore;
            public GameObject prefab;
        }

        [SerializeField] private Tool[] tools = Array.Empty<Tool>();

        public void Configure(Tool[] held) => tools = held;

        /// <summary>Null: bare hands.</summary>
        public GameObject For(Chore chore)
        {
            foreach (Tool tool in tools)
            {
                if (tool.chore == chore)
                {
                    return tool.prefab;
                }
            }

            return null;
        }
    }
}
