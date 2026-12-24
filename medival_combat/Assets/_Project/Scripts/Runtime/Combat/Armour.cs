using System;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>What covers a part of a body. Cloth and bare skin stop nothing.</summary>
    public enum ArmourMaterial
    {
        None,
        /// <summary>Leather and thick fur.</summary>
        Leather,
        /// <summary>Mail and scales.</summary>
        Mail,
        Plate,
    }

    /// <summary>What a character wears, part by part. The defaults are plain clothes.</summary>
    [Serializable]
    public struct ArmourSet
    {
        public ArmourMaterial head;
        [Tooltip("The helmet leaves the face bare: a point that finds it kills.")]
        public bool openFace;
        public ArmourMaterial torso;
        public ArmourMaterial upperArm;
        public ArmourMaterial forearm;
        public ArmourMaterial thigh;
        public ArmourMaterial shin;

        /// <summary>How much of his speed and of his breath is left him under the weight. The torso's armour decides.</summary>
        public float MoveScale => torso switch
        {
            ArmourMaterial.Mail => 0.97f,
            ArmourMaterial.Plate => 0.94f,
            _ => 1f,
        };

        public float StaminaRegenScale => torso switch
        {
            ArmourMaterial.Mail => 0.95f,
            ArmourMaterial.Plate => 0.9f,
            _ => 1f,
        };

        /// <summary>In a few words, for the menus.</summary>
        public string Describe()
        {
            string text = head == ArmourMaterial.None ? "沒戴頭盔" : openFace ? "頭盔（露臉）" : "頭盔（遮臉）";
            text += "・" + torso switch
            {
                ArmourMaterial.Leather => "皮甲",
                ArmourMaterial.Mail => "鎖甲",
                ArmourMaterial.Plate => "板甲",
                _ => "布衣",
            };
            text += Limb(forearm, "護臂");
            return text + Limb(shin, "護脛");
        }

        private static string Limb(ArmourMaterial material, string name) => material switch
        {
            ArmourMaterial.None => string.Empty,
            ArmourMaterial.Leather => "・皮" + name,
            _ => "・鐵" + name,
        };
    }

    /// <summary>How much of a blow comes through armour.</summary>
    public static class ArmourRules
    {
        /// <summary>
        /// A blow on the helmet that would have killed a bare head hurts this many times as much
        /// instead, before the helmet takes its share.
        /// </summary>
        public const float HelmetFactor = 2f;

        /// <summary>A blow through metal draws blood from this much damage on.</summary>
        public const float BleedsFrom = 15f;

        /// <summary>It rings and throws sparks.</summary>
        public static bool IsMetal(this ArmourMaterial material) => material is ArmourMaterial.Mail or ArmourMaterial.Plate;

        /// <summary>
        /// The share of a blow's damage that this material lets through. Shoves, falls and hooves are
        /// felt in full. A fist or the haft of a spear has neither point nor edge: no better than a cut.
        /// </summary>
        public static float Factor(ArmourMaterial material, WeaponDefinition weapon, AttackKind kind, bool shaftHit = false)
        {
            if (material == ArmourMaterial.None)
            {
                return 1f;
            }

            bool blunt = shaftHit || (weapon != null && weapon.IsBareHanded);
            return kind switch
            {
                AttackKind.Lance => Pick(material, 1f, 0.9f, 0.75f),
                AttackKind.Thrust when !blunt => Pick(material, 0.9f, 0.8f, 0.5f),
                AttackKind.Shot => Pick(material, 0.9f, 0.8f, 0.5f),
                AttackKind.Swing when !blunt && weapon != null && weapon.HasAxeHead => Pick(material, 0.9f, 0.7f, 0.65f),
                AttackKind.Swing or AttackKind.Thrust => Pick(material, 0.85f, 0.5f, 0.3f),
                _ => 1f,
            };
        }

        private static float Pick(ArmourMaterial material, float leather, float mail, float plate) => material switch
        {
            ArmourMaterial.Leather => leather,
            ArmourMaterial.Mail => mail,
            ArmourMaterial.Plate => plate,
            _ => 1f,
        };
    }
}
