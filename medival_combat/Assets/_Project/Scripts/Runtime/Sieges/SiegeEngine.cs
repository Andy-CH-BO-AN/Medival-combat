using System;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using UnityEngine;

namespace MedievalCombat.Sieges
{
    /// <summary>
    /// Something big that a crew takes straight up to the wall. It moves only while men have their hands on it,
    /// and the more of them the faster. It cannot be destroyed: whoever wants to stop it has to shoot its crew,
    /// and others take their places.
    /// </summary>
    public abstract class SiegeEngine : MonoBehaviour
    {
        /// <summary>With every place taken it goes this fast (m/s).</summary>
        protected virtual float FullSpeed => 1.15f;
        /// <summary>What a single man gets out of it, of that.</summary>
        private const float OneMan = 0.3f;
        /// <summary>How fast it comes up to speed and stops (m/s²).</summary>
        private const float Heaviness = 0.9f;
        /// <summary>One end of it rises or sinks no faster than this (m/s).</summary>
        private const float ClimbSpeed = 0.7f;
        /// <summary>Two of the crew change places if that makes the longer of their ways at least this much shorter (m).</summary>
        private const float WorthIt = 0.1f;

        private sealed class Hand
        {
            public DuelistBrain Man;
            public Station Post;
            public int Place;
        }

        private static readonly RaycastHit[] Hits = new RaycastHit[24];

        private readonly List<Hand> _crew = new List<Hand>();
        private Handhold[] _holds;
        private Func<float, Vector3> _way;
        private Func<Vector3, float> _land;
        private float _creaksAt;
        private float _foreAt, _aftAt;
        private bool _stood;

        /// <summary>How far its front is from the wall's outer face (m).</summary>
        public float Out { get; private set; }
        /// <summary>How fast it goes towards the wall now (m/s).</summary>
        public float Speed { get; private set; }
        /// <summary>Straight at the wall.</summary>
        public Vector3 Forward { get; private set; }
        /// <summary>The way it goes now, on the level.</summary>
        protected virtual Vector3 Heading => Forward;
        /// <summary>It is waiting for hands.</summary>
        public abstract bool NeedsCrew { get; }
        public int Places => _holds.Length;
        public int Crew => _crew.Count;
        /// <summary>Nobody is left to hold it, and it runs on until it is where it was meant to go.</summary>
        public bool GoesByItself { get; set; }
        /// <summary>How many have their hands on it.</summary>
        public int Hands { get; private set; }
        /// <summary>How much of a full crew is at it, 0..1.</summary>
        protected float Strength => Hands == 0 ? (GoesByItself ? OneMan : 0f) : Mathf.Lerp(OneMan, 1f, Hands / (float)Places);

        protected void Set(FortressLayout.Side side, float along, float front, Handhold[] holds) =>
            Set(outwards => side.At(along, outwards), at => FortressLayout.TerrainHeight(at.x, at.z), -(side.Rotation * Vector3.forward), front, holds);

        /// <param name="way">Where it comes along: the place on it so far from the wall's outer face (m), on the level of the wall's foot.</param>
        /// <param name="land">How high the bare ground lies there; what has been laid over it is found.</param>
        /// <param name="forward">Straight at the wall.</param>
        protected void Set(Func<float, Vector3> way, Func<Vector3, float> land, Vector3 forward, float front, Handhold[] holds)
        {
            (_way, _land, Forward, Out, _holds) = (way, land, forward, front, holds);
        }

        /// <summary>Where the man at this place stands, seen from the engine.</summary>
        protected abstract Vector3 Stand(int place);

        // ------------------------------------------------------------------ the crew

        /// <summary>One more, behind those who are there: the front places are always taken first.</summary>
        public void TakeOn(DuelistBrain man)
        {
            int place = _crew.Count;
            var hand = new Hand { Man = man, Place = place, Post = new Station { Leash = 0f, Work = _holds[place] } };
            _crew.Add(hand);
            Follow(hand);
            man.Hold(hand.Post);
        }

        public void DismissCrew() => Dismiss(0);

        /// <summary>Lets go all but the first so many.</summary>
        protected void Dismiss(int but)
        {
            for (int i = _crew.Count - 1; i >= but; i--)
            {
                Hand hand = _crew[i];
                _crew.RemoveAt(i);
                if (hand.Man != null && hand.Man.Station == hand.Post)
                {
                    hand.Man.Hold(null);
                }
            }

            Hands = Mathf.Min(Hands, _crew.Count);
        }

        private void Follow(Hand hand)
        {
            hand.Post.Place = transform.TransformPoint(Stand(hand.Place));
            hand.Post.Facing = Heading;
            hand.Post.Velocity = Heading * Speed;
        }

        private void CountHands()
        {
            _crew.RemoveAll(h => h.Man == null || h.Man.Self.IsDead || h.Man.Station != h.Post);
            if (Hands != _crew.Count)
            {
                ChangePlaces();
            }

            Hands = 0;
            for (int i = 0; i < _crew.Count; i++)
            {
                // Where somebody has fallen those behind him move up, or nobody could get past them to his place.
                Hand hand = _crew[i];
                hand.Place = i;
                hand.Post.Work = _holds[i];
                Hands += hand.Man.LendsHand ? 1 : 0;
                Follow(hand);
            }
        }

