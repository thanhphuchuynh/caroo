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
            Assert.That(state.JumpsLeft(Side.X), Is.EqualTo(5));
            Assert.That(state.JumpsLeft(Side.O), Is.EqualTo(6));
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public void OJump_GoesBelow()
        {
            var state = TestGame.Play(TestGame.Play(TestGame.Ten.Take(9).ToArray()), "0 5 3 3");
            Assert.That(TestGame.Ids(state), Is.EqualTo(new[] { -1, 0 }));
            Assert.That(state.JumpsLeft(Side.O), Is.EqualTo(5));
            Assert.That(state.ToMove, Is.EqualTo(Side.X));

            state = TestGame.Play(state, "0 6 3 0");
            Assert.That(TestGame.Ids(state), Is.EqualTo(new[] { -1, 0, 1 }));
            Assert.That(state.JumpsLeft(Side.X), Is.EqualTo(5));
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

        /// <summary>However far back it goes, one jump is one jump.</summary>
        [Test]
        public void OneJump_ReachesEveryOldBoard([Values(0, 2, 4, 6, 8)] int board)
        {
            var state = TestGame.Play(GameState.Start(new GameSetup(new PlayerSetup(1, 1, 1), new PlayerSetup(1, 1, 1))), TestGame.Ten);
            state = TestGame.Play(state, $"0 {board} 3 0");
            Assert.That((state.JumpsLeft(Side.X), state.JumpsLeft(Side.O)), Is.EqualTo((0, 1)));
        }

        [Test]
        public void WithoutAJump_NoOldBoardCanBePlayed([Values(0, 8)] int board)
        {
            var state = TestGame.Play(GameState.Start(new GameSetup(new PlayerSetup(0, 1, 1), new PlayerSetup(1, 1, 1))), TestGame.Ten);
            Assert.That(TestGame.Try(state, $"0 {board} 3 0"), Is.EqualTo(MoveError.NoJumpLeft));
        }

        [Test]
        public void IsOld_IsTrueForEveryBoardButTheLatest()
        {
            var state = TestGame.Play(TestGame.Ten);
            Assert.That(new[] { 0, 1, 9, 10, 11, -1 }.Select(board => state.IsOld(0, board)), Is.EqualTo(new[] { true, true, true, false, false, false }));
            Assert.That(state.IsOld(1, 0), Is.False, "no such timeline");
        }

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
