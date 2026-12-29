using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>A duel in the open arena: whoever walks into a gate has left it, and the tunnels do not lead on.</summary>
    public sealed partial class Colosseum
    {
        /// <summary>The scene whose arena keeps its gates shut as it wakes, for a battle, or null.</summary>
        public static string StaysShutIn { get; set; }

        /// <summary>From the face of the wall to where a tunnel is barred (m): room for a rider to get his mount's middle past the wall.</summary>
        private const float BarredAt = 3f;

        /// <summary>Unseen walls a little way into the two tunnels. (The gates of the sand end at their doors.)</summary>
        public void BarTheTunnels()
        {
            const float thick = 0.4f, height = L.PodiumHeight - 0.1f; // below the floor of the terrace
            foreach (float degrees in L.ExitTunnelDegrees)
            {
                var bay = new Bay(degrees * Mathf.Deg2Rad, 0f);
                var go = new GameObject("Barred") { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
                go.transform.SetParent(_generated, false);
                go.transform.localPosition = bay.At(0f, height * 0.5f, BarredAt + thick * 0.5f);
                go.transform.localRotation = Quaternion.LookRotation(bay.Out);
                go.AddComponent<BoxCollider>().size = new Vector3(L.TunnelHalfWidth * 2f + 0.4f, height, thick);
                go.AddComponent<InvisibleWall>();
            }
        }

        /// <summary>In a gate, a tunnel or under the stands: neither on the sand (with the stairs along its wall) nor up among the seats.</summary>
        public bool HasLeftTheSand(Vector3 place)
        {
            const float within = 0.3f; // past the wall: nobody who only leans on it gets there
            Vector3 local = transform.InverseTransformPoint(place);
            C.Locate(local.x, local.z, out _, out float d);
            return d > within && !IsInTheStands(local);
        }
    }
}
