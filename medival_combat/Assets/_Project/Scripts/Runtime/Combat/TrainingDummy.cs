using System.Collections.Generic;
using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Practice target: falls over in the direction of the killing blow, and stands back up where it
    /// started after a delay. Every hit makes it flash and shows the damage, where the player wants a
    /// fight told in words (see <see cref="CueSettings"/>).
    /// A post dummy (one Rigidbody on the root) topples as a whole; a <see cref="Mannequin"/>
    /// goes ragdoll (through <see cref="HitReactions"/> when it has them).
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class TrainingDummy : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float respawnDelay = 3f;
        [SerializeField, Min(0f)] private float toppleImpulse = 60f;
        [SerializeField] private Color flashColor = new Color(1f, 0.25f, 0.2f);
        [SerializeField, Min(0f)] private float flashSeconds = 0.12f;
        [SerializeField, Min(0f)] private float popupSeconds = 1.2f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private struct Popup
        {
            public Vector3 Position;
            public string Text;
            public Color Color;
            public float Born;
        }

        private readonly List<Popup> _popups = new List<Popup>();
        private Health _health;
        private Rigidbody _body;
        private Mannequin _mannequin;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _flashBlock;
        private Vector3 _homePosition;
        private Quaternion _homeRotation;
        private float _flashUntil = float.NegativeInfinity;
        private float _reviveAt = float.PositiveInfinity;
        private GUIStyle _popupStyle;

        public float RespawnDelay
        {
            get => respawnDelay;
            set => respawnDelay = Mathf.Max(0f, value);
        }

        public bool IsToppled => _mannequin != null ? _mannequin.IsLimp : _body != null && !_body.isKinematic;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _body = GetComponent<Rigidbody>();
            _mannequin = GetComponent<Mannequin>();
            if (_body != null)
            {
                _body.isKinematic = true;
            }

            _renderers = GetComponentsInChildren<Renderer>();
            _flashBlock = new MaterialPropertyBlock();
            _flashBlock.SetColor(BaseColorId, flashColor);
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
        }

        private void Update()
        {
            if (Time.time >= _flashUntil && _flashUntil > float.NegativeInfinity)
            {
                SetFlash(false);
                _flashUntil = float.NegativeInfinity;
            }

            if (Time.time >= _reviveAt)
            {
                StandUp();
            }

            _popups.RemoveAll(p => Time.time - p.Born > popupSeconds);
        }

        private void OnDamaged(Health health, HitInfo hit)
        {
            if (!CueSettings.Words)
            {
                return;
            }

            SetFlash(true);
            _flashUntil = Time.time + flashSeconds;

            string text = hit.Lethal ? $"{hit.Zone.ToString().ToUpperInvariant()}  KILL" : $"{hit.Zone}  -{hit.Damage:0}";
            Color color = hit.Lethal ? new Color(1f, 0.2f, 0.15f) : hit.Zone == BodyZone.Torso ? Color.white : new Color(1f, 0.85f, 0.4f);
            _popups.Add(new Popup { Position = hit.Point, Text = text, Color = color, Born = Time.time });
        }

        private void OnDied(Health health, HitInfo hit)
        {
            _reviveAt = Time.time + respawnDelay;
            Vector3 attacker = hit.Attacker != null ? hit.Attacker.transform.position : hit.Point - hit.Direction;
            Vector3 push = HitReactionRules.PushDirection(hit.Direction, attacker, transform.position, transform.forward);

            if (_mannequin != null)
            {
                if (!TryGetComponent(out HitReactions _))
                {
                    _mannequin.GoLimp(push, 3.6f, hit.Point, letGo: true);
                }

                return;
            }

            if (_body != null)
            {
                _body.isKinematic = false;
                _body.AddForceAtPosition(push * toppleImpulse, hit.Point, ForceMode.Impulse);
            }
        }

        private void StandUp()
        {
            _reviveAt = float.PositiveInfinity;
            if (_mannequin != null)
            {
                _mannequin.SnapToStand(); // bones kinematic before the root moves
            }

            if (_body != null)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
                _body.isKinematic = true;
                _body.position = _homePosition;
                _body.rotation = _homeRotation;
            }

            if (TryGetComponent(out MedievalCombat.Characters.FirstPersonMotor motor))
            {
                motor.Teleport(_homePosition, _homeRotation.eulerAngles.y); // a CharacterController cannot just be moved
            }
            else
            {
                transform.SetPositionAndRotation(_homePosition, _homeRotation);
            }
            _health.Revive();
        }

        private void SetFlash(bool on)
        {
            foreach (Renderer r in _renderers)
            {
                r.SetPropertyBlock(on ? _flashBlock : null);
            }
        }

        private void OnGUI()
        {
            Camera cam = Camera.main;
            if (cam == null || _popups.Count == 0)
            {
                return;
            }

            _popupStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            foreach (Popup popup in _popups)
            {
                float age = (Time.time - popup.Born) / popupSeconds;
                Vector3 screen = cam.WorldToScreenPoint(popup.Position + Vector3.up * (0.15f + age * 0.4f));
                if (screen.z <= 0f)
                {
                    continue;
                }

                Color color = popup.Color;
                color.a = 1f - age;
                _popupStyle.normal.textColor = color;
                GUI.Label(new Rect(screen.x - 120f, Screen.height - screen.y - 15f, 240f, 30f), popup.Text, _popupStyle);
            }
        }
    }
}
