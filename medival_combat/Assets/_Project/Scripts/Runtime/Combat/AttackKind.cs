namespace MedievalCombat.Combat
{
    /// <summary>
    /// How a fighter attacks. A swing sweeps the blade through an arc in one of eight directions;
    /// a thrust drives the point straight out along the line of sight; a bash drives the shield
    /// forward and a kick drives a foot forward, both to break a guard. A shot is an arrow.
    /// </summary>
    public enum AttackKind
    {
        Swing,
        Thrust,
        Bash,
        Kick,
        Shot,
    }
}
