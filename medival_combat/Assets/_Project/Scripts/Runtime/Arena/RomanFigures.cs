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
    /// before the player, and for all others the same movements as rows of thinned-out poses.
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

        private const int Magic = 0x4B4C4F46, Version = 2; // "FOLK"
        private const int PointSize = 21;

        private static readonly Dictionary<int, Clip> Clips = new Dictionary<int, Clip>();
        private static readonly Dictionary<int, Move> Moves = new Dictionary<int, Move>();
        private static byte[] _data;
        private static TextAsset _read;

        public static Clip Of(Look look, Act act, int level) => Clips.TryGetValue((int)look * 1000 + (int)act * 10 + level, out Clip clip) ? clip : null;

        /// <summary>Null where there is no whole model of him: a horse is good enough as it is.</summary>
        public static Move MoveOf(Look look, Act act) => Moves.TryGetValue((int)look * 1000 + (int)act, out Move move) ? move : null;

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
            using var reader = new BinaryReader(new MemoryStream(_data));
            if (_data.Length < 12 || reader.ReadInt32() != Magic || reader.ReadInt32() != Version)
            {
                Debug.LogError("StreetFolk.bytes is not what gen-street-folk.py writes; was it fetched with git lfs pull?");
                return false;
            }

            var figures = new Figure[reader.ReadInt32()];
            for (int i = 0; i < figures.Length; i++)
            {
                Figure figure = figures[i] = new Figure { Bones = reader.ReadByte(), Points = reader.ReadUInt16(), Skin = reader.ReadUInt16(), Cloth = reader.ReadUInt16() };
                figure.At = (int)reader.BaseStream.Position;
                reader.BaseStream.Position += figure.Bones * 12 + figure.Points * PointSize + (figure.Skin + figure.Cloth) * 2;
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

            return true;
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

        /// <summary>The whole model of a figure, hung on its bones.</summary>
        public static Mesh MeshOf(Figure figure)
        {
            if (figure.Mesh != null)
            {
                return figure.Mesh;
            }

            using var reader = new BinaryReader(new MemoryStream(_data)) { BaseStream = { Position = figure.At } };
            var binds = new Matrix4x4[figure.Bones];
            for (int i = 0; i < binds.Length; i++)
            {
                binds[i] = Matrix4x4.Translate(-new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()));
            }

            int n = figure.Points, at = (int)reader.BaseStream.Position;
            Vector3[] points = new Vector3[n], normals = new Vector3[n];
            var uv = new Vector2[n];
            var weights = new BoneWeight[n];
            for (int i = 0; i < n; i++, at += PointSize)
            {
                Point(at, out points[i], out normals[i]);
                byte[] d = _data;
                weights[i] = new BoneWeight
                {
                    boneIndex0 = d[at + 9], boneIndex1 = d[at + 10], boneIndex2 = d[at + 11], boneIndex3 = d[at + 12],
                    weight0 = d[at + 13] / 255f, weight1 = d[at + 14] / 255f, weight2 = d[at + 15] / 255f, weight3 = d[at + 16] / 255f,
                };
                uv[i] = new Vector2((d[at + 17] | d[at + 18] << 8) / 65535f, (d[at + 19] | d[at + 20] << 8) / 65535f);
            }

            reader.BaseStream.Position = at;
            var mesh = figure.Mesh = new Mesh { name = "Rome_Whole", hideFlags = HideFlags.DontSave };
            Fill(mesh, points, normals, uv, Corners(reader, figure.Skin), Corners(reader, figure.Cloth));
            (mesh.boneWeights, mesh.bindposes) = (weights, binds);
            mesh.UploadMeshData(false);
            return mesh;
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
