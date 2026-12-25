using MedievalCombat.Characters;
using MedievalCombat.Climbing;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>On a ladder his weapon hangs on his back; and a deep fall hurts, from wherever it is.</summary>
    public sealed partial class MeleeCombatant
    {
        /// <summary>A fall from lower than this does no harm (m).</summary>
        public const float SafeFall = 3f;
        /// <summary>From there on every metre costs this much, on top of the first bruise.</summary>
        private const float FallBruise = 6f, FallPerMetre = 14f;
        /// <summary>Until the weapon is off his back and in his hands again (s).</summary>
        public const float UnslingSeconds = 0.4f;

        /// <summary>The ladder he is on, or null. He cannot attack or block there, only hold his shield over his head.</summary>
        public Ladder OnLadder { get; private set; }

        internal void TakeToLadder(Ladder ladder)
        {
            CancelDraw();
            if (CurrentPhase != Phase.Idle && !IsDead)
            {
                EnterPhase(Phase.Idle);
            }

            _shieldHold = ShieldHold.AtHisSide; // that hand goes to the ladder first
            OnLadder = ladder;
        }

        internal void LeaveLadder()
        {
            OnLadder = null;
            _shieldHold = ShieldHold.AtHisSide;
            TakeWeaponInHandAgain();
        }

        private void TakeWeaponInHandAgain()
        {
            if (!IsDead && CurrentPhase == Phase.Idle)
            {
                EnterPhase(Phase.ChangingWeapon);
                _phaseDuration = UnslingSeconds;
            }
        }

        /// <summary>
        /// Slung on his back: the middle of the weapon at <paramref name="place"/>, along
        /// <paramref name="along"/>, flat against him, and the shield over it.
        /// </summary>
        /// <param name="slung">0: in his hands; 1: on his back.</param>
        internal void Sling(Vector3 place, Vector3 along, Vector3 behind, float slung)
        {
            if (WeaponPoseSuspended || weaponRig == null || weapon == null)
            {
                return;
            }

            if (!weapon.IsBareHanded)
            {
                Quaternion flat = Quaternion.LookRotation(along, Vector3.Cross(behind, along));
                Vector3 grip = place + behind * 0.04f - along * ((_weaponButt + _weaponTip) * 0.5f);
                weaponRig.SetPositionAndRotation(Vector3.Lerp(weaponRig.position, grip, slung), Quaternion.Slerp(weaponRig.rotation, flat, slung));
            }

            if (ShieldActive && shieldRig != null)
            {
                Quaternion face = Quaternion.LookRotation(behind, Vector3.up);
                shieldRig.SetPositionAndRotation(Vector3.Lerp(shieldRig.position, place + behind * 0.12f, slung), Quaternion.Slerp(shieldRig.rotation, face, slung));
            }
        }

        /// <summary>The shield carried this much of the way from where it is now to there (world).</summary>
        internal void CarryShieldAt(Pose there, float much)
        {
            if (!WeaponPoseSuspended && shieldRig != null)
            {
                shieldRig.SetPositionAndRotation(Vector3.Lerp(shieldRig.position, there.position, much), Quaternion.Slerp(shieldRig.rotation, there.rotation, much));
            }
        }

        private void HearLandings(bool hear)
        {
            if (TryGetComponent(out FirstPersonMotor motor))
            {
                motor.Landed -= OnLanded;
                if (hear)
                {
                    motor.Landed += OnLanded;
                }
            }
        }

        private void OnLanded(float drop)
        {
            if (drop <= SafeFall || _health == null || _health.IsDead)
            {
                return;
            }

            float hurt = FallBruise + (drop - SafeFall) * FallPerMetre;
            _health.ApplyHit(new HitInfo(BodyZone.Torso, hurt, false, transform.position + Vector3.up, Vector3.down, 4f, null, null, AttackKind.Fall));
        }
    }
}
