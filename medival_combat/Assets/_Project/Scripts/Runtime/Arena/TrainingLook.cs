using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// On the training ground, looking at the milestone or a distance post shows its name, the
    /// same way the arena shows a gate or a weapon.
    /// </summary>
    public sealed class TrainingLook : MonoBehaviour
    {
        private readonly List<Spot> _spots = new List<Spot>();
        private readonly List<Gaze.Target> _targets = new List<Gaze.Target>();
        private FirstPersonMotor _motor;
        private Spot _focus;

        private void Update()
        {
            if (GamePause.IsPaused)
            {
                _focus = null;
                return;
            }

            if (_motor == null)
            {
                _motor = FindAnyObjectByType<FirstPersonMotor>();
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
