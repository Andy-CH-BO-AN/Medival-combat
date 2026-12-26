using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The upper body of a fighter on the move. The running clip swings the chest from side to side,
    /// drops it and leans it forward, for a man with empty hands. One whose hands are both taken, by a
    /// two-handed weapon or by a boxer's guard, runs with his legs: his chest stays to the front as it
    /// is standing, and what he holds goes where his chest goes.
    /// </summary>
    public sealed partial class SoldierBody
    {
        /// <summary>The most he leans forward as he runs with both hands taken (degrees).</summary>
        private const float SteadyLean = 10f;
        /// <summary>Seconds in which the chest steadies, and in which the weapon starts or stops going with it.</summary>
        private const float SteadySeconds = 0.2f;
        /// <summary>The furthest what he holds goes with his chest (m).</summary>
        private const float FurthestCarry = 0.35f;

        private Quaternion _chestAtRest = Quaternion.identity; // seen from the root
        private Quaternion _headAtRest = Quaternion.identity;
        private Quaternion _neckAtRest = Quaternion.identity;
        private Vector3 _shouldersAtRest; // midway between them, standing, seen from the root
        private float _steady;  // 0 the clip's chest .. 1 held to the front
        private float _carried; // 0 the weapon where the eyes have it .. 1 with the chest
        private float _fistsCarried;
        private Vector3 _fistCarry; // how far a guarding fist has gone with the chest (view space)
        private float _looksAlongArrow;

        /// <summary>Call it while the model is in its rest pose.</summary>
        private void MeasureUpperBody()
        {
            Quaternion FromRoot(HumanBodyBones bone) =>
                Bone(bone) != null ? Quaternion.Inverse(transform.rotation) * Bone(bone).rotation : Quaternion.identity;
            _chestAtRest = FromRoot(HumanBodyBones.Chest);
            _neckAtRest = FromRoot(HumanBodyBones.Neck);
            _headAtRest = FromRoot(HumanBodyBones.Head);
            _shouldersAtRest = transform.InverseTransformPoint((_right.Shoulder + _left.Shoulder) * 0.5f);
        }

        private bool OnFootWithWeapon(bool standing) =>
            standing && !firstPerson && !_climbs && !_works && _combatant != null && !_combatant.IsDead && !_combatant.HandsOpen
            && _combatant.Weapon != null && _combatant.InHand >= 1f && _combatant.Ride == null;

        /// <summary>Takes the running clip's twist and most of its lean out of the chest. The head keeps looking where it did.</summary>
        private void SteadyUpperBody(bool standing)
        {
            bool bothHands = OnFootWithWeapon(standing) && !_combatant.Weapon.IsBow
                && (_combatant.Weapon.IsTwoHanded || _combatant.Weapon.IsBareHanded);
            _steady = Mathf.MoveTowards(_steady, bothHands ? 1f : 0f, _elapsed / SteadySeconds);
            Transform spine = Bone(HumanBodyBones.Spine), chest = Bone(HumanBodyBones.Chest), head = Bone(HumanBodyBones.Head);
            // Standing the clip is right as it is, and an attack's own clip turns the chest as it must.
            float swing = _combatant != null ? _combatant.BodySwingWeight : 0f;
            float weight = _steady * (1f - _standing) * (1f - Mathf.Max(_upperWeight, swing));
            if (weight <= 0f || spine == null || chest == null)
            {
                return;
            }

            Quaternion turned = Quaternion.Inverse(transform.rotation) * chest.rotation * Quaternion.Inverse(_chestAtRest);
            Vector3 up = turned * Vector3.up;
            float lean = Mathf.Clamp(Mathf.Atan2(up.z, up.y) * Mathf.Rad2Deg, 0f, SteadyLean);
            Quaternion back = transform.rotation * Quaternion.Euler(lean, 0f, 0f) * Quaternion.Inverse(turned) * Quaternion.Inverse(transform.rotation);
            Quaternion looking = head != null ? head.rotation : Quaternion.identity;
            spine.rotation = Quaternion.Slerp(Quaternion.identity, back, weight) * spine.rotation;
            if (head != null)
            {
                head.rotation = looking;
            }
        }

        /// <summary>
        /// How far the chest is from where it is standing: a guard goes along, or the body runs into
        /// its own weapon. A blow goes where the eyes aim it, so it lets go of the chest as it begins, and
        /// comes back to it once it is over. A fist that does not strike keeps the guard all the while.
        /// </summary>
        private void MeasureCarry(BodyClearance clearance, Transform view)
        {
            bool guards = OnFootWithWeapon(!_mannequin.IsLimp && !_mannequin.IsGettingUp) && !_combatant.Weapon.IsBow
                && (!_combatant.IsAttacking || _combatant.CurrentPhase == MeleeCombatant.Phase.Recovery) && _combatant.BodySwingWeight <= 0f;
            _carried = Mathf.MoveTowards(_carried, guards ? 1f : 0f, _elapsed / SteadySeconds);
            Vector3 middle = transform.InverseTransformPoint((_right.Shoulder + _left.Shoulder) * 0.5f);
            Vector3 moved = Vector3.ClampMagnitude(middle - _shouldersAtRest, FurthestCarry);
            _fistsCarried = Mathf.MoveTowards(_fistsCarried, OnFootWithWeapon(true) && _combatant.Weapon.IsBareHanded ? 1f : 0f, _elapsed / SteadySeconds);
            moved = view.InverseTransformVector(transform.TransformVector(moved * (1f - _standing)));
            clearance.Carry = moved * _carried;
            _fistCarry = moved * _fistsCarried;
        }

        /// <summary>
        /// Tells the arms where the trunk is, so that a guard's elbows bend beside it, not into it.
        /// A drawn blow and a shield's arm have rules of their own.
        /// </summary>
        private void KeepElbowsOut(bool twoHanded)
        {
            Transform neck = Bone(HumanBodyBones.Neck);
            Vector3 top = neck != null ? neck.position : (_right.Shoulder + _left.Shoulder) * 0.5f;
            float radius = twoHanded && !firstPerson && !_mannequin.IsLimp ? Mathf.Max(TrunkRadius, _waistRadius) : 0f;
            _right.Trunk = _left.Trunk = (_hips.position, top, radius);
        }

        /// <summary>Half the depth of a slim trunk and half the thickness of a sleeve (m); a stout or armoured one is as thick as his waist.</summary>
        private const float TrunkRadius = 0.17f;

        /// <summary>
        /// An archer looks along his arrow. The clip turns its head for a body that it has turned less
        /// than this one, so the face goes by where he aims, not by the clip; the neck takes half the way.
        /// </summary>
        private void LookAlongArrow(bool aiming)
        {
            _looksAlongArrow = Mathf.MoveTowards(_looksAlongArrow, aiming && !firstPerson ? 1f : 0f, _elapsed / SteadySeconds);
            Transform head = Bone(HumanBodyBones.Head), neck = Bone(HumanBodyBones.Neck);
            Transform view = _combatant != null ? _combatant.ViewAnchor : null;
            if (_looksAlongArrow <= 0f || head == null || view == null || _mannequin.IsLimp)
            {
                return;
            }

            float weight = SwingMath.SmoothStep01(_looksAlongArrow);
            Quaternion aim = Quaternion.LookRotation(view.forward, transform.up);
            Quaternion face = Quaternion.Slerp(head.rotation, aim * _headAtRest, weight);
            if (neck != null)
            {
                Vector3 across = transform.InverseTransformDirection(_right.Shoulder - _left.Shoulder);
                float turned = Mathf.Atan2(-across.z, across.x) * Mathf.Rad2Deg;
                Quaternion between = Quaternion.AngleAxis(turned * 0.5f, transform.up) * Quaternion.Slerp(transform.rotation, aim, 0.5f);
                neck.rotation = Quaternion.Slerp(neck.rotation, between * _neckAtRest, weight);
            }

            head.rotation = face;
        }
    }
}
