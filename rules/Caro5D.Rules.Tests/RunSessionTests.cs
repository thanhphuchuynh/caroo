using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>A game of a run: what comes back, and what the Eraser and the Magnifier do.</summary>
    [Parallelizable(ParallelScope.All)]
    public class RunSessionTests
    {
        static readonly PlayerSetup Hand = new PlayerSetup(6, 1, 1);
        static readonly GameSetup TwoTimelines = new GameSetup(Hand, Hand, 2);

        /// <summary>X gets four in a row, O does not stop it, and X wins with the last stone.</summary>
        const string XWins = "0 0 -1 0, 0 1 -3 -3, 0 2 0 0, 0 3 -3 -2, 0 4 1 0, 0 5 -3 -1, 0 6 2 0, 0 7 3 3, 0 8 3 0";

        static Session Run(GameSetup setup, Side computer, params Item[] items) => new Session(GameState.Start(setup), computer, items);

        static string Last(Session session) => session.State.History[session.State.History.Count - 1].ToString();

        /// <summary>Plays the stones through the session, each by whoever is to move: the player clicks, the computer is played for.</summary>
        static void Play(Session session, string moves)
        {
            foreach (var move in moves.Split(',').Select(Move.Parse))
            {
                if (session.IsComputersTurn) session.PlayForComputer(move);
                else
                {
                    session.Want(move.Card);
                    session.Click(new Spot(move.Timeline, move.Board, move.Cell));
                    session.ChooseCard(move.Card);
                    session.Confirm();
                }
                Assert.That(Last(session), Is.EqualTo(move.ToString()), session.Message);
            }
        }

        [Test]
        public void OnlyAGameWithItems_IsAGameOfARun()
        {
            Assert.That(Run(TestGame.OneTimeline, Side.O).IsRun, "a run can be without items");
            Assert.That(new Session(GameState.Start(TestGame.OneTimeline), Side.O).IsRun, Is.False);
        }

        [Test]
        public void AStone_ComesBack_UntilTheComputerAnswers()
        {
            var session = Run(TestGame.OneTimeline, Side.O);
            var start = session.State;
            Play(session, "0 0 0 0");
            Assert.That(session.CanUndo, "the computer has not answered yet");
            session.Undo();
            Assert.That(session.State, Is.SameAs(start));

            Play(session, "0 0 0 0, 0 1 1 1");
            var answered = session.State;
            Assert.That(session.CanUndo, Is.False, "the computer has answered");
            session.Undo();
            Assert.That(session.State, Is.SameAs(answered));

            Play(session, "0 2 1 0");
            session.Undo();
            Assert.That(session.State, Is.SameAs(answered), "the stone of the turn that goes on");
            Assert.That(session.CanUndo, Is.False);
            Assert.That(session.IsPractice, Is.False);
        }

        [Test]
        public void ATurnOfTwoStones_ComesBackStoneByStone()
        {
            var session = Run(TwoTimelines, Side.O);
            Play(session, "0 0 0 0, 1 0 0 0, 0 1 1 1, 1 1 1 1, 0 2 1 0, 1 2 1 0");
            Assert.That(session.IsComputersTurn);
            session.Undo();
            Assert.That(Last(session), Is.EqualTo("0 2 1 0"));
            session.Undo();
            Assert.That(Last(session), Is.EqualTo("1 1 1 1"));
            Assert.That(session.CanUndo, Is.False, "the turn before was answered");
        }

        [Test]
        public void AfterTheEnd_NoStoneComesBack()
        {
            var won = Run(TestGame.OneTimeline, Side.O);
            Play(won, XWins);
            Assert.That(won.State.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(won.CanUndo, Is.False, "the player won");

            var lost = Run(TestGame.OneTimeline, Side.X);
            Play(lost, XWins);
            var end = lost.State;
            Assert.That(lost.CanUndo, Is.False, "the computer won");
            lost.Undo();
            Assert.That(lost.State, Is.SameAs(end));
        }

        [Test]
        public void TheEraser_TakesTheLastTurnBack_WithItsAnswer_Once()
        {
            var session = Run(TestGame.OneTimeline, Side.O, Item.Eraser);
            Assert.That(session.CanErase, Is.False, "nothing was played");
            Play(session, "0 0 0 0, 0 1 1 1");
            var before = session.State;
            Assert.That(session.CanErase, "the computer has answered");
            Play(session, "0 2 1 0");
            Assert.That(session.CanErase, Is.False, "the computer is to move");
            Play(session, "0 3 2 2");
            Assert.That(session.CanErase);

            session.Erase();
            Assert.That(session.State, Is.SameAs(before), "before the player's last turn");
            Assert.That((session.CanErase, session.CanUndo, session.IsPractice), Is.EqualTo((false, false, false)));

            Play(session, "0 2 2 0");
            Assert.That(session.CanUndo, "a stone that was played since");
            Play(session, "0 3 2 2");
            Assert.That(session.CanErase, Is.False, "once per game");
            var now = session.State;
            session.Erase();
            Assert.That(session.State, Is.SameAs(now));
        }

        [Test]
        public void ATurnOfTwoStones_IsErasedWhole_AndTheStonesOfTheNextTurnWithIt()
        {
            var session = Run(TwoTimelines, Side.O, Item.Eraser);
            Play(session, "0 0 0 0, 1 0 0 0, 0 1 1 1, 1 1 1 1");
            var before = session.State;
            Play(session, "0 2 1 0, 1 2 1 0, 0 3 2 2");
            Assert.That(session.CanErase, Is.False, "the computer has one more board to play");
            Play(session, "1 3 2 2");
            Assert.That(session.CanErase);
            Play(session, "1 4 -1 0");
            Assert.That(session.CanErase, "in the middle of the next turn");

            session.Erase();
            Assert.That(session.State, Is.SameAs(before), "before the first of the two stones");
            Assert.That(session.CanUndo, Is.False);
        }

        [Test]
        public void TheEraser_AlsoTakesBackATurn_WhoseAnswerWonTheGame()
        {
            var moves = XWins.Split(',');
            var session = Run(TestGame.OneTimeline, Side.X, Item.Eraser);
            Play(session, string.Join(",", moves.Take(7)));
            var before = session.State;
            Play(session, string.Join(",", moves.Skip(7)));
            Assert.That(session.State.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(session.CanErase);

            session.Erase();
            Assert.That(session.State, Is.SameAs(before));
            Assert.That((session.State.Result, session.IsComputersTurn), Is.EqualTo((GameResult.InProgress, false)));
            Play(session, "0 7 3 0");
            Assert.That(session.CanUndo, "the game goes on");
        }

        [Test]
        public void WithoutTheEraser_NothingIsEverErased()
        {
            var session = Run(TestGame.OneTimeline, Side.X, Item.Magnifier);
            foreach (var move in XWins.Split(','))
            {
                Play(session, move);
                Assert.That(session.CanErase, Is.False, move);
            }
            var end = session.State;
            session.Erase();
            Assert.That(session.State, Is.SameAs(end));
        }

        [Test]
        public void OutsideARun_ThereIsNoEraser()
        {
            var session = new Session(GameState.Start(TestGame.OneTimeline), Side.O);
            Play(session, "0 0 0 0, 0 1 1 1");
            var now = session.State;
            Assert.That(session.CanErase, Is.False);
            session.Erase();
            Assert.That(session.State, Is.SameAs(now));
        }

        [Test]
        public void NothingIsErased_AfterThePlayerWon()
        {
            var session = Run(TestGame.OneTimeline, Side.O, Item.Eraser);
            Play(session, XWins);
            Assert.That(session.State.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(session.CanErase, Is.False);
        }

        [Test]
        public void NothingIsErased_InAGameThatNobodyWon([Values] Side computer)
        {
            var session = Run(TestGame.OneTimeline, computer, Item.Eraser);
            var moves = WinTests.FullBoardMoves();
            Play(session, string.Join(",", moves.Take(moves.Length - 1)));
            Assert.That(session.CanErase, Is.EqualTo(computer == Side.O), "before the last stone, when the player is to move");
            Play(session, moves[moves.Length - 1]);
            Assert.That(session.State.Result, Is.EqualTo(GameResult.Draw));
            Assert.That(session.CanErase, Is.False);
        }

        [Test]
        public void ThePlayerAsO_HasNothingToErase_BeforeTheFirstTurn()
        {
            var session = Run(TestGame.OneTimeline, Side.X, Item.Eraser);
            Play(session, "0 0 0 0");
            var before = session.State;
            Assert.That(session.CanErase, Is.False, "the player has not had a turn");
            Play(session, "0 1 1 1");
            Assert.That(session.CanErase, Is.False, "the computer has not answered");
            Play(session, "0 2 1 0");
            Assert.That(session.CanErase);

            session.Erase();
            Assert.That(session.State, Is.SameAs(before));
        }

        [Test]
        public void Erasing_ClosesAPreview()
        {
            var session = Run(TestGame.OneTimeline, Side.O, Item.Eraser);
            Play(session, "0 0 0 0, 0 1 1 1, 0 2 1 0, 0 3 2 2");
            session.Want(Card.Expand);
            session.Click(new Spot(0, 4, new Cell(-1, 0)));
            Assert.That(session.Pending, Is.Not.Null);
            Assert.That(session.CanErase);

            session.Erase();
            Assert.That((session.Pending, session.Wants, session.Message), Is.EqualTo(((Pending?)null, Card.None, "")));
            Assert.That(session.State.History, Has.Count.EqualTo(2));
        }

        [Test]
        public void TheMagnifier_GivesTheGameToLookAt_Once()
        {
            var session = Run(TestGame.OneTimeline, Side.O, Item.Magnifier, Item.Eraser);
            Play(session, "0 0 0 0, 0 1 1 1");
            session.Click(new Spot(0, 0, new Cell(2, 0)));
            Assert.That(session.Pending, Is.Not.Null, "going back is previewed");
            Assert.That(session.CanAdvise);

            Assert.That(session.TakeAdvice(), Is.SameAs(session.State));
            Assert.That(session.Pending, Is.Null, "the preview is closed");
            Assert.That(session.CanAdvise, Is.False, "once per game");
            Assert.That(session.TakeAdvice(), Is.Null);

            Play(session, "0 2 1 0, 0 3 2 2");
            Assert.That(session.CanAdvise, Is.False, "not in a later turn");
            session.Erase();
            Assert.That(session.CanAdvise, Is.False, "and the Eraser does not bring it back");
        }

        [Test]
        public void NoAdvice_WithoutTheMagnifier_OnTheComputersTurn_OrAfterTheEnd()
        {
            var without = Run(TestGame.OneTimeline, Side.O, Item.Eraser);
            Assert.That((without.CanAdvise, without.TakeAdvice()), Is.EqualTo((false, (GameState?)null)));
            var free = new Session(GameState.Start(TestGame.OneTimeline), Side.O);
            Assert.That((free.CanAdvise, free.TakeAdvice()), Is.EqualTo((false, (GameState?)null)), "outside a run");

            var moves = XWins.Split(',');
            var session = Run(TestGame.OneTimeline, Side.X, Item.Magnifier);
            Assert.That((session.CanAdvise, session.TakeAdvice()), Is.EqualTo((false, (GameState?)null)), "the computer is to move");
            Play(session, moves[0]);
            Assert.That(session.CanAdvise, "asking in vain did not use it up");

            Play(session, string.Join(",", moves.Skip(1)));
            Assert.That(session.State.Result, Is.EqualTo(GameResult.XWins));
            Assert.That((session.CanAdvise, session.TakeAdvice()), Is.EqualTo((false, (GameState?)null)), "the game is over");
        }
    }
}
