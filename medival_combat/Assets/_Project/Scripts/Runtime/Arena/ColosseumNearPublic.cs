using System.Collections.Generic;
using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Gives the public a face when the player climbs the stands. From afar all of them are parts of a few big
    /// meshes (<see cref="ColosseumCrowd"/>); those near him are taken out of these and played by people like those
    /// in the streets, who wear the same and start from the same pose, but move, and of whom the nearest are whole
    /// models (<see cref="RomanStreetFolk"/>). When he looks far over his bow (<see cref="FarSight"/>) those round
    /// what he aims at come out as well.
    /// </summary>
    public sealed class ColosseumNearPublic : MonoBehaviour
    {
        /// <summary>From this near they come out (m), and go back in from a little farther; never more of them than this.</summary>
        public const float Within = 15f, Beyond = 17f;
        public const int Most = 150;
        /// <summary>So often it is looked who is near (s), and so many change at a time.</summary>
        private const float Every = 0.1f;
        private const int AtOnce = 12, LeaveAtOnce = 24;
        /// <summary>With all of them out, the farthest makes room for somebody nearer than he is by this much (m).</summary>
        private const float Nearer = 1.5f;
        /// <summary>Whoever is this near (m) keeps his place even if the player looks far, and then each metre up to <see cref="Within"/> stands for so many degrees from the middle of the picture.</summary>
        private const float ComesFirst = 5f, DegreesEach = 1.5f;

        private readonly Dictionary<ColosseumCrowd.Placed, RomanStreetFolk.Person> _out = new Dictionary<ColosseumCrowd.Placed, RomanStreetFolk.Person>();
        private readonly List<(float distance, ColosseumCrowd.Placed who)> _near = new List<(float, ColosseumCrowd.Placed)>();
        /// <summary>Those who have got up and gone after somebody: their seats stay empty until they are back.</summary>
        private readonly Dictionary<RomanStreetFolk.Person, ColosseumCrowd.Placed> _gone = new Dictionary<RomanStreetFolk.Person, ColosseumCrowd.Placed>();
        private readonly HashSet<ColosseumCrowd.Placed> _empty = new HashSet<ColosseumCrowd.Placed>();
        private readonly List<ColosseumCrowd.Placed> _leaving = new List<ColosseumCrowd.Placed>();
        private readonly List<(float distance, ColosseumCrowd.Placed who)> _farthest = new List<(float, ColosseumCrowd.Placed)>();
        private Colosseum _colosseum;
        private Camera _camera;
        private Vector3 _eye, _way = Vector3.forward;
        private RomanStreetFolk _folk;
        private float _next;

        public RomanStreetFolk Folk => _folk;
        public int Count => _out.Count;

        internal void Begin(Colosseum colosseum, TextAsset recorded, Material material)
        {
            _folk = gameObject.AddComponent<RomanStreetFolk>();
            _colosseum = _folk.Begin(recorded, material, () => _out.Count > 0, () => (_eye, _way), RomanStreetFolk.ReachInTheStands) ? colosseum : null;
        }

        private void Update()
        {
            if (_colosseum == null)
            {
                return;
            }

            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
            }

            if (_camera != null)
            {
                Transform at = _camera.transform, arena = _colosseum.transform;
                (_eye, _way) = (arena.InverseTransformPoint(at.position), arena.InverseTransformDirection(at.forward));
            }

            if (_camera != null && Time.time >= _next)
            {
                _next = Time.time + Every;
                RomanCityView city = _colosseum.City; // none in a duel, where nobody gets out
                Look(_eye, city == null || (city.ArenaMoves && !city.Outside), _way);
            }
        }

        /// <summary>
        /// How far somebody is from being looked at: metres from the eyes, or, when these look far, the less the nearer he
        /// is to the middle of the picture.
        /// </summary>
        private static float Off(ColosseumCrowd.Placed who, Vector3 eye, Vector3 gaze)
        {
            Vector3 off = who.Position - eye;
            float distance = off.magnitude;
            // Farther off still he would be drawn no better than he is in the crowd.
            return FarSight.IsOpen && FarSight.Seems(off, gaze) < Mathf.Min(distance, RomanStreetFolk.ReachInTheStands[1])
                ? Mathf.Min(distance, ComesFirst + Vector3.Angle(off, gaze) / DegreesEach)
                : distance;
        }

        /// <summary>
        /// Lets come out who is near to these eyes (in the colosseum's space), and go back in who is not any more.
        /// </summary>
        /// <param name="gaze">Which way they look (length 1); it matters only to eyes that look far.</param>
        public void Look(Vector3 eye, bool inside, Vector3 gaze = default)
        {
            _leaving.Clear();
            foreach (ColosseumCrowd.Placed who in _out.Keys)
            {
                if (!inside || (_leaving.Count < LeaveAtOnce && Off(who, eye, gaze) > Beyond))
                {
                    _leaving.Add(who);
                }
            }

            foreach (ColosseumCrowd.Placed who in _leaving)
            {
                Return(who);
            }

            if (!inside)
            {
                return;
            }

            int atOnce = Mathf.Max(AtOnce, _leaving.Count); // as many may come as have gone
            _near.Clear();
            IReadOnlyList<ColosseumCrowd.Placed> everybody = ColosseumCrowd.Everybody;
            for (int i = 0; i < everybody.Count; i++)
            {
                float distance = Off(everybody[i], eye, gaze);
                if (distance < Within && !_out.ContainsKey(everybody[i]) && !_empty.Contains(everybody[i]))
                {
                    _near.Add((distance, everybody[i]));
                }
            }

            _near.Sort((a, b) => a.distance.CompareTo(b.distance));
            _farthest.Clear();
            if (_out.Count + atOnce > Most)
            {
                foreach (ColosseumCrowd.Placed who in _out.Keys)
                {
                    _farthest.Add((Off(who, eye, gaze), who));
                }

                _farthest.Sort((a, b) => b.distance.CompareTo(a.distance));
            }

            for (int i = 0, farthest = 0; i < Mathf.Min(atOnce, _near.Count); i++)
            {
                ColosseumCrowd.Placed who = _near[i].who;
                if (_out.Count >= Most)
                {
                    if (farthest >= _farthest.Count || _farthest[farthest].distance < _near[i].distance + Nearer)
                    {
                        break; // whoever comes next is farther off still
                    }

                    Return(_farthest[farthest++].who);
                }

                float seat = who.Act == RomanStreetFolk.Act.Cheer ? 0f : RomanStreetFolk.SeatHeight * who.Scale;
                _out[who] = _folk.Arrive(who.Look, who.Act, who.Moment, who.Position + Vector3.down * seat, who.Yaw, who.Scale, who.Dye, who.Skin);
                ColosseumCrowd.Hide(who, true);
            }
        }

        /// <summary>Whoever is out within <paramref name="reach"/> metres of this place gets up and is <paramref name="to"/>'s from now on.</summary>
        internal void CallAway(Vector3 place, float reach, RomanStreetFolk to, List<RomanStreetFolk.Person> into)
        {
            _leaving.Clear();
            foreach (ColosseumCrowd.Placed who in _out.Keys)
            {
                if ((who.Position - place).sqrMagnitude <= reach * reach)
                {
                    _leaving.Add(who);
                }
            }

            foreach (ColosseumCrowd.Placed who in _leaving)
            {
                into.Add(_out[who]);
                GetUp(who, to);
            }
        }

        /// <summary>The same for one of them.</summary>
        internal void CallAway(RomanStreetFolk.Person person, RomanStreetFolk to)
        {
            foreach (KeyValuePair<ColosseumCrowd.Placed, RomanStreetFolk.Person> pair in _out)
            {
                if (pair.Value == person)
                {
                    GetUp(pair.Key, to);
                    return;
                }
            }
        }

        private void GetUp(ColosseumCrowd.Placed who, RomanStreetFolk to)
        {
            RomanStreetFolk.Person person = _out[who];
            _out.Remove(who);
            _gone[person] = who;
            _empty.Add(who);
            _folk.Release(person, to);
        }

        /// <summary>He sits again as if he had never got up.</summary>
        internal void SitDown(RomanStreetFolk.Person person)
        {
            if (!_gone.TryGetValue(person, out ColosseumCrowd.Placed who))
            {
                return;
            }

            _gone.Remove(person);
            _empty.Remove(who);
            ColosseumCrowd.Hide(who, false);
        }

        private void OnDestroy()
        {
            // The merged meshes outlive the scene, and must not keep the gaps.
            foreach (ColosseumCrowd.Placed who in _out.Keys)
            {
                ColosseumCrowd.Hide(who, false);
            }

            foreach (ColosseumCrowd.Placed who in _gone.Values)
            {
                ColosseumCrowd.Hide(who, false);
            }

            _out.Clear();
            _gone.Clear();
        }

        private void Return(ColosseumCrowd.Placed who)
        {
            _folk.Leave(_out[who]);
            _out.Remove(who);
            ColosseumCrowd.Hide(who, false);
        }
    }
}
