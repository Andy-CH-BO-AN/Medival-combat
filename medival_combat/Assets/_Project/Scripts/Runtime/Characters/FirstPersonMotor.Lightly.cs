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
    /// a ledge, a shove, is for his controller: he has it back for that step. What he has to know for it he asks along
    /// with all the others (<see cref="Strides"/>).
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

        private bool _isUnderWay;
        private bool _wasSentBack; // the last time he set out
        private Vector3 _setOutFrom;
        private float _setOutFor; // s

        /// <summary>Nobody sees him: he moves on only every few frames.</summary>
        private bool MayGoLightly => MayTakeRoot && Beat != null && Beat.Every > 1;

        /// <summary>
        /// He stands where his step takes him, as everybody who walks after him in this frame goes round him there. Whether
        /// he may he is told when all of them have set out (<see cref="EndStride"/>). Who was sent back the last time, at
        /// a wall mostly, will be again: he waits where he is, or somebody would take his place.
        /// </summary>
        private void SetOut(Vector3 way, float dt)
        {
            Vector3 from = transform.position;
            if (!_wasSentBack)
            {
                transform.position = from + way;
            }

            float radius = _root.radius - Narrower;
            Ask(from, way, dt, false, radius, MeetsFrom + radius, MeetsTo - radius);
        }

        /// <summary>
        /// He stands, and asks whether the ground is where it was and nothing that moves (an engine, a gate) has come
        /// into him: that is for his controller to get clear of.
        /// </summary>
        private void FeelRoundHim(float dt) => Ask(transform.position, Vector3.zero, dt, true, HollowRadius, HollowFrom, HollowTo);

        private void Ask(Vector3 from, Vector3 way, float dt, bool rests, float radius, float low, float high)
        {
            (_setOutFrom, _setOutFor, _isUnderWay) = (from, dt, true);
            Strides.Take(new Strides.Stride
            {
                Who = this, From = from, Way = way, Rests = rests, Radius = radius, Low = low, High = high, Ahead = Ahead,
            });
        }

        /// <param name="ground">How high the ground is where he goes; null: there is none, or something solid is in his way.</param>
        internal void EndStride(in Strides.Stride stride, float? ground)
        {
            if (!_isUnderWay)
            {
                return; // he has his controller back since
            }

            _isUnderWay = false;
            if (ground is float height && Mathf.Abs(height - _rootedOn) <= (stride.Rests ? GroundMoves : LightStep))
            {
                if (!stride.Rests)
                {
                    Vector3 to = stride.From + stride.Way;
                    to.y = height + (stride.From.y - _rootedOn);
                    transform.position = to;
                    _rootedOn = height;
                    _highest = to.y;
                    _wasSentBack = false;
                }

                return;
            }

            if (stride.Rests)
            {
                Walk(_setOutFor, pressed: true);
                return;
            }

            // Those who set out after him may have counted on his being gone, and one of them may stand there now.
            _wasSentBack = true;
            transform.position = stride.From;
            Vector3 way = _planarVelocity * _setOutFor;
            RoundOthers(ref way);
            StepByController(way, _setOutFor);
        }

        /// <summary>Somebody wants his controller before he has been told whether he may go: he is back where he set out from.</summary>
        private void TurnBack()
        {
            if (_isUnderWay)
            {
                _isUnderWay = false;
                transform.position = _setOutFrom;
            }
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
