using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// What there is to know of a soldier before he is chosen: four bars (the common soldier's are all
    /// 100) and what protects him. The speed is what is left of it under his armour.
    /// </summary>
    public readonly struct SoldierCard
    {
        public const float Height = 84f;
        /// <summary>The bars run from here to there.</summary>
        private const float Least = 50f, Most = 150f;

        private readonly string _words;
        private readonly float _health, _stamina, _speed, _strength;

        public SoldierCard(SoldierRoster roster, int look)
        {
            BodyStats body = roster.Stats(look);
            ArmourSet armour = roster.Armour(look);
            _words = body.TierName + "・" + armour.Describe();
            _health = body.health;
            _stamina = body.stamina;
            _speed = body.speed * armour.MoveScale * 100f;
            _strength = body.strength * 100f;
        }

        public void Draw(Rect rect, GUIStyle style, float alpha = 1f)
        {
            const float gap = 28f;
            float width = (rect.width - gap * 3f) * 0.25f;
            Bar(0, "血量", _health);
            Bar(1, "耐力", _stamina);
            Bar(2, "速度", _speed);
            Bar(3, "力量", _strength);
            MenuStyle.Word(new Rect(rect.x, rect.y + 48f, rect.width, 34f), _words, style, 0.85f * alpha);

            void Bar(int place, string name, float value)
            {
                float x = rect.x + place * (width + gap);
                MenuStyle.Word(new Rect(x, rect.y, width, 32f), $"{name} {value:0}", style, alpha);
                var bar = new Rect(x, rect.y + 36f, width, 6f);
                MenuStyle.Fill(bar, new Color(0f, 0f, 0f, 0.45f * alpha));
                bar.width *= Mathf.InverseLerp(Least, Most, value);
                Color c = MenuStyle.Gold;
                c.a = alpha;
                MenuStyle.Fill(bar, c);
            }
        }
    }
}
