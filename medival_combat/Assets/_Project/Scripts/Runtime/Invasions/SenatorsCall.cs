using MedievalCombat.AI;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Invasions
{
    /// <summary>The senators in a refuge out in the city, to be spoken to: some of them come along to the arena.</summary>
    public sealed class SenatorsCall : Spot
    {
        private Senators _senators;
        private Refuge _refuge;

        internal static void Take(Senators senators, Refuge refuge, Transform parent)
        {
            var call = new GameObject("Senators in " + refuge.Name).AddComponent<SenatorsCall>();
            call.transform.SetParent(parent, false);
            call.transform.position = refuge.Place + Vector3.up * 1.4f;
            (call._senators, call._refuge) = (senators, refuge);
        }

        private bool IsThere => _refuge.Left > 0;

        /// <summary>The breast of whoever of them is nearest to the player's eyes.</summary>
        public override Vector3 Point
        {
            get
            {
                Camera view = Camera.main;
                Vector3 eye = view != null ? view.transform.position : transform.position, nearest = transform.position;
                float least = float.PositiveInfinity;
                foreach (DuelistBrain one in _refuge.There)
                {
                    float far = one != null ? (one.transform.position - eye).sqrMagnitude : float.PositiveInfinity;
                    if (far < least)
                    {
                        (least, nearest) = (far, one.transform.position + Vector3.up * 1.4f);
                    }
                }

                return nearest;
            }
        }

        public override float Size => 0.45f;
        /// <summary>When all have gone or died there is nobody to be looked at.</summary>
        public override float Reach => IsThere ? 5f : 0f;
        public override float NameHeight => 0.75f;
        public override bool NeedsSight => true;
        public override string Title => $"元老 {_refuge.Left} 位";
        public override string MineVerb => _senators.Led < Senators.AtOnce ? "跟我去競技場" : null;
        public override string Trait => _senators.Led < Senators.AtOnce ? null : "先把後面的人送到";

        public override void UseMine()
        {
            if (IsThere)
            {
                _senators.Lead(_refuge);
            }
        }
    }
}
