using System.Collections.Generic;
using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// Something in the arena that can be used by looking at it: a weapon on its rack, a man in the
    /// line, the gong, a gate. Its name shows only while it is looked at. E takes it for yourself,
    /// F gives it to your opponent; either may be missing.
    /// </summary>
    public abstract class Spot : MonoBehaviour
    {
        private static readonly List<Spot> Everything = new List<Spot>();

        /// <summary>Every spot that is switched on.</summary>
        public static IReadOnlyList<Spot> All => Everything;

        /// <summary>The middle of what is looked at (world).</summary>
        public virtual Vector3 Point => transform.position;
        /// <summary>How large it is to the eye (m), and from how far it can be used (m).</summary>
        public virtual float Size => 0.3f;
        public virtual float Reach => 4f;
        /// <summary>How far above <see cref="Point"/> its name stands (m).</summary>
        public virtual float NameHeight => Size + 0.25f;

        /// <summary>Its name, large.</summary>
        public abstract string Title { get; }
        /// <summary>A few words more, or null.</summary>
        public virtual string Trait => null;
        /// <summary>For a soldier: how strong he is and what he wears.</summary>
        public virtual SoldierCard? Card => null;
        /// <summary>What E does, or null when it does nothing.</summary>
        public virtual string MineVerb => null;
        /// <summary>What F does, or null.</summary>
        public virtual string TheirVerb => null;
        /// <summary>Striking with it in the crosshair, from however far, does the same as F.</summary>
        public virtual bool StrikePicks => false;
        /// <summary>It is far off among other things: only while nothing stands before it.</summary>
        public virtual bool NeedsSight => false;

        public virtual void UseMine()
        {
        }

        public virtual void UseTheirs()
        {
        }

        protected virtual void OnEnable() => Everything.Add(this);

        protected virtual void OnDisable() => Everything.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => Everything.Clear(); // statics survive when domain reload is off
    }
}
