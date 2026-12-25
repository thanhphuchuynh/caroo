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
    }
}
