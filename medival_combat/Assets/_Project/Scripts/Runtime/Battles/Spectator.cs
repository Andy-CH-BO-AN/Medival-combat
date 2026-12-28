using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.UI;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// Watching a comrade from behind once you have fallen: the mouse (or two fingers) turns round him,
    /// A and D or the arrows go to another, and when he falls the next one is watched.
    /// </summary>
    [DefaultExecutionOrder(200)] // after everybody has moved
    public sealed class Spectator : MonoBehaviour
    {
        private const float Behind = 3.6f, Above = 1.9f, NextAfter = 1.5f;

        private Func<IReadOnlyList<MeleeCombatant>> _comrades;
        private Func<bool> _isOver;
        private Camera _camera;
        private CinemachineBrain _brain;
        private readonly List<CombatHud> _huds = new List<CombatHud>();
        private float _yaw, _pitch = 12f;
        private float _fellAt = float.PositiveInfinity;
        private Vector3 _at;

        /// <summary>Whom he watches.</summary>
        public MeleeCombatant Watched { get; private set; }

        private void Awake() => enabled = false;

        public void Watch(BattleMatch match) => Watch(() => match.Comrades, match.Player.transform.position, () => match.ShowingResult);

        /// <param name="comrades">Whom he may watch; the fallen are passed over.</param>
        /// <param name="from">Where he fell: he begins with whoever is nearest.</param>
        /// <param name="isOver">There is something else on the screen; the view rests.</param>
        public void Watch(Func<IReadOnlyList<MeleeCombatant>> comrades, Vector3 from, Func<bool> isOver)
        {
            _comrades = comrades;
            _isOver = isOver;
            _camera = Camera.main;
            if (_camera == null)
            {
                return;
            }

            if (_camera.TryGetComponent(out _brain))
            {
                _brain.enabled = false; // the camera is his own now
            }

            foreach (CombatHud hud in FindObjectsByType<CombatHud>())
            {
                if (hud.enabled)
                {
                    hud.enabled = false;
                    _huds.Add(hud);
                }
            }

            _yaw = _camera.transform.eulerAngles.y;
            _at = from;
            Watched = null;
            _fellAt = float.PositiveInfinity;
            enabled = true;
            Next(1, nearest: true);
        }

        /// <summary>He is on his feet again and sees with his own eyes.</summary>
        public void Stop()
        {
            enabled = false;
            Watched = null;
            if (_brain != null)
            {
                _brain.enabled = true;
            }

            foreach (CombatHud hud in _huds)
            {
                if (hud != null)
                {
                    hud.enabled = true;
                }
            }

            _huds.Clear();
        }

        private void Next(int way, bool nearest = false)
        {
            IReadOnlyList<MeleeCombatant> men = _comrades();
            int from = Watched != null ? IndexOf(men, Watched) : 0;
            MeleeCombatant best = null;
            float least = float.PositiveInfinity;
            for (int i = 1; i <= men.Count; i++)
            {
                MeleeCombatant one = men[((from + way * i) % men.Count + men.Count) % men.Count];
                if (one == null || one.IsDead)
                {
                    continue;
                }

                float far = (one.transform.position - _at).sqrMagnitude;
                if (best == null || (nearest && far < least))
                {
                    best = one;
                    least = far;
                }

                if (!nearest)
                {
                    break;
                }
            }

            if (best != null)
            {
                Watched = best;
                _fellAt = float.PositiveInfinity;
            }
        }

        private static int IndexOf(IReadOnlyList<MeleeCombatant> men, MeleeCombatant one)
        {
            for (int i = 0; i < men.Count; i++)
            {
                if (men[i] == one)
                {
                    return i;
                }
            }

            return 0;
        }

        private void LateUpdate()
        {
            if (App.GamePause.IsPaused || _isOver())
            {
                return;
            }

            Keyboard keys = Keyboard.current;
            Gamepad pad = Gamepad.current;
            if ((keys != null && (keys.dKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame)) || (pad != null && pad.rightShoulder.wasPressedThisFrame))
            {
                Next(1);
            }
            else if ((keys != null && (keys.aKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame)) || (pad != null && pad.leftShoulder.wasPressedThisFrame))
            {
                Next(-1);
            }

            if (Watched == null || Watched.IsDead)
            {
                _fellAt = Mathf.Min(_fellAt, Time.time);
                if (Time.time >= _fellAt + NextAfter)
                {
                    Next(1, nearest: true);
                }
            }

            Vector2 look = (Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.12f : Vector2.zero)
                + (pad != null ? pad.rightStick.ReadValue() * (140f * Time.deltaTime) : Vector2.zero);
            _yaw += look.x;
            _pitch = Mathf.Clamp(_pitch - look.y, -20f, 60f);

            if (Watched != null)
            {
                _at = Watched.transform.position;
            }

            float ride = Watched != null && Watched.Ride != null ? 1.6f : 1f;
            Vector3 head = _at + Vector3.up * Above;
            Quaternion turn = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 back = turn * Vector3.back;
            float far = Behind * ride;
            foreach (RaycastHit hit in Physics.SphereCastAll(head, 0.2f, back, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance > 0f && MeleeCombatant.IsEnvironment(hit.collider))
                {
                    far = Mathf.Min(far, hit.distance);
                }
            }

            _camera.transform.SetPositionAndRotation(head + back * far, turn);
        }
    }
}
