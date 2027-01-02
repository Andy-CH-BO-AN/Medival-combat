namespace MedievalCombat.Combat
{
    /// <summary>
    /// What a man has eaten and drunk, as changes to what he does: all 1 for whoever has had nothing, and that is
    /// everybody but the player (see <see cref="Career.Nourishment"/>). Apart from <see cref="Practice"/>, which stays.
    /// </summary>
    public sealed class Fare
    {
        public static readonly Fare None = new Fare();

        /// <summary>How hard he hits, whatever with.</summary>
        public float Damage = 1f;
        /// <summary>How much his bow arm shakes.</summary>
        public float Shake = 1f;
    }
}
