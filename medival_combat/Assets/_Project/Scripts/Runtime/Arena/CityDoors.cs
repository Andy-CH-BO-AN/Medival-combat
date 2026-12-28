using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;
using UnityEngine.AI;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The doors of one of the city's gates, two leaves to each way through it, before the slot of the grating
    /// (<see cref="FallingGate"/>). They stand open until they are shut (<see cref="Shut"/>). Under the blows of a ram those
    /// of the great way shake, gape and lose boards, and in the end fly open for good; then those of the narrow ways
    /// beside it are unbarred from within.
    /// </summary>
    public sealed class CityDoors : MonoBehaviour, IBattered
    {
        /// <summary>So many blows of a fully manned ram they stand.</summary>
        public const float Strength = 12f;
        private const float Thick = 0.12f, Board = 0.3f, OpenAngle = 84f, HangsAt = 68f, HangsBy = 6f;
        /// <summary>A blow throws them inwards so far, and what it leaves of that before they break (degrees); and for so long (s).</summary>
        private const float Shake = 4.5f, Gape = 7f, ShakeSeconds = 0.45f;
        /// <summary>The great ones fly open in this long; the others are opened so much later and take so long (s).</summary>
        private const float FlySeconds = 0.5f, SidesAfter = 3f, SidesTake = 2.5f;
        private const int Splinters = 9;

        private sealed class Way
        {
            public Transform Root;
            public Transform[] Leaves;
            public Collider[] Solids;
            public NavMeshObstacle Closed;
            public GameObject Bars;
        }

        private readonly List<Way> _sides = new List<Way>();
        private readonly List<Transform> _splinters = new List<Transform>();
        private Way _great;
        private float _left, _struckAt = float.NegativeInfinity;
        private int _thrown;

        public bool IsOpen { get; private set; } = true;
        /// <summary>When they were broken in (s); minus infinity: they have never been shut.</summary>
        public float OpenedAt { get; private set; } = float.NegativeInfinity;
        public float FaceOut => Thick * 0.5f - Colosseum.DoorsIn;
        /// <summary>In the middle of the great way.</summary>
        public Vector3 Place => _great.Root.position;
        public Vector3 Outward => _great.Root.forward;
        /// <summary>They have been broken in.</summary>
        public event Action Broke;

        public static CityDoors Hang(int gate, Transform parent, PropMaterials materials)
        {
            var doors = new GameObject("City Doors " + gate).AddComponent<CityDoors>();
            doors.transform.SetParent(parent, false);
            foreach (Colosseum.GateWay way in Colosseum.DoorwaysOf(gate))
            {
                Way hung = doors.Hang(way, materials);
                if (doors._great == null || hung.Closed.size.x > doors._great.Closed.size.x)
                {
                    if (doors._great != null)
                    {
                        doors._sides.Add(doors._great);
                    }

                    doors._great = hung;
                }
                else
                {
                    doors._sides.Add(hung);
                }
            }

            doors.MakeSplinters(materials.Wood);
            doors.enabled = false;
            return doors;
        }

        private Way Hang(Colosseum.GateWay place, PropMaterials materials)
        {
            var way = new Way { Root = new GameObject("Doors").transform, Leaves = new Transform[2], Solids = new Collider[2] };
            way.Root.SetParent(transform, false);
            way.Root.SetPositionAndRotation(place.Foot, Quaternion.LookRotation(place.Outward));
            // Whoever works out the ground leaves out what has a body: while they are shut they are cut out of it instead.
            way.Root.gameObject.AddComponent<Rigidbody>().isKinematic = true;
            float wide = place.Wide * 0.5f - 0.02f;
            for (int i = 0; i < 2; i++)
            {
                Transform leaf = way.Leaves[i] = new GameObject("Leaf").transform;
                leaf.SetParent(way.Root, false);
                leaf.localPosition = Vector3.right * ((i == 0 ? -1f : 1f) * (place.Wide * 0.5f));
                Props.Piece(leaf, "Boards", Boards(wide, place.High, 17 + i), materials.Wood);
                Props.Piece(leaf, "Straps", Straps(wide, place.High), materials.Iron);
                way.Solids[i] = Props.Solid(leaf.gameObject, new Vector3(wide * 0.5f, place.High * 0.5f, 0f), new Vector3(wide, place.High, Thick + 0.06f), SurfaceKind.Wood);
            }

            var bars = new MeshBuilder { Vary = new System.Random(5), GrainAlong = true, Tint = new Color(0.40f, 0.31f, 0.22f) };
            foreach (float y in place.High > 4f ? new[] { 1.2f, 2.5f } : new[] { 1.2f })
            {
                bars.Box(new Vector3(0f, y, -Thick * 0.5f - 0.1f), new Vector3(place.Wide, 0.2f, 0.16f));
            }

            way.Bars = Props.Piece(way.Root, "Bars", bars, materials.Wood);
            way.Closed = way.Root.gameObject.AddComponent<NavMeshObstacle>();
            (way.Closed.shape, way.Closed.center, way.Closed.size, way.Closed.carving) = (NavMeshObstacleShape.Box, Vector3.up * 1.2f, new Vector3(place.Wide + 0.4f, 2.6f, 0.5f), true);
            Set(way, open: true);
            return way;
        }

        /// <summary>A leaf from its hinge along +X: upright boards, no two of the same tone.</summary>
        private static MeshBuilder Boards(float wide, float high, int seed)
        {
            var wood = new MeshBuilder { Vary = new System.Random(seed), Spread = 0.22f, GrainAlong = true, Tint = new Color(0.44f, 0.34f, 0.24f) };
            int count = Mathf.Max(2, Mathf.RoundToInt(wide / Board));
            float each = wide / count;
            for (int i = 0; i < count; i++)
            {
                wood.Box(new Vector3((i + 0.5f) * each, high * 0.5f, 0f), new Vector3(each - 0.012f, high, Thick - 0.02f * (i % 2)));
            }

            return wood;
        }

        private static MeshBuilder Straps(float wide, float high)
        {
            var iron = new MeshBuilder { Vary = new System.Random(31) };
            for (float y = 0.6f; y < high - 0.4f; y += 1.15f)
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    float face = z * (Thick * 0.5f + 0.012f);
                    iron.Box(new Vector3(wide * 0.48f, y, face), new Vector3(wide * 0.94f, 0.13f, 0.025f));
                    for (float x = 0.2f; x < wide - 0.1f; x += 0.42f)
                    {
                        iron.Box(new Vector3(x, y, face + z * 0.02f), new Vector3(0.05f, 0.05f, 0.025f));
                    }
                }
            }

            return iron;
        }

        private void MakeSplinters(Material material)
        {
            for (int i = 0; i < Splinters; i++)
            {
                var wood = new MeshBuilder { Vary = new System.Random(60 + i), GrainAlong = true, Tint = new Color(0.55f, 0.44f, 0.31f) };
                wood.Box(Vector3.zero, new Vector3(0.10f + 0.03f * (i % 3), 0.045f, 0.55f + 0.22f * (i % 4)));
                Transform piece = Props.Piece(transform, "Splinter", wood, material).transform;
                piece.gameObject.SetActive(false);
                _splinters.Add(piece);
            }
        }

        // ------------------------------------------------------------------ open and shut

        private static void Set(Way way, bool open)
        {
            Turn(way, open ? OpenAngle : 0f);
            Bar(way, !open);
        }

        private static void Bar(Way way, bool bars)
        {
            way.Bars.SetActive(bars);
            way.Closed.enabled = bars;
            foreach (Collider solid in way.Solids)
            {
                solid.enabled = bars; // folded back they lie against the wall, and nobody is to be caught on them
            }
        }

        /// <summary>Leaf 0 hangs on the left, 1 on the right; 0 degrees: shut; they open inwards.</summary>
        private static void Turn(Way way, float angle)
        {
            way.Leaves[0].localRotation = Quaternion.Euler(0f, angle, 0f);
            way.Leaves[1].localRotation = Quaternion.Euler(0f, 180f - angle, 0f);
        }

        /// <summary>Shut and barred, whole again.</summary>
        public void Shut()
        {
            (IsOpen, _left, _thrown) = (false, Strength, 0);
            Set(_great, open: false);
            _sides.ForEach(w => Set(w, open: false));
            enabled = true;
        }

        public void Strike(float force)
        {
            if (IsOpen)
            {
                return;
            }

            (_left, _struckAt) = (_left - force, Time.time);
            float broken = 1f - Mathf.Clamp01(_left / Strength);
            while (_thrown < Mathf.FloorToInt(broken * Splinters * 0.6f))
            {
                Throw(1.2f);
            }

            if (_left <= 0f)
            {
                Break();
            }
        }

        private void Break()
        {
            (IsOpen, OpenedAt) = (true, Time.time);
            Bar(_great, false);
            while (_thrown < Splinters)
            {
                Throw(2.6f);
            }

            Broke?.Invoke();
        }

        /// <summary>A piece of them flies inwards.</summary>
        private void Throw(float hard)
        {
            Transform piece = _splinters[_thrown++];
            piece.gameObject.SetActive(true);
            Vector3 from = _great.Root.TransformPoint(new Vector3(UnityEngine.Random.Range(-1.4f, 1.4f), UnityEngine.Random.Range(0.8f, 2.6f), -0.3f));
            piece.SetPositionAndRotation(from, UnityEngine.Random.rotation);
            Debris.Throw(piece, _great.Root.TransformDirection(new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(0.4f, 1.8f), -hard * UnityEngine.Random.Range(0.6f, 1.2f))));
        }

        private void Update()
        {
            float gapes = Gape * (1f - Mathf.Clamp01(_left / Strength));
            if (!IsOpen)
            {
                float t = (Time.time - _struckAt) / ShakeSeconds;
                Turn(_great, gapes + (t < 1f ? Mathf.Abs(Mathf.Sin(t * 14f)) * Shake * (1f - t) : 0f));
                return;
            }

            float since = Time.time - OpenedAt, flown = Mathf.Clamp01(since / FlySeconds), swing = 1f - (1f - flown) * (1f - flown);
            _great.Leaves[0].localRotation = Quaternion.Euler(0f, Mathf.Lerp(gapes, OpenAngle, swing), 0f);
            _great.Leaves[1].localRotation = Quaternion.Euler(0f, 180f - Mathf.Lerp(gapes, HangsAt, swing), 0f) * Quaternion.Euler(0f, 0f, -HangsBy * swing); // one of its hinges has gone
            float sides = Mathf.Clamp01((since - SidesAfter) / SidesTake);
            foreach (Way way in _sides)
            {
                if (sides > 0f && way.Closed.enabled)
                {
                    Bar(way, false);
                }

                Turn(way, OpenAngle * Mathf.SmoothStep(0f, 1f, sides));
            }

            enabled = flown < 1f || (_sides.Count > 0 && sides < 1f);
        }
    }
}
