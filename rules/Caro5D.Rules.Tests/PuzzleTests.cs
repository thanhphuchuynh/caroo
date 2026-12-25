using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>A puzzle is a position and a number of turns. The judge is the search, so every right answer counts.</summary>
    [Parallelizable(ParallelScope.All)]
    public class PuzzleTests
    {
        /// <summary>X went back and has two boards to play: 3 stones on one and 2 on the other finish the row in this turn.</summary>
        static Puzzle Join() => new Puzzle(1, PuzzleGroup.Join, 1, new GameSetup(new PlayerSetup(1, 0, 0), new PlayerSetup(0, 0, 0)),
            TestGame.Trick + "1 3 3 3");

        /// <summary>X has three in a row with both ends free. A fourth stone at either end wins in two turns.</summary>
        static Puzzle Force() => new Puzzle(4, PuzzleGroup.Force, 2, new GameSetup(new PlayerSetup(0, 0, 0), new PlayerSetup(0, 0, 0)),
            TestGame.OpenThree);

        static Spot At(int timeline, int board, int x, int y) => new Spot(timeline, board, new Cell(x, y));

        static void LetOAnswer(PuzzleRun run)
        {
            while (run.Reply != null) run.PlayReply();
        }

        [Test]
        public void APuzzle_BeginsWithXToMove()
        {
            var run = new PuzzleRun(Force());
            Assert.That((run.Session.State.ToMove, run.Session.Computer, run.State, run.TurnsLeft, run.Reply),
                Is.EqualTo(((Side?)Side.X, (Side?)Side.O, PuzzleState.Solving, 2, (Move?)null)));
            Assert.That(() => new Puzzle(1, PuzzleGroup.Join, 1, GameSetup.First, "0 0 0 0, 0 0 0 0"), Throws.ArgumentException, "a move that is not allowed");
        }

        [Test]
        public void TheRightTurn_SolvesAPuzzleOfOneTurn()
        {
            var run = new PuzzleRun(Join());
            run.Session.Click(At(0, 4, 2, 0));
            Assert.That((run.State, run.Reply), Is.EqualTo((PuzzleState.Solving, (Move?)null)), "half a turn is not judged");
            run.Session.Click(At(1, 4, -1, 0));
            Assert.That(run.State, Is.EqualTo(PuzzleState.Solved));
            Assert.That(run.Text, Is.EqualTo(Texts.Solved));
        }

        [Test]
        public void ATurnThatDoesNotWinInTime_IsRefuted()
        {
            var run = new PuzzleRun(Join());
            run.Session.Click(At(0, 4, 2, 0));
            run.Session.Click(At(1, 4, 2, 2));
            Assert.That((run.State, run.TurnsLeft, run.Reply), Is.EqualTo((PuzzleState.Refuted, 0, (Move?)null)));
            Assert.That(run.Text, Is.EqualTo(Texts.NoTurnLeft));
        }

        [Test]
        public void AWrongTurn_IsRefuted_AndOShowsWhy()
        {
            var run = new PuzzleRun(Force());
            run.Session.Click(At(0, 6, 0, 2));
            Assert.That(run.State, Is.EqualTo(PuzzleState.Refuted));
            Assert.That(run.Reply, Is.Not.Null);
            Assert.That(run.Text, Is.EqualTo(Texts.Refuted));

            LetOAnswer(run);
            Assert.That(run.Session.State.ToMove, Is.EqualTo(Side.X));
            Assert.That(Threats.WinningMove(run.Session.State), Is.Null, "O stopped what X could do in the turn that is left");
            Assert.That(run.State, Is.EqualTo(PuzzleState.Refuted), "it stays wrong, whatever X plays now");
            Assert.That(run.Hint(), Is.Empty);
        }

        [Test]
        public void AfterTheFirstRightTurn_OAnswers_AndThePuzzleGoesOn([Values(-2, 2)] int end)
        {
            // Either end of the three wins: nobody has to find the one answer that was stored.
            var run = new PuzzleRun(Force());
            run.Session.Click(At(0, 6, end, 0));
            Assert.That((run.State, run.TurnsLeft), Is.EqualTo((PuzzleState.Solving, 1)));
            Assert.That(run.Reply, Is.Not.Null);
            Assert.That(run.Text, Is.EqualTo(Texts.Puzzle(4, 1)));

            LetOAnswer(run);
            Assert.That((run.Session.State.ToMove, run.State), Is.EqualTo(((Side?)Side.X, PuzzleState.Solving)));
            var last = run.Hint().Single();
            run.Session.Click(last);
            Assert.That(run.State, Is.EqualTo(PuzzleState.Solved));
        }

        [Test]
        public void TheHint_IsTheFirstStoneOfAWin()
        {
            var run = new PuzzleRun(Force());
            var hint = run.Hint().Single();
            Assert.That((hint.Timeline, hint.Board, hint.Cell.Y), Is.EqualTo((0, 6, 0)));
            Assert.That(hint.Cell.X, Is.AnyOf(-2, 2));
        }

        [Test]
        public void Retry_StartsAgain()
        {
            var run = new PuzzleRun(Force());
            run.Session.Click(At(0, 6, 0, 2));
            LetOAnswer(run);
            run.Retry();
            Assert.That(run.Session.State, Is.SameAs(run.Puzzle.Start));
            Assert.That((run.State, run.TurnsLeft, run.Reply), Is.EqualTo((PuzzleState.Solving, 2, (Move?)null)));
        }

        [Test]
        public void AStone_CanBeTakenBack_UntilTheTurnIsOver()
        {
            var run = new PuzzleRun(Join());
            Assert.That(run.CanUndo, Is.False);
            run.Session.Click(At(0, 4, 2, 0));
            Assert.That(run.CanUndo);
            run.Undo();
            Assert.That(run.Session.State, Is.SameAs(run.Puzzle.Start));

            // A turn that was judged stays: otherwise every cell could be tried one by one.
            run.Session.Click(At(0, 4, 2, 0));
            run.Session.Click(At(1, 4, 2, 2));
            Assert.That(run.CanUndo, Is.False);
            run.Undo();
            Assert.That(run.State, Is.EqualTo(PuzzleState.Refuted));
        }
    }
}
