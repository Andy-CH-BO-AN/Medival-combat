using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>Makes an arrow's mesh: its tip at the origin, pointing along +Z; submeshes wood, steel, feathers.</summary>
    public static class ArrowModel
    {
        private const float ShaftRadius = 0.0045f;

        public static void Fill(Mesh mesh, ArrowKind kind, float length)
        {
            var vertices = new List<Vector3>();
            var parts = new[] { new List<int>(), new List<int>(), new List<int>() };

            // Each triangle has its own vertices: crisp facets.
            void Triangle(int part, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f;
                parts[part].Add(vertices.Count);
                parts[part].Add(vertices.Count + (flip ? 2 : 1));
                parts[part].Add(vertices.Count + (flip ? 1 : 2));
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
            }

            void Tube(int part, float z0, float r0, float z1, float r1, int sides = 8)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                    var d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
                    var d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);
                    Vector3 back = Vector3.forward * z0, front = Vector3.forward * z1;
                    Triangle(part, back + d0 * r0, front + d0 * r1, back + d1 * r0, d0 + d1);
                    Triangle(part, back + d1 * r0, front + d0 * r1, front + d1 * r1, d0 + d1);
                }
            }

            if (kind == ArrowKind.Bodkin)
            {
                const float head = 0.115f;
                Tube(0, -length, ShaftRadius, -head, ShaftRadius);
                Tube(1, -head, 0.0062f, -head * 0.72f, 0.0052f); // the socket
                Tube(1, -head * 0.72f, 0.0052f, -head * 0.6f, 0.0082f, 4); // and a square spike
                Tube(1, -head * 0.6f, 0.0082f, 0f, 0f, 4);
            }
            else
            {
                const float head = 0.055f;
                Tube(0, -length, ShaftRadius, -head, ShaftRadius);
                Tube(1, -head, 0.006f, -head * 0.75f, 0.0085f);
                Tube(1, -head * 0.75f, 0.0085f, 0f, 0f);
            }

            for (int i = 0; i < 3; i++)
            {
                float angle = (90f + i * 120f) * Mathf.Deg2Rad;
                var away = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                Vector3 side = Vector3.Cross(away, Vector3.forward);
                Vector3 At(float fromNock, float height) => Vector3.forward * (fromNock - length) + away * (ShaftRadius + height);
                Triangle(2, At(0.03f, 0f), At(0.02f, 0.018f), At(0.06f, 0.018f), side);
                Triangle(2, At(0.03f, 0f), At(0.06f, 0.018f), At(0.15f, 0f), side);
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.subMeshCount = parts.Length;
            for (int i = 0; i < parts.Length; i++)
            {
                mesh.SetTriangles(parts[i], i);
            }

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }
}
