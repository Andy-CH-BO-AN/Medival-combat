using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Climbing
{
    /// <summary>
    /// A fighter on a <see cref="Ladder"/>. He is carried along it as a rider is by his mount; his hands
    /// are full, so he does not strike, and any blow that would make him stagger throws him off. Others may
    /// climb it above and below him. With a shield he can hold that over his head and climb on with one hand,
    /// slower. <see cref="SoldierBody"/> puts his hands and feet on the rungs.
    /// </summary>
    [DefaultExecutionOrder(30)] // like a rider: after whoever steers him
    [RequireComponent(typeof(MeleeCombatant))]
    public sealed class Climber : MonoBehaviour
    {
        /// <summary>How far to either side of the ladder he can look (degrees).</summary>
        public const float LookLimit = 100f;
        private const float UpSpeed = 1.05f, DownSpeed = 1.35f;
        /// <summary>With one hand, the shield held over his head in the other, he goes this much of it.</summary>
        private const float OneHanded = 0.65f;
        private float _looksAgain;
        private const float TakeSeconds = 0.45f, TurnSeconds = 0.95f, OverSeconds = 0.75f, OverWallSeconds = 1.1f, DownSeconds = 0.25f;
        /// <summary>His feet hang no lower than this: from here he steps down (m above the ground).</summary>
        internal const float Lowest = 0.12f;

        private enum Step
        {
            Off,
            TakingHold,
            Climbing,
            SteppingOver,
            SteppingDown,
        }

        private MeleeCombatant _fighter;
        private FirstPersonMotor _motor;
        private CharacterController _controller;
        private Mannequin _mannequin;
        private HitReactions _reactions;
        private Step _step;
        private float _stepTime;
        private float _stepSeconds;
        private float _way;
        private float _height;
        private bool _fromAbove;
        private Vector3 _from;
        private float _yawFrom;
        private Vector3 _to;
        private Vector3 _placed;

        public Ladder Current { get; private set; }
        public MeleeCombatant Fighter => _fighter;
        public bool IsClimbing => Current != null;
        /// <summary>He has it in both hands and may go up or down.</summary>
        public bool HasHold => _step == Step.Climbing;
        /// <summary>Where he is going: up (above 0), down (below 0), or he hangs on.</summary>
        public float Way => _way;
        /// <summary>How high his feet are above the foot of the tower (m).</summary>
        public float Height => _height;
        /// <summary>How much of him is the ladder's rather than the ground's, 0..1.</summary>
        public float Hold { get; private set; }

        public static Climber Of(MeleeCombatant fighter) =>
            fighter.TryGetComponent(out Climber climber) ? climber : fighter.gameObject.AddComponent<Climber>();

        private void Awake()
        {
            _fighter = GetComponent<MeleeCombatant>();
            _motor = GetComponent<FirstPersonMotor>();
            _controller = GetComponent<CharacterController>();
            _mannequin = GetComponent<Mannequin>();
            _reactions = GetComponent<HitReactions>();
        }

        private void OnEnable()
        {
            if (_reactions != null)
            {
                _reactions.Reacted += OnReacted;
            }
        }

        private void OnDisable()
        {
            if (_reactions != null)
            {
                _reactions.Reacted -= OnReacted;
            }

            if (Current != null)
            {
                Leave();
            }
        }

        // ------------------------------------------------------------------ on and off

        /// <summary>The ladder he could climb from where he stands, or null.</summary>
        public static Ladder Find(MeleeCombatant fighter)
        {
            if (fighter.OnLadder == null && fighter.Ride == null)
            {
                Vector3 at = fighter.transform.position;
                foreach (Ladder ladder in Ladder.All)
                {
                    if (ladder.InReach(at) && ladder.HasRoomAt(StartsAt(ladder, at)))
                    {
                        return ladder;
                    }
                }
            }

            return null;
        }

        /// <summary>How high his feet are when he takes hold of it from here: at its foot, or up on the deck.</summary>
        private static float StartsAt(Ladder ladder, Vector3 at) =>
            ladder.InReachBelow(at) ? ladder.Lowest : ladder.Highest;

        /// <summary>Takes hold of it, from below or from the deck. Not from the saddle, and not where another is in the way.</summary>
        public bool TryTake(Ladder ladder)
        {
            if (ladder == null || Current != null || _fighter.Ride != null || _fighter.IsDead
                || (_reactions != null && _reactions.IsDown) || !ladder.InReach(transform.position))
            {
                return false;
            }

            float start = StartsAt(ladder, transform.position);
            if (!ladder.HasRoomAt(start))
            {
                return false;
            }

            Current = ladder;
            _fromAbove = !ladder.InReachBelow(transform.position);
            _height = start;
            ladder.Bear(this);
            _fighter.TakeToLadder(ladder);
            _way = 0f;
            Hold = 0f;
            _motor.Carry(true);
            _controller.enabled = false;
            if (_mannequin != null)
            {
                _mannequin.TreadmillVelocity = Vector3.zero; // carried, not walking
            }

            Begin(Step.TakingHold, _fromAbove ? TurnSeconds : TakeSeconds, ladder.Hanging(_height));
            return true;
        }

        /// <summary>1: up; -1: down; 0: hangs on.</summary>
        public void Steer(float way) => _way = Mathf.Clamp(way, -1f, 1f);

        /// <summary>Lets go and drops from where he is.</summary>
        public void LetGo()
        {
            if (Current == null)
            {
                return;
            }

            // On his way over the edge already: he is on the deck.
            bool inside = _step == Step.SteppingOver && _stepTime > _stepSeconds * 0.6f || (_step == Step.TakingHold && _fromAbove && _stepTime < _stepSeconds * 0.4f);
            Vector3 back = -Current.Facing;
            Leave();
            if (!inside)
            {
                _motor.AddKnockback(back * 1.6f, 2.5f);
            }
        }

        /// <summary>Whatever makes him stagger throws him off.</summary>
        private void OnReacted(HitReaction reaction)
        {
            if (Current != null && reaction.Tier != HitReactionTier.Flinch)
            {
                LetGo();
            }
        }

        private void Leave()
        {
            Ladder ladder = Current;
            Current = null;
            _step = Step.Off;
            Hold = 0f;
            if (ladder != null)
            {
                ladder.Free(this);
            }

            if (_mannequin != null)
            {
                _mannequin.TreadmillVelocity = null;
            }

            _controller.enabled = true;
            _motor.Carry(false);
            _fighter.LeaveLadder();
        }

        // ------------------------------------------------------------------ carried along

        private void Begin(Step step, float seconds, Vector3 to)
        {
            _step = step;
            _stepTime = 0f;
            _stepSeconds = seconds;
            _from = _placed = transform.position;
            _to = to;
            _yawFrom = transform.eulerAngles.y;
        }

        private void Update()
        {
            if (_step == Step.Off)
            {
                return;
            }

            if (Current == null || (transform.position - _placed).sqrMagnitude > 0.04f)
            {
                Leave(); // the ladder is gone, or somebody has put him elsewhere
                return;
            }

            _stepTime += Time.deltaTime;
            float t = Mathf.Clamp01(_stepTime / _stepSeconds);
            float facing = Current.transform.eulerAngles.y;
            switch (_step)
            {
                case Step.TakingHold:
                {
                    // From the deck he turns round and backs out through the gap before he goes down.
                    float over = SwingMath.SmoothStep01(Mathf.Clamp01(t / (_fromAbove ? 0.8f : 1f)));
                    float down = SwingMath.SmoothStep01(Mathf.Clamp01((t - 0.55f) / 0.45f));
                    Vector3 at = Vector3.Lerp(_from, _to, over);
                    at.y = Mathf.Lerp(_from.y, _to.y, _fromAbove ? down : over);
                    Place(at);
                    float turned = SwingMath.SmoothStep01(Mathf.Clamp01(t / 0.6f));
                    transform.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(_yawFrom, facing, turned), 0f);
                    Hold = SwingMath.SmoothStep01(Mathf.Clamp01(_fromAbove ? (t - 0.4f) / 0.6f : t));
                    if (t >= 1f)
                    {
                        _step = Step.Climbing;
                    }

                    break;
                }

                case Step.Climbing:
                    Hold = 1f;
                    Climb();
                    break;

                case Step.SteppingOver:
                {
                    float up = SwingMath.SmoothStep01(Mathf.Clamp01(t / 0.6f));
                    float over = SwingMath.SmoothStep01(Mathf.Clamp01((t - 0.15f) / 0.85f));
                    Vector3 at = Vector3.Lerp(_from, _to, over);
                    at.y = Mathf.Lerp(_from.y, _to.y, up);
                    if (Current.Shape.OnWall)
                    {
                        // Up onto the sill between two merlons, across it, and down behind it.
                        float sill = Current.transform.position.y + Current.Shape.Deck + 0.04f;
                        at.y = t < 0.4f ? Mathf.Lerp(_from.y, sill, SwingMath.SmoothStep01(t / 0.4f))
                            : t < 0.7f ? sill : Mathf.Lerp(sill, _to.y, (t - 0.7f) / 0.3f * ((t - 0.7f) / 0.3f));
                        float across = SwingMath.SmoothStep01(Mathf.Clamp01((t - 0.2f) / 0.6f));
                        (at.x, at.z) = (Mathf.Lerp(_from.x, _to.x, across), Mathf.Lerp(_from.z, _to.z, across));
                    }

                    Place(at);
                    Hold = 1f - SwingMath.SmoothStep01(Mathf.Clamp01((t - 0.25f) / 0.6f));
                    if (t >= 1f)
                    {
                        Leave();
                    }

                    break;
                }

                case Step.SteppingDown:
                    Place(Vector3.Lerp(_from, _to, SwingMath.SmoothStep01(t)));
                    Hold = 1f - t;
                    if (t >= 1f)
                    {
                        Leave();
                    }

                    break;
            }

            if (Current != null && _step != Step.TakingHold)
            {
                float turn = Mathf.DeltaAngle(facing, transform.eulerAngles.y);
                transform.rotation = Quaternion.Euler(0f, facing + Mathf.Clamp(turn, -LookLimit, LookLimit), 0f);
            }
        }

        private void Climb()
        {
            float ground = Current.Ground, highest = Current.Highest;
            float speed = (_way > 0f ? UpSpeed : DownSpeed) * (_fighter.ShieldOverhead ? OneHanded : 1f);
            _height = Current.Between(this, _height, _height + _way * speed * Time.deltaTime);
            if (_way > 0f && _height >= highest && Time.time >= _looksAgain)
            {
                if (Current.TryFindLanding(_fighter, out Vector3 landing))
                {
                    _height = highest;
                    Begin(Step.SteppingOver, Current.Shape.OnWall ? OverWallSeconds : OverSeconds, landing);
                    return;
                }

                _looksAgain = Time.time + 0.1f; // others stand in the way
            }

            if (_way < 0f && _height <= ground + Lowest)
            {
                Vector3 off = Current.Foot - Current.Facing * 0.1f;
                off.y += ground - Current.HeightOf(off) + 0.03f;
                Begin(Step.SteppingDown, DownSeconds, off);
                return;
            }

            _height = Mathf.Clamp(_height, ground + Lowest, highest);
            Place(Current.Hanging(_height));
        }

        private void Place(Vector3 at) => transform.position = _placed = at;
    }
}
