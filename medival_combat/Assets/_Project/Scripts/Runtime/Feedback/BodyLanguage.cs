using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// Lets the fighters near the eye show how they are in how they carry themselves. The player's blade
    /// leans to where his next cut will go; weariness and wounds let weapon and shield sink, and they shake
    /// once he is too weak to block; a parry or a broken guard knocks them aside. The others stoop as well.
    /// It is only how things are held between blows: a strike starts and hits as it always did. On
    /// horseback, and with a bow, weapons are held as they are; those have their own signs. Not in words
    /// (<see cref="CueStyle.Words"/>).
    /// </summary>
    [DefaultExecutionOrder(95)] // before the fighters (100) pose their weapons
    public sealed class BodyLanguage : MonoBehaviour
    {
        private const float LookEvery = 0.4f;

        private readonly Dictionary<MeleeCombatant, Carriage> _seen = new Dictionary<MeleeCombatant, Carriage>();
        private readonly List<MeleeCombatant> _gone = new List<MeleeCombatant>();
        private float _nextLook;

        private void OnEnable() => MeleeCombatant.AnyContact += OnContact;

        private void OnDisable()
        {
            MeleeCombatant.AnyContact -= OnContact;
            foreach (Carriage carriage in _seen.Values)
            {
                carriage.LetGo();
            }

            _seen.Clear();
        }

        private void LateUpdate()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Marks);
            Camera view = Camera.main;
            if (view == null)
            {
                return;
            }

            Vector3 eye = view.transform.position, gaze = view.transform.forward;
            if (Time.time >= _nextLook && !CueSettings.Words)
            {
                _nextLook = Time.time + LookEvery;
                foreach (MeleeCombatant man in MeleeCombatant.All)
                {
                    if (!_seen.ContainsKey(man) && IsNear(man, eye, gaze) && !man.IsDead)
                    {
                        _seen.Add(man, new Carriage(man));
                    }
                }
            }

            _gone.Clear();
            foreach (KeyValuePair<MeleeCombatant, Carriage> pair in _seen)
            {
                bool near = pair.Key != null && !pair.Key.IsDead && !CueSettings.Words && IsNear(pair.Key, eye, gaze);
                if (pair.Key == null || !pair.Value.Tick(Time.deltaTime, near))
                {
                    pair.Value.LetGo();
                    _gone.Add(pair.Key);
                }
            }

            foreach (MeleeCombatant gone in _gone)
            {
                _seen.Remove(gone);
            }
        }

        private static bool IsNear(MeleeCombatant man, Vector3 eye, Vector3 gaze) =>
            FarSight.Seems(man.transform.position - eye, gaze) < CueTuning.CarriedWithin;

        private void OnContact(CombatContact contact)
        {
            Carriage attacker = Of(contact.Attacker), defender = Of(contact.Defender);
            float mine = 0f, theirs = 0f;
            switch (contact.Type)
            {
                case ContactType.GuardBroken:
                    theirs = CueTuning.JoltBroken;
                    break;
                case ContactType.Parried:
                    (mine, theirs) = (CueTuning.JoltParried, CueTuning.JoltStopping);
                    break;
                case ContactType.Blocked:
                    (mine, theirs) = (CueTuning.JoltStopped, CueTuning.JoltStopping);
                    break;
                case ContactType.Clash:
                    mine = theirs = CueTuning.JoltStopped;
                    break;
                case ContactType.Environment:
                    mine = CueTuning.JoltStopped;
                    break;
            }

            if (!contact.ByArrow)
            {
                attacker?.Knock(-contact.Direction, mine); // back the way it came
            }

            defender?.Knock(contact.Direction, theirs);
        }

        private Carriage Of(MeleeCombatant man) => man != null && _seen.TryGetValue(man, out Carriage carriage) ? carriage : null;

        /// <summary>How one of them carries himself.</summary>
        private sealed class Carriage
        {
            private readonly MeleeCombatant _man;
            private readonly PlayerCombatInput _input; // the player only
            private readonly SoldierBody _body;
            private readonly float _own; // nobody shakes in time with another
            private float _shown;        // 0..1: comes and goes, never at once
            private float _free;         // 0 while he strikes .. 1 between blows
            private float _dazed;        // 0..1: struck or parried, he cannot do anything
            private float _blocking;
            private float _tired;        // 0..1, wounds counted in
            private float _weak;         // 0..1: could not stop a blow
            private float _breath, _heave;
            private Vector2 _lean;
            private Vector3 _knock, _knockSpeed; // turned about this axis by its length (view space, degrees)

            public Carriage(MeleeCombatant man)
            {
                _man = man;
                _input = man.GetComponent<PlayerCombatInput>();
                _body = man.GetComponent<SoldierBody>();
                _own = Random.value * 100f;
                man.CarryWeapon = Weapon;
                man.CarryShield = Shield;
            }

            public void LetGo()
            {
                if (_man != null)
                {
                    _man.CarryWeapon = null;
                    _man.CarryShield = null;
                }

                if (_body != null)
                {
                    _body.Stoop = 0f;
                }
            }

            private bool LeavesAlone => _shown <= 0f || _man.WeaponPoseSuspended;

            /// <summary>A blow against what he holds, along <paramref name="direction"/> (world).</summary>
            public void Knock(Vector3 direction, float degrees)
            {
                if (_man == null || _man.ViewAnchor == null || degrees <= 0f)
                {
                    return;
                }

                Vector3 way = _man.ViewAnchor.InverseTransformDirection(direction);
                Vector3 axis = Vector3.Cross(Vector3.up, way);
                axis = axis.sqrMagnitude > 0.01f ? axis.normalized : Vector3.right;
                // This fast it swings out about that far before the spring has it back.
                float most = CueTuning.JoltBroken * Mathf.Sqrt(CueTuning.JoltSpring) * 2.15f;
                _knockSpeed = Vector3.ClampMagnitude(_knockSpeed + axis * (degrees * Mathf.Sqrt(CueTuning.JoltSpring) * 2.15f), most);
            }

            /// <summary>False once nothing of it is to be seen any more.</summary>
            public bool Tick(float dt, bool near)
            {
                // What a bow or a rider's arm does is its own.
                bool shows = near && !_man.HasBow && _man.Ride == null;
                _shown = Mathf.MoveTowards(_shown, shows ? 1f : 0f, 3f * dt);
                bool striking = _man.IsAttacking && _man.CurrentPhase != MeleeCombatant.Phase.Recovery;
                _free = Mathf.MoveTowards(_free, striking ? 0f : 1f, (striking ? 9f : 4f) * dt);
                _dazed = Mathf.MoveTowards(_dazed, _man.IsStunned ? 1f : 0f, 8f * dt);
                _blocking = Mathf.MoveTowards(_blocking, _man.IsBlocking ? 1f : 0f, 6f * dt);

                Stamina stamina = _man.Stamina;
                Health health = _man.Health;
                float breathLeft = stamina != null && stamina.Max > 0f ? stamina.Current / stamina.Max : 1f;
                float lifeLeft = health != null && health.Max > 0f ? health.Current / health.Max : 1f;
                float tired = Mathf.InverseLerp(CueTuning.TiredFrom, CueTuning.TiredAt, breathLeft);
                float hurt = Mathf.InverseLerp(CueTuning.HurtFrom, CueTuning.HurtAt, lifeLeft);
                _tired = Mathf.MoveTowards(_tired, Mathf.Max(tired, hurt * CueTuning.HurtShare), 2f * dt);
                _weak = Mathf.MoveTowards(_weak, stamina != null && stamina.Current < _man.BlockStaminaCost ? 1f : 0f, 4f * dt);

                float effort = CombatAudio.Effort(stamina, health);
                _breath += dt * 2f * Mathf.PI / Mathf.Lerp(CueTuning.BreathSlow, CueTuning.BreathFast, effort);
                _heave = Mathf.Sin(_breath) * Mathf.Lerp(CueTuning.HeaveCalm, CueTuning.HeaveHard, effort);

                Vector2 lean = Vector2.zero;
                if (_input != null && !_man.HasBow && _man.Weapon != null && !_man.IsBlocking && !_man.IsStunned)
                {
                    bool riposte = _man.CanRiposte;
                    lean = _man.Weapon.AllowsSwings ? _man.SwingFor(_input.PredictedDirection).ToVector() * (riposte ? CueTuning.LeanRiposte : 1f)
                        : riposte ? Vector2.up : Vector2.zero; // fists and spears only go straight
                }

                _lean = Vector2.Lerp(_lean, lean, 1f - Mathf.Exp(-CueTuning.LeanSpeed * dt));

                for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.01f)
                {
                    float step = Mathf.Min(left, 0.01f);
                    _knockSpeed += (-CueTuning.JoltSpring * _knock - CueTuning.JoltDamping * _knockSpeed) * step;
                    _knock += _knockSpeed * step;
                }

                if (_body != null)
                {
                    float stoop = Mathf.Max(tired * CueTuning.StoopTired, hurt * CueTuning.StoopHurt) + _heave * 100f;
                    _body.Stoop = Mathf.MoveTowards(_body.Stoop, Mathf.Max(0f, stoop) * _shown * _free, (striking ? 140f : 40f) * dt); // upright before the blow comes round
                }

                return near || _shown > 0f;
            }

            private Pose Weapon(Pose pose)
            {
                if (LeavesAlone)
                {
                    return pose;
                }

                // The blade's own way: a sword's stands up, a spear's lies along the view.
                Vector3 blade = pose.rotation * Vector3.forward;
                float upright = Mathf.Clamp01(Mathf.Abs(blade.y));
                Vector3 aside = Vector3.Cross(blade, Vector3.right); // about this its point goes to the right
                float sag = _tired * _free * Mathf.Lerp(1f, CueTuning.SagInBlock, _blocking);
                float shake = _weak * _free * Mathf.Lerp(1f, CueTuning.ShakeInBlock, _blocking);

                float up = Mathf.Max(0f, _lean.y) * _free, down = Mathf.Max(0f, -_lean.y) * _free;
                Vector3 turn = aside * (_lean.x * _free * CueTuning.LeanAside);
                turn.x += Mathf.Min(down * CueTuning.LeanDown, Mathf.Lerp(CueTuning.LeanDownSpear, 90f, upright)) - up * CueTuning.LeanUp;
                turn.z += up * CueTuning.LeanUpInward * upright; // tipped back it seems to swing right: hold it in
                // The player's own must still tell the next cut when he is worn out: it sinks more than it tips.
                turn += _input != null
                    ? new Vector3(Mathf.Lerp(CueTuning.OwnSagSpear, CueTuning.OwnSag, upright) * sag, 0f, 0f)
                    : new Vector3(CueTuning.SagForward * sag, 0f, 0f) + aside * (CueTuning.SagOutward * sag);
                turn += Shaking(0f) * (CueTuning.Shake * shake) + _knock;

                var shift = new Vector3(_lean.x * _free * CueTuning.LeanHand, up * CueTuning.LeanLift - down * CueTuning.LeanHand - CueTuning.SagDown * sag + _heave * _free, 0f);
                shift += Shaking(20f) * (CueTuning.ShakeHand * shake) + Vector3.Cross(_knock, Vector3.up) * CueTuning.JoltHand;
                if (_input != null)
                {
                    // Knocked out to the side it would be out of his sight: he sees his hand sway there.
                    shift += CueTuning.DazedHand * _dazed;
                    turn.z += Mathf.Sin(Time.time * CueTuning.DazedSwayRate) * CueTuning.DazedSway * _dazed;
                }

                return Moved(pose, turn, shift);
            }

            private Pose Shield(Pose pose)
            {
                if (LeavesAlone)
                {
                    return pose;
                }

                // It is what stops a blade, too: it is never carried far from where the guard is.
                float sag = _tired * _free * Mathf.Lerp(1f, CueTuning.SagInBlock, _blocking);
                float shake = _weak * _free * Mathf.Lerp(1f, CueTuning.ShakeInBlock, _blocking);
                Vector3 turn = Shaking(40f) * (CueTuning.Shake * 0.6f * shake) + _knock * 0.5f;
                Vector3 shift = new Vector3(0f, _heave * _free - CueTuning.ShieldSag * sag, 0f) + Shaking(60f) * (CueTuning.ShakeHand * shake)
                    + Vector3.Cross(_knock, Vector3.up) * (CueTuning.JoltHand * 0.6f);
                return Moved(pose, turn, shift);
            }

            private Pose Moved(Pose pose, Vector3 turn, Vector3 shift)
            {
                turn *= _shown;
                return new Pose(pose.position + shift * _shown, Quaternion.AngleAxis(turn.magnitude, turn) * pose.rotation);
            }

            private Vector3 Shaking(float other)
            {
                float t = Time.time * CueTuning.ShakeRate;
                return new Vector3(Mathf.PerlinNoise(t, _own + other) - 0.5f, Mathf.PerlinNoise(t, _own + other + 5f) - 0.5f, Mathf.PerlinNoise(t, _own + other + 10f) - 0.5f) * 2f;
            }
        }
    }
}
