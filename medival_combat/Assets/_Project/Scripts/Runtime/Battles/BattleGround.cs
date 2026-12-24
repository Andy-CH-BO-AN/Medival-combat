using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// Where the two sides draw up on each field. Yours: the south of the grassland, the west end of the
    /// colosseum, the market inside a town, the yard of the fortress. Theirs: across from it, or on the
    /// roads outside the town or the fortress, a squad to each gate in turn.
    /// </summary>
    public static class BattleGround
    {
        private const float FootRoom = 1.7f, RidingRoom = 4f;
        private static readonly int[] MedievalGates = { 0, 1, 3 }; // not the one over the river

        /// <summary>The part of the scene that is fought over.</summary>
        public static Bounds Of(DuelField field) => field switch
        {
            DuelField.Colosseum => new Bounds(new Vector3(0f, 3f, 0f), new Vector3(70f, 12f, 50f)),
            DuelField.MedievalTown => new Bounds(new Vector3(0f, 5f, 0f), new Vector3(180f, 60f, 180f)),
            DuelField.VikingTown => new Bounds(new Vector3(-40f, 5f, 30f), new Vector3(240f, 60f, 240f)),
            DuelField.Fortress => new Bounds(new Vector3(0f, 5f, 0f), new Vector3(230f, 60f, 230f)),
            _ => new Bounds(new Vector3(0f, 10f, 0f), new Vector3(340f, 60f, 340f)),
        };

        /// <summary>The middle of a squad's front rank, and the way it looks.</summary>
        public static (Vector3 at, Vector3 facing) Front(DuelField field, bool mine, int squad, int squads)
        {
            switch (field)
            {
                case DuelField.Grassland:
                {
                    (float across, int row) = Line(squad, squads, 5, 24f);
                    float side = mine ? -1f : 1f;
                    return (new Vector3(-across * side, 0f, side * (50f + row * 14f)), Vector3.back * side);
                }

                case DuelField.Colosseum:
                {
                    (float across, int row) = Line(squad, squads, 3, 9.5f);
                    float side = mine ? -1f : 1f;
                    return (new Vector3(side * (14f + row * 4f), 0f, across), Vector3.left * side);
                }

                case DuelField.MedievalTown when !mine:
                {
                    float theta = MedievalTownLayout.Gates[MedievalGates[squad % MedievalGates.Length]].AngleDeg * Mathf.Deg2Rad;
                    return (MedievalTownLayout.PalisadePoint(theta, 12f + squad / MedievalGates.Length * 8f), -MedievalTownLayout.PalisadeNormal(theta));
                }

                case DuelField.VikingTown when !mine:
                {
                    Vector2 gate = TownLayout.Gates[(squad + 1) % TownLayout.Gates.Length];
                    Vector3 outward = squad % 2 == 0 ? new Vector3(-0.15f, 0f, 1f).normalized : Vector3.left;
                    return (new Vector3(gate.x, 0f, gate.y) + outward * (12f + squad / 2 * 8f), -outward);
                }

                case DuelField.Fortress:
                {
                    FortressLayout.Gate gate = FortressLayout.Gates[squad % FortressLayout.Gates.Length];
                    int row = squad / FortressLayout.Gates.Length;
                    Vector3 outward = gate.Rotation * Vector3.forward;
                    return mine
                        ? (gate.Position.normalized * (6f - row * 4.5f), outward) // in the yard, each squad before its gate
                        : (gate.Out(18f + row * 8f), -outward); // beyond the ditch and its stakes
                }

                default:
                {
                    (float across, int row) = Line(squad, squads, 3, 8f);
                    return (new Vector3(across, 0f, 1f - row * 5f), Vector3.forward); // clear of the stalls in front
                }
            }
        }

        /// <summary>Squads side by side, and behind each other once a line is full.</summary>
        private static (float across, int row) Line(int squad, int squads, int abreast, float apart)
        {
            int row = squad / abreast;
            int inRow = Mathf.Min(abreast, squads - row * abreast);
            return ((squad % abreast - (inRow - 1) * 0.5f) * apart, row);
        }

        /// <summary>
        /// Places for this many in ranks behind the front, each on ground that can be walked (or ridden) to
        /// from there, and none on top of another in <paramref name="taken"/>, to which they are added. Where the
        /// front itself lies off the field, they stand as much nearer to <paramref name="towards"/>.
        /// </summary>
        public static List<Vector3> Ranks(NavGround ground, Vector3 front, Vector3 facing, Vector3 towards, int count, bool riding, List<Vector3> taken)
        {
            float room = riding ? RidingRoom : FootRoom;
            const int files = 5;
            var places = new List<Vector3>();
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            Vector3 goal = Above(towards), start = front;
            for (int i = 0; i < 12; i++)
            {
                if (ground.TryPlace(Above(front + facing * (i * 4f)), riding, out start) && ground.IsReachable(start, goal, riding))
                {
                    break;
                }
            }

            // Rank by rank to the back; where that runs into a wall, further out to the sides and forward.
            for (int wider = 0; wider < 8 && places.Count < count; wider++)
            {
                for (int rank = -wider * 2; rank < 20 && places.Count < count; rank++)
                {
                    for (int file = -wider * 2; file < files + wider * 2 && places.Count < count; file++)
                    {
                        Vector3 wanted = start + right * ((file - (files - 1) * 0.5f) * room) - facing * (rank * room);
                        if (rank * room > (wider + 1) * 12f || !ground.TryPlace(wanted, riding, out Vector3 place, 1.5f)
                            || IsTaken(place, taken, room * 0.7f) || !ground.IsReachable(start, place, riding))
                        {
                            continue;
                        }

                        places.Add(place);
                        taken.Add(place);
                    }
                }
            }

            while (places.Count < count)
            {
                places.Add(start); // no room at all: they push each other apart
            }

            return places;
        }

        private static bool IsTaken(Vector3 place, List<Vector3> taken, float room)
        {
            foreach (Vector3 other in taken)
            {
                if ((other - place).sqrMagnitude < room * room)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>On the ground there, whatever its height.</summary>
        public static Vector3 Above(Vector3 at) =>
            Physics.Raycast(at + Vector3.up * 60f, Vector3.down, out RaycastHit hit, 90f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.point
                : at;
    }
}
