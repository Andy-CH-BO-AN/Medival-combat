using System;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// A weapon that has a scabbard (<see cref="WeaponDefinition.ScabbardPrefab"/>) can hang at his side while there
    /// is peace: he draws it when he needs it and puts it away afterwards. Until it is in his hand he can neither
    /// attack nor block. How that looks is his body's affair (SoldierBody.Sheath.cs).
    /// </summary>
    public sealed partial class MeleeCombatant
    {
        /// <summary>From letting his arm hang to holding the blade up before him, and back (s).</summary>
        public const float DrawSeconds = 0.95f, SheatheSeconds = 1.2f;
        /// <summary>In this part of it the blade comes out: before, he reaches for the grip; after, he raises it (as in scripts/gen-street-folk.py).</summary>
        public const float LeavesAt = 0.34f, OutAt = 0.66f;

        private bool _putsAway;

        /// <summary>Any fighter's blade begins to leave its scabbard.</summary>
        public static event Action<MeleeCombatant> BladeDrawn;

        /// <summary>0: it hangs at his side and his hands are free; 1: it is in his hand; between: on its way.</summary>
        public float InHand { get; private set; } = 1f;
        /// <summary>The blade is still, or again, all the way in its scabbard.</summary>
        public bool BladeInScabbard => InHand <= LeavesAt;
        public bool IsSheathed => InHand <= 0f;
        /// <summary>He is drawing it or putting it away just now.</summary>
        public bool HandlesScabbard => _putsAway ? InHand > 0f : InHand < 1f;
        public bool HasScabbard => weapon != null && weapon.ScabbardPrefab != null;
        /// <summary>The scabbard on his hip, once his body has put it there.</summary>
        public Transform Scabbard { get; set; }

        /// <summary>Draws his weapon. Does nothing if he has it in his hand.</summary>
        public void Unsheathe() => _putsAway = false;

        /// <summary>Puts his weapon away, or lets it hang there from the start.</summary>
        /// <returns>False for a weapon without a scabbard, and with a shield on his arm.</returns>
        public bool Sheathe(bool atOnce = false)
        {
            if (!HasScabbard || ShieldActive || IsDead)
            {
                return false;
            }

            _putsAway = true;
            if (atOnce)
            {
                InHand = 0f;
            }
            else if (CurrentPhase == Phase.Block)
            {
                EndBlock();
            }

            return true;
        }

        /// <summary>He has it in his hand this moment, as if he had drawn it long ago (<paramref name="much"/> below 1: as if he were still at it).</summary>
        public void TakeInHand(float much = 1f)
        {
            _putsAway = false;
            InHand = Mathf.Clamp01(much);
        }

        private void TickScabbard(float dt)
        {
            if (!HandlesScabbard || WeaponPoseSuspended || IsDead)
            {
                return;
            }

            if (_putsAway)
            {
                if (CurrentPhase == Phase.Idle)
                {
                    InHand = Mathf.Max(0f, InHand - dt / SheatheSeconds);
                }

                return;
            }

            bool inside = BladeInScabbard;
            InHand = Mathf.Min(1f, InHand + dt / DrawSeconds);
            if (inside && !BladeInScabbard)
            {
                BladeDrawn?.Invoke(this);
            }
        }
    }
}
