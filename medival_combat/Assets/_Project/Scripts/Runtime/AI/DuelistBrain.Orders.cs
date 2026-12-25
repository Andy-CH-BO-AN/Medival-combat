using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The duelist whose squad is under orders (<see cref="Squad.Order"/>). He fights round where it stands
    /// (<see cref="Squad.IsOutOfBounds"/>), and when it goes away without him he breaks off and follows.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>So far from his place he breaks off a fight (m): on foot, with a bow and in the saddle, who rides out and turns; and so near to it he looks round again.</summary>
        private const float FootStrays = 10f, BowStrays = 8f, RidingStrays = 30f, FootBack = 3f, RidingBack = 10f;
        /// <summary>Under orders he gallops while he is further than this from where he is to be (m).</summary>
        private const float GallopsBack = 12f;
        /// <summary>An archer under orders shoots within this of his place (m).</summary>
        private const float ShootsWithin = 1.5f;

        private bool _breaksOff;

        private bool UnderOrders => Squad != null && Squad.Order != SquadOrder.None && Station == null;

        /// <summary>His squad is too far away: he leaves whom he fights and goes after it.</summary>
        private bool BreaksOff()
        {
            if (!UnderOrders)
            {
                return _breaksOff = false;
            }

            bool riding = Mine != null;
            float off = Flat(Squad.PlaceOf(this) - transform.position).magnitude;
            return _breaksOff = off > (_breaksOff ? riding ? RidingBack : FootBack : riding ? RidingStrays : _self.HasBow ? BowStrays : FootStrays);
        }

        /// <returns>True: with nobody close to him he keeps to his place, and shoots from there.</returns>
        private bool ShootsFromTheRanks()
        {
            if (!UnderOrders || Distance < archerNear)
            {
                return false;
            }

            Vector3 off = Flat(Squad.PlaceOf(this) - transform.position);
            if (off.sqrMagnitude > ShootsWithin * ShootsWithin)
            {
                Vector3 step = transform.InverseTransformDirection(off.normalized);
                Walk(new Vector2(step.x, step.z), false);
                return true;
            }

            Walk(new Vector2(_friendInWay ? _dodge * 0.6f : 0f, 0f), false); // out from behind him
            return true;
        }
    }
}
