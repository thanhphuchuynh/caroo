using System.Linq;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class JumpTests
    {
        [Test]
        public void Jump_CreatesTimelineAndKeepsOldOne()
        {
            var state = TestGame.Play(TestGame.Play(TestGame.Ten), "0 4 3 0");
            var created = TestGame.Timeline(state, 1);

            Assert.That(TestGame.Ids(state), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(created.FirstNumber, Is.EqualTo(5));
            Assert.That(created.Latest.Number, Is.EqualTo(5));
            Assert.That(created.BoardAt(4), Is.Null);
            Assert.That(created.Latest[new Cell(3, 0)], Is.EqualTo(new Stone(Side.X, 1)));
            Assert.That(created.Latest[new Cell(0, 0)], Is.EqualTo(new Stone(Side.X, 0)));
            Assert.That(created.Latest[new Cell(-1, 1)], Is.Null, "played after the board that was jumped to");

            Assert.That(TestGame.Timeline(state, 0).Latest.Number, Is.EqualTo(10));
            Assert.That(TestGame.Timeline(state, 0).BoardAt(5)![new Cell(3, 0)], Is.Null);
            Assert.That(state.Energy(Side.X), Is.EqualTo(3));
            Assert.That(state.Energy(Side.O), Is.EqualTo(6));
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void OJump_GoesBelow_AndOddDistanceRoundsUp()
        {
            var state = TestGame.Play(TestGame.Play(TestGame.Ten.Take(9).ToArray()), "0 5 3 3");
            Assert.That(TestGame.Ids(state), Is.EqualTo(new[] { -1, 0 }));
            Assert.That(state.Energy(Side.O), Is.EqualTo(4));
            Assert.That(state.ToMove, Is.EqualTo(Side.X));

            state = TestGame.Play(state, "0 6 3 0");
            Assert.That(TestGame.Ids(state), Is.EqualTo(new[] { -1, 0, 1 }));
            Assert.That(state.Energy(Side.X), Is.EqualTo(4), "board 9 back to 6 is two of X's own turns");
            Assert.That(state.ToMove, Is.EqualTo(Side.X), "X still has to play the board that is waiting at 6");
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { -1 }));
        }

        [Test]
        public void AfterJump_OldTimelineWaits()
        {
            var state = TestGame.Play(TestGame.Play(TestGame.Ten), "0 4 3 0", "1 5 3 1");

            Assert.That(TestGame.Try(state, "0 10 3 0"), Is.EqualTo(MoveError.BoardWaiting));
            Assert.That(TestGame.Try(state, "0 4 3 0"), Is.EqualTo(MoveError.CellAlreadyPlayed));
            Assert.That(TestGame.Try(state, "1 4 3 3"), Is.EqualTo(MoveError.NoSuchBoard));
        }

        [Test]
        public void Jump_NeedsEnoughEnergy()
        {
            var setup = new GameSetup(new PlayerSetup(2, 1, 1), new PlayerSetup(6, 1, 1));
            var state = TestGame.Play(GameState.Start(setup), TestGame.Ten);

            Assert.That(TestGame.Try(state, "0 4 3 0"), Is.EqualTo(MoveError.NotEnoughEnergy));
            Assert.That(TestGame.Play(state, "0 6 3 0").Energy(Side.X), Is.EqualTo(0));
        }

        static GameState TenWithFlatJumpsForX(int energy) =>
            TestGame.Play(GameState.Start(new GameSetup(new PlayerSetup(energy, 1, 1, flatJumps: true), new PlayerSetup(6, 1, 1))), TestGame.Ten);

        [Test]
        public void WithFlatJumps_GoingBackCostsOne_HoweverFar()
        {
            var state = TenWithFlatJumpsForX(6);
            Assert.That(new[] { 0, 2, 4, 6, 8, 10, 11 }.Select(board => state.JumpCost(0, board)), Is.EqualTo(new int?[] { 1, 1, 1, 1, 1, 0, null }));
            Assert.That(new[] { 1, 5, 9 }.Select(board => state.JumpCost(0, board)), Is.EqualTo(new int?[] { 5, 3, 1 }), "O pays for every turn");

            state = TestGame.Play(state, "0 0 3 0", "1 1 3 1", "1 2 -3 0", "1 3 3 3");
            Assert.That(state.Energy(Side.X), Is.EqualTo(5));
            Assert.That(state.JumpCost(0, 2), Is.EqualTo(1), "also after the hand has changed");

            state = TestGame.Play(state, "0 2 3 3", "0 1 3 3");
            Assert.That(TestGame.Ids(state), Is.EqualTo(new[] { -1, 0, 1, 2 }));
            Assert.That((state.Energy(Side.X), state.Energy(Side.O)), Is.EqualTo((4, 1)));
        }

        [TestCase(1, MoveError.None)]
        [TestCase(0, MoveError.NotEnoughEnergy)]
        public void WithFlatJumps_OneEnergyReachesTheFirstBoard(int energy, MoveError expected) =>
            Assert.That(TestGame.Try(TenWithFlatJumpsForX(energy), "0 0 3 0"), Is.EqualTo(expected));

        [Test]
        public void TryApply_LeavesOldStateUntouched()
        {
            var state = TestGame.Play(TestGame.Ten);
            var before = TestGame.Dump(state);

            TestGame.Play(state, "0 4 3 0");
            TestGame.Play(state, "0 10 3 0");

            Assert.That(TestGame.Dump(state), Is.EqualTo(before));
            Assert.That(TestGame.Try(state, "0 4 3 0"), Is.EqualTo(MoveError.None), "the previewed jump is still available");
        }
    }
}
