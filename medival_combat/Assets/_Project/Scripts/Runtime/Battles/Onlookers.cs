using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>People who have made a ring round a <see cref="FriendlyBout"/>: they only stand there, and shout when somebody goes down or takes a hard blow.</summary>
    public sealed class Onlookers : MonoBehaviour
    {
        private const int Many = 18;
        private const float Hard = 22f, ShoutEvery = 2.5f, Loud = 0.7f;

        private CombatAudio _audio;
        /// <summary>They see what happens this near to them (m).</summary>
        private const float Sees = 60f;
        /// <summary>They stand along this line, or round this place.</summary>
        private Vector3 _from, _to;
        private float _nextShout;

        /// <summary>Puts them round it, each on ground one can walk to; where there is none, there is a gap in the ring.</summary>
        public void Gather(NavGround ground, Vector3 centre, float radius, SoldierRoster soldiers, int[] looks, Material shadow)
        {
            _from = _to = centre;
            for (int i = 0; i < Many; i++)
            {
                float a = (i + 0.3f * Mathf.Sin(i * 7.1f)) * Mathf.PI * 2f / Many;
                Vector3 wanted = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius + 0.6f * Mathf.Sin(i * 3.7f));
                if (!ground.TryPlace(BattleGround.Above(wanted), false, out Vector3 at, 1f) || !ground.IsReachable(centre, at, false))
                {
                    continue;
                }

                var one = new GameObject("Onlooker").transform;
                one.SetParent(transform, false);
                one.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.ProjectOnPlane(centre - at, Vector3.up)));
                Opponents.Figure(soldiers, looks[i % looks.Length], one, shadow, i);
            }
        }

        /// <summary>Puts them along both sides of a way, looking across it: so far from its middle, and from one to the next (m).</summary>
        public void Line(NavGround ground, Vector3 from, Vector3 to, float aside, float apart, SoldierRoster soldiers, int[] looks, Material shadow)
        {
            (_from, _to) = (from, to);
            Vector3 way = Vector3.ProjectOnPlane(to - from, Vector3.up), right = Vector3.Cross(Vector3.up, way.normalized);
            int number = 0;
            for (float at = 0f; at <= way.magnitude; at += apart)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    number++;
                    Vector3 middle = from + way.normalized * (at + 0.3f * apart * Mathf.Sin(number * 3.7f)), wanted = middle + right * (side * (aside + 0.5f * Mathf.Sin(number * 7.1f)));
                    if (!ground.TryPlace(BattleGround.Above(wanted), false, out Vector3 place, 1f))
                    {
                        continue;
                    }

                    var one = new GameObject("Onlooker").transform;
                    one.SetParent(transform, false);
                    one.SetPositionAndRotation(place, Quaternion.LookRotation(-right * side));
                    Opponents.Figure(soldiers, looks[number % looks.Length], one, shadow, number);
                }
            }
        }

        private void OnEnable() => Health.AnyDamaged += OnDamaged;

        private void OnDisable() => Health.AnyDamaged -= OnDamaged;

        private void OnDamaged(Health health, HitInfo hit)
        {
            if ((health.IsDead || hit.Damage >= Hard) && IsSeen(health.transform.position))
            {
                Shout(health.IsDead ? 1f : Loud);
            }
        }

        private bool IsSeen(Vector3 at)
        {
            Vector3 along = _to - _from;
            float share = along.sqrMagnitude > 0.01f ? Mathf.Clamp01(Vector3.Dot(at - _from, along) / along.sqrMagnitude) : 0f;
            return Vector3.Distance(at, _from + along * share) < Sees;
        }

        /// <summary>All of them at once; he hears less of it the further off he is.</summary>
        public void Shout(float loud)
        {
            if (Time.time < _nextShout && loud < 1f)
            {
                return;
            }

            _nextShout = Time.time + ShoutEvery;
            _audio = _audio != null ? _audio : FindAnyObjectByType<CombatAudio>();
            if (_audio != null)
            {
                _audio.PlayCrowd(_from, _to, loud);
            }
        }
    }
}
