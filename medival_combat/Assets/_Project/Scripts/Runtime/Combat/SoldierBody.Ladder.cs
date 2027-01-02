using MedievalCombat.Climbing;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The soldier on a ladder. Each hand and foot keeps its rung while he goes up or down past it, and
    /// moves on two rungs when it gets out of easy reach: one hand and the other foot about together,
    /// as one climbs. Where he stops, all four end up on something. His weapon hangs on his back; so does his
    /// shield, unless he holds it over his head (SoldierBody.Overhead.cs) and climbs with the other hand.
    /// </summary>
    public sealed partial class SoldierBody
    {
        /// <summary>Where a hand and a foot are most at ease, above his feet standing (m).</summary>
        private const float HandAtEase = 1.4f, FootAtEase = 0.32f;
        /// <summary>A limb moves on when its rung is this many rungs from there.</summary>
        private const float RungsOut = 1.1f;
        /// <summary>It is this long on its way (s), and goes round the ladder this far (m).</summary>
        private const float LimbSeconds = 0.24f, HandClears = 0.07f, FootClears = 0.12f;
        /// <summary>His knees are never straight on a ladder: he hangs this much lower (m).</summary>
        private const float Sinks = 0.08f;
        /// <summary>From the ball of the foot on the rung back and up to the ankle (m).</summary>
        private const float AnkleBehind = 0.11f, AnkleAbove = 0.1f;
        /// <summary>From his weapon to the rungs, and back (s).</summary>
        private const float HandsChange = MeleeCombatant.UnslingSeconds;

        private struct Limb
        {
            public int Rung;
            public Vector3 From, Now;
            public float Left; // when it let go of the last one
        }

        private static readonly HumanBodyBones[] ArmBones =
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
        };

        private readonly Limb[] _limbs = new Limb[4]; // left hand, right hand, left foot, right foot
        private readonly Quaternion[] _armsShown = new Quaternion[6], _armsWere = new Quaternion[6];
        private Climber _climber;
        private bool _climbs;
        private float _handsChanged = float.NegativeInfinity;
        private float _slung;

        /// <summary>Notices that he takes hold of a ladder or lets go of it. Before anything is posed.</summary>
        private void LookForLadder(bool standing)
        {
            bool climbs = standing && _combatant != null && _combatant.OnLadder != null && _combatant.TryGetComponent(out _climber);
            if (climbs == _climbs)
            {
                return;
            }

            _climbs = climbs;
            _handsChanged = Time.time;
            _armsShown.CopyTo(_armsWere, 0);
            _right?.ResetGrip();
            _left?.ResetGrip();
            if (!climbs)
            {
                return;
            }

            for (int i = 0; i < _limbs.Length; i++)
            {
                bool right = i % 2 == 1;
                Transform foot = Bone(right ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot);
                Vector3 from = i < 2 ? (right ? _right : _left)?.GripWorld ?? transform.position : foot != null ? foot.position : transform.position;
                _limbs[i] = new Limb { Rung = RungFor(i), From = from, Now = from, Left = Time.time };
            }
        }

        /// <summary>The rung next to where this limb is at ease; the right hand and the left foot take the even ones.</summary>
        private int RungFor(int limb)
        {
            float at = Ladder.RungAt(_climber.Height + (limb < 2 ? HandAtEase : FootAtEase));
            int odd = limb == 0 || limb == 3 ? 1 : 0;
            int rung = odd + 2 * Mathf.RoundToInt((at - odd) * 0.5f);
            return limb < 2 ? rung : Mathf.Max(rung, 0);
        }

        /// <summary>Moves a limb on where it must, and says where it is.</summary>
        private Vector3 Follow1(int limb, Ladder ladder, out Vector3 handle, out float radius, out float open)
        {
            ref Limb l = ref _limbs[limb];
            bool hand = limb < 2, right = limb % 2 == 1;
            float ease = Ladder.RungAt(_climber.Height + (hand ? HandAtEase : FootAtEase));
            if (Mathf.Abs(ease - l.Rung) > RungsOut && Time.time - l.Left > LimbSeconds)
            {
                int next = RungFor(limb);
                if (next != l.Rung)
                {
                    l = new Limb { Rung = next, From = l.Now, Now = l.Now, Left = Time.time };
                }
            }

            handle = ladder.Right;
            radius = Ladder.RungRadius;
            Vector3 to = hand
                ? ladder.Hold(l.Rung, right, out handle, out radius)
                : ladder.Stand(l.Rung, right) - ladder.Facing * AnkleBehind + Vector3.up * AnkleAbove;
            float t = Mathf.Clamp01((Time.time - l.Left) / LimbSeconds);
            open = Mathf.Sin(t * Mathf.PI);
            l.Now = Vector3.Lerp(l.From, to, SwingMath.SmoothStep01(t)) - ladder.Facing * (open * (hand ? HandClears : FootClears));
            return l.Now;
        }

        /// <summary>His hips and chest face the ladder wherever he looks, and his feet are on it.</summary>
        private void HangOnLadder()
        {
            Ladder ladder = _combatant.OnLadder;
            float hold = _climber.Hold;
            Transform head = Bone(HumanBodyBones.Head);
            Quaternion headWas = head != null ? head.rotation : Quaternion.identity;
            float turn = Vector3.SignedAngle(transform.forward, ladder.Facing, Vector3.up);
            _hips.rotation = Quaternion.AngleAxis(turn * hold, Vector3.up) * _hips.rotation;
            _hips.position += Vector3.down * (Sinks * hold);
            if (head != null)
            {
                head.rotation = headWas; // he looks where he looks
            }

            Follow1(2, ladder, out _, out _, out _);
            Follow1(3, ladder, out _, out _, out _);
            FeetOnRungs();
        }

        private void FeetOnRungs()
        {
            Ladder ladder = _combatant.OnLadder;
            for (int side = 0; side < 2; side++)
            {
                Vector3 outwards = ladder.Right * (side == 0 ? -1f : 1f);
                HangLeg(side, _limbs[2 + side].Now, ladder.Facing + outwards * 0.55f, ladder.Facing + outwards * 0.18f + Vector3.up * 0.06f, _climber.Hold);
            }
        }

        private void HandsOnRungs()
        {
            Ladder ladder = _combatant.OnLadder;
            for (int side = 0; side < 2; side++)
            {
                Arm arm = side == 0 ? _left : _right;
                if (arm == null)
                {
                    continue;
                }

                if (side == 0 && _heldOverhead)
                {
                    HoldOverhead(ladder.transform);
                    continue;
                }

                Vector3 at = Follow1(side, ladder, out Vector3 handle, out float radius, out float open);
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

                arm.Reach(at, handle, Vector3.zero, ladder.transform, new Vector3(side == 0 ? -0.55f : 0.55f, -1f, -0.25f));
                arm.Wrap(handle, radius + open * 0.03f, gripCurl);
            }
        }

        /// <summary>The hands on the rungs or on his weapon, and from one to the other; the weapon on his back meanwhile.</summary>
        private void ReachOut()
        {
            FollowOverhead();
            if (_climbs)
            {
                HandsOnRungs();
            }
            else if (_works)
            {
                HandsAtWork();
            }
            else
            {
                PlaceHands();
            }

            float t = (Time.time - _handsChanged) / HandsChange;
            if (Ladder.All.Count == 0 && !_works && t >= 1f && _slung <= 0f)
            {
                return;
            }

            _armsKeptAt = Time.frameCount;
            for (int i = 0; i < ArmBones.Length; i++)
            {
                Transform bone = Bone(ArmBones[i]);
                if (bone == null)
                {
                    continue;
                }

                if (t < 1f)
                {
                    bone.localRotation = Quaternion.Slerp(_armsWere[i], bone.localRotation, SwingMath.SmoothStep01(t));
                }

                _armsShown[i] = bone.localRotation;
            }

            _slung = _mannequin.IsLimp || _mannequin.IsGettingUp ? 0f : Mathf.MoveTowards(_slung, _climbs || _works ? 1f : 0f, _elapsed / HandsChange);
            if (_slung > 0f && _right != null && _left != null)
            {
                // From behind the right shoulder down to the left hip, flat on his back.
                Vector3 shoulders = (_right.Shoulder + _left.Shoulder) * 0.5f;
                Vector3 across = Vector3.ProjectOnPlane(_right.Shoulder - _left.Shoulder, Vector3.up).normalized;
                Vector3 up = (shoulders - _hips.position).normalized;
                Vector3 behind = Vector3.Cross(up, across).normalized;
                // Bent down over something he would see the hilt beside his own head: it hangs lower then.
                float lower = firstPerson && _crouchesBy > 0f ? 0.4f * _stoop : 0f;
                _combatant.Sling(shoulders - up * (0.2f + lower) + behind * slingDepth, (-up - across * 0.42f).normalized, behind, SwingMath.SmoothStep01(_slung));
                if (_overhead > 0f && _combatant.ShieldActive)
                {
                    _combatant.CarryShieldAt(OverheadPose(ShieldAhead), SwingMath.SmoothStep01(_overhead) * SwingMath.SmoothStep01(_slung));
                }
            }
        }
    }
}
