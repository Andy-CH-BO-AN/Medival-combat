using UnityEngine;

namespace MedievalCombat.Climbing
{
    /// <summary>A wall that ladders are set against: how long they have to be there, and how one is made.</summary>
    public interface IScaledWall
    {
        /// <summary>Its ladders as they lean on it, the wall's outer face at z = 0.</summary>
        Ladder.Plan LadderPlan { get; }

        /// <summary>One to be carried, with a kinematic body: drawn in <paramref name="body"/> along +Y from its foot at the origin, as it stands once it leans there.</summary>
        Transform MakeLadder(out Transform body);

        /// <summary>Makes one that stands against the wall now something to climb and to bump into.</summary>
        Ladder RaiseLadder(Vector3 at, Quaternion facing);
    }
}
