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
        Mail,
        Plate,
        // New ones last: prefabs keep the number.
        /// <summary>Iron scales or lamellae over mail and padding: the Byzantine heavy horseman and his horse.</summary>
        Scale,
        /// <summary>The Romans' iron hoops: thinner than plate, and with more gaps.</summary>
        Roman,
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
            ArmourMaterial.Mail or ArmourMaterial.Roman => 0.97f,
            ArmourMaterial.Plate or ArmourMaterial.Scale => 0.94f,
            _ => 1f,
        };

        public float StaminaRegenScale => torso switch
        {
            ArmourMaterial.Mail or ArmourMaterial.Roman => 0.95f,
            ArmourMaterial.Plate or ArmourMaterial.Scale => 0.9f,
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
                ArmourMaterial.Scale => "鱗甲",
                ArmourMaterial.Roman => "羅馬甲",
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
        public static bool IsMetal(this ArmourMaterial material) => material is ArmourMaterial.Mail || material.TurnsArrows();

        /// <summary>Hard and smooth enough that arrows glance off; in mail they stick. A bodkin glances off plate alone.</summary>
        public static bool TurnsArrows(this ArmourMaterial material, ArrowKind arrow = ArrowKind.Plain) =>
            material is ArmourMaterial.Plate || (arrow == ArrowKind.Plain && material is ArmourMaterial.Scale or ArmourMaterial.Roman);

        /// <summary>
        /// The share of a blow's damage that this material lets through. Shoves, falls and hooves are
        /// felt in full. A fist or the haft of a spear has neither point nor edge: no better than a cut.
        /// Swords and arrows do next to nothing to scales and plate; it takes the weight of a great axe
        /// or a spear's long shaft. A hand axe is too light, and glances off;
        /// a mace need not bite, and is felt through all of them. A bodkin arrow is made for mail;
        /// good plate stops that too.
        /// </summary>
        /// <param name="arrow">Of a shot: what the arrow has at its tip.</param>
        public static float Factor(ArmourMaterial material, WeaponDefinition weapon, AttackKind kind, bool shaftHit = false, ArrowKind arrow = ArrowKind.Plain)
        {
            if (material == ArmourMaterial.None)
            {
                return 1f;
            }

            bool blunt = shaftHit || (weapon != null && weapon.IsBareHanded);
            return kind switch
            {
                AttackKind.Lance => Pick(material, 1f, 0.85f, 0.8f, 0.8f, 0.65f),
                AttackKind.Thrust when !blunt && weapon != null && weapon.Couchable => Pick(material, 0.9f, 0.7f, 0.65f, 0.6f, 0.35f), // spears
                AttackKind.Thrust when !blunt => Pick(material, 0.9f, 0.5f, 0.3f, 0.2f, 0.15f),
                AttackKind.Shot when arrow == ArrowKind.Bodkin => Pick(material, 0.95f, 0.8f, 0.45f, 0.2f, 0.08f),
                AttackKind.Shot => Pick(material, 0.9f, 0.5f, 0.3f, 0.1f, 0.05f),
                AttackKind.Swing when !blunt && weapon != null && weapon.HasAxeHead => weapon.IsTwoHanded
                    ? Pick(material, 0.9f, 0.7f, 0.65f, 0.6f, 0.35f)
                    : Pick(material, 0.9f, 0.35f, 0.25f, 0.2f, 0.1f),
                AttackKind.Swing when !blunt && weapon != null && weapon.HasMaceHead => Pick(material, 0.95f, 0.8f, 0.7f, 0.65f, 0.4f),
                AttackKind.Swing or AttackKind.Thrust => Pick(material, 0.85f, 0.3f, 0.15f, 0.1f, 0.05f),
                _ => 1f,
            };
        }

        private static float Pick(ArmourMaterial material, float leather, float mail, float roman, float scale, float plate) => material switch
        {
            ArmourMaterial.Leather => leather,
            ArmourMaterial.Mail => mail,
            ArmourMaterial.Roman => roman,
            ArmourMaterial.Scale => scale,
            ArmourMaterial.Plate => plate,
            _ => 1f,
        };
    }
}
