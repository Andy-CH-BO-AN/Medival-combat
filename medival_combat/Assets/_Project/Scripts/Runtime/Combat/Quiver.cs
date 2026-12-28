using System;

namespace MedievalCombat.Combat
{
    /// <summary>The arrows somebody has, of each kind, and which kind he takes next.</summary>
    public sealed class Quiver
    {
        /// <summary>As a number of arrows: they never run out.</summary>
        public const int Endless = -1;

        private readonly int[] _left;
        private readonly int[] _full;
        private readonly Action _spent;
        private ArrowKind _nocked;

        /// <param name="left">How many of each kind, by its number. It is this very list that gets shorter.</param>
        /// <param name="spent">Told after every arrow that is gone for good.</param>
        public Quiver(int[] left, Action spent = null)
        {
            if (left == null || left.Length != ArrowRules.Kinds)
            {
                throw new ArgumentException("one number for each kind of arrow", nameof(left));
            }

            (_left, _full, _spent) = (left, (int[])left.Clone(), spent);
        }

        /// <summary>Where nobody counts: the arena, dummies, tests.</summary>
        public static Quiver WithoutEnd(bool allKinds = false) => new Quiver(new[] { Endless, allKinds ? Endless : 0 });

        /// <summary>What a man who is no player brings: a sheaf of plain ones; the best have some bodkins among them.</summary>
        public static Quiver Of(SoldierTier tier) => new Quiver(tier >= SoldierTier.Elite ? new[] { 16, 8 } : new[] { 24, 0 });

        /// <summary>How many he has of this kind, or <see cref="Endless"/>.</summary>
        public int Left(ArrowKind kind) => _left[(int)kind];
        public bool Has(ArrowKind kind) => Left(kind) != 0;
        public bool IsEmpty => Kinds == 0;
        /// <summary>He has more than one kind to choose from.</summary>
        public bool HasChoice => Kinds > 1;

        private int Kinds
        {
            get
            {
                int kinds = 0;
                foreach (int left in _left)
                {
                    kinds += left != 0 ? 1 : 0;
                }

                return kinds;
            }
        }

        /// <summary>The kind on the string, or that goes there next: the one he chose, as long as there are any of it.</summary>
        public ArrowKind Nocked
        {
            get
            {
                int other = Has(_nocked) ? -1 : Array.FindIndex(_left, n => n != 0);
                return other < 0 ? _nocked : (ArrowKind)other;
            }
        }

        /// <summary>The next kind he has, for one key that goes round.</summary>
        public ArrowKind Next
        {
            get
            {
                var now = Nocked;
                for (int i = 1; i < _left.Length; i++)
                {
                    var next = (ArrowKind)(((int)now + i) % _left.Length);
                    if (Has(next))
                    {
                        return next;
                    }
                }

                return now;
            }
        }

        internal void Choose(ArrowKind kind) => _nocked = kind;

        /// <summary>The nocked arrow is gone.</summary>
        internal ArrowKind Spend()
        {
            ArrowKind kind = Nocked;
            if (_left[(int)kind] > 0)
            {
                _left[(int)kind]--;
                _spent?.Invoke();
            }

            return kind;
        }

        /// <summary>As full again as it was at first.</summary>
        public void Refill() => _full.CopyTo(_left, 0);
    }
}
