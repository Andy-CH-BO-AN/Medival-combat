using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Where a visible body holds its shield (view space, the shield's +Z out of its face): in front
    /// of the torso, covering it, rather than the first-person poses at the edge of the view.
    /// </summary>
    public sealed class ShieldStance
    {
        public Pose Rest;
        public Pose Raised;
        public Pose BashWindup;
        /// <summary>How far a bash drives the shield out from the raised pose (m): as far as the arm reaches.</summary>
        public float BashTravel;

        public ShieldStance(Pose rest, Pose raised, Pose bashWindup, float bashTravel)
        {
            Rest = rest;
            Raised = raised;
            BashWindup = bashWindup;
            BashTravel = bashTravel;
        }
    }
}
