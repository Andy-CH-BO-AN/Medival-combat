using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The public that sits still: thousands of small static figures merged into a few meshes, so they cost
    /// a handful of draws and nothing per frame. The figures come from Models/Spectators/Spectators.txt
    /// (made by scripts/gen-spectators.py): sitting men, women and senators in three levels of detail, with
    /// their colours in the points. The merged meshes are kept between scene loads.
    /// </summary>
    internal static class ColosseumCrowd
    {
        public const int Levels = 3;

        private sealed class Figure
        {
            public string Name;
            public readonly Vector3[][] Points = new Vector3[Levels][];
            public readonly Vector3[][] Normals = new Vector3[Levels][];
            public readonly Color32[][] Colours = new Color32[Levels][];
            public readonly int[][] Triangles = new int[Levels][];
        }

        /// <summary>One of the public: where, looking which way, who (m, w or s), up on his feet or not, and how finely made.</summary>
        public readonly struct Seat
        {
            public readonly Vector3 Position, Facing;
            public readonly char Who;
            public readonly bool Standing;
            public readonly int Level, Block, Luck;
            public readonly float Scale;

            public Seat(Vector3 position, Vector3 facing, char who, bool standing, int level, int block, int luck, float scale)
            {
                (Position, Facing, Who, Standing, Level, Block, Luck, Scale) = (position, facing, who, standing, level, block, luck, scale);
            }
        }

        /// <summary>
        /// Clothes come in more colours than the models have, and in Rome mostly in undyed wool: whole figures
        /// are tinted, lighter than the models, which were made for a colder and muddier place.
        /// </summary>
        private static readonly Color[] Dyes =
        {
            new Color(1.15f, 1.12f, 1.08f), new Color(2.6f, 2.5f, 2.3f), new Color(1.9f, 1.35f, 1.1f), new Color(1.2f, 1.3f, 1.5f),
            new Color(2.2f, 2.0f, 1.35f), new Color(1.0f, 0.92f, 0.86f), new Color(3.0f, 2.9f, 2.75f), new Color(1.55f, 1.1f, 1.05f),
        };

        private static string _key;
        private static List<Mesh> _built = new List<Mesh>();

        /// <summary>
        /// The merged meshes for these seats, one for each block that has anyone in it. The same
        /// <paramref name="key"/> gives back the ones built before.
        /// </summary>
        public static IReadOnlyList<Mesh> Build(string key, TextAsset figures, Func<List<Seat>> seats)
        {
            if (_key == key && _built.TrueForAll(m => m != null))
            {
                return _built;
            }

            Forget();
#if UNITY_EDITOR
            // Nothing else knows these meshes once a recompile has emptied the statics.
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Forget;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Forget;
#endif

            List<Figure> all = Read(figures.text);
            var small = new Dictionary<(Figure, int, int), Mesh>();
            var blocks = new SortedDictionary<int, List<CombineInstance>>();
            foreach (Seat seat in seats())
            {
                Figure figure = Pick(all, seat);
                if (figure == null)
                {
                    continue;
                }

                int dye = seat.Who == 's' ? 0 : 1 + seat.Luck / 64 % (Dyes.Length - 1);
                if (!small.TryGetValue((figure, seat.Level, dye), out Mesh mesh))
                {
                    small[(figure, seat.Level, dye)] = mesh = Dyed(figure, seat.Level, Dyes[dye]);
                }

                if (!blocks.TryGetValue(seat.Block, out List<CombineInstance> block))
                {
                    blocks[seat.Block] = block = new List<CombineInstance>();
                }

                block.Add(new CombineInstance
                {
                    mesh = mesh,
                    transform = Matrix4x4.TRS(seat.Position, Quaternion.LookRotation(seat.Facing), Vector3.one * seat.Scale),
                });
            }

            var merged = new List<Mesh>();
            foreach (KeyValuePair<int, List<CombineInstance>> block in blocks)
            {
                var mesh = new Mesh { name = $"Public_{block.Key}", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(block.Value.ToArray(), mergeSubMeshes: true, useMatrices: true);
                mesh.UploadMeshData(true); // the copy in main memory is not needed any more
                merged.Add(mesh);
            }

            Destroy(small.Values);
            (_key, _built) = (key, merged);
            return merged;
        }

        private static void Forget()
        {
            Destroy(_built);
            (_key, _built) = (null, new List<Mesh>());
        }

        private static void Destroy(IEnumerable<Mesh> meshes)
        {
            foreach (Mesh mesh in meshes)
            {
                if (mesh == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(mesh);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
            }
        }

        private static Figure Pick(List<Figure> all, Seat seat)
        {
            int count = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                int wanted = count == 0 ? 0 : seat.Luck % count;
                foreach (Figure figure in all)
                {
                    if (figure.Name[0] != seat.Who || figure.Name.Contains("-up-") != seat.Standing)
                    {
                        continue;
                    }

                    if (pass == 0)
                    {
                        count++;
                    }
                    else if (wanted-- == 0)
                    {
                        return figure;
                    }
                }
            }

            return null;
        }

        private static Mesh Dyed(Figure figure, int level, Color dye)
        {
            var colours = new Color32[figure.Colours[level].Length];
            for (int i = 0; i < colours.Length; i++)
            {
                Color32 c = figure.Colours[level][i];
                colours[i] = new Color32((byte)Mathf.Min(255f, c.r * dye.r), (byte)Mathf.Min(255f, c.g * dye.g), (byte)Mathf.Min(255f, c.b * dye.b), 90);
            }

            var mesh = new Mesh { name = figure.Name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(figure.Points[level]);
            mesh.SetNormals(figure.Normals[level]);
            mesh.SetColors(colours);
            mesh.SetTriangles(figure.Triangles[level], 0);
            return mesh;
        }

        private static List<Figure> Read(string text)
        {
            var all = new List<Figure>();
            int at = 0;
            string Line()
            {
                int end = text.IndexOf('\n', at);
                string line = text.Substring(at, (end < 0 ? text.Length : end) - at);
                at = end < 0 ? text.Length : end + 1;
                return line;
            }

            var numbers = new int[9];
            void Numbers()
            {
                int n = 0, value = 0;
                bool minus = false, any = false;
                for (; at < text.Length; at++)
                {
                    char c = text[at];
                    if (c >= '0' && c <= '9')
                    {
                        value = value * 10 + (c - '0');
                        any = true;
                    }
                    else if (c == '-')
                    {
                        minus = true;
                    }
                    else if (any)
                    {
                        numbers[n++] = minus ? -value : value;
                        value = 0;
                        minus = any = false;
                    }

                    if (c == '\n')
                    {
                        at++;
                        return;
                    }
                }
            }

            while (at < text.Length)
            {
                string line = Line();
                if (!line.StartsWith("figure ", StringComparison.Ordinal))
                {
                    continue;
                }

                string[] words = line.Split(' ');
                int level = int.Parse(words[2], CultureInfo.InvariantCulture), points = int.Parse(words[3], CultureInfo.InvariantCulture), triangles = int.Parse(words[4], CultureInfo.InvariantCulture);
                Figure figure = all.Find(f => f.Name == words[1]);
                if (figure == null)
                {
                    all.Add(figure = new Figure { Name = words[1] });
                }

                figure.Points[level] = new Vector3[points];
                figure.Normals[level] = new Vector3[points];
                figure.Colours[level] = new Color32[points];
                figure.Triangles[level] = new int[triangles * 3];
                for (int i = 0; i < points; i++)
                {
                    Numbers();
                    figure.Points[level][i] = new Vector3(numbers[0], numbers[1], numbers[2]) * 0.001f;
                    figure.Normals[level][i] = new Vector3(numbers[3], numbers[4], numbers[5]).normalized;
                    figure.Colours[level][i] = new Color32((byte)numbers[6], (byte)numbers[7], (byte)numbers[8], 255);
                }

                for (int i = 0; i < triangles; i++)
                {
                    Numbers();
                    for (int k = 0; k < 3; k++)
                    {
                        figure.Triangles[level][i * 3 + k] = numbers[k];
                    }
                }
            }

            return all;
        }
    }
}
