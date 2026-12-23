namespace MedievalCombat.Combat
{
    /// <summary>
    /// How a fighter attacks. A swing sweeps the blade through an arc in one of eight directions;
    /// a thrust drives the point straight out along the line of sight; a bash drives the shield
    /// forward and a kick drives a foot forward, both to break a guard. A shot is an arrow.
    /// The last two are not a fighter's own: being run down, and hitting the ground.
    /// </summary>
    public enum AttackKind
    {
        Swing,
        Thrust,
        Bash,
        Kick,
        Shot,
        /// <summary>A lance held level under the arm, the mount's speed behind it.</summary>
        Lance,
        /// <summary>Run down by a mount.</summary>
        Trample,
        /// <summary>Thrown from the saddle onto the ground.</summary>
        Fall,
    }
}
