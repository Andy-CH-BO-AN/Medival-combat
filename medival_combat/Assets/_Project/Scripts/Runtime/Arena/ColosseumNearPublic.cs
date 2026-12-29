using System.Collections.Generic;
using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Gives the public a face when the player climbs the stands. From afar all of them are parts of a few big
    /// meshes (<see cref="ColosseumCrowd"/>); those near him are taken out of these and played by people like those
    /// in the streets, who wear the same and start from the same pose, but move, and of whom the nearest are whole
    /// models (<see cref="RomanStreetFolk"/>). When he looks far over his bow (<see cref="FarSight"/>) some of those
    /// round what he aims at come out as well, to be looked at: they are not his neighbours, and nobody near loses his
    /// place to them.
    /// </summary>
    public sealed class ColosseumNearPublic : MonoBehaviour
    {
        /// <summary>From this near they come out (m), and go back in from a little farther; never more of them than this.</summary>
        public const float Within = 15f, Beyond = 17f;
        public const int Most = 150;
        /// <summary>So often it is looked who is near (s), and so many change at a time.</summary>
        private const float Every = 0.1f;
        private const int AtOnce = 12;
        /// <summary>With all of them out, the farthest makes room for somebody nearer than he is by this much (m).</summary>
        private const float Nearer = 1.5f;
        /// <summary>So many more come out for whoever looks far, from this near to the middle of the picture (degrees), and go back in from a little farther.</summary>
        private const int MostFar = 60;
        private const float RoundWithin = 15f, RoundBeyond = 17f;

        private readonly Dictionary<ColosseumCrowd.Placed, RomanStreetFolk.Person> _out = new Dictionary<ColosseumCrowd.Placed, RomanStreetFolk.Person>();
        private readonly List<(float distance, ColosseumCrowd.Placed who)> _near = new List<(float, ColosseumCrowd.Placed)>();
        /// <summary>Those who have got up and gone after somebody: their seats stay empty until they are back.</summary>
        private readonly Dictionary<RomanStreetFolk.Person, ColosseumCrowd.Placed> _gone = new Dictionary<RomanStreetFolk.Person, ColosseumCrowd.Placed>();
        private readonly HashSet<ColosseumCrowd.Placed> _empty = new HashSet<ColosseumCrowd.Placed>();
        private readonly List<ColosseumCrowd.Placed> _leaving = new List<ColosseumCrowd.Placed>();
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
                RomanCityView city = _colosseum.City; // none in a battle, where nobody gets out
                Look(_eye, city == null || (city.ArenaMoves && !city.Outside), _way);
            }
        }

        /// <summary>Those who are out because the player is among them, not because he aims at them from afar.</summary>
        internal void Neighbours(List<RomanStreetFolk.Person> into)
        {
            foreach (KeyValuePair<ColosseumCrowd.Placed, RomanStreetFolk.Person> pair in _out)
            {
                if (IsNear(pair.Key, _eye))
                {
                    into.Add(pair.Value);
                }
            }
        }

        private static bool IsNear(ColosseumCrowd.Placed who, Vector3 eye) => (who.Position - eye).sqrMagnitude <= Beyond * Beyond;

        /// <summary>How far somebody is from the middle of the picture (degrees), to eyes that look far; infinite for whoever would be drawn no better than he is in the crowd.</summary>
        private static float Aside(ColosseumCrowd.Placed who, Vector3 eye, Vector3 gaze)
        {
            Vector3 off = who.Position - eye;
            return FarSight.IsOpen && FarSight.Seems(off, gaze) < RomanStreetFolk.ReachInTheStands[1] ? Vector3.Angle(off, gaze) : float.PositiveInfinity;
        }

        /// <summary>Lets come out who is near to these eyes (in the colosseum's space), and go back in who is not any more.</summary>
        /// <param name="gaze">Which way they look (length 1); it matters only to eyes that look far.</param>
        public void Look(Vector3 eye, bool inside, Vector3 gaze = default)
        {
            _leaving.Clear();
            foreach (ColosseumCrowd.Placed who in _out.Keys)
            {
                if (!inside || (!IsNear(who, eye) && Aside(who, eye, gaze) > RoundBeyond))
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

            _near.Clear();
            IReadOnlyList<ColosseumCrowd.Placed> everybody = ColosseumCrowd.Everybody;
            for (int i = 0; i < everybody.Count; i++)
            {
                float distance = (everybody[i].Position - eye).sqrMagnitude;
                if (distance < Within * Within && !_out.ContainsKey(everybody[i]) && !_empty.Contains(everybody[i]))
                {
                    _near.Add((distance, everybody[i]));
                }
            }

            _near.Sort((a, b) => a.distance.CompareTo(b.distance));
            _leaving.Clear();
            int near = 0;
            foreach (ColosseumCrowd.Placed who in _out.Keys)
            {
                near += IsNear(who, eye) ? 1 : 0;
            }

            if (near + AtOnce > Most)
            {
                foreach (ColosseumCrowd.Placed who in _out.Keys)
                {
                    if (IsNear(who, eye))
                    {
                        _leaving.Add(who);
                    }
                }

                _leaving.Sort((a, b) => (b.Position - eye).sqrMagnitude.CompareTo((a.Position - eye).sqrMagnitude));
            }

            for (int i = 0, farthest = 0; i < Mathf.Min(AtOnce, _near.Count); i++)
            {
                ColosseumCrowd.Placed who = _near[i].who;
                if (near >= Most)
                {
                    if (farthest >= _leaving.Count || (_leaving[farthest].Position - eye).magnitude < Mathf.Sqrt(_near[i].distance) + Nearer)
                    {
                        break; // whoever comes next is farther off still
                    }

                    Return(_leaving[farthest++]);
                    near--;
                }

                ComeOut(who);
                near++;
            }

            if (FarSight.IsOpen)
            {
                LookFar(eye, gaze, _out.Count - near);
            }
        }

        /// <summary>The same for those round what he aims at.</summary>
        /// <param name="far">So many of them are out already.</param>
        private void LookFar(Vector3 eye, Vector3 gaze, int far)
        {
            _near.Clear();
            IReadOnlyList<ColosseumCrowd.Placed> everybody = ColosseumCrowd.Everybody;
            for (int i = 0; i < everybody.Count; i++)
            {
                ColosseumCrowd.Placed who = everybody[i];
                if (!IsNear(who, eye) && !_out.ContainsKey(who) && !_empty.Contains(who) && Aside(who, eye, gaze) is float aside && aside < RoundWithin)
                {
                    _near.Add((aside, who));
                }
            }

            _near.Sort((a, b) => a.distance.CompareTo(b.distance));
            _leaving.Clear();
            if (far + AtOnce > MostFar)
            {
                foreach (ColosseumCrowd.Placed who in _out.Keys)
                {
                    if (!IsNear(who, eye))
                    {
                        _leaving.Add(who);
                    }
                }

                _leaving.Sort((a, b) => Vector3.Angle(b.Position - eye, gaze).CompareTo(Vector3.Angle(a.Position - eye, gaze)));
            }

            for (int i = 0, farthest = 0; i < Mathf.Min(AtOnce, _near.Count); i++)
            {
                if (far >= MostFar)
                {
                    if (farthest >= _leaving.Count || Vector3.Angle(_leaving[farthest].Position - eye, gaze) < _near[i].distance + Nearer)
                    {
                        break;
                    }

                    Return(_leaving[farthest++]);
                    far--;
                }

                ComeOut(_near[i].who);
                far++;
            }
        }

        private void ComeOut(ColosseumCrowd.Placed who)
        {
            float seat = who.Act == RomanStreetFolk.Act.Cheer ? 0f : RomanStreetFolk.SeatHeight * who.Scale;
            _out[who] = _folk.Arrive(who.Look, who.Act, who.Moment, who.Position + Vector3.down * seat, who.Yaw, who.Scale, who.Dye, who.Skin);
            ColosseumCrowd.Hide(who, true);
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
