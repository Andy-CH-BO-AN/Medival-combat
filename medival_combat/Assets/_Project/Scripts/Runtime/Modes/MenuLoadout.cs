using MedievalCombat.Arena;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Modes
{
    /// <summary>
    /// Outside the duel (the training ground, a walk through a town), dresses and arms the player as picked
    /// before he came, so it can all be tried on the dummies; on a job, with what he owns (<see cref="PlayerKit"/>).
    /// </summary>
    public sealed class MenuLoadout : MonoBehaviour
    {
        [SerializeField] private WeaponCatalog weapons;
        [SerializeField] private SoldierRoster soldiers;
        [Tooltip("Set where there is room to ride: the player starts on the mount picked, and gets a fresh one with every new life.")]
        [SerializeField] private MountRoster mounts;

        private MeleeCombatant _player;
        private Mount _mount;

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
            var player = FindAnyObjectByType<PlayerCombatInput>();
            if (soldiers != null)
            {
                soldiers.Dress(player, PlayerKit.Pick(soldiers, weapons, mounts).Look);
            }
        }

        private void Start()
        {
            var player = FindAnyObjectByType<PlayerCombatInput>();
            if (PlayerCareer.OnDuty && player != null)
            {
                if (Duty.TakePlace(out Vector3 at, out float yaw))
                {
                    player.GetComponent<FirstPersonMotor>().Teleport(at, yaw); // before he is given his mount
                }

                if (Duty.Job == null)
                {
                    gameObject.AddComponent<SellswordTown>();
                }
            }

            bool strolls = Duty.Job == null && !TryGetComponent(out TrainingYard _); // the dummies are for trying things out
            if (Duty.Job == null && player != null)
            {
                var fighter = player.GetComponent<MeleeCombatant>();
                gameObject.AddComponent<SparePractice>().Keep(() => fighter, () => strolls);
            }

            if (weapons != null && player != null)
            {
                PlayerKit.Arm(player.GetComponent<MeleeCombatant>(), weapons, PlayerKit.Pick(soldiers, weapons, mounts), strolls);
            }

            if (mounts != null && player != null && Duty.Job?.IsVenture != true) // else he gets it in the square, or none
            {
                _player = player.GetComponent<MeleeCombatant>();
                _mount = mounts.GiveMount(_player, PlayerKit.Pick(soldiers, weapons, mounts).Mount);
                if (player.TryGetComponent(out PlayerVitals vitals))
                {
                    vitals.Respawned += OnRespawned;
                }
            }
        }

        private void OnRespawned(PlayerVitals vitals)
        {
            if (_player.Ride != null)
            {
                return;
            }

            if (_mount != null)
            {
                Destroy(_mount.gameObject);
            }

            _mount = mounts.GiveMount(_player, PlayerKit.Pick(soldiers, weapons, mounts).Mount);
        }
    }
}
