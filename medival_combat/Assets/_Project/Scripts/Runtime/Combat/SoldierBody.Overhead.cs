using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The shield over the head, on a raised left arm: its face to the sky and leaning a little towards what is
    /// before him, its lower end forward.
    /// </summary>
    public sealed partial class SoldierBody
    {
        /// <summary>The grip is this far above the eyes and to their left (m), over a helmet; the face leans forward this much (degrees).</summary>
        private const float OverheadRise = 0.24f, OverheadAside = 0.05f, OverheadLean = 20f;
        /// <summary>It sticks out no further than this before him (m): there the ladder is, or the next man.</summary>
        private const float OverheadAhead = 0.5f;
        /// <summary>A shield whose mesh cannot be read is taken to reach this far down from its grip (m).</summary>
        private const float ShieldFoot = 0.45f;
        /// <summary>Up over his head or down again takes this long (s).</summary>
        private const float OverheadSeconds = 0.35f;

        private bool _heldOverhead;
        private float _overhead;

        /// <summary>Notices that he raises it or lets it down, and starts the arms on their way.</summary>
        private void FollowOverhead()
        {
            bool held = _climbs && _combatant.ShieldOverhead && _left != null;
            _overhead = Mathf.MoveTowards(_overhead, held ? 1f : 0f, Time.deltaTime / OverheadSeconds);
            if (held == _heldOverhead)
            {
                return;
            }

            _heldOverhead = held;
            _left?.ResetGrip();
            if (!_climbs || _left == null)
            {
                return; // he has let go of the ladder, which has started them already
            }

            _handsChanged = Time.time;
            _armsShown.CopyTo(_armsWere, 0);
            if (!held)
            {
                Vector3 from = _left.GripWorld;
                _limbs[0] = new Limb { Rung = RungFor(0), From = from, Now = from, Left = Time.time };
            }
        }

        /// <summary>Where the shield is (world) when he holds it over his head, facing <paramref name="ahead"/>.</summary>
        private Pose OverheadPose(Vector3 ahead)
        {
            Vector3 right = Vector3.Cross(Vector3.up, ahead).normalized;
            Quaternion leans = Quaternion.AngleAxis(OverheadLean, right);
            Quaternion held = Quaternion.LookRotation(leans * Vector3.up, leans * -ahead);
            ShieldBack back = BackOf(_combatant.Shield);
            float foot = (back != null ? -back.Bottom : ShieldFoot) * Mathf.Cos(OverheadLean * Mathf.Deg2Rad);
            Vector3 grip = _combatant.ViewAnchor.position + Vector3.up * OverheadRise - right * OverheadAside
                + ahead * Mathf.Min(0f, OverheadAhead - foot);
            // No higher than the arm goes: a short man has it nearer to his helmet.
            Vector3 arm = grip - _left.Shoulder;
            return new Pose(_left.Shoulder + Vector3.ClampMagnitude(arm, _left.Length), held);
        }

        /// <summary>The left hand on the shield's handle over his head. <paramref name="facing"/>: the way his body faces.</summary>
        private void HoldOverhead(Transform facing)
        {
            Pose shield = OverheadPose(facing.forward);
            Vector3 handle = shield.rotation * Vector3.right;
            _left.Clip = default;
            _left.AllowRegrip = false;
            _left.MaxGripRoll = 0f;
            _left.ElbowPull = 2f;
            _left.HomePull = 3f;
            Vector3 wrist = _left.WristFor(shield.position, handle, Vector3.zero, facing);
            if (firstPerson)
            {
                _left.KeepShoulder(wrist, maxShoulderSlide);
            }
            else
            {
                _left.Protract(wrist, maxShoulderReach);
            }

            _left.Reach(shield.position, handle, Vector3.zero, facing, new Vector3(-1f, -0.35f, 0.25f));
            _left.Wrap(handle, handleRadius, gripCurl);
        }
    }
}
