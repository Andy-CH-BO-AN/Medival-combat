using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>What an arrow has at its tip. Saved by number (<see cref="Career.CareerData"/>): new ones last.</summary>
    public enum ArrowKind
    {
        /// <summary>The common head: a wide wound, but armour stops it.</summary>
        Plain,
        /// <summary>A long square spike: a smaller wound, but it goes through mail and between hoops and scales.</summary>
        Bodkin,
    }

    /// <summary>What sets the kinds of arrow apart. What armour does to them is in <see cref="ArmourRules"/>.</summary>
    public static class ArrowRules
    {
        public const int Kinds = 2;

        /// <summary>By number, as goods are named in the shops.</summary>
        private static readonly string[] Ids = { "A_Plain", "A_Bodkin" };

        public static string Name(ArrowKind kind) => kind == ArrowKind.Bodkin ? "錐頭箭" : "一般箭";

        public static string Id(ArrowKind kind) => Ids[(int)kind];

        /// <summary>The kind of this name, as a number; −1 when there is none.</summary>
        public static int Find(string id) => System.Array.IndexOf(Ids, id);

        /// <summary>Times the bow's damage, before armour.</summary>
        public static float Damage(ArrowKind kind) => kind == ArrowKind.Bodkin ? 0.8f : 1f;

        /// <summary>Of those in the quiver, the one that hurts somebody in this armour most.</summary>
        public static ArrowKind BestAgainst(ArmourMaterial armour, Quiver arrows)
        {
            ArrowKind best = arrows.Nocked;
            for (int i = 0; i < Kinds; i++)
            {
                var kind = (ArrowKind)i;
                if (arrows.Has(kind) && Through(armour, kind) > Through(armour, best))
                {
                    best = kind;
                }
            }

            return best;
        }

        private static float Through(ArmourMaterial armour, ArrowKind kind) =>
            Damage(kind) * ArmourRules.Factor(armour, null, AttackKind.Shot, arrow: kind);

        // ------------------------------------------------------------------ how it looks

        private static Mesh s_bodkin;

        /// <summary>The model for this kind, given that of a plain arrow: the same three parts (wood, steel, feathers).</summary>
        public static Mesh Model(Mesh plain, ArrowKind kind, float length)
        {
            if (kind == ArrowKind.Plain)
            {
                return plain;
            }

            if (s_bodkin == null)
            {
                s_bodkin = new Mesh { name = "Bodkin arrow", hideFlags = HideFlags.DontSave };
                ArrowModel.Fill(s_bodkin, ArrowKind.Bodkin, length);
            }

            return s_bodkin;
        }
    }
}
