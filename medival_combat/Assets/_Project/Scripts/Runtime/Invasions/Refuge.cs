using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Invasions
{
    /// <summary>Where some of the senators have gone to hide, and who of them is left there.</summary>
    public sealed class Refuge
    {
        public readonly string Name;
        /// <summary>The middle of where they stand, and the way to the door.</summary>
        public readonly Vector3 Place, Facing;
        /// <summary>The nearest place before it that a rider gets to; from there on they go on foot.</summary>
        public readonly Vector3 Before;
        public readonly int Quota;
        /// <summary>In the arena itself: when nobody is left anywhere else, all fall back there.</summary>
        public readonly bool IsLast;

        private Refuge(string name, int quota, Vector3 place, Vector3 facing, Vector3 before, bool last = false) =>
            (Name, Quota, Place, Facing, Before, IsLast) = (name, quota, place, facing.normalized, before, last);

        /// <summary>Those who hide here; null: nobody has been put here.</summary>
        public Squad Senators { get; internal set; }
        /// <summary>Who of them is there now: some may have been led away, or here.</summary>
        internal readonly List<DuelistBrain> There = new List<DuelistBrain>();
        public int Left => There.Count;

        /// <summary>The four of them, empty.</summary>
        public static List<Refuge> All()
        {
            Post temple = Posts.Of("temple"), basilica = Posts.Of("basilica"), baths = Posts.Of("baths");
            Vector3 box = Colosseum.ImperialBox;
            // Into the arena by a tunnel, and from the edge of the sand up the stairs and round behind the seats.
            Vector3 tunnel = L.Point(L.ExitTunnelDegrees[0] * Mathf.Deg2Rad, 0f);
            return new List<Refuge>
            {
                new Refuge("會堂", 8, new Vector3(Colosseum.BasilicaMiddle.x, basilica.Place.y, Colosseum.BasilicaMiddle.z), basilica.Facing, basilica.Before),
                new Refuge("大神廟", 6, temple.Place - temple.Facing * 14f, temple.Facing, temple.Before),
                new Refuge("浴場", 6, baths.Place - baths.Facing * 4.6f, baths.Facing, baths.Before),
                new Refuge("皇帝包廂", 10, box, Vector3.back, new Vector3(tunnel.x, 0f, tunnel.z) * 0.86f, last: true),
            };
        }
    }
}
