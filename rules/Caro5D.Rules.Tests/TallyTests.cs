using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>What a player has won and lost against one level of the computer.</summary>
    public class TallyTests
    {
        static (int, int, int, int) Numbers(Tally tally) => (tally.Wins, tally.Losses, tally.Streak, tally.Best);

        [Test]
        public void Wins_MakeAStreak_AndALossEndsIt()
        {
            var tally = default(Tally).After(true).After(true).After(true);
            Assert.That(Numbers(tally), Is.EqualTo((3, 0, 3, 3)));

            tally = tally.After(false);
            Assert.That(Numbers(tally), Is.EqualTo((3, 1, 0, 3)), "the best streak stays");

            Assert.That(Numbers(tally.After(true)), Is.EqualTo((4, 1, 1, 3)));
        }

        [Test]
        public void ATally_IsMadeOfItsFourNumbers() => Assert.That(Numbers(new Tally(12, 7, 2, 5)), Is.EqualTo((12, 7, 2, 5)));
    }
}
