using System.Linq;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class TurnTests
    {
        [Test]
        public void Start_IsOneEmptySevenBySevenBoardWithXToMove()
        {
            var state = GameState.Start(TestGame.OneTimeline);

            Assert.That(TestGame.Ids(state), Is.EqualTo(new[] { 0 }));
            Assert.That(state.Timelines[0].Latest.Radius, Is.EqualTo(3));
            Assert.That(state.Timelines[0].Latest.Stones, Is.Empty);
            Assert.That(state.PresentNumber, Is.EqualTo(0));
            Assert.That(state.ToMove, Is.EqualTo(Side.X));
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { 0 }));
            Assert.That(state.Result, Is.EqualTo(GameResult.InProgress));
            foreach (var side in new[] { Side.X, Side.O })
            {
                Assert.That(state.JumpsLeft(side), Is.EqualTo(6));
                Assert.That(state.ExpandCards(side), Is.EqualTo(1));
                Assert.That(state.RotateCards(side), Is.EqualTo(1));
            }
        }

        [Test]
        public void Place_AddsBoardAndPassesTurn()
        {
            var state = TestGame.Play("0 0 2 -1");

            Assert.That(state.Timelines[0].Boards, Has.Count.EqualTo(2));
            Assert.That(state.Timelines[0].Latest[new Cell(2, -1)], Is.EqualTo(new Stone(Side.X, 0)));
            Assert.That(state.PresentNumber, Is.EqualTo(1));
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
            Assert.That(state.JumpsLeft(Side.X), Is.EqualTo(6));
            Assert.That(state.History.Select(m => m.ToString()), Is.EqualTo(new[] { "0 0 2 -1" }));
        }

        [TestCase("0 3 3 0", MoveError.OpponentsBoard)]
        [TestCase("0 4 -1 1", MoveError.CellAlreadyPlayed)]
        [TestCase("0 4 0 0", MoveError.CellOccupied)]
        [TestCase("0 4 4 0", MoveError.CellOutside)]
        [TestCase("0 11 3 0", MoveError.NoSuchBoard)]
        [TestCase("0 -1 3 0", MoveError.NoSuchBoard)]
        [TestCase("5 0 0 0", MoveError.NoSuchTimeline)]
        [TestCase("0 10 0 0", MoveError.CellOccupied)]
        public void IllegalMove_ReturnsErrorAndSameState(string move, MoveError expected)
        {
            var state = TestGame.Play(TestGame.Ten);
            var result = state.TryApply(Move.Parse(move));

            Assert.That(result.Error, Is.EqualTo(expected));
            Assert.That(result.State, Is.SameAs(state));
        }

        [Test]
        public void ExtremeNumbers_ReturnErrorsInsteadOfThrowing()
        {
            var state = GameState.Start(TestGame.OneTimeline);
            MoveError Try(int timeline, int board, int x, int y) =>
                state.TryApply(new Move(timeline, board, new Cell(x, y))).Error;

            Assert.That(Try(0, 0, int.MinValue, 0), Is.EqualTo(MoveError.CellOutside));
            Assert.That(Try(0, 0, 0, int.MaxValue), Is.EqualTo(MoveError.CellOutside));
            Assert.That(Try(0, int.MinValue, 0, 0), Is.EqualTo(MoveError.NoSuchBoard));
            Assert.That(Try(0, int.MaxValue, 0, 0), Is.EqualTo(MoveError.NoSuchBoard));
            Assert.That(Try(int.MaxValue, 0, 0, 0), Is.EqualTo(MoveError.NoSuchTimeline));
        }

        [Test]
        public void TiedBoards_SamePlayerMustPlayAllOfThem()
        {
            var state = TestGame.Play(TestGame.Play(TestGame.Ten),
                "0 4 3 0", "1 5 3 1", "1 6 3 3", "1 7 3 -3", "1 8 -3 1", "1 9 -3 0");
            Assert.That(state.ToMove, Is.EqualTo(Side.X));
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { 0, 1 }));

            state = TestGame.Play(state, "0 10 3 0");
            Assert.That(state.ToMove, Is.EqualTo(Side.X));
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { 1 }));

            state = TestGame.Play(state, "1 10 0 3");
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { 0, 1 }));
        }
    }
}
