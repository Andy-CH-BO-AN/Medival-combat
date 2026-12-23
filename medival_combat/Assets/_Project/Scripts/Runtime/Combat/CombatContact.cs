using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>A swing that was stopped by something other than a body.</summary>
    public enum ContactType
    {
        /// <summary>Caught on the defender's held weapon; the defender paid stamina.</summary>
        Blocked,
        /// <summary>Blocked at the last moment: the attacker is stunned, the defender may riposte.</summary>
        Parried,
        /// <summary>Blocked without enough stamina: the blow is stopped but the defender is stunned.</summary>
        GuardBroken,
        /// <summary>Two swings met blade to blade; both bounce off.</summary>
        Clash,
        /// <summary>The blade struck a wall, the ground or a prop and glanced off.</summary>
        Environment,
    }

    public readonly struct CombatContact
    {
        public readonly ContactType Type;
        public readonly Vector3 Point;
        /// <summary>Unit direction the attacking blade was travelling.</summary>
        public readonly Vector3 Direction;
        public readonly MeleeCombatant Attacker;
        /// <summary>The other fighter (blocker, parrier, clash partner); null for environment hits.</summary>
        public readonly MeleeCombatant Defender;
        public readonly SurfaceKind Surface;
        /// <summary>It was an arrow, not a held weapon: the attacker feels nothing of it.</summary>
        public readonly bool ByArrow;

        public CombatContact(ContactType type, Vector3 point, Vector3 direction, MeleeCombatant attacker,
            MeleeCombatant defender, SurfaceKind surface, bool byArrow = false)
        {
            Type = type;
            Point = point;
            Direction = direction;
            Attacker = attacker;
            Defender = defender;
            Surface = surface;
            ByArrow = byArrow;
        }

        public bool Involves(MeleeCombatant combatant)
        {
            return combatant != null && (Attacker == combatant || Defender == combatant);
        }
    }
}
