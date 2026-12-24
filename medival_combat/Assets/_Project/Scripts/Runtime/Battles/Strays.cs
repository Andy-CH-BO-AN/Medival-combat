using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// A crowd may press a man where there is no way back from: behind a wall, onto a cart. Nobody could
    /// get at him there and the battle would never end, so after a while he is put back where he last
    /// stood right. One man is looked at a frame, in turn; the player is left alone.
    /// </summary>
    public sealed class Strays : MonoBehaviour
    {
        /// <summary>Off the field for this long (s) he does not get back by himself.</summary>
        private const float Patience = 4f;
        /// <summary>So far (m) from where the ground ends one may stand, pressed against a wall.</summary>
        private const float Beside = 0.25f;

        private sealed class Man
        {
            public MeleeCombatant Self;
            public Vector3 LastRight;
            public float OffSince = float.PositiveInfinity;
        }

        private readonly List<Man> _men = new List<Man>();
        private NavGround _ground;
        private Vector3[] _middles;
        private int _next;

        /// <summary>How many were put back.</summary>
        public int PutBack { get; private set; }

        /// <param name="middles">Places on the field: everybody has to be able to walk to one of them.</param>
        public void Watch(NavGround ground, Host host, params Vector3[] middles)
        {
            _ground = ground;
            _middles = System.Array.ConvertAll(middles, BattleGround.Above);
            foreach (Squad squad in host.Squads)
            {
                foreach (DuelistBrain brain in squad.Members)
                {
                    _men.Add(new Man { Self = brain.GetComponent<MeleeCombatant>(), LastRight = brain.transform.position });
                }
            }
        }

        /// <summary>On the ground one can walk on, not merely near it: just inside a wall the nearest is outside.</summary>
        private bool StandsRight(Vector3 at)
        {
            if (!_ground.TryPlace(at, false, out Vector3 place, 1f))
            {
                return false;
            }

            Vector3 off = at - place;
            off.y = 0f;
            return off.sqrMagnitude < Beside * Beside && System.Array.Exists(_middles, m => _ground.IsReachable(place, m, false));
        }

        private void Update()
        {
            if (_men.Count == 0)
            {
                return;
            }

            _next = (_next + 1) % _men.Count;
            Man man = _men[_next];
            if (man.Self == null || man.Self.IsDead || man.Self.Ride != null)
            {
                return; // a mount is too big to be pressed through anything
            }

            if (Ladder.Of(man.Self) != null)
            {
                man.OffSince = float.PositiveInfinity;
                return; // on a tower, where he means to be
            }

            Vector3 at = man.Self.transform.position;
            if (StandsRight(at))
            {
                man.LastRight = at;
                man.OffSince = float.PositiveInfinity;
                return;
            }

            man.OffSince = Mathf.Min(man.OffSince, Time.time);
            if (Time.time >= man.OffSince + Patience)
            {
                man.Self.GetComponent<FirstPersonMotor>().Teleport(man.LastRight + Vector3.up * 0.05f, man.Self.transform.eulerAngles.y);
                man.OffSince = float.PositiveInfinity;
                PutBack++;
            }
        }
    }
}