        /// <summary>
        /// Nobody gets through between two who are at work. Whoever would have to, because he comes last to a
        /// front place or moves up to the other side, takes the place of one who is in his way and sends him on.
        /// </summary>
        private void ChangePlaces()
        {
            for (int i = 1; i < _crew.Count; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    if (Mathf.Max(Way(i, j), Way(j, i)) < Mathf.Max(Way(i, i), Way(j, j)) - WorthIt)
                    {
                        (_crew[i], _crew[j]) = (_crew[j], _crew[i]);
                    }
                }
            }
        }

        /// <summary>How far this one of the crew is from that place (m).</summary>
        private float Way(int man, int place) => Vector3.Distance(_crew[man].Man.transform.position, transform.TransformPoint(Stand(place)));

        // ------------------------------------------------------------------ on its way

        protected virtual void Update()
        {
            CountHands();
            Work(Time.deltaTime);
        }

        protected abstract void Work(float dt);

        /// <summary>Rolls on as far as this (its front, metres from the wall), if there is anybody to push it.</summary>
        /// <returns>True once it is there.</returns>
        protected bool RollTo(float front, float dt, bool creaks = true)
        {
            float left = Out - front;
            float wanted = left <= 0f ? 0f : Mathf.Min(FullSpeed * Strength, Mathf.Sqrt(2f * Heaviness * left) + 0.05f);
            Speed = Mathf.MoveTowards(Speed, wanted, Heaviness * dt);
            Out = Mathf.Max(front, Out - Speed * dt);
            if (creaks && Speed > 0.2f && Time.time >= _creaksAt)
            {
                _creaksAt = Time.time + UnityEngine.Random.Range(1.4f, 2.6f);
                SiegeSounds.Play(SoundId.CartCreak, transform.position + Vector3.up * 0.5f, 0.8f, UnityEngine.Random.Range(0.9f, 1.1f));
            }

            if (left > 0.01f)
            {
                return false;
            }

            Speed = 0f;
            return true;
        }

        /// <summary>Pushed on whether anybody has hold of it or not, this fast.</summary>
        protected void SlideTo(float front, float speed, float dt)
        {
            Speed = Out > front ? speed : 0f;
            Out = Mathf.Max(front, Out - Speed * dt);
        }

        /// <summary>On top of what the crew do: it goes on at least this fast.</summary>
        protected void ShoveTo(float front, float speed, float dt)
        {
            if (Speed < speed)
            {
                Out = Mathf.Max(front, Out - (speed - Speed) * dt);
                Speed = speed;
            }
        }

        /// <summary>Back from the wall until its front is so far out, whether anybody has hold of it or not, this fast.</summary>
        /// <returns>True once it is there.</returns>
        protected bool DrawBackTo(float front, float speed, float dt)
        {
            Speed = Mathf.MoveTowards(Speed, Out < front ? -speed : 0f, 2f * Heaviness * dt);
            Out = Mathf.Min(front, Out - Mathf.Min(0f, Speed) * dt);
            if (Out < front)
            {
                return false;
            }

            Speed = 0f;
            return true;
        }

        /// <summary>From here on it goes another way: the same as before as far as it has come.</summary>
        protected void GoAnotherWay(Func<float, Vector3> way) => _way = way;

        /// <summary>Stands it on the ground under two points of its length, this far behind its front.</summary>
        protected void StandOn(float fore, float aft)
        {
            Vector3 a = GroundAt(Out + fore), b = GroundAt(Out + aft);
            float climbs = _stood ? ClimbSpeed * Time.deltaTime : float.PositiveInfinity; // over a step it does not jump
            _stood = true;
            a.y = _foreAt = Mathf.MoveTowards(_foreAt, a.y, climbs);
            b.y = _aftAt = Mathf.MoveTowards(_aftAt, b.y, climbs);
            Vector3 way = (a - b).normalized;
            transform.SetPositionAndRotation(a + way * fore, Quaternion.LookRotation(way, Vector3.up));
        }

        /// <summary>The ground, or what has been laid over it, this far from the wall in its way.</summary>
        protected Vector3 GroundAt(float outwards)
        {
            Vector3 at = _way(outwards);
            float from = Mathf.Max(_land(at), 0f) + 1.2f;
            int count = Physics.RaycastNonAlloc(new Vector3(at.x, from, at.z), Vector3.down, Hits, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            at.y = from - 1.2f;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                // Engines have a body as long as they go: neither this one nor another.
                if (Hits[i].distance < nearest && Hits[i].rigidbody == null && MeleeCombatant.IsEnvironment(Hits[i].collider))
                {
                    nearest = Hits[i].distance;
                    at.y = Hits[i].point.y;
                }
            }

            return at;
        }

        /// <summary>The place on its way so far from the wall's outer face (m).</summary>
        public Vector3 Place(float outwards) => _way(outwards);

        protected Vector3 At(float outwards, float up) => _way(outwards) + Vector3.up * up;

        /// <summary>It stays where it is now for good, and is something to stand on and to walk round.</summary>
        /// <param name="then">Called once the ground is being worked out again with it in it.</param>
        protected void ComeToRest(Action then = null)
        {
            DismissCrew();
            Destroy(GetComponent<Rigidbody>());
            StartCoroutine(TellTheGround(then));
        }

        private static System.Collections.IEnumerator TellTheGround(Action then)
        {
            yield return null; // the body is gone from the next frame on
            NavGround.Current?.Refresh();
            then?.Invoke();
        }

        /// <summary>Turns a wheel as it rolls; the wheel's axle is its X.</summary>
        protected void Turn(Transform[] wheels, float radius, float dt)
        {
            foreach (Transform wheel in wheels)
            {
                wheel.Rotate(Speed * dt / radius * Mathf.Rad2Deg, 0f, 0f, Space.Self);
            }
        }
    }
}
