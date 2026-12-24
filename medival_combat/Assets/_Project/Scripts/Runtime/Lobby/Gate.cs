using System;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// A way out of the arena: walk into it, or look at it from anywhere and press E. It works once
    /// per visit: whoever turns round in it has to step away before it takes him again.
    /// </summary>
    public sealed class Gate : Spot
    {
        /// <summary>This near the wall he is in it (m); a rider's mount keeps its nose off the wall.</summary>
        private const float Depth = 1.3f, MountedDepth = 2.2f, HalfWidth = 1.5f;

        private bool _used;
        private Action _enter;
        private string _title;
        private string _verb;
        private Func<string> _says;
        private Func<string> _fightVerb;
        private Action _fight;

        /// <param name="says">A few words on what is behind it.</param>
        /// <param name="enter">Walking in, or E.</param>
        public void Configure(string title, Func<string> says, Action enter, string verb = "過去")
        {
            _title = title;
            _says = says;
            _enter = enter;
            _verb = verb;
        }

        /// <summary>F goes there too, but to fight: for a place to walk about in.</summary>
        public void OrFight(Func<string> verb, Action fight)
        {
            _fightVerb = verb;
            _fight = fight;
        }

        public override Vector3 Point => transform.position + Vector3.up * 1.3f;
        public override float Size => 1.5f;
        public override float Reach => 70f;
        public override float NameHeight => 1.6f;
        public override string Title => _title;
        public override string Trait => _says?.Invoke();
        public override string MineVerb => _verb;
        public override string TheirVerb => _fightVerb?.Invoke();
        public override void UseMine() => _enter?.Invoke();
        public override void UseTheirs() => _fight?.Invoke();

        /// <summary>
        /// He was put where he is, not walked there (into the saddle, whose rider counts as in the
        /// gate from farther off): if that is in the gate, it waits until he has stepped away.
        /// </summary>
        public void Settle(Vector3 feet, bool mounted) => _used = IsIn(transform.InverseTransformPoint(feet), mounted ? MountedDepth : Depth);

        private static bool IsIn(Vector3 local, float depth) => // +Z into the arena
            local.z < depth && Mathf.Abs(local.x) < HalfWidth && Mathf.Abs(local.y) < 2f;

        /// <summary>Tells the gate where the player is; true in the moment he walks into it.</summary>
        public bool Watch(Vector3 feet, bool mounted)
        {
            Vector3 local = transform.InverseTransformPoint(feet);
            float depth = mounted ? MountedDepth : Depth;
            if (IsIn(local, depth) && !_used)
            {
                _used = true;
                _enter?.Invoke();
                return true;
            }

            if (_used && (local.z > depth + 1f || Mathf.Abs(local.x) > HalfWidth + 0.5f))
            {
                _used = false;
            }

            return false;
        }
    }
}
