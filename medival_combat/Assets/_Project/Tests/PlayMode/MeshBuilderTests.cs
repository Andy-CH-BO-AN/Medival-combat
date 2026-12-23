using MedievalCombat.Arena;
using NUnit.Framework;
using UnityEngine;

namespace MedievalCombat.Tests
{
    /// <summary>The procedural meshes carry tangents and metre UVs, so PBR textures and normal maps work.</summary>
    public class MeshBuilderTests
    {
        [Test]
        public void Mesh_HasATangentPerVertex()
        {
            var builder = new MeshBuilder();
            builder.Box(Vector3.zero, new Vector3(2f, 1f, 3f));
            builder.Cylinder(Vector3.zero, Vector3.up, 0.5f, 0.5f, 2f, 12);
            Mesh mesh = builder.ToMesh("Test");
            try
            {
                Vector4[] tangents = mesh.tangents;
                Assert.That(tangents.Length, Is.EqualTo(mesh.vertexCount));
                Vector3[] normals = mesh.normals;
                for (int i = 0; i < tangents.Length; i++)
                {
                    var t = new Vector3(tangents[i].x, tangents[i].y, tangents[i].z);
                    Assert.That(t.magnitude, Is.EqualTo(1f).Within(0.01f), $"unit tangent at {i}");
                    Assert.That(Mathf.Abs(Vector3.Dot(t, normals[i])), Is.LessThan(0.01f), $"tangent on the surface at {i}");
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void Triangle_UvsAreMetresAndSharedAcrossItsPlane()
        {
            var builder = new MeshBuilder();
            // Two triangles of one wall facing +Z, 2 m wide and 3 m tall between them.
            builder.Triangle(new Vector3(0f, 0f, 0f), new Vector3(2f, 0f, 0f), new Vector3(2f, 3f, 0f), Vector3.forward);
            builder.Triangle(new Vector3(0f, 0f, 0f), new Vector3(2f, 3f, 0f), new Vector3(0f, 3f, 0f), Vector3.forward);
            Mesh mesh = builder.ToMesh("Test");
            try
            {
                Vector3[] vertices = mesh.vertices;
                var uvs = new System.Collections.Generic.List<Vector2>();
                mesh.GetUVs(0, uvs);
                for (int i = 0; i < vertices.Length; i++)
                {
                    for (int j = 0; j < vertices.Length; j++)
                    {
                        Assert.That(Vector2.Distance(uvs[i], uvs[j]), Is.EqualTo(Vector3.Distance(vertices[i], vertices[j])).Within(1e-4f),
                            "UV distances are metres");
                        if (vertices[i] == vertices[j])
                        {
                            Assert.That(uvs[i], Is.EqualTo(uvs[j]), "a shared corner gets one UV: no seam");
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void Arch_PanelAndHeadShareUvsAtTheSpringLine()
        {
            var builder = new MeshBuilder();
            builder.Arch(new Vector3(3f, 0.7f, 5f), Vector3.right, Vector3.forward, 2f, 3f, 8);
            Mesh mesh = builder.ToMesh("Test");
            try
            {
                Vector3[] vertices = mesh.vertices;
                var uvs = new System.Collections.Generic.List<Vector2>();
                mesh.GetUVs(0, uvs);
                int shared = 0;
                for (int i = 0; i < vertices.Length; i++)
                {
                    for (int j = i + 1; j < vertices.Length; j++)
                    {
                        if (Vector3.Distance(vertices[i], vertices[j]) < 1e-4f)
                        {
                            shared++;
                            Assert.That(Vector2.Distance(uvs[i], uvs[j]), Is.LessThan(1e-3f), $"no seam at {vertices[i]}");
                        }
                    }
                }

                Assert.That(shared, Is.GreaterThan(2), "the panel's top corners meet the head's fan");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void Cylinder_UvsRunRoundTheCircumferenceAndUpTheSide()
        {
            const float radius = 0.5f, height = 3f;
            var builder = new MeshBuilder();
            builder.Cylinder(Vector3.zero, Vector3.up, radius, radius, height, 16, caps: false);
            Mesh mesh = builder.ToMesh("Test");
            try
            {
                var uvs = new System.Collections.Generic.List<Vector2>();
                mesh.GetUVs(0, uvs);
                float maxU = 0f, maxV = 0f;
                foreach (Vector2 uv in uvs)
                {
                    maxU = Mathf.Max(maxU, uv.x);
                    maxV = Mathf.Max(maxV, uv.y);
                }

                Assert.That(maxU, Is.EqualTo(2f * Mathf.PI * radius).Within(1e-3f), "once round, in metres");
                Assert.That(maxV, Is.EqualTo(height).Within(1e-3f), "up the side, in metres");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }
    }
}
