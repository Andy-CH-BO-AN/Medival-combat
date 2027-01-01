using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>Rides straight along the rail with his lance levelled at whoever comes the other way, in place of a brain.</summary>
    internal sealed class Jouster : MonoBehaviour
    {
        /// <summary>He levels his lance when the other is so near (m), and minds nothing but his own way once he is past.</summary>
        private const float Levels = 38f, Past = 2f;
        /// <summary>He keeps to his line by looking so far ahead (m).</summary>
        private const float LooksAhead = 9f;
        private const float TurnSpeed = 220f;

        private MeleeCombatant _self, _other;
        private FirstPersonMotor _motor;
        private Vector3 _from, _to;
        /// <summary>From the other's feet in the saddle to what he aims at: up, and to the other's left.</summary>
        private Vector2 _mark;

        private void Awake()
        {
            _self = GetComponent<MeleeCombatant>();
            _motor = GetComponent<FirstPersonMotor>();
        }

        /// <summary>He stands at his end.</summary>
        public void Wait() => _other = null;

        /// <summary>Off he goes, to the other end.</summary>
        public void Go(MeleeCombatant other, Vector3 to, JoustRun.Knight knight, System.Random rng)
        {
            _from = _self.Ride != null ? _self.Ride.transform.position : transform.position;
            (_other, _to) = (other, to);
            float roll = (float)rng.NextDouble(), aside = (float)rng.NextDouble() * 0.12f - 0.06f;
            _mark = roll < knight.Misses ? new Vector2(1.25f + (float)rng.NextDouble() * 0.3f, 0.75f)
                : roll < knight.Misses + knight.Heads ? new Vector2(1.55f, aside)
                : roll < knight.Misses + knight.Heads + 0.35f ? new Vector2(1.15f, 0.28f + aside)
                : new Vector2(1.15f, aside);
        }

        private void Update()
        {
            Mount mount = _self.Ride;
            if (mount == null)
            {
                return;
            }

            if (_other == null)
            {
                _self.LowerLance();
                mount.Motor.Steer(mount.Motor.Speed > 0.2f ? -1f : 0f, 0f, false);
                return;
            }

            Vector3 at = mount.transform.position, way = Flat(_to - _from).normalized;
            Vector3 ahead = _from + way * (Vector3.Dot(Flat(at - _from), way) + LooksAhead);
            float off = Vector3.SignedAngle(mount.transform.forward, Flat(ahead - at), Vector3.up);
            float left = Vector3.Dot(Flat(_to - at), way);
            mount.Motor.Steer(left > 12f ? 1f : mount.Motor.Speed > 2f ? -1f : 0f, Mathf.Clamp(off / 12f, -1f, 1f), left > 12f && Mathf.Abs(off) < 15f);

            Vector3 him = _other.transform.position;
            float gap = Vector3.Dot(Flat(him - at), way);
            if (gap < Past || gap > Levels)
            {
                _self.LowerLance();
                LookAt(_self.ViewAnchor.position + way * 8f);
                return;
            }

            LookAt(him + Vector3.up * _mark.x - _other.transform.right * _mark.y);
            if (_self.CanCouch)
            {
                _self.TryCouchLance();
            }
        }

        private void LookAt(Vector3 point)
        {
            Vector3 to = point - _self.ViewAnchor.position;
            float flat = Flat(to).magnitude;
            if (flat < 0.05f)
            {
                return;
            }

            float wanted = Vector3.SignedAngle(_self.Ride.transform.forward, Flat(to), Vector3.up);
            float yaw = Mathf.Clamp(wanted, -Rider.LookLimit, Rider.LookLimit) - _self.Ride.Rider.Twist;
            float up = _motor.Pitch - Mathf.Atan2(-to.y, flat) * Mathf.Rad2Deg; // AddLook: up is positive
            float most = TurnSpeed * Time.deltaTime;
            _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -most, most), Mathf.Clamp(up, -most, most)));
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
