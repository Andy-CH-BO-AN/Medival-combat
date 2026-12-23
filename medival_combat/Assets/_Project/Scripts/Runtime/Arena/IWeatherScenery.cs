using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>What the weather needs to know of the generated place it falls on.</summary>
    public interface IWeatherScenery
    {
        Transform Generated { get; }
        ReflectionProbe ReflectionProbe { get; }
        /// <summary>Fires that burn brighter in the dark.</summary>
        IReadOnlyList<Light> BrazierLights { get; }
        /// <summary>Names of the generated parts whose material the rain wets and frost whitens.</summary>
        IReadOnlyList<string> GroundParts { get; }
        /// <summary>How much brighter than usual the shade is here.</summary>
        float AmbientScale { get; }
        /// <summary>The ground under a point.</summary>
        float GroundHeight(Vector3 position);
        /// <summary>Under a roof, where no rain or snow falls.</summary>
        bool Sheltered(Vector3 position);
    }
}
