using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class LeadsTests
    {
        static GameState After(params string[] moves) => moves.Aggregate(GameState.Start(new GameSetup(new PlayerSetup(PlayerSetup.NoLimit, 0, 0), new PlayerSetup(PlayerSetup.NoLimit, 0, 0))), (state, move) =>
        {
            var result = state.TryApply(Move.Parse(move));
            Assert.That(result.Error, Is.EqualTo(MoveError.None), move);
            return result.State;
        });

        static Side? On(GameState state, int timeline) => Leads.Of(state.Timelines.Single(t => t.Id == timeline));

        [Test]
        public void NobodyIsAheadWithTwoStonesInARow() => Assert.That(On(After("0 0 0 0", "0 1 3 3", "0 2 1 0"), 0), Is.Null);

        [Test]
        public void TheLongerOpenRowIsAhead() => Assert.That(On(After("0 0 0 0", "0 1 3 3", "0 2 1 0", "0 3 3 -3", "0 4 -1 0"), 0), Is.EqualTo(Side.X));

        [Test]
        public void EqualRowsAreNoLead() =>
            Assert.That(On(After("0 0 0 0", "0 1 0 2", "0 2 1 0", "0 3 1 2", "0 4 -1 0", "0 5 -1 2"), 0), Is.Null);

        [Test]
        public void ARowThatCannotBecomeFiveCountsForNothing() =>
            Assert.That(On(After("0 0 0 0", "0 1 -2 0", "0 2 1 0", "0 3 3 0", "0 4 2 0"), 0), Is.Null);

        [Test]
        public void EveryTimelineHasItsOwnLead()
        {
            // X has three on the old timeline. The new one began before the third stone.
            var state = After("0 0 0 0", "0 1 3 3", "0 2 1 0", "0 3 3 -3", "0 4 -1 0", "0 5 -3 3", "0 2 -3 -3");
            Assert.That((On(state, 0), On(state, 1)), Is.EqualTo(((Side?)Side.X, (Side?)null)));
        }
    }
}
