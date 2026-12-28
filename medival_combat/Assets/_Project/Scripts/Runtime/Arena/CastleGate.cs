using System;
using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// A gate that can be shut and broken in. From outside inwards there are three things to get through: the
    /// drawbridge, pulled up against the way in, the portcullis and the doors. Each gives after so many blows of
    /// a ram, the outermost first, and once the doors fly open the way is free. In its own space the wall's
    /// outer face is at z = 0 and +Z points outwards.
    /// </summary>
    public sealed class CastleGate : MonoBehaviour, IBattered
    {
        public enum Barrier
        {
            Drawbridge,
            Portcullis,
            Doors,
        }

        /// <summary>Where the parts go, as the gatehouse is built.</summary>
        public struct Measures
        {
            /// <summary>How far the portcullis is drawn up.</summary>
            public float PortcullisUp;
            /// <summary>The right chain: where it holds the drawbridge (seen from its hinge), and where it goes into the wall.</summary>
            public Vector3 ChainFrom, ChainTo;
            public float HalfWide, High;
        }

        /// <summary>Blows of a fully manned ram that each stands.</summary>
        private static readonly float[] Strength = { 7f, 5f, 8f };
        private const float OpenAngle = 83f;
        /// <summary>The doors fly open in this long (s).</summary>
        private const float FlySeconds = 0.45f;
        /// <summary>A blow shakes them this far (m), for about this long (s).</summary>
        private const float Shake = 0.07f, ShakeSeconds = 0.35f;

        /// <summary>Those within take this long to open it (s).</summary>
        private const float OpenSeconds = 5f;

        private static readonly List<CastleGate> Standing = new List<CastleGate>();

        private readonly float[] _left = new float[3];
        private Transform _bridge, _portcullis;
        private Transform[] _doors, _chains, _boards, _bars;
        private Vector3 _bridgeAt, _portcullisAt;
        private Measures _is;
        private int _next = 3;
        private float _struckAt = float.NegativeInfinity;
        private float _flungAt = float.PositiveInfinity;
        private float _opensSince = float.PositiveInfinity;

        public static IReadOnlyList<CastleGate> All => Standing;

        /// <summary>What a ram meets first; null: the way is free.</summary>
        public Barrier? Bars => _next < 3 ? (Barrier)_next : (Barrier?)null;

        /// <summary>Nothing bars the way.</summary>
        public bool IsOpen => _next >= 3;

        /// <summary>How far out from the wall the outermost of what is left stands (m).</summary>
        public float FaceOut => _next switch
        {
            0 => _bridgeAt.z + 0.35f,
            1 => _portcullisAt.z + 0.05f,
            _ => _doors[0].localPosition.z + 0.08f,
        };

        /// <summary>One of the three has given way.</summary>
        public event Action<CastleGate, Barrier> Gave;
        /// <summary>It has been opened from within.</summary>
        public event Action<CastleGate> Opened;

        internal void Hang(Transform bridge, Transform portcullis, Transform[] doors, Transform[] chains, Transform[] boards, Transform[] bars, Measures measures)
        {
            (_bridge, _portcullis, _doors, _chains, _boards, _bars, _is) = (bridge, portcullis, doors, chains, boards, bars, measures);
            (_bridgeAt, _portcullisAt) = (bridge.localPosition, portcullis.localPosition);
            Open();
        }

        private void OnEnable() => Standing.Add(this);

        private void OnDisable() => Standing.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => Standing.Clear();

        /// <summary>The drawbridge down, the portcullis up in its slot, the doors folded back: as in time of peace.</summary>
        public void Open() => Set(shut: false);

        public void Shut() => Set(shut: true);

        /// <summary>Those within open what is left of it: the doors, then the portcullis, and the drawbridge comes down.</summary>
        public void OpenFromWithin()
        {
            if (!IsOpen && float.IsPositiveInfinity(_opensSince))
            {
                _opensSince = Time.time;
            }
        }

        private void GoOnOpening()
        {
            float t = Mathf.Clamp01((Time.time - _opensSince) / OpenSeconds);
            float Part(float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));
            Turn(0, OpenAngle * Part(0f, 0.35f));
            Turn(1, OpenAngle * Part(0f, 0.35f));
            _portcullis.localPosition = _portcullisAt + Vector3.up * (_is.PortcullisUp * Part(0.25f, 0.6f));
            _bridge.localRotation = Quaternion.Euler(Mathf.Lerp(-90f, 0f, Part(0.5f, 1f)), 0f, 0f);
            HangChains();
            if (t < 1f)
            {
                return;
            }

            _opensSince = float.PositiveInfinity;
            _next = 3;
            Block(_portcullis, false);
            Block(_doors[0], false);
            Block(_doors[1], false);
            Opened?.Invoke(this);
        }

        private void Set(bool shut)
        {
            _next = shut ? 0 : 3;
            Strength.CopyTo(_left, 0);
            _flungAt = _opensSince = float.PositiveInfinity;
            _bridge.gameObject.SetActive(true);
            _portcullis.gameObject.SetActive(true);
            _bridge.localRotation = Quaternion.Euler(shut ? -90f : 0f, 0f, 0f);
            _portcullis.localPosition = _portcullisAt + Vector3.up * (shut ? 0f : _is.PortcullisUp);
            Block(_portcullis, shut);
            for (int i = 0; i < 2; i++)
            {
                Turn(i, shut ? 0f : OpenAngle);
                // Folded back they lie against the wall, and nobody is to be caught on them.
                Block(_doors[i], shut);
                _chains[i].gameObject.SetActive(true);
            }

            foreach (Transform piece in _boards)
            {
                piece.gameObject.SetActive(false);
            }

            foreach (Transform piece in _bars)
            {
                piece.gameObject.SetActive(false);
            }

            HangChains();
        }

        private static void Block(Transform part, bool blocks)
        {
            foreach (Collider solid in part.GetComponentsInChildren<Collider>(true))
            {
                solid.enabled = blocks;
            }
        }

        /// <summary>Door 0 hangs on the left, 1 on the right; 0 degrees: shut.</summary>
        private void Turn(int door, float angle) =>
            _doors[door].localRotation = Quaternion.Euler(0f, door == 0 ? angle : 180f - angle, 0f);

        private void HangChains()
        {
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 Mirrored(Vector3 v) => new Vector3(v.x * side, v.y, v.z);
                Vector3 from = _bridge.localPosition + _bridge.localRotation * Mirrored(_is.ChainFrom), to = Mirrored(_is.ChainTo);
                _chains[i].SetLocalPositionAndRotation(from, Quaternion.LookRotation(to - from));
                _chains[i].localScale = new Vector3(1f, 1f, Vector3.Distance(from, to));
            }
        }

        // ------------------------------------------------------------------ under the ram

        /// <summary>A blow of a ram; 1 with all hands on it.</summary>
        public void Strike(float force)
        {
            if (IsOpen || !float.IsPositiveInfinity(_opensSince))
            {
                return;
            }

            _struckAt = Time.time;
            _left[_next] -= force;
            if (_left[_next] > 0f)
            {
                return;
            }

            var barrier = (Barrier)_next;
            _next++;
            switch (barrier)
            {
                case Barrier.Drawbridge:
                    _bridge.gameObject.SetActive(false);
                    foreach (Transform chain in _chains)
                    {
                        chain.gameObject.SetActive(false);
                    }

                    Scatter(_boards, _bridgeAt.z);
                    break;
                case Barrier.Portcullis:
                    _portcullis.gameObject.SetActive(false);
                    Scatter(_bars, _portcullisAt.z);
                    break;
                default:
                    _flungAt = Time.time;
                    Block(_doors[0], false);
                    Block(_doors[1], false);
                    break;
            }

            Gave?.Invoke(this, barrier);
        }

        private void Scatter(Transform[] pieces, float z)
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                float across = (i + 0.5f) / pieces.Length * 2f - 1f;
                Transform piece = pieces[i];
                piece.gameObject.SetActive(true);
                piece.SetLocalPositionAndRotation(new Vector3(across * _is.HalfWide * 0.85f, UnityEngine.Random.Range(0.5f, _is.High * 0.85f), z), UnityEngine.Random.rotation);
                Vector3 way = new Vector3(across * 1.3f, UnityEngine.Random.Range(0.4f, 2.4f), UnityEngine.Random.Range(-1.6f, 1.2f));
                Debris.Throw(piece, transform.TransformDirection(way));
            }
        }

        private void Update()
        {
            if (Time.time >= _opensSince)
            {
                GoOnOpening();
                return;
            }

            float since = Time.time - _struckAt;
            if (since < ShakeSeconds + 0.1f && !IsOpen)
            {
                float off = since >= ShakeSeconds ? 0f : Mathf.Sin(since * 55f) * Shake * (1f - since / ShakeSeconds);
                switch (_next)
                {
                    case 0:
                        _bridge.localRotation = Quaternion.Euler(-90f + off * 25f, 0f, 0f);
                        HangChains();
                        break;
                    case 1:
                        _portcullis.localPosition = _portcullisAt + Vector3.back * Mathf.Abs(off);
                        break;
                    default:
                        Turn(0, Mathf.Abs(off) * 40f);
                        Turn(1, Mathf.Abs(off) * 40f);
                        break;
                }
            }

            if (Time.time >= _flungAt)
            {
                float t = Mathf.Clamp01((Time.time - _flungAt) / FlySeconds);
                float angle = OpenAngle * (1f - (1f - t) * (1f - t));
                Turn(0, angle);
                Turn(1, angle);
                if (t >= 1f)
                {
                    _flungAt = float.PositiveInfinity;
                }
            }
        }
    }
}
