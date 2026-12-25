using System;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>A game against the computer.</summary>
    [Parallelizable(ParallelScope.All)]
    public class ComputerTests
    {
        static Session After(string moves, Side computer) => new Session(TestGame.PlayWith("6,1,1", "6,1,1", moves), computer);

        static Spot At(int timeline, int board, int x, int y) => new Spot(timeline, board, new Cell(x, y));

        static string Last(Session session) => session.State.History[session.State.History.Count - 1].ToString();

        [Test]
        public void OnTheComputersTurn_ThePlayerCannotDoAnything()
        {
            var session = After("0 0 0 0", Side.O);
            var state = session.State;
            Assert.That(session.IsComputersTurn);
            session.Click(At(0, 1, 1, 1));
            session.Want(Card.Expand);
            Assert.That(session.State, Is.SameAs(state));
            Assert.That((session.Pending, session.Wants), Is.EqualTo(((Pending?)null, Card.None)));

            session.PlayForComputer(Move.Parse("0 1 1 1"));
            Assert.That(Last(session), Is.EqualTo("0 1 1 1"));
            Assert.That(session.IsComputersTurn, Is.False);
            session.Click(At(0, 2, 1, 0));
            Assert.That(Last(session), Is.EqualTo("0 2 1 0"));
        }

        [Test]
        public void OnlyTheComputersOwnLegalMoves_ArePlayedForIt()
        {
            var session = After("0 0 0 0", Side.O);
            Assert.Throws<InvalidOperationException>(() => session.PlayForComputer(Move.Parse("0 1 0 0")), "this cell is taken");
            session.PlayForComputer(Move.Parse("0 1 1 1"));
            Assert.Throws<InvalidOperationException>(() => session.PlayForComputer(Move.Parse("0 2 1 0")), "the player is to move");
            Assert.Throws<InvalidOperationException>(() => new Session(GameState.Start(TestGame.OneTimeline)).PlayForComputer(Move.Parse("0 0 0 0")), "nobody is a computer");
        }

        [Test]
        public void WithoutAComputer_ItIsNeverTheComputersTurn()
        {
            Assert.That(new Session(GameState.Start(TestGame.OneTimeline)).IsComputersTurn, Is.False);
            var over = new Session(TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed + ", 0 8 3 0"));
            Assert.That(over.State.ToMove, Is.Null);
            Assert.That(over.IsComputersTurn, Is.False);
        }

        [Test]
        public void Undo_AlsoTakesBackWhatTheComputerPlayedSince_StepByStep()
        {
            var session = new Session(GameState.Start(TestGame.OneTimeline), Side.O);
            var start = session.State;
            session.Click(At(0, 0, 0, 0));
            session.PlayForComputer(Move.Parse("0 1 1 1"));
            var second = session.State;
            session.Click(At(0, 2, 1, 0));
            session.PlayForComputer(Move.Parse("0 3 2 0"));
            Assert.That(session.CanUndo);
            session.Undo();
            Assert.That(session.State, Is.SameAs(second));
            session.Undo();
            Assert.That(session.State, Is.SameAs(start));
            Assert.That(session.CanUndo, Is.False);
        }

        [Test]
        public void Undo_WhileTheComputerThinks_TakesOnlyTheOwnStoneBack()
        {
            var session = new Session(GameState.Start(TestGame.OneTimeline), Side.O);
            var start = session.State;
            session.Click(At(0, 0, 0, 0));
            Assert.That(session.CanUndo);
            session.Undo();
            Assert.That(session.State, Is.SameAs(start));
        }

        [Test]
        public void Undo_WhenOnlyTheComputerPlayed_IsNotPossible()
        {
            var session = new Session(GameState.Start(TestGame.OneTimeline), Side.X);
            session.PlayForComputer(Move.Parse("0 0 0 0"));
            Assert.That(session.CanUndo, Is.False);
        }

        [Test]
        public void Undo_AfterALostGame_GoesOnFromBeforeTheMistake()
        {
            var eight = TestGame.Missed.Split(',').Select(m => m.Trim()).ToArray();
            var session = After(string.Join(",", eight.Take(eight.Length - 1)), Side.X);
            var before = session.State;
            var last = Move.Parse(eight[eight.Length - 1]);
            Assert.That(before.ToMove, Is.EqualTo(Side.O));
            session.Click(new Spot(last.Timeline, last.Board, last.Cell));
            session.PlayForComputer(Move.Parse("0 8 3 0"));
            Assert.That(session.State.Result, Is.EqualTo(GameResult.XWins));
            session.Undo();
            Assert.That(session.State, Is.SameAs(before));
        }

        /// <summary>A stone taken back before the computer answered is a slip of the hand. After the answer it is trying again.</summary>
        [Test]
        public void TakingBackWhatTheComputerAnswered_MakesItAPracticeGame()
        {
            var session = After("0 0 0 0, 0 1 1 1", Side.O);
            Assert.That(session.Counts);

            session.Click(At(0, 2, 1, 0));
            session.Undo();
            Assert.That((session.IsPractice, session.Counts), Is.EqualTo((false, true)), "the computer had not answered yet");

            session.Click(At(0, 2, 1, 0));
            session.PlayForComputer(Move.Parse("0 3 2 2"));
            session.Undo();
            Assert.That((session.IsPractice, session.Counts), Is.EqualTo((true, false)));
        }

        [Test]
        public void GoingBackToAnEarlierTurn_MakesItAPracticeGame()
        {
            var session = After("0 0 0 0, 0 1 1 1", Side.O);
            var turn = session.State;
            session.Click(At(0, 2, 1, 0));
            session.PlayForComputer(Move.Parse("0 3 2 2"));
            session.Click(At(0, 4, 2, 0));

            // The review plays the game again, so it asks with a state of its own.
            var same = TestGame.PlayWith("6,1,1", "6,1,1", "0 0 0 0, 0 1 1 1");
            Assert.That(session.RewindTo(same), Is.True);
            Assert.That(session.State, Is.SameAs(turn));
            Assert.That((session.IsPractice, session.CanUndo), Is.EqualTo((true, false)));
        }

        [Test]
        public void GoingBackToATurnThatIsGone_ChangesNothing()
        {
            var session = After("0 0 0 0, 0 1 1 1", Side.O);
            session.Click(At(0, 2, 1, 0));
            var now = session.State;
            Assert.That(session.RewindTo(TestGame.PlayWith("6,1,1", "6,1,1", "0 0 2 2, 0 1 1 1")), Is.False);
            Assert.That(session.RewindTo(GameState.Start(TestGame.TwoTimelines)), Is.False);
            Assert.That(session.State, Is.SameAs(now));
            Assert.That(session.IsPractice, Is.False);
        }

        [Test]
        public void OnlyGamesWithTheSameHandForBoth_Count()
        {
            Assert.That(new Session(TestGame.PlayWith("6,1,1", "6,1,1", "0 0 0 0"), Side.O).Counts);
            Assert.That(new Session(TestGame.PlayWith("9,1,1", "6,1,1", "0 0 0 0"), Side.O).Counts, Is.False);
            Assert.That(new Session(TestGame.PlayWith("6,1,1", "6,0,1", "0 0 0 0"), Side.O).Counts, Is.False);
            var flatForX = new GameSetup(new PlayerSetup(6, 1, 1, flatJumps: true), new PlayerSetup(6, 1, 1));
            Assert.That(new Session(GameState.Start(flatForX), Side.O).Counts, Is.False);
        }

        [Test]
        public void BetweenTwoPeople_NothingCounts() =>
            Assert.That(new Session(GameState.Start(TestGame.TwoTimelines)).Counts, Is.False);

        [Test]
        public void WhatTheComputerDidBesidesAStone_IsSaid()
        {
            // The player never saw a preview of it.
            var session = After("0 0 0 0, 0 1 1 1, 0 2 1 0, 0 3 -1 -1", Side.X);
            session.PlayForComputer(Move.Parse("0 0 2 2 expand"));
            Assert.That(session.Message, Is.EqualTo("The computer went back to board 0 of timeline 0, for 2 energy. It played the card Expand."));

            session = After("0 0 0 0, 0 1 1 1", Side.X);
            session.PlayForComputer(Move.Parse("0 2 1 0"));
            Assert.That(session.Message, Is.Empty);
        }

        [Test]
        public void WhyTheComputerWentBack_IsSaid()
        {
            // The jump of the lesson: two stones on the old timeline, and the new one starts the same row.
            var session = After("0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1", Side.X);
            session.PlayForComputer(Move.Parse("0 2 -2 0"));
            Assert.That(session.Message, Is.EqualTo("The computer went back to board 2 of timeline 0, for 1 energy, to threaten on timeline +1."));
        }

        [Test]
        public void WhatTheComputerDid_StaysUntilItsTurnIsOver()
        {
            // Two boards to play: the first stone comes with a card, the second one is ordinary.
            var session = After("0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 2 -2 0, 1 3 3 3", Side.X);
            session.PlayForComputer(Move.Parse("0 4 3 -3 expand"));
            Assert.That(session.IsComputersTurn);
            session.PlayForComputer(Move.Parse("1 4 2 2"));
            Assert.That(session.Message, Is.EqualTo("The computer played the card Expand."));

            session.Click(At(0, 5, 3, 3));
            Assert.That(session.Message, Is.Empty);
        }

        [Test]
        public void TheStrip_SpeaksToThePlayer()
        {
            var start = GameState.Start(TestGame.OneTimeline);
            Assert.That(Texts.Status(start, Side.O), Is.EqualTo("Your turn"));
            Assert.That(Texts.Status(start, Side.X), Is.EqualTo("The computer is thinking"));
            var won = TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed + ", 0 8 3 0");
            Assert.That(Texts.Status(won, Side.O), Is.EqualTo("You win"));
            Assert.That(Texts.Status(won, Side.X), Is.EqualTo("The computer wins"));
            Assert.That(Texts.Status(won), Is.EqualTo("X wins"));
            Assert.That(Texts.Status(TestGame.Play(WinTests.FullBoardMoves()), Side.X), Is.EqualTo("Draw"));
            Assert.That((Texts.Who(Side.X, Side.O), Texts.Who(Side.O, Side.O), Texts.Who(Side.O, null)), Is.EqualTo(("You", "Computer", "")));
        }

        /// <summary>The bot never chooses a move that the session refuses, on either side.</summary>
        [Test]
        public void WholeGames_CanBePlayedAgainstTheComputer([Values] Side computer, [Range(0, 5)] int seed)
        {
            var session = new Session(GameState.Start(TestGame.TwoTimelines), computer);
            var (bot, player) = (new Bot(seed), new Bot(seed + 100));
            while (session.State.Result == GameResult.InProgress)
            {
                if (session.IsComputersTurn)
                {
                    session.PlayForComputer(bot.Choose(session.State));
                    continue;
                }
                var move = player.Choose(session.State);
                session.Want(move.Card);
                session.Click(new Spot(move.Timeline, move.Board, move.Cell));
                session.ChooseCard(move.Card);
                session.Confirm();
                Assert.That(Last(session), Is.EqualTo(move.ToString()));
            }
        }
    }
}
