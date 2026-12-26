using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The soldier in the saddle: his hips ride on it and face where the mount goes, his legs hang
    /// round its sides with the feet in the stirrups, and his spine turns from there to where he
    /// looks, so from the shoulders up he is as he is on foot.
    /// </summary>
    public sealed partial class SoldierBody
    {
        /// <summary>Looking further round than this he also turns his hips in the saddle (degrees).</summary>
        private const float WaistTurn = 75f;
        /// <summary>
        /// Drawing a bow his chest turns side on (left shoulder to the target) by the shortest path
        /// from the mount's nose — so aiming backward-right (+150°) turns left like a Parthian shot
        /// instead of wringing the waist past 180°. The hips turn up to <see cref="ArcherHips"/>
        /// toward the chest so the waist stays comfortable at every angle.
        /// </summary>
        private const float ArcherHips = 60f, ArcherHipShare = 0.4f;
        /// <summary>How much of the saddle's tipping the hips take up; the waist evens out the rest.</summary>
        private const float HipsFollowSaddle = 0.7f;
        /// <summary>Seen from his own eyes the shoulders turn less, or the near one would come round in front of them.</summary>
        private const float OwnShoulderTurn = 0.3f;
        /// <summary>And he leans back from under them (degrees at a turn of 34).</summary>
        private const float OwnLean = 20f;
        /// <summary>The knee never locks straight.</summary>
        private const float StraightestLeg = 0.97f;

        private readonly Quaternion[] _footAtRest = new Quaternion[2]; // left, right; seen from the root
        private readonly Quaternion[] _spineWas = new Quaternion[3];
        private static readonly HumanBodyBones[] SpineBones = { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest };

        private Vector3 _spineAtRest; // local
        private Vector3 _quietHips;   // where his hips would be if they rode as smoothly as his eyes
        private Quaternion _saddleTip = Quaternion.identity;
        private float _seated;

        private void MeasureSpine()
        {
            Transform spine = Bone(HumanBodyBones.Spine);
            _spineAtRest = spine != null ? spine.localPosition : Vector3.zero;
        }

        /// <summary>
        /// In the saddle he cannot step back from under his eyes as he does on foot: only his
        /// upper body draws back as he looks down, or he would look into his own collar. His
        /// hips and legs stay where they sit, and the hit zones too. His eyes ride out most of
        /// the gait's rise and fall, and his waist does the same: a chest that rose with every
        /// stride would come up in front of them.
        /// </summary>
        private void DrawBackFromTheEyes()
        {
            Transform spine = Bone(HumanBodyBones.Spine);
            Transform view = _combatant.ViewAnchor;
            if (spine != null && view != null)
            {
                spine.localPosition = _spineAtRest; // no clip moves it back for us
                Vector3 up = Quaternion.Inverse(_saddleTip) * (spine.position - _hips.position);
                spine.position = Vector3.Lerp(spine.position, _quietHips + up, _seated) - StepBack(view);
            }
        }

        private void MeasureFeet()
        {
            for (int side = 0; side < 2; side++)
            {
                Transform foot = Bone(side == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                _footAtRest[side] = foot != null ? Quaternion.Inverse(transform.rotation) * foot.rotation : Quaternion.identity;
            }
        }

        /// <summary>
        /// Sits him down. Called after the animator and before the fighter poses his weapon.
        /// </summary>
        /// <param name="saddle">The saddle point, the mount's nose along +Z.</param>
        /// <param name="quiet">The same point as his eyes ride on it, without most of the gait's rise and fall.</param>
        /// <param name="hips">His hip joints from there.</param>
        /// <param name="foot">His right ankle from there (the left mirrors it).</param>
        /// <param name="kneesOut">0: knees straight ahead, 1: straight out to the side.</param>
        /// <param name="twist">Where he looks from the mount's nose, degrees.</param>
        /// <param name="turned">How far his shoulders turn on from there, to strike beside the mount's neck.</param>
        /// <param name="seated">How far he sits rather than stands, 0..1.</param>
        /// <param name="bow">How far he bends down over the mount's neck, degrees. Not seen from his own eyes.</param>
        public void Sit(Pose saddle, Vector3 quiet, Vector3 hips, Vector3 foot, float kneesOut, float twist, float turned, float seated, float bow = 0f)
        {
            if (!_bound || !_animated || _mannequin.IsLimp || _mannequin.IsGettingUp)
            {
                return;
            }

            for (int i = 0; i < SpineBones.Length; i++)
            {
                Transform b = Bone(SpineBones[i]);
                _spineWas[i] = b != null ? b.rotation : Quaternion.identity;
            }

            float normalHips = Mathf.Sign(twist) * Mathf.Max(0f, Mathf.Abs(twist) - WaistTurn) * 0.5f;
            float sideOn = firstPerson ? 0f : SwingMath.SmoothStep01(_sideOn);
            float clipYaw = 0f;
            if (sideOn > 0f && _right != null && _left != null)
            {
                Vector3 across = transform.InverseTransformDirection(_right.Shoulder - _left.Shoulder);
                clipYaw = Mathf.Atan2(-across.z, across.x) * Mathf.Rad2Deg;
            }

            float archerTurn = Mathf.Max(0f, sideOnTurn - clipYaw) * sideOn;
            float chestFromNose = Mathf.DeltaAngle(0f, twist + sideOnTurn);
            float archerHips = Mathf.Clamp(chestFromNose * ArcherHipShare, -ArcherHips, ArcherHips);
            float hipsFromNose = Mathf.Lerp(normalHips, archerHips, sideOn);
            float hipsTurn = Mathf.DeltaAngle(twist, hipsFromNose);
            Quaternion toNose = Quaternion.AngleAxis(hipsTurn * seated, Vector3.up);
            Quaternion tip = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, saddle.rotation * Vector3.up), HipsFollowSaddle * seated);
            Quaternion turn = tip * toNose;
            _saddleTip = tip;
            _quietHips = quiet + Quaternion.Inverse(tip) * (saddle.rotation * hips);
            _seated = seated;
            float shoulderAngle = (turned * (firstPerson ? OwnShoulderTurn : 1f) + archerTurn) * seated;
            Quaternion shoulders = Quaternion.AngleAxis(shoulderAngle, Vector3.up);
            Transform head = Bone(HumanBodyBones.Head);
            Quaternion headWas = head != null ? head.rotation : Quaternion.identity;
            _hips.rotation = turn * _hips.rotation;
            _hips.position = Vector3.Lerp(_hips.position, saddle.position + saddle.rotation * hips, seated);

            Quaternion lean = Quaternion.identity;
            if (firstPerson)
            {
                Vector3 look = transform.forward;
                lean = Quaternion.AngleAxis(-OwnLean * Mathf.Clamp01(Mathf.Abs(turned) / 34f) * seated, Vector3.Cross(Vector3.up, look));
            }

            // Bent mostly at the hips, the rest of it up the spine.
            Vector3 over = saddle.rotation * Vector3.right;
            float bends = firstPerson ? 0f : bow * seated;

            // The turn from the hips to the shoulders is shared out up the spine.
            int joints = Bone(HumanBodyBones.UpperChest) != null ? 3 : 2;
            for (int i = 0; i < joints; i++)
            {
                Transform b = Bone(SpineBones[i]);
                if (b != null)
                {
                    float share = (i + 1f) / joints;
                    b.rotation = Quaternion.AngleAxis(bends * Mathf.Lerp(0.7f, 1f, share), over) * (i < joints - 1 ? lean : Quaternion.identity) * Quaternion.Slerp(turn, shoulders, share) * _spineWas[i];
                }
            }

            Transform neck = Bone(HumanBodyBones.Neck);
            if (neck != null && archerTurn > 0.01f)
            {
                neck.rotation = Quaternion.AngleAxis(-archerTurn * seated * 0.5f, Vector3.up) * neck.rotation;
            }

            if (head != null)
            {
                head.rotation = headWas; // he looks where he looks
            }

            for (int side = 0; side < 2; side++)
            {
                float outwards = side == 0 ? -1f : 1f;
                Vector3 ankle = saddle.position + saddle.rotation * new Vector3(foot.x * outwards, foot.y, foot.z);
                Vector3 knee = saddle.rotation * new Vector3(outwards * kneesOut, 0.25f, 1f - kneesOut * 0.5f);
                Vector3 toes = saddle.rotation * new Vector3(outwards * (0.12f + kneesOut * 0.35f), 0.12f, 1f);
                HangLeg(side, ankle, knee, toes, seated);
            }
        }

        private void HangLeg(int side, Vector3 ankle, Vector3 kneeHint, Vector3 toes, float seated)
        {
            Transform thigh = Bone(side == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            Transform shin = Bone(side == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            Transform foot = Bone(side == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            if (thigh == null || shin == null || foot == null)
            {
                return;
            }

            float a = Vector3.Distance(thigh.position, shin.position);
            float b = Vector3.Distance(shin.position, foot.position);
            Vector3 to = ankle - thigh.position;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.02f, (a + b) * StraightestLeg);
            Vector3 along = to.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(kneeHint, along).normalized;
            float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            Vector3 thighWay = along * cos + bend * Mathf.Sqrt(1f - cos * cos);
            Vector3 shinWay = (thigh.position + along * d - (thigh.position + thighWay * a)).normalized;
            int bone = side == 0 ? 7 : 9;
            Quaternion thighTurn = LegAlong(thighWay, bend) * _drives[bone].Offset;
            Quaternion shinTurn = LegAlong(shinWay, bend) * _drives[bone + 1].Offset;
            thigh.rotation = Quaternion.Slerp(thigh.rotation, thighTurn, seated);
            shin.rotation = Quaternion.Slerp(shin.rotation, shinTurn, seated);
            foot.rotation = Quaternion.Slerp(foot.rotation, Quaternion.LookRotation(toes, Vector3.up) * _footAtRest[side], seated);
        }

        /// <summary>A mannequin leg bone hangs along its −Y with its front along +Z.</summary>
        private static Quaternion LegAlong(Vector3 along, Vector3 front) =>
            Quaternion.LookRotation(Vector3.ProjectOnPlane(front, along), -along);
    }
}
