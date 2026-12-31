using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Characters
{
    /// <summary>
    /// How one of a crowd walks while nobody sees him: his root (see <see cref="MayTakeRoot"/>) is simply put a step
    /// further, round whoever stands in the way. A step of a CharacterController takes many times as long, and in a
    /// melee most of them end at somebody. Whatever is not as simple as that, a wall, a horse, somebody who lies there,
    /// a ledge, a shove, is for his controller: he has it back for that step.
    /// </summary>
    public sealed partial class FirstPersonMotor
    {
        /// <summary>Two men come no nearer than their two widths and this (m), as controllers do.</summary>
        private const float Between = 0.02f;
        /// <summary>Who has come nearer all the same gives way by at most so much in a step (m).</summary>
        private const float GivesWay = 0.15f;
        /// <summary>He slides along so many others in one step, and then stops.</summary>
        private const int SlidesAlong = 3;
        /// <summary>What stands in his way is looked for between these heights (m): he steps over what is lower. So much narrower than he is, and so much further than he goes (m).</summary>
        private const float MeetsFrom = 0.37f, MeetsTo = 1.78f, Narrower = 0.02f, Ahead = 0.03f;
        /// <summary>Up or down more than this at a step (m) is for his controller.</summary>
        private const float LightStep = 0.35f;
        /// <summary>Somebody this much higher or lower stands on another floor (m).</summary>
        private const float AnotherFloor = 1.7f;

        private static readonly List<MeleeCombatant> Others = new List<MeleeCombatant>();
        private static readonly RaycastHit[] InTheWay = new RaycastHit[32];

        /// <summary>Nobody sees him: he moves on only every few frames.</summary>
        private bool MayGoLightly => MayTakeRoot && Beat != null && Beat.Every > 1;

        /// <returns>False: this step is for his controller, and he has not moved.</returns>
        private bool StepLightly(Vector3 way)
        {
            Vector3 from = transform.position;
            float far = way.magnitude;
            if (far > 1e-4f)
            {
                float radius = _root.radius - Narrower;
                int count = Physics.CapsuleCastNonAlloc(from + Vector3.up * (MeetsFrom + radius), from + Vector3.up * (MeetsTo - radius), radius,
                    way / far, InTheWay, far + Ahead, Mounts.MountGround.Solid, QueryTriggerInteraction.Ignore);
                if (count == InTheWay.Length)
                {
                    return false; // more than can be told
                }

                for (int i = 0; i < count; i++)
                {
                    if (!InTheWay[i].collider.TryGetComponent(out FirstPersonMotor _))
                    {
                        return false;
                    }
                }
            }

            Vector3 to = from + way;
            if (!Mounts.MountGround.Below(to, out Vector3 ground, GroundAbove, GroundBelow) || Mathf.Abs(ground.y - _rootedOn) > LightStep)
            {
                return false;
            }

            to.y = ground.y + (from.y - _rootedOn);
            transform.position = to;
            _rootedOn = ground.y;
            _highest = to.y;
            return true;
        }

        /// <summary>
        /// Shortens and bends his way so that he comes to nobody nearer than he may. By where everybody is this moment:
        /// the physics, and so his controller, does not know of those who have gone lightly in this frame.
        /// </summary>
        /// <returns>False when a horse is about, which is wider than a man: his way is as it was.</returns>
        private bool RoundOthers(ref Vector3 way)
        {
            Vector3 from = transform.position;
            float apart = _controller.radius * 2f + Between;
            Crowd.Near(from, apart + way.magnitude + GivesWay, Others);
            Vector3 gives = Vector3.zero;
            for (int i = Others.Count - 1; i >= 0; i--)
            {
                MeleeCombatant one = Others[i];
                if (one.Ride != null)
                {
                    return false;
                }

                Vector3 off = from - one.transform.position;
                if (one == _fighter || one.OnLadder != null || Mathf.Abs(off.y) > AnotherFloor)
                {
                    Others.RemoveAt(i);
                    continue;
                }

                off.y = 0f;
                float distance = off.magnitude;
                if (distance < apart - Between)
                {
                    gives += (distance > 1e-3f ? off / distance : transform.right) * (apart - distance);
                }
            }

            Vector3 left = way + Vector3.ClampMagnitude(gives, GivesWay), gone = Vector3.zero;
            for (int slides = 0; slides < SlidesAlong && left.sqrMagnitude > 1e-8f; slides++)
            {
                float until = 1f;
                Vector3 side = Vector3.zero;
                foreach (MeleeCombatant one in Others)
                {
                    Vector3 to = one.transform.position - from - gone;
                    to.y = 0f;
                    float nearer = Vector3.Dot(to, left), over = to.sqrMagnitude - apart * apart;
                    if (nearer <= 0f)
                    {
                        continue; // he goes away from that one
                    }

                    float at = 0f;
                    if (over > 0f)
                    {
                        float length = left.sqrMagnitude, meets = nearer * nearer - length * over;
                        if (meets <= 0f)
                        {
                            continue; // past him
                        }

                        at = (nearer - Mathf.Sqrt(meets)) / length;
                    }

                    if (at < until)
                    {
                        (until, side) = (at, (left * at - to).normalized);
                    }
                }

                gone += left * until;
                if (until >= 1f)
                {
                    break;
                }

                left *= 1f - until;
                left -= side * Mathf.Min(0f, Vector3.Dot(left, side));
            }

            way = gone;
            return true;
        }
    }
}
