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
    /// On the training ground, looking at the milestone, a distance stone, a weapon, a shield or one of
    /// those who teach shows its name. E takes a weapon or shield, asks a master to teach his drill, or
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
            if (GamePause.IsPaused)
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

            int looked = Gaze.Pick(eye.position, eye.forward, _targets, _focus != null ? _spots.IndexOf(_focus) : -1);
            _focus = looked >= 0 ? _spots[looked] : null;

            if (_focus != null && _focus.MineVerb != null && UsePressed())
            {
                _focus.UseMine();
            }
        }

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
            if (GamePause.IsPaused || _focus == null)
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
