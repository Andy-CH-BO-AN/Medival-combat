using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The training-ground racks: looking shows the name, E takes the weapon or shield, and
    /// taking another hangs the previous one back. The player is re-armed from the pick.
    /// The mount chosen before entry is still given by <see cref="MenuLoadout"/>.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public sealed class TrainingYard : MonoBehaviour
    {
        [SerializeField] private WeaponCatalog weapons;
        [SerializeField] private SoldierRoster soldiers;
        [SerializeField] private MountRoster mounts;

        private Picks _picks;
        private MeleeCombatant _player;

        public WeaponCatalog Weapons
        {
            get => weapons;
            set => weapons = value;
        }

        public SoldierRoster Soldiers
        {
            get => soldiers;
            set => soldiers = value;
        }

        public MountRoster Mounts
        {
            get => mounts;
            set => mounts = value;
        }

        private void Awake()
        {
            if (weapons == null || soldiers == null || mounts == null)
            {
                return;
            }

            _picks = new Picks(soldiers, weapons, mounts);
            foreach (TrainingSlotBind bind in FindObjectsByType<TrainingSlotBind>(FindObjectsInactive.Exclude))
            {
                if (bind.shield)
                {
                    ShieldSlot slot = bind.GetComponent<ShieldSlot>() ?? bind.gameObject.AddComponent<ShieldSlot>();
                    slot.Configure(_picks, bind.shieldNumber, bind.model, bind.point);
                }
                else
                {
                    WeaponSlot slot = bind.GetComponent<WeaponSlot>() ?? bind.gameObject.AddComponent<WeaponSlot>();
                    slot.Configure(_picks, bind.grips, bind.model, bind.point);
                }
            }
        }

        private void Start()
        {
            var input = FindAnyObjectByType<PlayerCombatInput>();
            _player = input != null ? input.GetComponent<MeleeCombatant>() : null;
            if (_picks != null)
            {
                _picks.MineChanged += Arm;
                Arm();
            }
        }

        private void OnDestroy()
        {
            if (_picks != null)
            {
                _picks.MineChanged -= Arm;
            }
        }

        private void Arm()
        {
            if (_player == null || weapons == null || _picks == null)
            {
                return;
            }

            weapons.Arm(_player, _picks.Mine.Weapon, _picks.Mine.Shield);
        }
    }
}
