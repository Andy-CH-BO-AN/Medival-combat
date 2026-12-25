using MedievalCombat.Combat;
using Unity.Cinemachine;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// Hit-stop and camera shake for everything the player takes part in: landing hits, being hit,
    /// blocks, parries, clashes, glancing off walls and knockdowns. Stronger events freeze and
    /// shake longer.
    /// </summary>
    [RequireComponent(typeof(MeleeCombatant))]
    public sealed class CombatFeedback : MonoBehaviour
    {
        [System.Serializable]
        public struct Response
        {
            [Min(0f)] public float hitStop;
            [Min(0f)] public float shake;

            public Response(float hitStop, float shake)
            {
                this.hitStop = hitStop;
                this.shake = shake;
            }
        }

        [SerializeField] private Response landHit = new Response(0.07f, 0.12f);
        [SerializeField] private Response landKill = new Response(0.13f, 0.2f);
        [SerializeField] private Response takeHit = new Response(0.09f, 0.5f);
        [SerializeField] private Response blocked = new Response(0.05f, 0.18f);
        [SerializeField] private Response parried = new Response(0.1f, 0.25f);
        [SerializeField] private Response guardBroken = new Response(0.09f, 0.45f);
        [SerializeField] private Response clash = new Response(0.08f, 0.3f);
        [SerializeField] private Response glance = new Response(0.04f, 0.2f);
        [SerializeField] private Response landKnockdown = new Response(0.12f, 0.25f);
        [SerializeField] private Response arrowLands = new Response(0.03f, 0f);
        [SerializeField] private Response knockedDown = new Response(0.1f, 0.7f);

        private MeleeCombatant _self;
        private Health _health;
        private CinemachineImpulseSource _impulse;

        private void Awake()
        {
            _self = GetComponent<MeleeCombatant>();
            _health = GetComponent<Health>();
            _impulse = GetComponent<CinemachineImpulseSource>();
        }

        private void Start() => EyeShake.HoldIn(_self.ViewAnchor);

        private void OnEnable()
        {
            MeleeCombatant.AnyHitLanded += OnAnyHit;
            MeleeCombatant.AnyContact += OnAnyContact;
            HitReactions.AnyReaction += OnAnyReaction;
            if (_health != null)
            {
                _health.Damaged += OnDamaged;
            }
        }

        private void OnDisable()
        {
            MeleeCombatant.AnyHitLanded -= OnAnyHit;
            MeleeCombatant.AnyContact -= OnAnyContact;
            HitReactions.AnyReaction -= OnAnyReaction;
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
            }
        }

        private void OnAnyHit(MeleeCombatant attacker, HitInfo hit, HitZone zone)
        {
            if (attacker == _self && hit.Kind == AttackKind.Shot)
            {
                Play(arrowLands, hit.Direction); // felt from afar, not in the hands
            }
            else if (attacker == _self)
            {
                Play(hit.Lethal ? landKill : landHit, hit.Direction);
            }
        }

        private void OnDamaged(Health health, HitInfo hit) => Play(takeHit, hit.Direction);

        private void OnAnyContact(CombatContact contact)
        {
            if (!contact.Involves(_self) || (contact.ByArrow && contact.Defender != _self))
            {
                return;
            }

            switch (contact.Type)
            {
                case ContactType.Blocked: Play(blocked, contact.Direction); break;
                case ContactType.Parried: Play(parried, contact.Direction); break;
                case ContactType.GuardBroken: Play(guardBroken, contact.Direction); break;
                case ContactType.Clash: Play(clash, contact.Direction); break;
                case ContactType.Environment: Play(glance, -contact.Direction); break;
            }
        }

        private void OnAnyReaction(HitReaction reaction)
        {
            if (reaction.Tier != HitReactionTier.Knockdown)
            {
                return;
            }

            if (reaction.Target.gameObject == gameObject)
            {
                Play(knockedDown, reaction.Push);
            }
            else if (reaction.Hit.Attacker == gameObject)
            {
                Play(landKnockdown, reaction.Push);
            }
        }

        private void Play(Response response, Vector3 direction)
        {
            HitStop.Request(response.hitStop);
            if (_impulse != null && response.shake > 0f)
            {
                Vector3 kick = direction.sqrMagnitude > 1e-6f ? direction.normalized : Random.onUnitSphere;
                _impulse.GenerateImpulseWithVelocity(kick * response.shake);
            }
        }
    }
}
