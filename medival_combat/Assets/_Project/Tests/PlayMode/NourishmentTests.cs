using MedievalCombat.Career;
using NUnit.Framework;

namespace MedievalCombat.Tests
{
    /// <summary>What food and drink do to him, and for how long.</summary>
    public class NourishmentTests
    {
        [Test]
        public void Bread_MendsSlowerInAFight_ButNoLessInTheEnd()
        {
            float peace = MendedIn(10f, fights: false), fight = MendedIn(10f, fights: true);
            Assert.That(fight, Is.GreaterThan(0f).And.LessThan(peace * 0.5f), "in a fight it does not save him");
            Assert.That(MendedIn(600f, fights: true), Is.EqualTo(MendedIn(600f, fights: false)).Within(0.001f));
        }

        [Test]
        public void TooMuchDrink_MakesHimDrunk_AndHeGetsSoberAgain()
        {
            var had = new Nourishment();
            had.Take(Food.Mead);
            float breath = had.Breath;
            Assert.That(breath, Is.GreaterThan(1f), "one warms him");
            had.Take(Food.Mead);
            had.Take(Food.Ale);
            Assert.That(had.IsDrunk, Is.True);
            Assert.That(had.Breath, Is.LessThan(breath));
            had.Pass(3600f, false);
            Assert.That((had.IsDrunk, had.Sway, had.Breath, had.Damage, had.Says().Count), Is.EqualTo((false, 0f, 1f, 1f, 0)), "he has slept it off");
        }

        private static float MendedIn(float seconds, bool fights)
        {
            var had = new Nourishment();
            had.Take(Food.Bread);
            float mended = 0f;
            for (float t = 0f; t < seconds; t += 0.5f)
            {
                mended += had.Pass(0.5f, fights);
            }

            return mended;
        }
    }
}
