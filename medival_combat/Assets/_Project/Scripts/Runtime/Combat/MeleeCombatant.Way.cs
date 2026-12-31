using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The way of a blade in one frame, looked over once before it is gone along step by step. In a press of men a blade
    /// touches something at every step, but nearly always himself, a friend or somebody it has already struck.
    /// </summary>
    public sealed partial class MeleeCombatant
    {
        /// <summary>The blade at one step of its way (world).</summary>
        private readonly struct BladeStep
        {
            /// <summary>How far the blow has come: the angle, the grip's extension or the share of the way.</summary>
            public readonly float At;
            public readonly Vector3 Base, Tip;
            /// <summary>The way the blade goes.</summary>
            public readonly Vector3 Travel;

            public BladeStep(float at, Vector3 from, Vector3 tip, Vector3 travel) => (At, Base, Tip, Travel) = (at, from, tip, travel);
        }

        /// <summary>The steps of the blow that is being struck. One is over before the next begins, whosever it is.</summary>
        private static readonly List<BladeStep> BladeWay = new List<BladeStep>();
        /// <summary>Where the things are that it may strike.</summary>
        private static readonly List<Bounds> OnTheWay = new List<Bounds>();
        private static readonly Collider[] AboutTheWay = new Collider[128];
        /// <summary>To the hair's breadth is not needed: whatever may be touched is looked at closely (m).</summary>
        private const float WayMargin = 0.02f;

        private static bool s_wayIsKnown;
        private static int s_struckByThen;

        /// <summary>Those struck in this blow: it changes what is about, for whoever falls drops what he holds.</summary>
        private int Struck => _hitThisSwing.Count + _crushedThisSwing.Count;

        /// <summary>Finds what it may strike on all of <see cref="BladeWay"/>. After <see cref="FindNearBlades"/>, when those near have their limbs.</summary>
        private void LookAlongTheWay()
        {
            OnTheWay.Clear();
            s_struckByThen = Struck;
            BladeStep first = BladeWay[0], last = BladeWay[^1];
            Vector3 blade = first.Tip - first.Base + last.Tip - last.Base, gone = last.Tip - first.Tip + last.Base - first.Base;
            Quaternion lies = blade.sqrMagnitude < 1e-8f ? Quaternion.identity
                : Quaternion.LookRotation(blade, Vector3.Cross(blade, gone).sqrMagnitude > 1e-8f ? Vector3.Cross(blade, gone) : Vector3.up);
            Quaternion toBox = Quaternion.Inverse(lies);
            var box = new Bounds(Vector3.zero, Vector3.zero);
            foreach (BladeStep step in BladeWay)
            {
                box.Encapsulate(toBox * (step.Base - first.Base));
                box.Encapsulate(toBox * (step.Tip - first.Base));
            }

            int count = Physics.OverlapBoxNonAlloc(first.Base + lies * box.center, box.extents + Vector3.one * (weapon.BladeRadius + WayMargin), AboutTheWay,
                lies, hitMask, QueryTriggerInteraction.Collide);
            s_wayIsKnown = count < AboutTheWay.Length;
            for (int i = 0; i < count && s_wayIsKnown; i++)
            {
                if (Matters(AboutTheWay[i], out _, out _))
                {
                    OnTheWay.Add(AboutTheWay[i].bounds);
                }
            }
        }

        /// <returns>False: at this step it strikes nothing.</returns>
        private bool MayMeet(in BladeStep step)
        {
            if (!s_wayIsKnown || Struck != s_struckByThen)
            {
                return true;
            }

            if (OnTheWay.Count == 0)
            {
                return false;
            }

            var about = new Bounds(step.Base, Vector3.zero);
            about.Encapsulate(step.Tip);
            about.Expand((weapon.BladeRadius + WayMargin) * 2f);
            foreach (Bounds one in OnTheWay)
            {
                if (one.Intersects(about))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// An enemy he has not struck yet in this blow, the shield of one, or scenery; and not himself, a friend, somebody
        /// dead, or the capsule somebody walks in.
        /// </summary>
        /// <param name="face">The shield, or null.</param>
        /// <param name="zone">The part of a body, or null; both null: scenery.</param>
        private bool Matters(Collider other, out ShieldFace face, out HitZone zone)
        {
            (face, zone) = (null, null);
            if (IsOwn(other.transform))
            {
                return false;
            }

            if (other.TryGetComponent(out face))
            {
                MeleeCombatant bearer = face.Owner;
                return bearer != null && bearer != this && bearer._health != null && !_hitThisSwing.Contains(bearer._health)
                    && !Sides.AreFriends(this, bearer._health);
            }

            if (other.TryGetComponent(out zone))
            {
                Health owner = zone.Owner;
                return owner != null && !owner.IsDead && !_hitThisSwing.Contains(owner) && !Sides.AreFriends(this, owner);
            }

            return IsEnvironment(other);
        }
    }
}
