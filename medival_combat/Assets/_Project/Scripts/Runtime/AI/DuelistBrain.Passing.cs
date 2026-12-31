using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The duelist among friends where there is room for one: on a stair, in a doorway. Two who come from either
    /// end would stand face to face for good, and everybody behind them. After a while they squeeze past each other,
    /// and past a mount that has lost its rider in a gateway: the ways do not know of it.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>He squeezes past who is this near (m), and has done so once they are this far apart (m).</summary>
        private const float Touches = 0.95f, IsPast = 0.8f;

        private readonly List<DuelistBrain> _passing = new List<DuelistBrain>();
        private readonly List<Mount> _passingMounts = new List<Mount>();
        private CharacterController _body;
        /// <summary>Where he wants to go, on the ground plan; zero: he stands.</summary>
        private Vector3 _heading;

        private CharacterController Body => _body != null ? _body : _body = GetComponent<CharacterController>();

        /// <summary>He is letting somebody through.</summary>
        internal bool IsPassing => _passing.Count > 0 || _passingMounts.Count > 0;

        /// <summary>He has got no further for a while: he lets those through who come towards him or stand before him, and they him.</summary>
        private void SqueezePast(Vector3 at)
        {
            Crowd.Near(at, Touches, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (one == _self || one.Ride != null || one.OnLadder != null || !Sides.AreFriends(_self, one) || Mathf.Abs(one.transform.position.y - at.y) > 1f
                    || !one.TryGetComponent(out DuelistBrain other) || !other.enabled || other.Station?.Work != null || _passing.Contains(other))
                {
                    continue; // the player is nobody to walk through
                }

                bool standsBefore = other._heading == Vector3.zero && Vector3.Dot(Flat(one.transform.position - at), _heading) > 0f;
                if (standsBefore || Vector3.Dot(other._heading, _heading) < -0.2f)
                {
                    LetThrough(other, true);
                    other.LetThrough(this, true);
                }
            }

            foreach (Mount mount in Mount.All)
            {
                if (mount.Rider == null && !mount.IsDead && !_passingMounts.Contains(mount) && Mathf.Abs(mount.transform.position.y - at.y) < 1f && IsBeside(mount, at, Touches))
                {
                    _motor.Uproot();
                    _passingMounts.Add(mount);
                    Ignore(mount, true);
                }
            }
        }

        private void LetThrough(DuelistBrain other, bool through)
        {
            if (through)
            {
                _motor.Uproot();
                other._motor.Uproot();
                _passing.Add(other);
            }
            else
            {
                _passing.Remove(other);
            }

            if (other != null && Body.enabled && other.Body.enabled)
            {
                Physics.IgnoreCollision(Body, other.Body, through || (InTestudo && IsMate(other._self)));
            }
        }

        /// <param name="near">From the body of a man to its flank, nose or tail at most (m).</param>
        private static bool IsBeside(Mount mount, Vector3 at, float near)
        {
            Vector3 to = Flat(mount.transform.InverseTransformPoint(at));
            to.z = Mathf.Max(0f, Mathf.Abs(to.z) - mount.Definition.Length * 0.5f);
            to.x = Mathf.Max(0f, Mathf.Abs(to.x) - mount.Definition.Width * 0.5f);
            return to.sqrMagnitude < near * near;
        }

        private void Ignore(Mount mount, bool through)
        {
            if (!Body.enabled)
            {
                return;
            }

            if (mount.TryGetComponent(out CharacterController body) && body.enabled)
            {
                Physics.IgnoreCollision(Body, body, through);
            }

            if (mount.Bulk != null && mount.Bulk.enabled)
            {
                Physics.IgnoreCollision(Body, mount.Bulk, through);
            }
        }

        /// <summary>Whom he has got past he bumps into again.</summary>
        private void EndPassing(Vector3 at)
        {
            for (int i = _passing.Count - 1; i >= 0; i--)
            {
                DuelistBrain other = _passing[i];
                if (other == null || other._self.IsDead || Flat(other.transform.position - at).sqrMagnitude > IsPast * IsPast)
                {
                    LetThrough(other, false);
                }
            }

            for (int i = _passingMounts.Count - 1; i >= 0; i--)
            {
                Mount mount = _passingMounts[i];
                if (mount == null || !IsBeside(mount, at, 0.45f))
                {
                    _passingMounts.RemoveAt(i);
                    if (mount != null)
                    {
                        Ignore(mount, false);
                    }
                }
            }
        }
    }
}
