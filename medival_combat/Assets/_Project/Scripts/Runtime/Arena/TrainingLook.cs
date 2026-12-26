using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Outside the arena, looking at a <see cref="Spot"/> shows its name: on the training ground the milestone,
    /// a distance stone, a weapon, a shield or one of those who teach; on a job, merchants and who gives jobs. E takes a weapon or shield, asks a master to teach his drill, or
    /// sends an instructor into the ring. A mount is still got on and off by holding E.
    /// </summary>
    public sealed class TrainingLook : MonoBehaviour
    {
        private const float TapSeconds = 0.38f;

        private readonly List<Spot> _spots = new List<Spot>();
        private readonly List<Gaze.Target> _targets = new List<Gaze.Target>();
        private FirstPersonMotor _motor;
        private MeleeCombatant _fighter;
        private InputAction _interact;
        private Spot _focus;
        private float _pressedAt = float.NegativeInfinity;

        /// <summary>A page is open over it: nothing is looked at.</summary>
        public bool Held { get; set; }

        private void Awake()
        {
            if (InputSystem.actions != null)
            {
                InputActionMap player = InputSystem.actions.FindActionMap("Player", throwIfNotFound: false);
                _interact = player?.FindAction("Interact");
            }
        }

        private void Update()
        {
            if (GamePause.IsPaused || Held)
            {
                _focus = null;
                return;
            }

            if (_motor == null)
            {
                var player = FindAnyObjectByType<PlayerCombatInput>(); // those who teach have a motor too
                _motor = player != null ? player.GetComponent<FirstPersonMotor>() : null;
                _fighter = _motor != null ? _motor.GetComponent<MeleeCombatant>() : null;
            }

            if (_motor == null || _motor.CameraAnchor == null)
            {
                _focus = null;
                return;
            }

            Transform eye = _motor.CameraAnchor;
            _spots.Clear();
            _targets.Clear();
            foreach (Spot spot in Spot.All)
            {
                _spots.Add(spot);
                _targets.Add(new Gaze.Target(spot.Point, spot.Size, spot.Reach));
            }

            Spot before = _focus;
            _focus = null;
            while (_focus == null)
            {
                int looked = Gaze.Pick(eye.position, eye.forward, _targets, before != null ? _spots.IndexOf(before) : -1);
                if (looked < 0)
                {
                    break;
                }

                if (!_spots[looked].NeedsSight || Sees(eye.position, _spots[looked]))
                {
                    _focus = _spots[looked];
                }
                else
                {
                    _spots.RemoveAt(looked); // hidden: perhaps the one beside it
                    _targets.RemoveAt(looked);
                }
            }

            if (_focus != null && _focus.MineVerb != null && UsePressed())
            {
                _focus.UseMine();
            }
        }

        private bool Sees(Vector3 from, Spot spot) =>
            !Physics.Linecast(from, spot.Point, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.transform.IsChildOf(spot.transform) || hit.transform.IsChildOf(_motor.transform)
            || (_fighter != null && _fighter.Ride != null && hit.transform.IsChildOf(_fighter.Ride.transform))
            || Vector3.Distance(hit.point, spot.Point) < 0.7f; // the rack it hangs on

        /// <summary>E: at once on foot; in the saddle as it is let go, since holding it gets him off.</summary>
        private bool UsePressed()
        {
            if (_interact == null)
            {
                return false;
            }

            bool pressed = _interact.WasPressedThisFrame();
            if (pressed)
            {
                _pressedAt = Time.time;
            }

            bool riding = _fighter != null && _fighter.Ride != null;
            return riding ? _interact.WasReleasedThisFrame() && Time.time - _pressedAt < TapSeconds : pressed;
        }

        private void OnGUI()
        {
            if (GamePause.IsPaused || Held || _focus == null)
            {
                return;
            }

            MenuStyle.Fit();
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            LobbyWords.Name(_focus);
        }
    }
}
