using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>The soldier with both hands on something he pushes, carries or swings with others (<see cref="Handhold"/>).</summary>
    public sealed partial class SoldierBody
    {
        private bool _works;
        private float _stoop, _stoopsBy, _crouchesBy; // how far he has come down to it, and how far down that is (degrees)
        private int _armsKeptAt = -1;

        /// <summary>Notices that he lays his hands on something or lets go of it. After <see cref="LookForLadder"/>.</summary>
        private void LookForWork(bool standing)
        {
            bool works = standing && !_climbs && _combatant != null && _combatant.AtWork != null;
            if (works)
            {
                (_stoopsBy, _crouchesBy) = (_combatant.AtWork.Stoop, _combatant.AtWork.Crouch);
            }

            _stoop = Mathf.MoveTowards(_stoop, works ? 1f : 0f, _elapsed / HandsChange);
            if (works == _works)
            {
                return;
            }

            _works = works;
            if (_climbs)
            {
                return; // the ladder has started the arms already
            }

            _handsChanged = Time.time;
            for (int i = 0; i < ArmBones.Length; i++)
            {
                // Where no ladder stands nobody has kept them.
                Transform bone = Bone(ArmBones[i]);
                _armsWere[i] = _armsKeptAt >= _posedBefore || bone == null ? _armsShown[i] : bone.localRotation;
            }

            _right?.ResetGrip();
            _left?.ResetGrip();
        }

        /// <summary>He puts his weight behind it, his eyes ahead.</summary>
        private void StoopToWork()
        {
            Transform spine = Bone(HumanBodyBones.Spine), head = Bone(HumanBodyBones.Head);
            if (_stoop <= 0f || spine == null)
            {
                return;
            }

            float much = SwingMath.SmoothStep01(_stoop);
            if (_crouchesBy > 0f)
            {
                CrouchBy(_crouchesBy * much);
            }

            Quaternion looks = head != null ? head.rotation : Quaternion.identity;
            spine.rotation = Quaternion.AngleAxis(_stoopsBy * much, transform.right) * spine.rotation;
            if (head != null)
            {
                head.rotation = looks;
            }
        }

        /// <summary>His knees come forward and his hips go down between his heels; his feet stay where they are.</summary>
        private void CrouchBy(float degrees)
        {
            Transform left = Bone(HumanBodyBones.LeftFoot), right = Bone(HumanBodyBones.RightFoot);
            if (left == null || right == null)
            {
                return;
            }

            Vector3 stood = (left.position + right.position) * 0.5f;
            foreach ((HumanBodyBones thigh, HumanBodyBones shin, Transform foot) in new[]
                { (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, left), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, right) })
            {
                Transform upper = Bone(thigh), lower = Bone(shin);
                Quaternion flat = foot.rotation;
                upper.rotation = Quaternion.AngleAxis(-degrees, transform.right) * upper.rotation;
                lower.rotation = Quaternion.AngleAxis(degrees * 2f, transform.right) * lower.rotation;
                foot.rotation = flat;
            }

            _hips.position += stood - (left.position + right.position) * 0.5f;
        }

        /// <summary>An arm on a bar he only just gets to is stretched so far (share of its length).</summary>
        private const float NearlyStraight = 0.95f;

        /// <summary>The least way along a bar to a place on it that is within reach of the shoulder; where none is, to the nearest.</summary>
        private static float AlongToReach(Vector3 toShoulder, Vector3 bar, float reach)
        {
            float nearest = Vector3.Dot(toShoulder, bar);
            float aside = toShoulder.sqrMagnitude - nearest * nearest;
            float within = Mathf.Sqrt(Mathf.Max(0f, reach * reach - aside));
            return Mathf.Clamp(0f, nearest - within, nearest + within);
        }

        private void HandsAtWork()
        {
            Handhold hold = _combatant.AtWork;
            for (int side = 0; side < 2; side++)
            {
                Arm arm = side == 0 ? _left : _right;
                if (arm == null)
                {
                    continue;
                }

                Vector3 at = hold.At(side == 1), handle = hold.AlongFor(side == 1);
                if (!hold.IsAnother(side == 1) && Vector3.Dot(handle, transform.right + transform.forward * 0.5f) < 0f)
                {
                    handle = -handle; // thumbs inwards, whichever side of it he stands on
                }

                if (_keepsPose)
                {
                    // It has gone on and he has not yet: he has hold of it as far along as he gets.
                    at += handle * AlongToReach(arm.Shoulder - at, handle, arm.Length * NearlyStraight);
                }

                arm.Clip = default;
                arm.AllowRegrip = false;
                arm.MaxGripRoll = 0f;
                arm.ElbowPull = 2f;
                arm.HomePull = 3f;
                Vector3 wrist = arm.WristFor(at, handle, Vector3.zero, transform);
                if (firstPerson)
                {
                    arm.KeepShoulder(wrist, maxShoulderSlide);
                }
                else
                {
                    arm.Protract(wrist, maxShoulderReach);
                }

                arm.Reach(at, handle, Vector3.zero, transform, new Vector3(side == 0 ? -0.55f : 0.55f, -1f, -0.25f));
                arm.Wrap(handle, hold.Thick(side == 1), gripCurl);
            }
        }
    }
}
