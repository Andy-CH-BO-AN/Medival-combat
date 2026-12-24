using MedievalCombat.Modes;
using NUnit.Framework;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// Every duel can be ridden, so whoever ran the game with a mount picked would find riders in all the
    /// scenes the tests load. They start on foot; a test that wants a mount picks it itself.
    /// </summary>
    [SetUpFixture]
    public class EverybodyOnFoot
    {
        private (int mine, int theirs) _saved;

        [OneTimeSetUp]
        public void Dismount()
        {
            _saved = (DuelSettings.PlayerMount, DuelSettings.OpponentMount);
            DuelSettings.PlayerMount = DuelSettings.OpponentMount = 0;
        }

        [OneTimeTearDown]
        public void Restore() => (DuelSettings.PlayerMount, DuelSettings.OpponentMount) = _saved;
    }
}
