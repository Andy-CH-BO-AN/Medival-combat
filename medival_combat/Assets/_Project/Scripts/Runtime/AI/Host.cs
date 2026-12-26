using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// All the squads of a battle. It moves them on, lets them make their plans one after the other, a frame
    /// each, and hands out the few searches for a way that a frame has time for.
    /// </summary>
    [DefaultExecutionOrder(-20)] // before the men, who follow their squad
    public sealed class Host : MonoBehaviour
    {
        [Tooltip("Ways worked out for single men in one frame, at most.")]
        [SerializeField, Min(1)] private int waysPerFrame = 4;
        [Tooltip("Every squad makes a new plan after this long (s).")]
        [SerializeField, Min(0.1f)] private float planEvery = 1.5f;

        private readonly List<Squad> _squads = new List<Squad>();
        private readonly Queue<DuelistBrain> _asking = new Queue<DuelistBrain>();
        private int _next;
        private float _due;

        public IReadOnlyList<Squad> Squads => _squads;

        public Squad Raise(int side)
        {
            var squad = new Squad(side);
            _squads.Add(squad);
            return squad;
        }

        /// <summary>Nobody of it is left, and it is not counted any more.</summary>
        public void Dismiss(Squad squad) => _squads.Remove(squad);

        /// <summary>Puts these into squads of about ten, in the order given.</summary>
        public void Enlist(int side, IReadOnlyList<MeleeCombatant> men, int size = 10)
        {
            int squads = Mathf.Max(1, Mathf.RoundToInt(men.Count / (float)size));
            for (int s = 0, i = 0; s < squads; s++)
            {
                Squad squad = Raise(side);
                for (int end = men.Count * (s + 1) / squads; i < end; i++)
                {
                    men[i].Side = side;
                    if (men[i].TryGetComponent(out DuelistBrain brain))
                    {
                        brain.Host = this;
                        squad.Add(brain);
                    }
                }
            }
        }

        public int Standing(int side)
        {
            int n = 0;
            foreach (Squad squad in _squads)
            {
                n += squad.Side == side ? squad.Standing : 0;
            }

            return n;
        }

        /// <summary>He wants a way of his own; it comes when it is his turn.</summary>
        internal void AskTheWay(DuelistBrain man) => _asking.Enqueue(man);

        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Squads);
            float dt = Time.deltaTime;
            foreach (Squad squad in _squads)
            {
                squad.Count();
                squad.March(dt);
            }

            _due += dt * _squads.Count / planEvery;
            for (; _due >= 1f && _squads.Count > 0; _due -= 1f)
            {
                _next = (_next + 1) % _squads.Count;
                _squads[_next].Plan(_squads);
            }

            int ways = Mathf.Clamp(_asking.Count / 8, waysPerFrame, waysPerFrame * 3); // more when many go about on their own
            for (int i = 0; i < ways && _asking.Count > 0; i++)
            {
                DuelistBrain man = _asking.Dequeue();
                if (man != null)
                {
                    man.FindWay();
                }
            }
        }
    }
}
