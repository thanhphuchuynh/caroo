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

        public static IEnumerable<TestCaseData> All() => Puzzles.All.Select(p => new TestCaseData(p).SetArgDisplayNames($"{p.Number} {p.Group}"));

        static Verdict Attack(GameState state, int turns) => new StrikeSearch(PuzzleRun.Budget, Defence.Full).Attack(state, turns);

        /// <summary>After a first stone that spoils the win there is nothing to point at. For a hint, that stone comes back.</summary>
        [Test]
        public void AStoneThatSpoilsTheWin_ComesBackForTheHint()
        {
            var run = new PuzzleRun(Join());
            run.Session.Click(At(0, 4, -3, 3));
            Assert.That(run.Session.State.History.Count, Is.EqualTo(run.Puzzle.Start.History.Count + 1), "the stone is played");
            Assert.That(run.State, Is.EqualTo(PuzzleState.Solving), "half a turn is not judged");
            Assert.That(run.HintMove, Is.Null, "no win is left with this stone");

            Assert.That(run.BackToAWin(), Is.True);
            Assert.That(run.Session.State, Is.SameAs(run.Puzzle.Start));
            Assert.That(run.HintMove, Is.Not.Null);
        }

        [Test]
        public void AStoneOfTheWin_StaysForTheHint()
        {
            var run = new PuzzleRun(Join());
            var first = run.HintMove!;
            run.Session.Click(new Spot(first.Timeline, first.Board, first.Cell));

            Assert.That(run.BackToAWin(), Is.False);
            Assert.That(run.Session.State.History.Count, Is.EqualTo(run.Puzzle.Start.History.Count + 1));
            Assert.That(run.HintMove, Is.Not.Null);
        }

        [Test]
        public void ThereAreTwelve_ThreeOfEachGroup_InOrder()
        {
            Assert.That(Puzzles.All.Select(p => p.Number), Is.EqualTo(Enumerable.Range(1, 12)));
            Assert.That(Puzzles.All.Select(p => p.Group), Is.EqualTo(Enumerable.Range(0, 12).Select(i => (PuzzleGroup)(i / 3))));
            Assert.That(Puzzles.All.Select(p => GameRecord.Write(p.Start)).Distinct().Count(), Is.EqualTo(12), "no two are the same");
        }

        [TestCaseSource(nameof(All))]
        public void IsSolvedInItsTurns_AndNotSooner(Puzzle puzzle)
        {
            Assert.That(puzzle.Turns, Is.EqualTo(Puzzles.TurnsOf(puzzle.Group)));
            Assert.That(Attack(puzzle.Start, puzzle.Turns), Is.EqualTo(Verdict.Win));
            if (puzzle.Turns > 1) Assert.That(Attack(puzzle.Start, puzzle.Turns - 1), Is.EqualTo(Verdict.No));
        }

        [TestCaseSource(nameof(All))]
        public void MeetsTheConditionOfItsGroup(Puzzle puzzle) => Assert.That(Puzzles.Fits(puzzle.Group, puzzle.Start));

        [TestCaseSource(nameof(All))]
        public void IsSmall_AndOHasNothingToGetAwayWith(Puzzle puzzle)
        {
            var start = puzzle.Start;
            Assert.That(start.Timelines.Sum(t => t.Latest.Stones.Count()), Is.LessThanOrEqualTo(16));
            Assert.That(start.Timelines.Count, Is.LessThanOrEqualTo(2));
            Assert.That((start.JumpsLeft(Side.O), start.ExpandCards(Side.O), start.RotateCards(Side.O)), Is.EqualTo((0, 0, 0)));
        }

        /// <summary>Following the hint, with O answering, ends in a win within the turns of the puzzle.</summary>
        [TestCaseSource(nameof(All))]
        public void TheHintLeadsToTheEnd(Puzzle puzzle)
        {
            var run = new PuzzleRun(puzzle);
            for (var stone = 0; stone < 12 && run.State == PuzzleState.Solving; stone++)
            {
                if (run.Reply != null)
                {
                    run.PlayReply();
                    continue;
                }
                var move = run.HintMove;
                Assert.That(move, Is.Not.Null, $"no hint after {stone} stones");
                run.Session.Want(move!.Card);
                run.Session.Click(new Spot(move.Timeline, move.Board, move.Cell));
                if (run.Session.Pending != null)
                {
                    run.Session.ChooseCard(move.Card);
                    run.Session.Confirm();
                }
            }
            Assert.That(run.State, Is.EqualTo(PuzzleState.Solved));
        }

        /// <summary>Whatever ordinary turn the player tries first, the judge can say whether it is right.</summary>
        [TestCaseSource(nameof(All))]
        public void EveryOrdinaryFirstTurn_GetsAVerdict(Puzzle puzzle)
        {
            if (puzzle.Turns == 1) return;
            foreach (var after in OrdinaryTurns(puzzle.Start).Where(a => a.ToMove == Side.O))
                Assert.That(new StrikeSearch(PuzzleRun.Budget, Defence.Full).Hold(after, Side.X, puzzle.Turns - 1), Is.Not.EqualTo(Verdict.OutOfBudget),
                    string.Join(", ", after.History.Skip(puzzle.Start.History.Count)));
        }

        /// <summary>Every way to put one ordinary stone on each board to play.</summary>
        static IEnumerable<GameState> OrdinaryTurns(GameState state)
        {
            if (state.ToMove != Side.X)
            {
                yield return state;
                yield break;
            }
            var timeline = state.Timelines.First(t => state.PlayableTimelines.Contains(t.Id));
            for (var cells = timeline.FreeCells(timeline.Latest); cells.Any; cells = cells.WithoutFirst())
            {
                var next = state.TryApply(new Move(timeline.Id, timeline.Latest.Number, cells.FirstCell()));
                if (next.Error != MoveError.None) continue;
                foreach (var after in OrdinaryTurns(next.State)) yield return after;
            }
        }

        [Test]
        public void TheSamples_FitTheirGroups_AndNoOther()
        {
            Assert.That(Puzzles.Fits(PuzzleGroup.Join, Join().Start));
            Assert.That(Puzzles.Fits(PuzzleGroup.Force, Force().Start));
            Assert.That(Puzzles.Fits(PuzzleGroup.Force, Join().Start), Is.False, "it is won at once");
            Assert.That(Puzzles.Fits(PuzzleGroup.Join, Force().Start), Is.False);
            Assert.That(Puzzles.Fits(PuzzleGroup.Past, Force().Start), Is.False, "nobody has to go back for it");
            Assert.That(Puzzles.Fits(PuzzleGroup.Cards, Force().Start), Is.False);
        }

        /// <summary>X holds the card Expand, but the open three wins without it. O's stones are in the ring that only a board of 9 by 9 has.</summary>
        [Test]
        public void OnBoardsOfNineByNine_AWinWithoutTheCard_IsNoPuzzleAboutCards()
        {
            var big = new GameSetup(new PlayerSetup(0, 1, 0), new PlayerSetup(0, 0, 0), 1, radius: 4);
            var start = TestGame.Play(GameState.Start(big), "0 0 0 0", "0 1 -4 -4", "0 2 1 0", "0 3 4 -4", "0 4 -1 0", "0 5 -4 4");
            Assert.That(Puzzles.Fits(PuzzleGroup.Cards, start), Is.False);
        }

        [Test]
        public void APuzzle_BeginsWithXToMove()
        {
            var run = new PuzzleRun(Force());
            Assert.That((run.Session.State.ToMove, run.Session.Computer, run.State, run.TurnsLeft, run.Reply),
                Is.EqualTo(((Side?)Side.X, (Side?)Side.O, PuzzleState.Solving, 2, (Move?)null)));
            Assert.That(() => new Puzzle(1, PuzzleGroup.Join, 1, TestGame.TwoTimelinesNoCards, "0 0 0 0, 0 0 0 0"), Throws.ArgumentException, "a move that is not allowed");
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

        /// <summary>O is lost after the right turn, but it stops what it can. A stone somewhere else would look like giving up.</summary>
        [Test]
        public void AfterTheRightTurn_OStopsOneEnd([Values(-2, 2)] int end)
        {
            var run = new PuzzleRun(Force());
            run.Session.Click(At(0, 6, end, 0));
            var reply = run.Reply!;
            Assert.That(reply.Cell.Y, Is.EqualTo(0));
            Assert.That(reply.Cell.X, Is.EqualTo(end == 2 ? -2 : 2).Or.EqualTo(end == 2 ? 3 : -3), "one of the two ends of the four");
        }

        [Test]
        public void WhenOWinsFirst_ThePuzzleSaysSo()
        {
            // X has a three, but O has four in a row and X looks away.
            var run = new PuzzleRun(new Puzzle(5, PuzzleGroup.Force, 2, new GameSetup(new PlayerSetup(0, 0, 0), new PlayerSetup(0, 0, 0)),
                "0 0 0 0, 0 1 -3 -3, 0 2 1 0, 0 3 -2 -3, 0 4 -1 0, 0 5 -1 -3, 0 6 3 3, 0 7 0 -3"));
            run.Session.Click(At(0, 8, 2, 0));
            LetOAnswer(run);
            Assert.That(run.Session.State.Result, Is.EqualTo(GameResult.OWins));
            Assert.That((run.State, run.Text), Is.EqualTo((PuzzleState.Refuted, Texts.OWinsFirst)));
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
