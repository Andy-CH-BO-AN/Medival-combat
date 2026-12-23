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
        private Func<string> _says;

        /// <param name="says">A few words on what is behind it.</param>
        public void Configure(string title, Func<string> says, Action enter)
        {
            _title = title;
            _says = says;
            _enter = enter;
        }

        public override Vector3 Point => transform.position + Vector3.up * 1.3f;
        public override float Size => 1.5f;
        public override float Reach => 70f;
        public override float NameHeight => 1.6f;
        public override string Title => _title;
        public override string Trait => _says?.Invoke();
        public override string MineVerb => "過去";
        public override void UseMine() => _enter?.Invoke();

        /// <summary>Tells the gate where the player is; true in the moment he walks into it.</summary>
        public bool Watch(Vector3 feet, bool mounted)
        {
            Vector3 local = transform.InverseTransformPoint(feet); // +Z into the arena
            float depth = mounted ? MountedDepth : Depth;
            bool inside = local.z < depth && Mathf.Abs(local.x) < HalfWidth && Mathf.Abs(local.y) < 2f;
            if (inside && !_used)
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
