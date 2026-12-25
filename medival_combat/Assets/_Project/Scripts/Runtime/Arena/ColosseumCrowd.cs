using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The public as it looks from afar: thousands of small static figures merged into a few meshes, so they cost
    /// a handful of draws and nothing per frame. The figures come from Models/Spectators/Spectators.txt
    /// (made by scripts/gen-street-folk.py): men, women and senators in three levels of detail, with their colours
    /// in the points. The merged meshes are kept between scene loads. Whoever the player comes near to is taken out
    /// of his mesh (<see cref="Hide"/>) and played by one of the people of <see cref="RomanStreetFolk"/>, who has
    /// the same clothes and is in the same pose.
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
            /// <summary>Where the dye takes: cloth, not skin or leather.</summary>
            public readonly bool[][] Cloth = new bool[Levels][];
            public RomanStreetFolk.Look Look;
            public RomanStreetFolk.Act Act;
            public float Moment;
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

        /// <summary>One who was seated: who he is when seen from close by, and which corners of which mesh are his.</summary>
        internal sealed class Placed
        {
            public Vector3 Position;
            public float Yaw, Scale;
            public RomanStreetFolk.Look Look;
            public RomanStreetFolk.Act Act;
            /// <summary>The moment of what he does that he is caught in (0 to 1).</summary>
            public float Moment;
            public int Dye, Skin;
            public bool Hidden;
            internal int Mesh, First, Base;
            internal int[] Corners;
        }

        /// <summary>What senators wear over the white: wool, or something from the dearer end of <see cref="RomanStreetFolk.Dyes"/>.</summary>
        private static readonly int[] Cloaks = { 0, 7, 2, 8 };

        private static readonly List<Placed> People = new List<Placed>();
        private static int[] _corners = Array.Empty<int>();

        /// <summary>Everybody in the merged meshes.</summary>
        public static IReadOnlyList<Placed> Everybody => People;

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
                foreach (Placed person in People)
                {
                    Hide(person, false); // the last scene may have ended with the player among them
                }

                return _built;
            }

            Forget();
#if UNITY_EDITOR
            // Nothing else knows these meshes once a recompile has emptied the statics.
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= Forget;
            UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += Forget;
#endif

            List<Figure> all = Read(figures.text);
            var small = new Dictionary<(Figure, int, int, int), Mesh>();
            var blocks = new SortedDictionary<int, List<(CombineInstance figure, Placed who)>>();
            foreach (Seat seat in seats())
            {
                Figure figure = Pick(all, seat);
                if (figure == null)
                {
                    continue;
                }

                int luck = seat.Luck / 64, dye = seat.Who == 's' ? Cloaks[luck % Cloaks.Length] : luck % RomanStreetFolk.Dyes.Length, skin = luck / 16 % RomanStreetFolk.Skins.Length;
                if (!small.TryGetValue((figure, seat.Level, dye, skin), out Mesh mesh))
                {
                    small[(figure, seat.Level, dye, skin)] = mesh = Dyed(figure, seat.Level, RomanStreetFolk.Dyes[dye], RomanStreetFolk.Skins[skin]);
                }

                if (!blocks.TryGetValue(seat.Block, out List<(CombineInstance, Placed)> block))
                {
                    blocks[seat.Block] = block = new List<(CombineInstance, Placed)>();
                }

                var who = new Placed
                {
                    Position = seat.Position, Yaw = Mathf.Atan2(seat.Facing.x, seat.Facing.z) * Mathf.Rad2Deg, Scale = seat.Scale,
                    Look = figure.Look, Act = figure.Act, Moment = figure.Moment, Dye = dye, Skin = skin, Corners = figure.Triangles[seat.Level],
                };
                block.Add((new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(seat.Position, Quaternion.Euler(0f, who.Yaw, 0f), Vector3.one * seat.Scale) }, who));
            }

            var merged = new List<Mesh>();
            foreach (KeyValuePair<int, List<(CombineInstance figure, Placed who)>> block in blocks)
            {
                (int first, int points) = (0, 0);
                foreach ((CombineInstance figure, Placed who) in block.Value)
                {
                    (who.Mesh, who.First, who.Base) = (merged.Count, first, points);
                    first += who.Corners.Length;
                    points += figure.mesh.vertexCount;
                    People.Add(who);
                }

                var mesh = new Mesh { name = $"Public_{block.Key}", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(block.Value.ConvertAll(one => one.figure).ToArray(), mergeSubMeshes: true, useMatrices: true);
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
            foreach (Placed person in People)
            {
                person.Hidden = false; // there is nothing left to put him back into
            }

            People.Clear();
        }

        /// <summary>Takes somebody out of the merged mesh he is in, or puts him back: his triangles shrink to nothing.</summary>
        public static void Hide(Placed person, bool hidden)
        {
            if (person.Hidden == hidden || person.Mesh >= _built.Count || _built[person.Mesh] == null)
            {
                return;
            }

            person.Hidden = hidden;
            int n = person.Corners.Length;
            if (_corners.Length < n)
            {
                _corners = new int[n];
            }

            for (int i = 0; i < n; i++)
            {
                _corners[i] = person.Base + (hidden ? 0 : person.Corners[i]);
            }

            _built[person.Mesh].SetIndexBufferData(_corners, 0, person.First, n, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers);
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

        private static Mesh Dyed(Figure figure, int level, Color dye, Color skin)
        {
            var colours = new Color32[figure.Colours[level].Length];
            for (int i = 0; i < colours.Length; i++)
            {
                Color32 c = figure.Colours[level][i];
                Color by = figure.Cloth[level][i] ? dye : skin;
                colours[i] = new Color32((byte)Mathf.Min(255f, c.r * by.r), (byte)Mathf.Min(255f, c.g * by.g), (byte)Mathf.Min(255f, c.b * by.b), 0);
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

            var numbers = new int[10];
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
                    all.Add(figure = new Figure
                    {
                        Name = words[1], Look = (RomanStreetFolk.Look)int.Parse(words[5], CultureInfo.InvariantCulture),
                        Act = (RomanStreetFolk.Act)int.Parse(words[6], CultureInfo.InvariantCulture), Moment = float.Parse(words[7], CultureInfo.InvariantCulture),
                    });
                }

                figure.Points[level] = new Vector3[points];
                figure.Normals[level] = new Vector3[points];
                figure.Colours[level] = new Color32[points];
                figure.Cloth[level] = new bool[points];
                figure.Triangles[level] = new int[triangles * 3];
                for (int i = 0; i < points; i++)
                {
                    Numbers();
                    figure.Points[level][i] = new Vector3(numbers[0], numbers[1], numbers[2]) * 0.001f;
                    figure.Normals[level][i] = new Vector3(numbers[3], numbers[4], numbers[5]).normalized;
                    figure.Colours[level][i] = new Color32((byte)numbers[6], (byte)numbers[7], (byte)numbers[8], 255);
                    figure.Cloth[level][i] = numbers[9] != 0;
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
