using MedievalCombat.Combat;
using UnityEditor;
using UnityEngine;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// The duel arena's plan: an ellipse of sand (semi-axes 30 × 20 m, major axis on X) ringed by
    /// a 2.6 m stone podium wall. The Imperial box will face the arena from +Z, the main gate
    /// from -Z. This first pass is the playable floor and wall; the stands, facade and statues
    /// build on the same numbers.
    /// </summary>
    public static class ColosseumBuilder
    {
        public const float ArenaA = 30f;
        public const float ArenaB = 20f;
        public const float PodiumHeight = 2.6f;
        public const float PodiumWallThickness = 0.45f;
        public const int Sectors = 96;

        public static void Build(Transform root)
        {
            Material sand = GameScenesBuilder.Material("M_Sand");
            Material stone = GameScenesBuilder.Material("M_Stone");

            // Sand floor: a flattened cylinder carries both look and collision.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "ArenaSand";
            floor.transform.SetParent(root, false);
            floor.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            floor.transform.localScale = new Vector3(ArenaA * 2f + 4f, 0.25f, ArenaB * 2f + 4f);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            var floorCollider = floor.AddComponent<BoxCollider>();
            floorCollider.size = new Vector3(1f, 2f, 1f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = sand;
            floor.AddComponent<Surface>().Kind = SurfaceKind.Dirt;
            GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.BatchingStatic);

            // Podium wall: one box per sector, tangent to the ellipse.
            var wall = new GameObject("PodiumWall").transform;
            wall.SetParent(root, false);
            for (int i = 0; i < Sectors; i++)
            {
                float t0 = i * Mathf.PI * 2f / Sectors;
                float t1 = (i + 1) * Mathf.PI * 2f / Sectors;
                Vector3 a = Point(t0, PodiumWallThickness * 0.5f);
                Vector3 b = Point(t1, PodiumWallThickness * 0.5f);
                var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                piece.name = $"Wall_{i:00}";
                piece.transform.SetParent(wall, false);
                piece.transform.localPosition = (a + b) * 0.5f + Vector3.up * PodiumHeight * 0.5f;
                piece.transform.localRotation = Quaternion.LookRotation(b - a, Vector3.up);
                piece.transform.localScale = new Vector3(PodiumWallThickness, PodiumHeight, Vector3.Distance(a, b) + 0.05f);
                piece.GetComponent<MeshRenderer>().sharedMaterial = stone;
                GameObjectUtility.SetStaticEditorFlags(piece, StaticEditorFlags.BatchingStatic);
            }
        }

        /// <summary>Point on the arena ellipse at parameter <paramref name="theta"/>, pushed <paramref name="d"/> metres outward.</summary>
        public static Vector3 Point(float theta, float d)
        {
            float c = Mathf.Cos(theta), s = Mathf.Sin(theta);
            Vector2 n = new Vector2(c / ArenaA, s / ArenaB).normalized;
            return new Vector3(ArenaA * c + n.x * d, 0f, ArenaB * s + n.y * d);
        }

        /// <summary>Unit outward normal of the ellipse at <paramref name="theta"/>.</summary>
        public static Vector3 Normal(float theta)
        {
            Vector2 n = new Vector2(Mathf.Cos(theta) / ArenaA, Mathf.Sin(theta) / ArenaB).normalized;
            return new Vector3(n.x, 0f, n.y);
        }
    }
}
