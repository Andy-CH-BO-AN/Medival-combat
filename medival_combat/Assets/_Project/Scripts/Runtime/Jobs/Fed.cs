using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using Unity.Cinemachine;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Lets the player feel what he has eaten and drunk (<see cref="Nourishment"/>): in his wounds, his breath, his arm,
    /// and, after too much of it, in what he sees. There is nothing on the screen for it but that.
    /// </summary>
    public sealed class Fed : MonoBehaviour
    {
        /// <summary>So long after a blow, his own or another's, he is still in the fight (s).</summary>
        private const float FightLasts = 6f;
        private const float MendsEvery = 0.5f;

        private readonly Fare _fare = new Fare();
        private MeleeCombatant _self;
        private FirstPersonMotor _motor;
        private Stamina _stamina;
        private HitReactions _reactions;
        private CinemachineCamera _camera;
        private float _foughtAt = float.NegativeInfinity, _mends, _nextMend, _sway;
        private Vector2 _swayed;

        private void Awake()
        {
            _self = GetComponent<MeleeCombatant>();
            TryGetComponent(out _motor);
            TryGetComponent(out _stamina);
            TryGetComponent(out _reactions);
        }

        private void Start()
        {
            foreach (CinemachineCamera candidate in FindObjectsByType<CinemachineCamera>())
            {
                if (_self.ViewAnchor != null && candidate.Follow == _self.ViewAnchor)
                {
                    _camera = candidate;
                }
            }
        }

        private void OnEnable()
        {
            _self.Fare = _fare;
            _self.Health.Damaged += OnStruck;
            _self.HitLanded += OnStrikes;
        }

        private void OnDisable()
        {
            _self.Health.Damaged -= OnStruck;
            _self.HitLanded -= OnStrikes;
            _self.Fare = Fare.None;
            if (_stamina != null)
            {
                (_stamina.Fed, _stamina.Warmth) = (1f, 1f);
            }

            if (_reactions != null)
            {
                _reactions.Nerve = 1f;
            }

            Roll(0f);
        }

        private void OnStruck(Health health, HitInfo hit) => _foughtAt = Time.time;

        private void OnStrikes(HitInfo hit, HitZone zone) => _foughtAt = Time.time;

        private void Update()
        {
            if (GamePause.IsPaused)
            {
                return;
            }

            Nourishment had = Nourishment.Current;
            if (!_self.IsDead)
            {
                _mends += had.Pass(Time.deltaTime, Time.time < _foughtAt + FightLasts) * _self.Health.Max;
                if (_mends > 0f && Time.time >= _nextMend)
                {
                    _self.Health.Mend(_mends);
                    (_mends, _nextMend) = (0f, Time.time + MendsEvery);
                }
            }

            (_fare.Damage, _fare.Shake) = (had.Damage, had.Shake);
            if (_stamina != null)
            {
                if (_stamina.Fed != had.Stamina)
                {
                    _stamina.Fed = had.Stamina;
                }

                _stamina.Warmth = had.Breath;
            }

            if (_reactions != null)
            {
                _reactions.Nerve = had.Steady;
            }

            See(_self.IsDead ? 0f : had.Sway);
        }

        /// <summary>His look wanders off and comes back, and the horizon with it.</summary>
        private void See(float wanted)
        {
            _sway = Mathf.MoveTowards(_sway, wanted, Time.deltaTime * 1.5f);
            if (_sway <= 0f && _swayed == Vector2.zero)
            {
                return;
            }

            float t = Time.time * 0.37f;
            var now = new Vector2(Mathf.PerlinNoise(t, 3.1f) * 2f - 1f, (Mathf.PerlinNoise(7.7f, t) * 2f - 1f) * 0.6f) * _sway;
            if (_motor != null)
            {
                _motor.AddLook(now - _swayed);
            }

            _swayed = now;
            Roll((Mathf.PerlinNoise(t * 0.8f, 11.3f) * 2f - 1f) * _sway * 1.6f);
        }

        private void Roll(float degrees)
        {
            if (_camera != null)
            {
                _camera.Lens.Dutch = degrees;
            }
        }
    }
}
