using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Act = MedievalCombat.Arena.RomanStreetFolk.Act;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// What <c>scripts/gen-street-folk.py</c> made of the project's characters (Models/Spectators/StreetFolk.bytes;
    /// how the file is laid out is written there): whole models with the movements of their bones, for whoever stands
    /// before the player, and for all others the same movements as rows of thinned-out poses. The same whole models
    /// are there once more to be worn over the full skeletons of the soldiers they were made from, by those who fight.
    /// </summary>
    internal static class RomanFigures
    {
        /// <summary>One movement at one level of detail, as a row of poses.</summary>
        internal sealed class Clip
        {
            /// <summary>Points as they are drawn; several can share a place, and only places were recorded.</summary>
            public int Frames, Points, Places, At;
            public float Seconds;
            public Vector2[] Uv;
            public int[] Place, SkinCorners, ClothCorners;
            public Mesh[] Poses;
        }

        /// <summary>A whole model, made when somebody is first seen from close by.</summary>
        internal sealed class Figure
        {
            public int Bones, Points, Skin, Cloth, At;
            public Mesh Mesh;
        }

        /// <summary>One movement of a whole model: where its joints are and how its bones have turned, frame by frame.</summary>
        internal sealed class Move
        {
            public Figure Figure;
            public int Frames, Bones;
            public Vector3[] Joints;
            public Quaternion[] Turns;
        }

        private const int Magic = 0x4B4C4F46, Version = 3; // "FOLK"
        private const int PointSize = 21;

        /// <summary>
        /// How many bones every whole model has, down to the hands (<see cref="RomanCloseUp"/>); after them come the
        /// things he holds: a man's scabbard and sword or a guard's spear first, then what else he carries.
        /// </summary>
        public const int Bones = 17;

        /// <summary>A whole model with all the bones of the soldier it was made from, fingers and all.</summary>
        internal sealed class Body
        {
            public string[] Names;
            public Figure Figure;
        }

        private static readonly Dictionary<Look, Body> Bodies = new Dictionary<Look, Body>();
        private static readonly Dictionary<Figure, Mesh> Loads = new Dictionary<Figure, Mesh>();
        private static readonly Dictionary<int, Clip> Clips = new Dictionary<int, Clip>();
        private static readonly Dictionary<int, Move> Moves = new Dictionary<int, Move>();
        private static byte[] _data;
        private static TextAsset _read;

        public static Clip Of(Look look, Act act, int level) => Clips.TryGetValue((int)look * 1000 + (int)act * 10 + level, out Clip clip) ? clip : null;

        /// <summary>Null where there is no whole model of him: a horse is good enough as it is.</summary>
        public static Move MoveOf(Look look, Act act) => Moves.TryGetValue((int)look * 1000 + (int)act, out Move move) ? move : null;

        /// <summary>His body to be worn over a soldier's skeleton; null for a horse.</summary>
        public static Body BodyOf(Look look) => Bodies.TryGetValue(look == Look.Fighter ? Look.Man : look, out Body body) ? body : null;

        /// <summary>Where his joints are and how his bones have turned at this moment (0 to 1). Returns how many bones there are.</summary>
        public static int Sample(Move move, float moment, Vector3[] at, Quaternion[] turned)
        {
            float frame = moment * move.Frames;
            int from = Mathf.Min((int)frame, move.Frames - 1), to = (from + 1) % move.Frames;
            float t = frame - from;
            int count = Mathf.Min(move.Bones, at.Length);
            for (int i = 0, a = from * move.Bones, b = to * move.Bones; i < count; i++, a++, b++)
            {
                at[i] = Vector3.LerpUnclamped(move.Joints[a], move.Joints[b], t);
                turned[i] = Quaternion.LerpUnclamped(move.Turns[a], move.Turns[b], t);
            }

            return count;
        }

        public static bool Read(TextAsset recorded)
        {
            if (ReferenceEquals(_read, recorded) && _data != null && Clips.Count > 0)
            {
                return true;
            }

            _read = recorded;
            _data = recorded.bytes;
            Clips.Clear();
            Moves.Clear();
            Bodies.Clear();
            Loads.Clear();
            using var reader = new BinaryReader(new MemoryStream(_data));
            if (_data.Length < 12 || reader.ReadInt32() != Magic || reader.ReadInt32() != Version)
            {
                Debug.LogError("StreetFolk.bytes is not what gen-street-folk.py writes; was it fetched with git lfs pull?");
                return false;
            }

            var figures = new Figure[reader.ReadInt32()];
            for (int i = 0; i < figures.Length; i++)
            {
                figures[i] = Next(reader);
            }

            for (int count = reader.ReadInt32(); count > 0; count--)
            {
                int look = reader.ReadByte(), act = reader.ReadByte();
                var move = new Move { Figure = figures[reader.ReadByte()], Frames = reader.ReadByte() };
                reader.ReadSingle(); // as long as the recorded poses take
                int n = move.Frames * (move.Bones = move.Figure.Bones);
                (move.Joints, move.Turns) = (new Vector3[n], new Quaternion[n]);
                for (int i = 0; i < n; i++)
                {
                    move.Joints[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    move.Turns[i] = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                }

                Moves[look * 1000 + act] = move;
            }

            for (int count = reader.ReadInt32(); count > 0; count--)
            {
                int look = reader.ReadByte(), act = reader.ReadByte(), level = reader.ReadByte();
                var clip = new Clip { Frames = reader.ReadByte(), Seconds = reader.ReadSingle(), Points = reader.ReadUInt16(), Places = reader.ReadUInt16() };
                int skin = reader.ReadUInt16(), cloth = reader.ReadUInt16();
                (clip.Uv, clip.Place) = (new Vector2[clip.Points], new int[clip.Points]);
                for (int i = 0; i < clip.Points; i++)
                {
                    clip.Place[i] = reader.ReadUInt16();
                    clip.Uv[i] = new Vector2(reader.ReadUInt16() / 65535f, reader.ReadUInt16() / 65535f);
                }

                clip.SkinCorners = Corners(reader, skin);
                clip.ClothCorners = Corners(reader, cloth);
                clip.At = (int)reader.BaseStream.Position;
                clip.Poses = new Mesh[clip.Frames];
                reader.BaseStream.Position += clip.Frames * clip.Places * 9;
                Clips[look * 1000 + act * 10 + level] = clip;
            }

            for (int count = reader.ReadInt32(); count > 0; count--)
            {
                var look = (Look)reader.ReadByte();
                var body = new Body { Names = new string[reader.ReadByte()] };
                for (int i = 0; i < body.Names.Length; i++)
                {
                    body.Names[i] = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadByte()));
                }

                body.Figure = Next(reader);
                Bodies[look] = body;
            }

            return true;
        }

        /// <summary>Notes where a whole model begins, and goes on behind it.</summary>
        private static Figure Next(BinaryReader reader)
        {
            var figure = new Figure { Bones = reader.ReadByte(), Points = reader.ReadUInt16(), Skin = reader.ReadUInt16(), Cloth = reader.ReadUInt16() };
            figure.At = (int)reader.BaseStream.Position;
            reader.BaseStream.Position += figure.Bones * 12 + figure.Points * PointSize + (figure.Skin + figure.Cloth) * 2;
            return figure;
        }

        /// <summary>One pose as a mesh, made when somebody first strikes it and kept from then on.</summary>
        public static Mesh PoseOf(Clip clip, int frame)
        {
            Mesh mesh = clip.Poses[frame];
            if (mesh != null)
            {
                return mesh;
            }

            var points = new Vector3[clip.Points];
            var normals = new Vector3[clip.Points];
            for (int i = 0; i < clip.Points; i++)
            {
                Point(clip.At + (frame * clip.Places + clip.Place[i]) * 9, out points[i], out normals[i]);
            }

            clip.Poses[frame] = mesh = new Mesh { name = "Rome_Pose", hideFlags = HideFlags.DontSave };
            Fill(mesh, points, normals, clip.Uv, clip.SkinCorners, clip.ClothCorners);
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>
        /// The moment (0 to 1) of what somebody does, as plain points to cut in stone: metres, he stands on zero
        /// and looks along Z. Null where it was not recorded. Any thread may ask, once <see cref="Read"/> is through.
        /// </summary>
        public static (Vector3[] points, Vector3[] normals, int[] corners)? Cut(Look look, Act act, int level, float moment)
        {
            Clip clip = Of(look, act, level);
            if (clip == null)
            {
                return null;
            }

            int frame = Mathf.Min(clip.Frames - 1, (int)(moment * clip.Frames));
            var points = new Vector3[clip.Places];
            var normals = new Vector3[clip.Places];
            for (int i = 0; i < clip.Places; i++)
            {
                Point(clip.At + (frame * clip.Places + i) * 9, out points[i], out normals[i]);
            }

            var corners = new int[clip.SkinCorners.Length + clip.ClothCorners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                corners[i] = clip.Place[i < clip.SkinCorners.Length ? clip.SkinCorners[i] : clip.ClothCorners[i - clip.SkinCorners.Length]];
            }

            return (points, normals, corners);
        }

        /// <summary>All there is of a whole model.</summary>
        private struct Shape
        {
            public Vector3[] Joints, Points, Normals;
            public Vector2[] Uv;
            public BoneWeight[] Weights;
            public int[] Skin, Cloth;
        }

        private static Shape ShapeOf(Figure figure)
        {
            using var reader = new BinaryReader(new MemoryStream(_data)) { BaseStream = { Position = figure.At } };
            int n = figure.Points;
            var shape = new Shape { Joints = new Vector3[figure.Bones], Points = new Vector3[n], Normals = new Vector3[n], Uv = new Vector2[n], Weights = new BoneWeight[n] };
            for (int i = 0; i < figure.Bones; i++)
            {
                shape.Joints[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            }

            int at = (int)reader.BaseStream.Position;
            for (int i = 0; i < n; i++, at += PointSize)
            {
                Point(at, out shape.Points[i], out shape.Normals[i]);
                byte[] d = _data;
                shape.Weights[i] = new BoneWeight
                {
                    boneIndex0 = d[at + 9], boneIndex1 = d[at + 10], boneIndex2 = d[at + 11], boneIndex3 = d[at + 12],
                    weight0 = d[at + 13] / 255f, weight1 = d[at + 14] / 255f, weight2 = d[at + 15] / 255f, weight3 = d[at + 16] / 255f,
                };
                shape.Uv[i] = new Vector2((d[at + 17] | d[at + 18] << 8) / 65535f, (d[at + 19] | d[at + 20] << 8) / 65535f);
            }

            reader.BaseStream.Position = at;
            (shape.Skin, shape.Cloth) = (Corners(reader, figure.Skin), Corners(reader, figure.Cloth));
            return shape;
        }

        /// <summary>The whole model of a figure, hung on its bones.</summary>
        public static Mesh MeshOf(Figure figure)
        {
            if (figure.Mesh != null)
            {
                return figure.Mesh;
            }

            Shape shape = ShapeOf(figure);
            var mesh = figure.Mesh = new Mesh { name = "Rome_Whole", hideFlags = HideFlags.DontSave };
            Fill(mesh, shape.Points, shape.Normals, shape.Uv, shape.Skin, shape.Cloth);
            (mesh.boneWeights, mesh.bindposes) = (shape.Weights, System.Array.ConvertAll(shape.Joints, joint => Matrix4x4.Translate(-joint)));
            mesh.UploadMeshData(false);
            return mesh;
        }

        /// <summary>
        /// A body cut in two, skin and clothes, and hung on the bones of the soldier it was made from.
        /// </summary>
        /// <param name="model">That soldier, in his rest pose.</param>
        /// <param name="bones">His bones in the order of <see cref="Body.Names"/>.</param>
        /// <param name="scale">How much larger the figure is than he.</param>
        public static (Mesh skin, Mesh cloth) HangOn(Body body, Transform model, Transform[] bones, out float scale)
        {
            Shape shape = ShapeOf(body.Figure);
            int hips = System.Array.IndexOf(body.Names, "hips"), head = System.Array.IndexOf(body.Names, "head");
            Vector3 low = model.InverseTransformPoint(bones[hips].position), high = model.InverseTransformPoint(bones[head].position);
            scale = (shape.Joints[head] - shape.Joints[hips]).magnitude / (high - low).magnitude;
            // From the figure to the soldier, and from there to each of his bones.
            Matrix4x4 back = Matrix4x4.Translate(low) * Matrix4x4.Scale(Vector3.one / scale) * Matrix4x4.Translate(-shape.Joints[hips]);
            var binds = new Matrix4x4[bones.Length];
            for (int i = 0; i < binds.Length; i++)
            {
                binds[i] = bones[i].worldToLocalMatrix * model.localToWorldMatrix * back;
            }

            return (Part(shape, shape.Skin, binds, "Rome_Skin"), Part(shape, shape.Cloth, binds, "Rome_Clothes"));
        }

        /// <summary>These corners of a model as a mesh of their own, without the points they do not need.</summary>
        private static Mesh Part(in Shape shape, int[] corners, Matrix4x4[] binds, string name)
        {
            var now = new Dictionary<int, int>();
            var was = new List<int>();
            var own = new int[corners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                if (!now.TryGetValue(corners[i], out own[i]))
                {
                    now[corners[i]] = own[i] = was.Count;
                    was.Add(corners[i]);
                }
            }

            Shape all = shape;
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(was.ConvertAll(i => all.Points[i]));
            mesh.SetNormals(was.ConvertAll(i => all.Normals[i]));
            mesh.SetUVs(0, was.ConvertAll(i => all.Uv[i]));
            mesh.SetTriangles(own, 0, false);
            mesh.bounds = Room;
            if (binds != null)
            {
                (mesh.boneWeights, mesh.bindposes) = (was.ConvertAll(i => all.Weights[i]).ToArray(), binds);
            }

            return mesh;
        }

        /// <summary>
        /// The sack or the jar that somebody carries in this movement, on its own: seen from where he holds it.
        /// Null if he carries nothing.
        /// </summary>
        public static Mesh LoadOf(Move move, Look look)
        {
            int bone = Bones + (look is Look.Man or Look.Fighter ? 2 : look == Look.Guard ? 1 : 0);
            if (move == null)
            {
                return null;
            }

            if (Loads.TryGetValue(move.Figure, out Mesh load) && load != null)
            {
                return load;
            }

            Shape shape = ShapeOf(move.Figure);
            var corners = new List<int>();
            for (int i = 0; i < shape.Skin.Length; i += 3) // things are drawn with the skin's material
            {
                if (shape.Weights[shape.Skin[i]].boneIndex0 == bone)
                {
                    corners.AddRange(new[] { shape.Skin[i], shape.Skin[i + 1], shape.Skin[i + 2] });
                }
            }

            if (corners.Count == 0)
            {
                return null;
            }

            Loads[move.Figure] = load = Part(shape, corners.ToArray(), null, "Rome_Load");
            load.RecalculateBounds();
            return load;
        }

        private static int[] Corners(BinaryReader reader, int n)
        {
            var corners = new int[n];
            for (int i = 0; i < n; i++)
            {
                corners[i] = reader.ReadUInt16();
            }

            return corners;
        }

        private static void Point(int at, out Vector3 place, out Vector3 normal)
        {
            byte[] d = _data;
            place = new Vector3((short)(d[at] | d[at + 1] << 8), (short)(d[at + 2] | d[at + 3] << 8), (short)(d[at + 4] | d[at + 5] << 8)) * (1f / 12000f);
            normal = new Vector3((sbyte)d[at + 6], (sbyte)d[at + 7], (sbyte)d[at + 8]) * (1f / 127f);
        }

        /// <summary>One box round all poses, for the camera to go by.</summary>
        internal static readonly Bounds Room = new Bounds(new Vector3(0f, 0.95f, 0f), new Vector3(2.6f, 2.8f, 2.8f));

        private static void Fill(Mesh mesh, Vector3[] points, Vector3[] normals, Vector2[] uv, int[] skin, int[] cloth)
        {
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(skin, 0, false);
            mesh.SetTriangles(cloth, 1, false);
            mesh.bounds = Room;
        }
    }
}
