using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.UI
{
    /// <summary>
    /// Minimal debug HUD (IMGUI): crosshair, the swing direction a click would use, and the last hit.
    /// </summary>
    public sealed class CombatHud : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float lastHitSeconds = 1.5f;

        private PlayerCombatInput _input;
        private MeleeAttacker _attacker;
        private HitInfo _lastHit;
        private float _lastHitTime = float.NegativeInfinity;
        private GUIStyle _crosshairStyle;
        private GUIStyle _arrowStyle;
        private GUIStyle _hitStyle;

        private void Start()
        {
            _input = FindAnyObjectByType<PlayerCombatInput>();
            if (_input != null)
            {
                _attacker = _input.GetComponent<MeleeAttacker>();
                _attacker.HitLanded += OnHitLanded;
            }
        }

        private void OnDestroy()
        {
            if (_attacker != null)
            {
                _attacker.HitLanded -= OnHitLanded;
            }
        }

        private void OnHitLanded(HitInfo hit, HitZone zone)
        {
            _lastHit = hit;
            _lastHitTime = Time.time;
        }

        private void OnGUI()
        {
            if (_input == null)
            {
                return;
            }

            EnsureStyles();
            var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            GUI.Label(new Rect(center.x - 10f, center.y - 12f, 20f, 24f), "+", _crosshairStyle);

            SwingDirection shown = _attacker.IsAttacking ? _attacker.CurrentDirection : _input.PredictedDirection;
            Vector2 offset = shown.ToVector() * 34f;
            _arrowStyle.normal.textColor = _attacker.IsAttacking ? new Color(1f, 0.6f, 0.2f) : new Color(1f, 1f, 1f, 0.75f);
            GUI.Label(new Rect(center.x + offset.x - 15f, center.y - offset.y - 15f, 30f, 30f), shown.Arrow(), _arrowStyle);

            if (Time.time - _lastHitTime < lastHitSeconds)
            {
                string text = _lastHit.Lethal
                    ? $"{_lastHit.Zone.ToString().ToUpperInvariant()} — KILL"
                    : $"{_lastHit.Zone}  {_lastHit.Damage:0} dmg   ({_lastHit.Speed:0.0} m/s)";
                GUI.Label(new Rect(center.x - 200f, Screen.height * 0.68f, 400f, 30f), text, _hitStyle);
            }
        }

        private void EnsureStyles()
        {
            if (_crosshairStyle != null)
            {
                return;
            }

            _crosshairStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            _crosshairStyle.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
            _arrowStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _hitStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _hitStyle.normal.textColor = Color.white;
        }
    }
}
