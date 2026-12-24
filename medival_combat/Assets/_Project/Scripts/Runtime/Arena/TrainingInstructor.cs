using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// An instructor at the duel ring. Looking shows the name, 教官 and the rank. E or a swing
    /// sends him into the ring.
    /// </summary>
    public sealed class TrainingInstructor : Spot
    {
        [SerializeField] private int look;
        [SerializeField] private Vector3 home;
        [SerializeField] private float yaw;

        private SoldierRoster _soldiers;
        private TrainingDuel _duel;

        public int Look => look;
        public Vector3 Home => home;
        public float Yaw => yaw;
        public bool Waiting => _duel == null || _duel.Waiting(this);

        public void Configure(int rosterLook, Vector3 stand, float standYaw)
        {
            look = rosterLook;
            home = stand;
            yaw = standYaw;
        }

        public void Bind(SoldierRoster soldiers, TrainingDuel duel)
        {
            _soldiers = soldiers;
            _duel = duel;
        }

        public override Vector3 Point => transform.position + Vector3.up * 1.3f;
        public override float Size => 0.45f;
        public override float Reach => 22f;
        public override float NameHeight => 0.85f;
        public override bool StrikePicks => Waiting;
        public override string Title => _soldiers != null ? _soldiers.Name(look) : name;

        public override string Trait
        {
            get
            {
                if (_soldiers == null)
                {
                    return "教官";
                }

                return "教官・" + _soldiers.Stats(look).TierName;
            }
        }

        public override SoldierCard? Card => _soldiers != null ? new SoldierCard(_soldiers, look) : (SoldierCard?)null;
        public override string MineVerb => Waiting ? "下場" : null;

        public override void UseMine()
        {
            if (Waiting)
            {
                _duel?.Challenge(this);
            }
        }
    }
}
