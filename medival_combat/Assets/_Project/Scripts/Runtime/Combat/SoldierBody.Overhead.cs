using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The shield held up (<see cref="ShieldHold"/>). Over the head, on a raised left arm: its face to the sky and
    /// leaning a little towards what is before him, its lower end forward. High: upright before him, its rim at his brow.
    /// </summary>
    public sealed partial class SoldierBody
    {
        /// <summary>The grip is this far above the eyes and to their left (m), over a helmet; the face leans forward this much (degrees).</summary>
        private const float OverheadRise = 0.24f, OverheadAside = 0.05f, OverheadLean = 20f;
        /// <summary>The player's own leans less on foot: its tip would hang down before what he looks at.</summary>
        private const float OverheadLeanInView = 7f;
        /// <summary>It sticks out no further than this before him (m): there the ladder is, or the next man.</summary>
        private const float OverheadAhead = 0.5f;
        /// <summary>A shield whose mesh cannot be read is taken to reach this far down from its grip (m).</summary>
        private const float ShieldFoot = 0.45f;
        /// <summary>Up over his head or down again takes this long (s).</summary>
        private const float OverheadSeconds = 0.35f;
        /// <summary>His arm goes no straighter up than this much of its length.</summary>
        private const float OverheadStretch = 0.94f;
        /// <summary>From the middle of a closed fist to its knuckles (m).</summary>
        private const float Fist = 0.05f;
        /// <summary>On its way there it swings out this far, round his face (m).</summary>
        private const float OverheadRound = 0.16f;
        /// <summary>The rim of a shield held high is this far above his eyes (m).</summary>
        private const float Brow = 0.03f;
        /// <summary>To that and down again takes this long (s).</summary>
        private const float HighSeconds = 0.25f;
        private static readonly Vector3 OverheadElbow = new Vector3(-1f, -0.35f, 0.25f);

        private bool _heldOverhead;
        private float _overhead, _high;

        /// <summary>Notices that he raises it or lets it down, and starts the arms on their way.</summary>
        private void FollowOverhead()
        {
            ShieldHold hold = _combatant != null && _left != null ? _combatant.ShieldHold : ShieldHold.AtHisSide;
            bool held = hold == ShieldHold.Overhead;
            _high = Mathf.MoveTowards(_high, hold == ShieldHold.High ? 1f : 0f, _elapsed / HighSeconds);
            _overhead = Mathf.MoveTowards(_overhead, held ? 1f : 0f, _elapsed / OverheadSeconds);
            if (held == _heldOverhead)
            {
                return;
            }

            _heldOverhead = held;
            _left?.ResetGrip();
            if (!_climbs || _left == null)
            {
                return; // on foot the arm follows the shield; off a ladder it has been started already
            }

            _handsChanged = Time.time;
            _armsShown.CopyTo(_armsWere, 0);
            if (!held)
            {
                Vector3 from = _left.GripWorld;
                _limbs[0] = new Limb { Rung = RungFor(0), From = from, Now = from, Left = Time.time };
            }
        }

        /// <summary>
        /// The way he faces under a shield over his head. The fighter asks before this body has noticed that he let
        /// go of the ladder, so <see cref="_climbs"/> alone does not say that there is one.
        /// </summary>
        private Vector3 ShieldAhead => _climbs && _combatant.OnLadder != null ? _combatant.OnLadder.Facing : transform.forward;

        /// <summary>Where the shield is (world) when he holds it over his head, facing <paramref name="ahead"/>.</summary>
        private Pose OverheadPose(Vector3 ahead)
        {
            Vector3 right = Vector3.Cross(Vector3.up, ahead).normalized;
            float lean = firstPerson && !_climbs ? OverheadLeanInView : OverheadLean;
            Quaternion leans = Quaternion.AngleAxis(lean, right);
            Quaternion held = Quaternion.LookRotation(leans * Vector3.up, leans * -ahead);
            ShieldBack back = BackOf(_combatant.Shield);
            float foot = (back != null ? -back.Bottom : ShieldFoot) * Mathf.Cos(lean * Mathf.Deg2Rad);
            Vector3 fist = held * Vector3.forward * FistRoom(back);
            Vector3 grip = _combatant.ViewAnchor.position + Vector3.up * OverheadRise - right * OverheadAside
                + ahead * Mathf.Min(0f, OverheadAhead - foot) - fist;
            // Where the arm is too short for that he keeps it up off his helmet, and nearer to his shoulder.
            Vector3 arm = grip - _left.Shoulder;
            float reach = _left.Length + reachAllowance;
            float up = Mathf.Min(arm.y, reach * OverheadStretch);
            Vector3 aside = Vector3.ClampMagnitude(new Vector3(arm.x, 0f, arm.z), Mathf.Sqrt(reach * reach - up * up));
            return new Pose(_left.Shoulder + aside + Vector3.up * up + fist, held);
        }

        /// <summary>How far behind the shield's grip his hand is while he holds it up (m): his fist against the board, neither in it nor short of it.</summary>
        private static float FistRoom(ShieldBack back) => back != null ? Mathf.Clamp(Fist - back.AtHand, -Fist, Fist) : 0f;

        /// <summary>Where his left hand holds the shield (world).</summary>
        private Vector3 ShieldHandle()
        {
            Transform rig = _combatant.ShieldRig;
            float up = Mathf.Max(SwingMath.SmoothStep01(_overhead), SwingMath.SmoothStep01(_high));
            return up <= 0f ? rig.position : rig.position - rig.forward * (FistRoom(BackOf(_combatant.Shield)) * up);
        }

        /// <summary>Called by the fighter: where he holds his shield, for where it would be at his side (both view space).</summary>
        private Pose HoldShieldAsTold(Pose pose)
        {
            if (_overhead <= 0f || _left == null)
            {
                return firstPerson ? pose : HoldShieldClear(pose);
            }

            Transform view = _combatant.ViewAnchor;
            Vector3 ahead = ShieldAhead;
            Pose there = OverheadPose(ahead);
            float up = SwingMath.SmoothStep01(_overhead);
            there.position += ahead * (OverheadRound * Mathf.Sin(up * Mathf.PI));
            there = new Pose(view.InverseTransformPoint(there.position), Quaternion.Inverse(view.rotation) * there.rotation);
            return _overhead >= 1f ? there : SwingMath.Blend(firstPerson ? pose : HoldShieldClear(pose), there, up);
        }

        /// <summary>Upright, its rim at his brow however long it is.</summary>
        private Pose HighPose(ShieldBack back) =>
            new Pose(new Vector3(shieldRaisedPosition.x, Brow - back.Top, shieldRaisedPosition.z), Quaternion.LookRotation(shieldRaisedFacing, Vector3.up));

        /// <summary>The left hand on the shield's handle over his head. <paramref name="facing"/>: the way his body faces.</summary>
        private void HoldOverhead(Transform facing)
        {
            Pose shield = OverheadPose(facing.forward);
            Vector3 handle = shield.rotation * Vector3.right;
            Vector3 grip = shield.position - shield.rotation * Vector3.forward * FistRoom(BackOf(_combatant.Shield));
            _left.Clip = default;
            _left.AllowRegrip = false;
            _left.MaxGripRoll = 0f;
            _left.ElbowPull = 2f;
            _left.HomePull = 3f;
            Vector3 wrist = _left.WristFor(grip, handle, Vector3.zero, facing);
            if (firstPerson)
            {
                _left.KeepShoulder(wrist, maxShoulderSlide);
            }
            else
            {
                _left.Protract(wrist, maxShoulderReach);
            }

            _left.Reach(grip, handle, Vector3.zero, facing, OverheadElbow);
            _left.Wrap(handle, handleRadius, gripCurl);
        }

        /// <summary>Where the left elbow goes, for where the right one does: out to the side under a shield over his head.</summary>
        private Vector3 ShieldElbow(Vector3 right) =>
            Vector3.Lerp(Vector3.Scale(right, new Vector3(-1f, 1f, 1f)), OverheadElbow, SwingMath.SmoothStep01(_overhead));
    }
}
