using System;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace MedievalCombat.Sieges
{
    /// <summary>
    /// A log with an iron head, slung on ropes under a roof on wheels. Its crew walk under the roof, out of the
    /// arrows; at the gate they swing the log until what bars the way gives, move up to the next, and when the
    /// doors fly open they push it through and out of the others' way, or where there is no room for it behind the gate
    /// draw it back to the side of the road.
    /// </summary>
    public sealed class Ram : SiegeEngine
    {
        /// <summary>From its front to what it strikes (m).</summary>
        private const float StandOff = 1.15f;
        /// <summary>The log is drawn back this far (m), and how long that and the blow take (s).</summary>
        private const float DrawnBack = 0.75f, DrawSeconds = 1.5f, SwingSeconds = 0.34f, RestSeconds = 0.75f;
        /// <summary>The men go this much of the way back and forth with it.</summary>
        private const float Sway = 0.85f;
        /// <summary>The yard behind a gate is clear as far in as this (m).</summary>
        private const float RestsAt = -13f;
        /// <summary>Through the broken gate it goes at least this fast (m/s).</summary>
        private const float ShoveSpeed = 0.7f;

        /// <summary>Back from a gate it goes this fast (m/s).</summary>
        private const float BackSpeed = 1.9f;

        private Fortress.RamParts _parts;
        private IBattered _gate;
        private float? _pace;
        private Func<float, Vector3> _aside;
        private float _asideAt;
        private float _swing;      // where the log is, forwards
        private float _beat;       // how far into this blow
        private bool _struck;
        private bool _rests;
        private NavMeshObstacle[] _shell;

        /// <summary>The way to the gate has been laid.</summary>
        public bool Goes { get; set; }
        /// <summary>It stands in the yard, and the ground takes account of it.</summary>
        public bool IsThrough { get; private set; }
        /// <summary>Blows struck so far.</summary>
        public int Blows { get; private set; }

        public override bool NeedsCrew => Goes && !_rests && !(_aside != null && _gate.IsOpen);
        protected override float FullSpeed => _pace ?? base.FullSpeed;
        protected override Vector3 Heading => Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

        public static Ram Build(Fortress fortress, FortressLayout.Side side, float along, float from, CastleGate gate)
        {
            Ram ram = Make(fortress.BuildRam(), gate);
            ram.Set(side, along, from, ram.Holds());
            ram.StandOn(0.9f, Fortress.RamLength - 0.9f);
            return ram;
        }

        /// <summary>One for any gate at the end of a road.</summary>
        /// <param name="way">Where it comes along: the place so far from the outer face of the gate (m).</param>
        /// <param name="land">How high the ground lies there.</param>
        /// <param name="forward">Straight at the gate.</param>
        /// <param name="pace">How fast a full crew push it (m/s).</param>
        /// <param name="aside">Where it is drawn back when the gate is broken: as <paramref name="way"/> up to the gate, further out to the side of the road.</param>
        /// <param name="asideAt">So far out it is left (m).</param>
        public static Ram Build(Fortress.RamParts parts, IBattered gate, Func<float, Vector3> way, Func<Vector3, float> land, Vector3 forward, float from, float pace, Func<float, Vector3> aside, float asideAt)
        {
            Ram ram = Make(parts, gate);
            (ram._pace, ram._aside, ram._asideAt) = (pace, aside, asideAt);
            ram.Set(way, land, forward, from, ram.Holds());
            ram.StandOn(0.9f, Fortress.RamLength - 0.9f);
            return ram;
        }

        private static Ram Make(Fortress.RamParts parts, IBattered gate)
        {
            var ram = parts.Root.gameObject.AddComponent<Ram>();
            (ram._parts, ram._gate) = (parts, gate);
            // U-shaped carving obstacles along the sides and front: bystanders route around the ram while crew can still walk in from the open back.
            ram._shell = new[]
            {
                AddObstacle(ram.transform, "ObstacleLeft", new Vector3(-1.15f, 1f, -Fortress.RamLength * 0.5f), new Vector3(0.45f, 2f, Fortress.RamLength)),
                AddObstacle(ram.transform, "ObstacleRight", new Vector3(1.15f, 1f, -Fortress.RamLength * 0.5f), new Vector3(0.45f, 2f, Fortress.RamLength)),
                AddObstacle(ram.transform, "ObstacleFront", new Vector3(0f, 1f, -0.1f), new Vector3(2.3f, 2f, 0.6f)),
            };
            return ram;
        }

        private static NavMeshObstacle AddObstacle(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var obs = go.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.center = center;
            obs.size = size;
            obs.carving = true;
            obs.carveOnlyStationary = false;
            obs.carvingMoveThreshold = 0.25f;
            return obs;
        }

        private void SealObstacle()
        {
            if (_shell != null)
            {
                foreach (NavMeshObstacle obs in _shell)
                {
                    if (obs != null)
                    {
                        Destroy(obs.gameObject);
                    }
                }

                _shell = null;
            }

            var inTheWay = gameObject.AddComponent<NavMeshObstacle>();
            (inTheWay.shape, inTheWay.center, inTheWay.size, inTheWay.carving) = (NavMeshObstacleShape.Box, new Vector3(0f, 1f, -Fortress.RamLength * 0.5f), new Vector3(2.9f, 2f, Fortress.RamLength + 0.4f), true);
        }

        private Handhold[] Holds()
        {
            var holds = new Handhold[Fortress.RamBars * 2];
            for (int i = 0; i < holds.Length; i++)
            {
                float z = -Fortress.RamFirstBar - i / 2 * Fortress.RamBarApart, x = i % 2 == 0 ? -0.6f : 0.6f;
                holds[i] = new Handhold { On = _parts.Log, Left = new Vector3(x - 0.17f, 0f, z), Right = new Vector3(x + 0.17f, 0f, z) };
            }

            return holds;
        }

        protected override Vector3 Stand(int place) =>
            new Vector3(place % 2 == 0 ? -0.6f : 0.6f, 0f, -Fortress.RamFirstBar - 0.4f - place / 2 * Fortress.RamBarApart + _swing * Sway);

        protected override void Work(float dt)
        {
            if (_rests)
            {
                return;
            }

            if (_aside != null && _gate.IsOpen)
            {
                MakeWay(dt);
                return;
            }

            if (!Goes)
            {
                return;
            }

            float goal = _gate.IsOpen ? RestsAt : _gate.FaceOut + StandOff;
            bool there = Mathf.Abs(Out - goal) < 0.02f;
            if (_swing == 0f && _beat == 0f)
            {
                there = RollTo(goal, dt);
                if (_gate.IsOpen && !there)
                {
                    // Those who come after it shove it on, whatever becomes of its crew: it must not block the way.
                    ShoveTo(goal, ShoveSpeed, dt);
                }
            }

            Turn(_parts.Wheels, Fortress.RamWheel, dt);
            StandOn(0.9f, Fortress.RamLength - 0.9f);
            if (there && _gate.IsOpen && _beat == 0f)
            {
                _rests = true;
                SealObstacle();
                ComeToRest(() => IsThrough = true);
                return;
            }

            Batter((there || _beat > 0f) && !_gate.IsOpen, dt);
        }

        /// <summary>The way in is free: off it with the ram, to the side of the road.</summary>
        private void MakeWay(float dt)
        {
            _beat = 0f;
            _swing = Mathf.MoveTowards(_swing, 0f, dt);
            Hang();
            if (Out < _asideAt) // else it had not got there yet, and stays where it is
            {
                GoAnotherWay(_aside);
            }

            bool there = DrawBackTo(_asideAt, BackSpeed, dt);
            Turn(_parts.Wheels, Fortress.RamWheel, dt);
            StandOn(0.9f, Fortress.RamLength - 0.9f);
            if (!there)
            {
                return;
            }

            _rests = true;
            DismissCrew();
            // Cut out of the ground where it stands: to work all of that out again would take too long for so small a thing.
            SealObstacle();
        }

        /// <summary>One blow after the other: slowly back, all together forward, and a moment to get their breath.</summary>
        private void Batter(bool goesOn, float dt)
        {
            if (_beat == 0f && (!goesOn || Hands == 0))
            {
                _swing = Mathf.MoveTowards(_swing, 0f, dt);
                Hang();
                return;
            }

            // A few men take longer over it, and strike less hard.
            _beat += dt * (_beat < DrawSeconds ? Mathf.Lerp(0.5f, 1f, Strength) : 1f);
            float reach = StandOff - Fortress.RamHead;
            if (_beat < DrawSeconds)
            {
                _swing = -DrawnBack * SwingMath.SmoothStep01(_beat / DrawSeconds);
            }
            else if (_beat < DrawSeconds + SwingSeconds)
            {
                float t = (_beat - DrawSeconds) / SwingSeconds;
                _swing = Mathf.Lerp(-DrawnBack, reach, t * t);
            }
            else
            {
                if (!_struck)
                {
                    _struck = true;
                    Blows++;
                    Vector3 at = At(Out - StandOff, Fortress.RamHeight);
                    SiegeSounds.Play(SoundId.RamBlow, at, Mathf.Lerp(0.6f, 1f, Strength), Random.Range(0.94f, 1.05f));
                    _gate.Strike(Mathf.Max(0.35f, Strength));
                }

                float t = Mathf.Clamp01((_beat - DrawSeconds - SwingSeconds) / RestSeconds);
                _swing = Mathf.Lerp(reach, 0f, SwingMath.SmoothStep01(t));
                if (t >= 1f)
                {
                    (_beat, _swing, _struck) = (0f, 0f, false);
                }
            }

            Hang();
        }

        /// <summary>The log on its ropes, as far forward as it has swung.</summary>
        private void Hang()
        {
            float angle = Mathf.Asin(Mathf.Clamp(_swing / Fortress.RamRope, -0.9f, 0.9f));
            _parts.Log.localPosition = new Vector3(0f, Fortress.RamHeight + Fortress.RamRope * (1f - Mathf.Cos(angle)), _swing);
            foreach (Transform rope in _parts.Ropes)
            {
                rope.localRotation = Quaternion.Euler(-angle * Mathf.Rad2Deg, 0f, 0f);
            }
        }
    }
}
