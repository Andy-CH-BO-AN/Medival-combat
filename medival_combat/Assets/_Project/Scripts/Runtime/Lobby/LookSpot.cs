using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// A named thing on the training ground: the 0 m milestone, a distance post. Looking at it
    /// shows <see cref="Title"/>; it does nothing when used.
    /// </summary>
    public sealed class LookSpot : Spot
    {
        [SerializeField] private string title = "";
        [SerializeField] private float size = 0.6f;
        [SerializeField] private float reach = 14f;
        [SerializeField] private float nameHeight = 0.9f;

        public override string Title => title;
        public override float Size => size;
        public override float Reach => reach;
        public override float NameHeight => nameHeight;
        public override Vector3 Point => transform.position + Vector3.up * (nameHeight * 0.45f);

        public void Configure(string name, float spotSize, float spotReach, float height)
        {
            title = name;
            size = spotSize;
            reach = spotReach;
            nameHeight = height;
        }
    }
}
