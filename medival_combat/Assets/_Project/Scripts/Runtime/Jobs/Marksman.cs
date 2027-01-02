using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>Shoots at a mark that stands still, in place of a brain: takes his time, and is only as good as his hand.</summary>
    internal sealed class Marksman : MonoBehaviour
    {
        private const float TurnSpeed = 90f, NearEnough = 0.12f;

        private MeleeCombatant _self;
        private FirstPersonMotor _motor;
        private System.Random _rng;
        private Vector3 _mark, _aim;
        private float _spread, _next, _holds;
        private int _shots;

        private void Awake()
        {
            _self = GetComponent<MeleeCombatant>();
            _motor = GetComponent<FirstPersonMotor>();
            _self.SwayScale = 0f; // how far off he is, is settled before he lets go
        }

        /// <param name="spread">No arrow is further off than this (degrees).</param>
        public void Shoot(Vector3 mark, int shots, float spread, float after, System.Random rng)
        {
            (_mark, _shots, _spread, _rng) = (mark, shots, spread, rng);
            _aim = mark;
            _next = Time.time + after + (float)rng.NextDouble() * 1.5f;
        }

        private void Update()
        {
            if (_rng == null || _self.IsDead)
            {
                return;
            }

            WeaponDefinition bow = _self.Weapon;
            Vector3 eye = _self.ViewAnchor.position;
            Vector3 to = Arrow.AimFor(eye, _aim, bow.ArrowSpeedRange.y, bow.ArrowPrefab != null ? bow.ArrowPrefab.Drag : 0f) - eye;
            float yaw = Vector3.SignedAngle(transform.forward, Vector3.ProjectOnPlane(to, Vector3.up), Vector3.up);
            float pitch = Mathf.Asin(Mathf.Clamp(to.normalized.y, -1f, 1f)) * Mathf.Rad2Deg + _motor.Pitch;
            float most = TurnSpeed * Time.deltaTime;
            _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -most, most), Mathf.Clamp(pitch, -most, most)));
            if (_self.IsDrawing)
            {
                if (_self.HeldAtFullDraw > _holds && Mathf.Abs(yaw) < NearEnough && Mathf.Abs(pitch) < NearEnough && _self.ReleaseShot())
                {
                    _shots--;
                    _next = Time.time + 1.2f + (float)_rng.NextDouble() * 1.6f;
                }

                return;
            }

            if (_shots <= 0 || Time.time < _next || !_self.TryStartDraw())
            {
                return;
            }

            _holds = 0.3f + (float)_rng.NextDouble() * 0.9f;
            float angle = (float)_rng.NextDouble() * Mathf.PI * 2f, off = Mathf.Sqrt((float)_rng.NextDouble()) * Mathf.Tan(_spread * Mathf.Deg2Rad) * Vector3.Distance(eye, _mark);
            Vector3 right = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(_mark - eye, Vector3.up)).normalized;
            _aim = _mark + right * (Mathf.Cos(angle) * off) + Vector3.up * (Mathf.Sin(angle) * off);
        }
    }
}
