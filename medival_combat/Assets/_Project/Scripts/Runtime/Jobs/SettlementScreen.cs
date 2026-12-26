using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>Shows a <see cref="Jobs.Settlement"/> where no duel and no battle does it with its own result.</summary>
    public sealed class SettlementScreen : MonoBehaviour
    {
        /// <summary>First he sees how it ended, and then has a moment to take his fingers off the keys (s).</summary>
        private const float After = 2.5f, ReadSeconds = 0.7f;

        private readonly MenuInput _input = new MenuInput();
        private Settlement _settlement;
        private float _due;
        private bool _shown;
        private PlayerCombatInput _combat;
        private PlayerInputReader _reader;

        public Settlement Settlement => _settlement;
        public bool IsShown => _shown;

        public void Show(Settlement settlement)
        {
            _settlement = settlement;
            _due = Time.time + After;
            var pause = FindAnyObjectByType<PauseMenu>();
            if (pause != null)
            {
                pause.Allowed = false;
            }
        }

        private void Update()
        {
            if (_settlement == null || Time.time < _due || Blink.IsBusy)
            {
                return;
            }

            if (!_shown)
            {
                _shown = true;
                Free();
                _input.Reset();
                return;
            }

            Free(); // getting up from a fall would give him his limbs back
            if (Time.time < _due + ReadSeconds)
            {
                return;
            }

            _input.Read();
            if (_input.Back || MenuInput.StartPressed)
            {
                _settlement.Go();
            }
            else
            {
                _settlement.Answers.Handle(_input);
            }
        }

        /// <summary>The mouse is for the page now, not for the sword.</summary>
        private void Free()
        {
            if (_combat == null)
            {
                _combat = FindAnyObjectByType<PlayerCombatInput>();
                _reader = _combat.GetComponent<PlayerInputReader>();
            }

            _combat.Suppressed = true;
            _reader.Suppressed = true;
            _reader.ManageCursor = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnGUI()
        {
            if (_shown)
            {
                MenuStyle.Fit();
                _settlement.Draw();
            }
        }
    }
}
