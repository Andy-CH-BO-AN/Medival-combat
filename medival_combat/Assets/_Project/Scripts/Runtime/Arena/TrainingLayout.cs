using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The grassland training ground: the same 400 × 400 m field as <see cref="GrasslandLayout"/>,
    /// with the spawn, the duel ring and the 0–110 m shooting lane pressed flat so a target at
    /// 100 m stays in sight. Trees and bushes are cleared from that lane and from the middle of
    /// the field; grass stays, and the distant woods stay round the outside.
    ///
    /// The 0 m milestone, shooting rail, target rows, distance posts, weapon and shield
    /// racks, the paddock of mounts, the rope duel ring with its instructors, the melee
    /// posts and the five lesson boards stand on the points below.
    /// </summary>
    public static class TrainingLayout
    {
        /// <summary>The packed earth of the flattened yard (m).</summary>
        public const float FlatHeight = 1.6f;
        /// <summary>How far the flatten fades back into the rolling field (m).</summary>
        public const float FlattenBlend = 10f;
        /// <summary>Shooting lane runs from the 0 m line to this far along +Z.</summary>
        public const float LaneFrom = 0f;
        public const float LaneTo = 110f;
        /// <summary>Half-width of the three-target rows (centre, left, right).</summary>
        public const float LaneHalfWidth = 10f;
        /// <summary>A horse lane sits on +X of the shooting lane, for mounted archery.</summary>
        public const float HorseLaneFrom = 12f;
        public const float HorseLaneTo = 22f;
        public const float DuelRadius = 12f;
        /// <summary>Trees and bushes stay out of this radius of the origin.</summary>
        public const float ClearedCentre = 72f;
        /// <summary>Woods from this reach outward are the distant ring, always kept.</summary>
        public const float DistantTreesFrom = 165f;

        /// <summary>Where the player appears, looking down the shooting lane.</summary>
        public static readonly Vector3 Spawn = new Vector3(0f, 0f, -8f);
        /// <summary>The 0 m line, in front of the spawn.</summary>
        public static readonly Vector3 Zero = new Vector3(0f, 0f, 0f);
        /// <summary>The weathered milestone, just left of the lane and behind the shooting rail.</summary>
        public static readonly Vector3 Milestone = new Vector3(-2.3f, 0f, -0.45f);
        /// <summary>Shooting rail sits on the 0 m line; standing behind it is 0 m.</summary>
        public const float RailZ = 0f;
        public const float RailFromX = -10f;
        public const float RailToX = 10f;
        /// <summary>First target row, then every <see cref="TargetStep"/> metres to <see cref="TargetLast"/>.</summary>
        public const float TargetFirst = 10f;
        public const float TargetLast = 100f;
        public const float TargetStep = 10f;
        /// <summary>Left, centre and right of each row, metres across the lane.</summary>
        public static readonly float[] TargetAcross = { -4f, 0f, 4f };
        /// <summary>Distance posts stand on −X of each row, clear of the horse path.</summary>
        public const float DistancePostX = -12.2f;
        public const int TargetRows = 10;
        public const int TargetCount = TargetRows * 3;
        /// <summary>Weapon racks, on −X of the milestone.</summary>
        public static readonly Vector3 WeaponRacks = new Vector3(-8f, 0f, -2f);
        /// <summary>Shield racks, beside the weapon racks.</summary>
        public static readonly Vector3 ShieldRacks = new Vector3(-8f, 0f, -6f);
        /// <summary>The middle of the mount stalls, further on −X.</summary>
        public static readonly Vector3 MountStalls = new Vector3(-18f, 0f, -4f);
        /// <summary>How many mounts stand in the paddock.</summary>
        public const int MountCount = 9;
        /// <summary>Width of one stall along the paddock rail (m).</summary>
        public const float StallWidth = 2.05f;
        /// <summary>How far behind the stall line the back fence stands (m).</summary>
        public const float PaddockBack = 2.1f;
        /// <summary>How far in front of the stall line the tying rail stands (m).</summary>
        public const float PaddockRail = 1.85f;
        /// <summary>How far past the end stalls the side fences stand (m).</summary>
        public const float PaddockSide = 1.15f;
        /// <summary>Melee posts and sparring, between the spawn and the duel ring.</summary>
        public static readonly Vector3 Melee = new Vector3(10f, 0f, -6f);
        /// <summary>The rope duel ring, on +X of the milestone.</summary>
        public static readonly Vector3 DuelRing = new Vector3(28f, 0f, 4f);
        /// <summary>Wooden posts round the rope ring.</summary>
        public const int DuelPosts = 16;
        /// <summary>How far outside the rope the instructors stand (m).</summary>
        public const float InstructorStandOut = 2.4f;
        /// <summary>Spacing of the three instructors along the near side of the ring (m).</summary>
        public const float InstructorSpacing = 2.3f;
        /// <summary>Lesson boards, just behind the milestone on the spawn side.</summary>
        public static readonly Vector3 LessonBoards = new Vector3(4f, 0f, -3f);
        /// <summary>How many lesson boards stand by the milestone.</summary>
        public const int LessonCount = 5;
        /// <summary>Spacing of the lesson boards (m).</summary>
        public const float LessonSpacing = 1.35f;
        /// <summary>Melee posts around <see cref="Melee"/>.</summary>
        public const int MeleePosts = 3;

        public static float Height(float x, float z)
        {
            float rolling = GrasslandLayout.Height(x, z);
            return Mathf.Lerp(rolling, FlatHeight, Flatten(x, z));
        }

        public static Vector3 OnGround(float x, float z) => new Vector3(x, Height(x, z), z);

        /// <summary>How fully this place is pressed to <see cref="FlatHeight"/>: 1 on the yard, 0 on the open field.</summary>
        public static float Flatten(float x, float z)
        {
            float spawn = Disk(x, z, Spawn.x, Spawn.z, 14f);
            float duel = Disk(x, z, DuelRing.x, DuelRing.z, DuelRadius + 4f);
            float lane = Lane(x, z);
            return Mathf.Max(spawn, Mathf.Max(duel, lane));
        }

        /// <summary>True where a trunk or a bush would hide the lane or crowd the yard.</summary>
        public static bool ClearsPlants(float x, float z)
        {
            if (GrasslandLayout.Reach(x, z) >= DistantTreesFrom)
            {
                return false;
            }

            if (new Vector2(x, z).magnitude < ClearedCentre)
            {
                return true;
            }

            if (Disk(x, z, DuelRing.x, DuelRing.z, DuelRadius + 8f) > 0f)
            {
                return true;
            }

            const float Margin = 8f;
            float laneMinX = -LaneHalfWidth - Margin;
            float laneMaxX = HorseLaneTo + Margin;
            return x >= laneMinX && x <= laneMaxX && z >= LaneFrom - Margin && z <= LaneTo + Margin;
        }

        /// <summary>The field's plants, minus those cleared from the lane and the middle, stood on the training ground.</summary>
        public static List<GrasslandLayout.Plant> Plants(int seed = 1066)
        {
            var kept = new List<GrasslandLayout.Plant>();
            foreach (GrasslandLayout.Plant plant in GrasslandLayout.Plants(seed))
            {
                if (ClearsPlants(plant.Position.x, plant.Position.z))
                {
                    continue;
                }

                kept.Add(new GrasslandLayout.Plant(plant.Kind, OnGround(plant.Position.x, plant.Position.z), plant.Yaw, plant.Scale));
            }

            return kept;
        }

        /// <summary>A point on the shooting lane, <paramref name="metres"/> from the 0 m line.</summary>
        public static Vector3 OnLane(float metres, float x = 0f) => OnGround(x, LaneFrom + metres);

        /// <summary>The three straw targets of the row at <paramref name="metres"/>, left then centre then right.</summary>
        public static Vector3[] TargetsAt(int metres)
        {
            var spots = new Vector3[TargetAcross.Length];
            for (int i = 0; i < TargetAcross.Length; i++)
            {
                spots[i] = OnLane(metres, TargetAcross[i]);
            }

            return spots;
        }

        /// <summary>The wooden distance post beside the row at <paramref name="metres"/>.</summary>
        public static Vector3 DistancePostAt(int metres) => OnLane(metres, DistancePostX);

        /// <summary>The middle of the riding path beside the shooting lane.</summary>
        public static float HorseLaneCentre => (HorseLaneFrom + HorseLaneTo) * 0.5f;

        /// <summary>The weapon rack, stood on the flattened yard.</summary>
        public static Vector3 WeaponRackAt => OnGround(WeaponRacks.x, WeaponRacks.z);

        /// <summary>The shield rack, stood on the flattened yard.</summary>
        public static Vector3 ShieldRackAt => OnGround(ShieldRacks.x, ShieldRacks.z);

        /// <summary>Stall <paramref name="index"/> of <paramref name="count"/>, counted from 0, along the paddock.</summary>
        public static Vector3 MountStallAt(int index, int count = MountCount)
        {
            float z = MountStalls.z + (index - (count - 1) * 0.5f) * StallWidth;
            return OnGround(MountStalls.x, z);
        }

        /// <summary>The yaw a paddock mount stands at: nose toward the tying rail, on +X.</summary>
        public const float MountStallYaw = 90f;

        /// <summary>The rope duel ring, stood on the flattened yard.</summary>
        public static Vector3 DuelRingAt => OnGround(DuelRing.x, DuelRing.z);

        /// <summary>A post of the rope ring, counted from 0, starting on +X and going round.</summary>
        public static Vector3 DuelPostAt(int index, int count = DuelPosts)
        {
            float a = index * Mathf.PI * 2f / count;
            return OnGround(DuelRing.x + Mathf.Cos(a) * DuelRadius, DuelRing.z + Mathf.Sin(a) * DuelRadius);
        }

        /// <summary>Where instructor <paramref name="index"/> of three stands, on the spawn side of the ring.</summary>
        public static Vector3 InstructorStandAt(int index)
        {
            Vector3 ring = DuelRingAt;
            Vector3 spawn = OnGround(Spawn.x, Spawn.z);
            Vector3 outward = spawn - ring;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.left;
            Vector3 along = Vector3.Cross(Vector3.up, outward);
            float side = (index - 1) * InstructorSpacing;
            Vector3 at = ring + outward * (DuelRadius + InstructorStandOut) + along * side;
            return OnGround(at.x, at.z);
        }

        /// <summary>The yaw an instructor stands at: facing the spawn.</summary>
        public static float InstructorYaw(int index)
        {
            Vector3 at = InstructorStandAt(index);
            Vector3 spawn = OnGround(Spawn.x, Spawn.z);
            Vector3 look = spawn - at;
            look.y = 0f;
            return look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look).eulerAngles.y : 180f;
        }

        /// <summary>Lesson board <paramref name="index"/> of five, counted from 0, beside the milestone.</summary>
        public static Vector3 LessonBoardAt(int index)
        {
            float x = LessonBoards.x + (index - (LessonCount - 1) * 0.5f) * LessonSpacing;
            return OnGround(x, LessonBoards.z);
        }

        /// <summary>A melee post around <see cref="Melee"/>, counted from 0.</summary>
        public static Vector3 MeleePostAt(int index)
        {
            float x = Melee.x + (index - (MeleePosts - 1) * 0.5f) * 2.2f;
            return OnGround(x, Melee.z);
        }

        /// <summary>The sparring partner beside the melee posts.</summary>
        public static Vector3 SparringAt => OnGround(Melee.x + 4.2f, Melee.z - 1.4f);

        /// <summary>Faces a rack toward the spawn, so its row runs across the view from there.</summary>
        public static Quaternion FaceSpawn(Vector3 at)
        {
            Vector3 spawn = OnGround(Spawn.x, Spawn.z);
            Vector3 look = spawn - at;
            look.y = 0f;
            return look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look) : Quaternion.identity;
        }

        private static float Disk(float x, float z, float cx, float cz, float radius)
        {
            float d = new Vector2(x - cx, z - cz).magnitude;
            return 1f - Smooth(radius, radius + FlattenBlend, d);
        }

        private static float Lane(float x, float z)
        {
            float along = 1f;
            if (z < LaneFrom)
            {
                along = 1f - Smooth(0f, FlattenBlend, LaneFrom - z);
            }
            else if (z > LaneTo)
            {
                along = 1f - Smooth(0f, FlattenBlend, z - LaneTo);
            }

            float across = 1f;
            float minX = -LaneHalfWidth;
            float maxX = HorseLaneTo;
            if (x < minX)
            {
                across = 1f - Smooth(0f, FlattenBlend, minX - x);
            }
            else if (x > maxX)
            {
                across = 1f - Smooth(0f, FlattenBlend, x - maxX);
            }

            return along * across;
        }

        private static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
