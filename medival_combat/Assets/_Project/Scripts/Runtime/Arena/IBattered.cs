namespace MedievalCombat.Arena
{
    /// <summary>Something that bars a way in and gives after so many blows of a ram (<see cref="Sieges.Ram"/>).</summary>
    public interface IBattered
    {
        /// <summary>Nothing bars the way any more.</summary>
        bool IsOpen { get; }
        /// <summary>How far out from the wall's outer face stands what a ram meets now (m); less than 0: further in than the face.</summary>
        float FaceOut { get; }
        /// <summary>A blow; 1 with all hands on the ram.</summary>
        void Strike(float force);
    }
}
