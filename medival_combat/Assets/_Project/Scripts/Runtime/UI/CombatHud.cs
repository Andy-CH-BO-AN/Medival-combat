using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.UI
{
    /// <summary>
    /// What the player is told of his own fight (IMGUI), as he chose it (<see cref="CueSettings"/>).
    /// In words: crosshair with the swing direction a click would use, guard state, health and
    /// stamina bars, a call-out for blocks, parries and clashes, the last hit landed, staggers and
    /// knockdowns, and the death screen. Without words: what the fight itself does not show yet, as
    /// small signs (<see cref="CombatSigns"/>), and red at the edge a blow came from. In words the
    /// whole picture flashes. How badly he is hurt shows on his own arms (<see cref="Wounds"/>).
    /// </summary>
    public sealed class CombatHud : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float lastHitSeconds = 1.5f;
        [SerializeField, Min(0f)] private float calloutSeconds = 0.9f;
        [SerializeField, Min(0f)] private float hurtFlashSeconds = 0.35f;

        /// <summary>How long the arc towards whoever struck him stays (s).</summary>
        private const float HurtArcSeconds = 0.9f;

        private PlayerCombatInput _input;
        private DuelMatch _match;
        private MeleeCombatant _combatant;
        private Health _health;
        private Stamina _stamina;
        private PlayerVitals _vitals;

        private HitInfo _lastHit;
        private float _lastHitTime = float.NegativeInfinity;
        private string _callout;
        private Color _calloutColor;
        private float _calloutTime = float.NegativeInfinity;
        private int _calloutFrame = -1;
        private int _calloutPriority;
        private float _hurtTime = float.NegativeInfinity;
        private Vector3 _hurtFrom; // which way it came from (world)
        // Whose guard was broken last, by its colour. A sign of its own, whatever else the blow does.
        private Color _brokenColor;
        private float _brokenTime = float.NegativeInfinity;

        private GUIStyle _centerStyle;
        private GUIStyle _arrowStyle;
        private GUIStyle _bigStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _quiverStyle;
        private GUIStyle _leftStyle;

        private void Start()
        {
            if (FindAnyObjectByType<Wounds>() == null)
            {
                gameObject.AddComponent<Wounds>(); // wherever there is a fight there are these
                gameObject.AddComponent<BodyLanguage>();
            }

            _match = FindAnyObjectByType<DuelMatch>();
            _input = FindAnyObjectByType<PlayerCombatInput>();
            if (_input == null)
            {
                return;
            }

            _combatant = _input.GetComponent<MeleeCombatant>();
            _health = _input.GetComponent<Health>();
            _stamina = _input.GetComponent<Stamina>();
            _vitals = _input.GetComponent<PlayerVitals>();

            _combatant.HitLanded += OnHitLanded;
            MeleeCombatant.AnyContact += OnContact;
            MeleeCombatant.ShieldWorn += OnShieldWorn;
            HitReactions.AnyReaction += OnReaction;
            if (_health != null)
            {
                _health.Damaged += OnHurt;
            }
        }

        private void OnDestroy()
        {
            MeleeCombatant.AnyContact -= OnContact;
            MeleeCombatant.ShieldWorn -= OnShieldWorn;
            HitReactions.AnyReaction -= OnReaction;
            if (_combatant != null)
            {
                _combatant.HitLanded -= OnHitLanded;
            }

            if (_health != null)
            {
                _health.Damaged -= OnHurt;
            }
        }

        private void OnHitLanded(HitInfo hit, HitZone zone)
        {
            _lastHit = hit;
            _lastHitTime = Time.unscaledTime;
        }

        private void OnHurt(Health health, HitInfo hit)
        {
            _hurtTime = Time.unscaledTime;
            _hurtFrom = hit.Attacker != null ? hit.Attacker.transform.position - _input.transform.position : -hit.Direction;
            Callout(hit.Lethal ? $"{hit.Zone.ToString().ToUpperInvariant()} — 致命" : $"受傷 {hit.Zone} -{hit.Damage:0}",
                new Color(1f, 0.3f, 0.25f));
        }

        private void OnContact(CombatContact contact)
        {
            if (!contact.Involves(_combatant))
            {
                return;
            }

            bool defending = contact.Defender == _combatant;
            switch (contact.Type)
            {
                case ContactType.Parried:
                    Callout(defending ? "PARRY！反擊！" : "被 PARRY — 僵直", defending ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.6f, 0.2f));
                    break;
                case ContactType.Blocked:
                    Callout(defending ? "格擋" : "被擋下", new Color(0.75f, 0.85f, 1f));
                    break;
                case ContactType.GuardBroken:
                    Callout(defending ? "破防！" : "破防對手", defending ? new Color(1f, 0.35f, 0.25f) : new Color(0.4f, 1f, 0.5f));
                    (_brokenColor, _brokenTime) = (defending ? CombatSigns.Bad : CombatSigns.Good, Time.unscaledTime);
                    break;
                case ContactType.Clash:
                    Callout("互撞", new Color(1f, 0.85f, 0.4f));
                    break;
                case ContactType.Environment:
                    Callout("砍到障礙物", new Color(0.8f, 0.8f, 0.8f));
                    break;
            }
        }

        private void OnShieldWorn(MeleeCombatant bearer, float before, float now)
        {
            if (bearer == _combatant && now <= ShieldRules.Cracked && (now <= 0f || before > ShieldRules.Cracked))
            {
                Callout(now <= 0f ? "盾碎了！" : "盾快碎了", new Color(1f, 0.35f, 0.25f), 3);
            }
        }

        private void OnReaction(HitReaction reaction)
        {
            bool mine = reaction.Hit.Attacker != null && reaction.Hit.Attacker == _input.gameObject;
            bool me = reaction.Target.gameObject == _input.gameObject;
            switch (reaction.Tier)
            {
                case HitReactionTier.Knockdown when mine:
                    Callout("擊倒！", new Color(0.4f, 1f, 0.5f), 2);
                    break;
                case HitReactionTier.Knockdown when me:
                    Callout("被擊倒 — 爬起中", new Color(1f, 0.35f, 0.25f), 2);
                    break;
                case HitReactionTier.Stagger when mine:
                    Callout($"踉蹌 {Arrow(reaction.Direction)}", new Color(1f, 0.85f, 0.4f), 1);
                    break;
                case HitReactionTier.Stagger when me:
                    Callout("踉蹌", new Color(1f, 0.6f, 0.2f), 2);
                    break;
            }
        }

        private static string Arrow(StaggerDirection direction) => direction switch
        {
            StaggerDirection.Forward => "↑",
            StaggerDirection.ForwardRight => "↗",
            StaggerDirection.Right => "→",
            StaggerDirection.BackRight => "↘",
            StaggerDirection.Back => "↓",
            StaggerDirection.BackLeft => "↙",
            StaggerDirection.Left => "←",
            _ => "↖",
        };

        /// <summary>
        /// Shows a call-out. Within one frame a lower-priority call-out (e.g. "hurt") does not
        /// replace a higher one (e.g. "knocked down") raised by the same blow.
        /// </summary>
        private void Callout(string text, Color color, int priority = 1)
        {
            if (Time.frameCount == _calloutFrame && priority < _calloutPriority)
            {
                return;
            }

            _calloutFrame = Time.frameCount;
            _calloutPriority = priority;
            _callout = text;
            _calloutColor = color;
            _calloutTime = Time.unscaledTime;
        }

        private void OnGUI()
        {
            if (_input == null)
            {
                return;
            }

            MenuStyle.Fit();
            EnsureStyles();
            float now = Time.unscaledTime;
            var center = new Vector2(MenuStyle.Width * 0.5f, MenuStyle.Height * 0.5f);

            DrawHurtFlash(now);
            if (_match != null && _match.ShowingResult)
            {
                return; // it is over, and the result says how
            }

            if (_health != null && _health.IsDead)
            {
                if (CueSettings.Words)
                {
                    DrawDeath();
                }
                else if (BattleMatch.Active == null || !BattleMatch.Active.ShowingResult)
                {
                    // His eyes close over where he fell; nothing has to say it.
                    Blink.DrawLids(Mathf.Clamp01((now - _hurtTime) / CueTuning.LidSeconds) * CueTuning.LidsShut);
                }

                return;
            }

            Vector2 aim = center + SwayOnScreen();
            if (!CueSettings.Words)
            {
                DrawSigns(center, aim, now);
                return;
            }

            if (Event.current.type == EventType.Repaint)
            {
                _centerStyle.normal.textColor = OnEnemy() ? new Color(1f, 0.15f, 0.1f) : new Color(1f, 1f, 1f, 0.8f);
            }

            GUI.Label(new Rect(aim.x - 10f, aim.y - 12f, 20f, 24f), "+", _centerStyle);
            if (_combatant.HasBow && (_combatant.CurrentPhase == MeleeCombatant.Phase.Idle || _combatant.CurrentAttack == AttackKind.Shot)
                && _combatant.CurrentPhase != MeleeCombatant.Phase.Stunned)
            {
                DrawBow(aim);
            }
            else
            {
                DrawDirection(center);
            }

            DrawBars();
            DrawCallout(center, _callout, _calloutColor, now - _calloutTime);

            if (now - _lastHitTime < lastHitSeconds)
            {
                string text = _lastHit.Lethal
                    ? $"{_lastHit.Zone.ToString().ToUpperInvariant()} — KILL"
                    : $"{_lastHit.Zone}{(_lastHit.ShaftHit ? " (矛桿)" : "")}  {_lastHit.Damage:0} dmg   ({_lastHit.Speed:0.0} m/s)";
                GUI.Label(new Rect(center.x - 200f, MenuStyle.Height * 0.68f, 400f, 30f), text, _labelStyle);
            }
        }

        private void DrawCallout(Vector2 center, string text, Color color, float age)
        {
            if (age < calloutSeconds && !string.IsNullOrEmpty(text))
            {
                color.a = 1f - age / calloutSeconds;
                _bigStyle.normal.textColor = color;
                GUI.Label(new Rect(center.x - 250f, MenuStyle.Height * 0.3f, 500f, 40f), text, _bigStyle);
            }
        }

        // ------------------------------------------------------------------ without words

        /// <summary>The fight without words: only what cannot be seen or heard in it.</summary>
        private void DrawSigns(Vector2 center, Vector2 aim, float now)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            // In the Body style his blade, arms, wounds and ears tell him the rest. In the saddle weapons are
            // held as they are, so there the next cut and the stamina keep their signs.
            bool signs = CueSettings.Style == CueStyle.Signs;
            bool carried = signs || _combatant.Ride != null;
            CombatSigns.Dot(aim, OnEnemy() ? CombatSigns.Bad : CombatSigns.Plain);
            bool shooting = _combatant.HasBow && _combatant.CurrentPhase != MeleeCombatant.Phase.Stunned;
            if (shooting)
            {
                DrawBow(aim);
            }
            else if (!carried)
            {
                // his blade leans there
            }
            else if (_combatant.CurrentPhase == MeleeCombatant.Phase.Stunned)
            {
                CombatSigns.Cross(center, CombatSigns.Bad);
            }
            else if (_combatant.CanRiposte && _combatant.Weapon != null && !_combatant.Weapon.AllowsSwings)
            {
                CombatSigns.Notch(center, SwingDirection.Up, CombatSigns.Good, true); // fists and spears only go straight
            }
            else if (!_combatant.IsBlocking && _combatant.Weapon != null && _combatant.Weapon.AllowsSwings
                && !(_combatant.IsAttacking && _combatant.CurrentAttack != AttackKind.Swing))
            {
                bool riposte = _combatant.CanRiposte;
                SwingDirection next = _combatant.IsAttacking ? _combatant.CurrentDirection : _combatant.SwingFor(_input.PredictedDirection);
                CombatSigns.Notch(center, next, _combatant.IsAttacking ? CombatSigns.Strike : riposte ? CombatSigns.Good : CombatSigns.Plain, riposte);
            }

            float hurt = 1f - (now - _hurtTime) / HurtArcSeconds;
            if (signs && hurt > 0f)
            {
                CombatSigns.Arc(center, CombatSigns.Bearing(_combatant.ViewAnchor.forward, _hurtFrom), hurt);
            }

            if ((carried || _combatant.HasBow) && _stamina != null && _stamina.Current < _stamina.Max)
            {
                bool tooLow = !_combatant.HasBow && _stamina.Current < _combatant.BlockStaminaCost;
                CombatSigns.Thin(new Rect(center.x - 42f, center.y + 72f, 84f, 5f), _stamina.Current / _stamina.Max,
                    tooLow ? CombatSigns.Strike : CombatSigns.Plain, tooLow);
            }

            if (carried && _combatant.ShieldActive && _combatant.ShieldLeft < 1f)
            {
                bool cracked = _combatant.ShieldLeft <= ShieldRules.Cracked;
                CombatSigns.Thin(new Rect(center.x - 42f, center.y + 82f, 84f, 3f), _combatant.ShieldLeft,
                    cracked ? CombatSigns.Bad : CombatSigns.Plain, cracked);
            }

            float y = MenuStyle.Height - 40f;
            if (signs && _health != null && _health.Current < _health.Max)
            {
                CombatSigns.Thin(new Rect(24f, y, 220f, 8f), _health.Current / _health.Max, CombatSigns.Plain);
            }

            Mount mount = _combatant.Ride;
            if (signs && mount != null && mount.Health.Current < mount.Health.Max)
            {
                CombatSigns.Thin(new Rect(24f, y - 16f, 150f, 5f), mount.Health.Current / mount.Health.Max, CombatSigns.Plain);
            }

            float broken = (now - _brokenTime) / calloutSeconds;
            if (broken < 1f && (CueSettings.Style == CueStyle.Signs || !SoundSettings.Enabled))
            {
                CombatSigns.Split(center, broken, _brokenColor); // its own sound tells it otherwise
            }
        }

        /// <summary>How far a shaking bow arm has carried the aim (menu units, y down).</summary>
        private Vector2 SwayOnScreen()
        {
            Camera view = Camera.main;
            if (view == null || !_combatant.IsDrawing)
            {
                return Vector2.zero;
            }

            float perTangent = MenuStyle.Height * 0.5f / Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector2 sway = _combatant.AimSway * Mathf.Deg2Rad;
            return new Vector2(Mathf.Tan(sway.x), -Mathf.Tan(sway.y)) * perTangent;
        }

        /// <summary>How far the bow is drawn: grey too little to shoot, white, then gold at full draw.</summary>
        private void DrawBow(Vector2 aim)
        {
            DrawArrows();
            if (!_combatant.IsDrawing)
            {
                return;
            }

            const float width = 64f;
            float draw = _combatant.Draw;
            bool tiring = _combatant.HeldAtFullDraw > _combatant.Weapon.SteadyTime;
            Color fill = !_combatant.CanLoose ? new Color(0.65f, 0.65f, 0.65f)
                : tiring ? new Color(1f, 0.45f, 0.3f)
                : draw >= 1f ? new Color(1f, 0.8f, 0.3f) : Color.white;
            Bar(new Rect(aim.x - width * 0.5f, aim.y + 24f, width, 5f), draw, fill);
        }

        /// <summary>Which arrow is on the string and how many he has left, at the lower right; nothing where that never changes. Nothing else tells it, so in any style.</summary>
        private void DrawArrows()
        {
            Quiver arrows = _combatant.Arrows;
            int left = arrows.Left(arrows.Nocked);
            if (left == Quiver.Endless && !arrows.HasChoice)
            {
                return;
            }

            _quiverStyle ??= new GUIStyle(_labelStyle) { alignment = TextAnchor.MiddleRight };
            string text = arrows.IsEmpty ? "沒有箭了" : left == Quiver.Endless ? ArrowRules.Name(arrows.Nocked) : $"{ArrowRules.Name(arrows.Nocked)}　{left}";
            _quiverStyle.normal.textColor = left is >= 0 and <= 5 ? new Color(1f, 0.45f, 0.3f) : Color.white;
            GUI.Label(new Rect(MenuStyle.Width - 324f, MenuStyle.Height - 60f, 300f, 36f), text, _quiverStyle);
        }

        private void DrawDirection(Vector2 center)
        {
            string text;
            Color color;
            Vector2 offset;
            switch (_combatant.CurrentPhase)
            {
                case MeleeCombatant.Phase.Block:
                    text = "⛨";
                    color = new Color(0.6f, 0.85f, 1f);
                    offset = new Vector2(0f, -34f);
                    break;
                case MeleeCombatant.Phase.Stunned:
                    text = "✶";
                    color = new Color(1f, 0.45f, 0.3f);
                    offset = new Vector2(0f, -34f);
                    break;
                case MeleeCombatant.Phase.Windup:
                case MeleeCombatant.Phase.Release:
                case MeleeCombatant.Phase.Recovery:
                    if (_combatant.CurrentAttack is not (AttackKind.Thrust or AttackKind.Lance))
                    {
                        goto default;
                    }

                    text = _combatant.CurrentAttack == AttackKind.Lance ? "槍" : "刺";
                    color = new Color(1f, 0.6f, 0.2f);
                    offset = new Vector2(0f, -34f);
                    break;
                default:
                {
                    SwingDirection shown = _combatant.IsAttacking ? _combatant.CurrentDirection : _input.PredictedDirection;
                    text = shown.Arrow();
                    color = _combatant.IsAttacking ? new Color(1f, 0.6f, 0.2f)
                        : _combatant.CanRiposte ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 1f, 1f, 0.75f);
                    offset = shown.ToVector() * 34f;
                    break;
                }
            }

            _arrowStyle.normal.textColor = color;
            GUI.Label(new Rect(center.x + offset.x - 15f, center.y - offset.y - 15f, 30f, 30f), text, _arrowStyle);
        }

        /// <summary>The mount's hit points over the rider's, and how to get on or off.</summary>
        private void DrawMount(float x, float y, float width, float height)
        {
            Mount mount = _combatant.Ride;
            string hint = null;
            if (mount != null)
            {
                Bar(new Rect(x, y - 18f, width, height), mount.Health.Current / mount.Health.Max, new Color(0.62f, 0.42f, 0.22f));
                hint = $"坐騎  {Mathf.Abs(mount.Motor.Speed) * 3.6f:0} km/h{(Mathf.Abs(mount.Motor.Speed) < Rider.SlowEnough ? "   長按 E：下馬" : _combatant.CanCouch ? "   按住 Q：平舉騎槍" : "")}";
            }
            else if (_combatant.TryGetComponent(out Rider rider) && !rider.IsMounted && rider.FindMount() != null)
            {
                hint = "長按 E：上馬";
            }

            if (_combatant.OnLadder != null)
            {
                hint = _combatant.ShieldActive ? "W、S：上下爬   空白鍵：放手   按住右鍵：舉盾護頭" : "W、S：上下爬   空白鍵：放手";
            }
            else if (Climber.Find(_combatant) != null)
            {
                hint = "E：爬梯子";
            }

            if (hint != null)
            {
                GUI.Label(new Rect(x, y - (mount != null ? 74f : 56f), 420f, 24f), hint, _leftStyle ??= new GUIStyle(_labelStyle) { alignment = TextAnchor.MiddleLeft });
            }
        }

        private void DrawBars()
        {
            const float width = 220f;
            const float height = 12f;
            const float x = 24f;
            float y = MenuStyle.Height - 54f;

            if (_health != null)
            {
                Bar(new Rect(x, y, width, height), _health.Current / _health.Max, new Color(0.8f, 0.15f, 0.12f));
            }

            if (_stamina != null)
            {
                bool tooLow = _stamina.Current < _combatant.BlockStaminaCost;
                Bar(new Rect(x, y + 18f, width, height), _stamina.Current / _stamina.Max,
                    tooLow ? new Color(0.95f, 0.5f, 0.15f) : new Color(0.9f, 0.8f, 0.25f));
            }

            DrawMount(x, y, width, height);
            WeaponDefinition weapon = _combatant.Weapon;
            if (weapon != null)
            {
                string text = weapon.DisplayName;
                if (_combatant.CurrentPhase == MeleeCombatant.Phase.ChangingWeapon)
                {
                    text += "  換手中…";
                }

                if (_combatant.ShieldActive)
                {
                    text = $"{text}   ＋{_combatant.Shield.DisplayName} {Mathf.CeilToInt(_combatant.ShieldLeft * 100f)}%";
                }

                TextAnchor previous = _labelStyle.alignment;
                _labelStyle.alignment = TextAnchor.MiddleLeft;
                GUI.Label(new Rect(x, y - (_combatant.Ride != null ? 48f : 30f), 720f, 24f), text, _labelStyle);
                _labelStyle.alignment = previous;
            }
        }

        private static void Bar(Rect rect, float fraction, Color fill)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fraction), rect.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private void DrawHurtFlash(float now)
        {
            float age = now - _hurtTime;
            bool dead = _health != null && _health.IsDead;
            float alpha = dead ? 0.45f : age < hurtFlashSeconds ? 0.35f * (1f - age / hurtFlashSeconds) : 0f;
            if (alpha <= 0f)
            {
                return;
            }

            if (!dead && !CueSettings.Words)
            {
                DrawHurtEdge(alpha / 0.35f * CueTuning.HurtAlpha);
                return;
            }

            Color previous = GUI.color;
            GUI.color = new Color(0.6f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, MenuStyle.Width, MenuStyle.Height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        /// <summary>Red from the side the blow came from: ahead is up, behind is down.</summary>
        private void DrawHurtEdge(float alpha)
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            float bearing = CombatSigns.Bearing(_combatant.ViewAnchor.forward, _hurtFrom) * Mathf.Deg2Rad;
            float side = Mathf.Sin(bearing), ahead = Mathf.Cos(bearing);
            bool nowhere = new Vector2(_hurtFrom.x, _hurtFrom.z).sqrMagnitude < 0.01f; // a fall: from all round
            float w = MenuStyle.Width * CueTuning.HurtEdge, h = MenuStyle.Height * CueTuning.HurtEdge;
            CombatSigns.Edge(new Rect(0f, 0f, w, MenuStyle.Height), false, false, alpha * (nowhere ? 0.6f : Mathf.Max(0f, -side)));
            CombatSigns.Edge(new Rect(MenuStyle.Width - w, 0f, w, MenuStyle.Height), false, true, alpha * (nowhere ? 0.6f : Mathf.Max(0f, side)));
            CombatSigns.Edge(new Rect(0f, 0f, MenuStyle.Width, h), true, false, alpha * (nowhere ? 0.6f : Mathf.Max(0f, ahead)));
            CombatSigns.Edge(new Rect(0f, MenuStyle.Height - h, MenuStyle.Width, h), true, true, alpha * (nowhere ? 0.6f : Mathf.Max(0f, -ahead)));
        }

        /// <summary>In a battle of two sides the crosshair turns red on a living enemy.</summary>
        private bool OnEnemy()
        {
            Health met = _combatant.Side == Sides.None ? null : _combatant.AimedAt();
            return met != null && !met.IsDead && Sides.AreEnemies(_combatant, met);
        }

        private void DrawDeath()
        {
            _bigStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(0f, MenuStyle.Height * 0.4f, MenuStyle.Width, 40f), "你死了", _bigStyle);
            if (_vitals != null && _vitals.AutoRespawn)
            {
                GUI.Label(new Rect(0f, MenuStyle.Height * 0.4f + 44f, MenuStyle.Width, 30f),
                    $"{_vitals.RespawnCountdown:0.0} 秒後重生", _labelStyle);
            }
        }

        private void EnsureStyles()
        {
            if (_centerStyle != null)
            {
                return;
            }

            _centerStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            _centerStyle.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
            _arrowStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _labelStyle.normal.textColor = Color.white;
        }
    }
}
