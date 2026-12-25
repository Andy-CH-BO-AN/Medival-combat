using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.FortressLayout;

namespace MedievalCombat.Arena
{
    /// <summary>The rooms of the keep, as places where somebody is or is not.</summary>
    public sealed partial class Fortress
    {
        /// <summary>One room, in the keep's own space.</summary>
        public readonly struct Room
        {
            public readonly string Name;
            public readonly float Floor;
            private readonly Vector2 _from, _to, _door;

            public Room(string name, float floor, Vector2 from, Vector2 to, Vector2 door) => (Name, Floor, _from, _to, _door) = (name, floor, from, to, door);

            /// <summary>The way in from the rest of the keep.</summary>
            public Vector3 Door => L.Keep.ToWorld(_door.x, Floor, _door.y);

            /// <summary>Somebody with his feet here is in it.</summary>
            public bool Holds(Vector3 at)
            {
                Vector3 p = Quaternion.Inverse(L.Keep.Rotation) * (at - L.Keep.Position);
                return p.y > Floor - 0.5f && p.y < Floor + 3f && p.x > _from.x && p.x < _to.x && p.z > _from.y && p.z < _to.y;
            }

            /// <summary>From here to its furthest corner (m).</summary>
            public float Reach(Vector3 from)
            {
                float reach = 0f;
                foreach (float x in new[] { _from.x, _to.x })
                {
                    foreach (float z in new[] { _from.y, _to.y })
                    {
                        reach = Mathf.Max(reach, Vector3.Distance(L.Keep.ToWorld(x, Floor, z), from));
                    }
                }

                return reach;
            }

            /// <summary>Spots all over its floor, those furthest from the door first; furniture may stand on some.</summary>
            public List<Vector3> Spots()
            {
                const float margin = 0.45f, apart = 0.6f;
                var spots = new List<Vector3>();
                for (float x = _from.x + margin; x < _to.x - margin + 0.01f; x += apart)
                {
                    for (float z = _from.y + margin; z < _to.y - margin + 0.01f; z += apart)
                    {
                        spots.Add(L.Keep.ToWorld(x, Floor, z));
                    }
                }

                Vector3 door = Door;
                spots.Sort((a, b) => (b - door).sqrMagnitude.CompareTo((a - door).sqrMagnitude));
                return spots;
            }
        }

        private const float HallWall = HallEnd - Partition * 0.5f, NorthWall = NorthRooms + Partition * 0.5f, SouthWall = NorthRooms - Partition * 0.5f,
            WestWall = Between - Partition * 0.5f, EastWall = Between + Partition * 0.5f;

        /// <summary>All but the stair hall.</summary>
        public static readonly Room[] Rooms =
        {
            new Room("Great hall", KeepGround, new Vector2(-RoomX, -RoomZ), new Vector2(HallWall, SouthWall), new Vector2(DoorX, -RoomZ)),
            new Room("Kitchen", KeepGround, new Vector2(-RoomX, NorthWall), new Vector2(WestWall, RoomZ), new Vector2(-5.4f, NorthRooms)),
            new Room("Armoury", KeepGround, new Vector2(EastWall, NorthWall), new Vector2(HallWall, RoomZ), new Vector2(2.5f, NorthRooms)),
            new Room("Council room", KeepUpper, new Vector2(EastWall, -RoomZ), new Vector2(HallWall, SouthWall), new Vector2(HallEnd, -5.4f)),
            new Room("Bedchamber", KeepUpper, new Vector2(-RoomX, -RoomZ), new Vector2(WestWall, SouthWall), new Vector2(Between, -4.7f)),
            new Room("Chapel", KeepUpper, new Vector2(-RoomX, NorthWall), new Vector2(WestWall, RoomZ), new Vector2(-5.4f, NorthRooms)),
            new Room("Scribe's room", KeepUpper, new Vector2(EastWall, NorthWall), new Vector2(HallWall, RoomZ), new Vector2(HallEnd, 4.6f)),
        };

        /// <summary>Within the walls of the keep, on whatever floor.</summary>
        public static bool IsInKeep(Vector3 at)
        {
            Vector3 p = Quaternion.Inverse(L.Keep.Rotation) * (at - L.Keep.Position);
            return Mathf.Abs(p.x) < RoomX && Mathf.Abs(p.z) < RoomZ;
        }

        /// <summary>Looks of people who live here and are no soldiers.</summary>
        public GameObject[] Servants => kit.servants;
    }
}
