using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using UnityEngine;
using UnityEngine.AI;

namespace MedievalCombat.Sieges
{
    /// <summary>
    /// A long boarded crossing on two wheels. Its crew push it from behind up to a ditch, run it out over the
    /// edge until its front is across, and let it drop. From then on it is a bridge.
    /// </summary>
    public sealed class BridgeCart : SiegeEngine
    {
        /// <summary>Laid, its boards are this high above the ground at its ends (m).</summary>
        private const float LaidTop = 0.27f;
        /// <summary>It is run out this fast (m/s), and drops in this long (s).</summary>
        private const float RunOut = 1.7f, DropSeconds = 0.4f;
        /// <summary>The men stand this far behind the bar they push (m).</summary>
        private const float BehindBar = 0.42f;

        private Fortress.CartParts _parts;
        private float _length, _half, _edge, _across;
        private int _files;
        private float _height;
        private Quaternion _tilt;
        private float _dropsAt = float.PositiveInfinity;
        private BoxCollider _blocker;
        private NavMeshObstacle _obstacle;

        /// <summary>It lies across the ditch, and one can walk over it.</summary>
        public bool IsLaid { get; private set; }

        public override bool NeedsCrew => !IsLaid && float.IsPositiveInfinity(_dropsAt);

        /// <param name="edge">Where the ground ends before the gap, and <paramref name="across"/>: where the front end comes to lie, both outwards from the wall.</param>
        public static BridgeCart Build(Fortress fortress, FortressLayout.Side side, float along, float from, float edge, float across, float half)
        {
            float length = edge - across + (edge - across > 6f ? 1.1f : 1.5f);
            Fortress.CartParts parts = fortress.BuildBridgeCart(length, half);
            var cart = parts.Root.gameObject.AddComponent<BridgeCart>();
            (cart._parts, cart._length, cart._half, cart._edge, cart._across) = (parts, length, half, edge, across);
            cart._files = half > 1.3f ? 3 : 2;
            var holds = new Handhold[cart._files * Fortress.CartBars];
            for (int i = 0; i < holds.Length; i++)
            {
                Vector3 bar = cart.Stand(i) + new Vector3(0f, Fortress.CartBarHeight, BehindBar);
                holds[i] = new Handhold { On = parts.Poles, Left = bar + Vector3.left * 0.2f, Right = bar + Vector3.right * 0.2f };
            }

            cart.Set(side, along, from, holds);
            cart.StandOn(length * Fortress.CartAxle, length + 1f);
            // Block movement and pathfinding while rolling; removed once laid flat across the ditch.
            cart._blocker = cart.gameObject.AddComponent<BoxCollider>();
            cart._blocker.center = new Vector3(0f, (Fortress.CartTop + 0.4f) * 0.5f, -length * 0.5f);
            cart._blocker.size = new Vector3(half * 2f, Fortress.CartTop + 0.4f, length);
            cart._obstacle = cart.gameObject.AddComponent<NavMeshObstacle>();
            cart._obstacle.shape = NavMeshObstacleShape.Box;
            cart._obstacle.center = new Vector3(0f, (Fortress.CartTop + 0.6f) * 0.5f, -length * 0.5f);
            cart._obstacle.size = new Vector3(half * 2f, Fortress.CartTop + 0.6f, length);
            cart._obstacle.carving = true;
            cart._obstacle.carveOnlyStationary = false;
            cart._obstacle.carvingMoveThreshold = 0.25f;
            return cart;
        }

        protected override Vector3 Stand(int place)
        {
            float x = (place % _files - (_files - 1) * 0.5f) * (_files == 2 ? 1f : 1.05f);
            return new Vector3(x, 0f, -_length - Fortress.CartFirstBar - place / _files * Fortress.CartBarApart - BehindBar);
        }

        /// <summary>From here on its wheels have no ground under them.</summary>
        private float RunsOutFrom => _edge + 0.15f - _length * Fortress.CartAxle;

        protected override void Work(float dt)
        {
            if (IsLaid)
            {
                return;
            }

            if (Out > RunsOutFrom + 0.01f)
            {
                RollTo(RunsOutFrom, dt);
                Turn(_parts.Wheels, Fortress.CartWheel, dt);
                StandOn(_length * Fortress.CartAxle, _length + 1f);
                (_height, _tilt) = (transform.position.y, transform.rotation);
                return;
            }

            if (Out > _across)
            {
                // Out over the edge, for as long as there is somebody to hold it down behind.
                SlideTo(_across, Hands > 0 || GoesByItself ? RunOut * Mathf.Max(0.5f, Strength) : 0f, dt);
                Vector3 at = At(Out, 0f);
                at.y = _height;
                transform.SetPositionAndRotation(at, _tilt);
                return;
            }

            if (float.IsPositiveInfinity(_dropsAt))
            {
                _dropsAt = Time.time;
                DismissCrew();
            }

            float t = Mathf.Clamp01((Time.time - _dropsAt) / DropSeconds);
            Vector3 lies = At(_across, LaidTop - Fortress.CartTop), held = At(_across, 0f);
            held.y = _height;
            transform.SetPositionAndRotation(Vector3.Lerp(held, lies, t * t), Quaternion.Slerp(_tilt, Quaternion.LookRotation(Forward, Vector3.up), t * t));
            if (t >= 1f)
            {
                IsLaid = true;
                if (_blocker != null)
                {
                    Destroy(_blocker);
                }

                if (_obstacle != null)
                {
                    Destroy(_obstacle);
                }

                _parts.Poles.gameObject.SetActive(false);
                SiegeSounds.Play(SoundId.WoodCrash, At(_across + _length * 0.5f, 0f), 0.8f, 0.85f);
                ComeToRest();
            }
        }
    }
}
