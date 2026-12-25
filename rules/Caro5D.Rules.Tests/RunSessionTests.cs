using System;
using System.Collections.Generic;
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

        static readonly Item[] Both = { Item.Eraser, Item.Magnifier };

        /// <summary>A stone for whoever is to move, or what the player does besides.</summary>
        static void Do(Session session, string step)
        {
            if (step == "undo") session.Undo();
            else if (step == "erase") session.Erase();
            else if (step == "advice") session.TakeAdvice();
            else Play(session, step);
        }

        static Session After(Session session, IEnumerable<string> steps)
        {
            foreach (var step in steps) Do(session, step);
            return session;
        }

        static string Look(Session session) => $"{string.Join(", ", session.State.History)} | undo {session.CanUndo}, erase {session.CanErase}, "
            + $"advice {session.CanAdvise}, computer {session.IsComputersTurn}, practice {session.IsPractice}, run {session.IsRun}";

        /// <summary>What there is to see of a session, and of every game that taking back leads to from there.</summary>
        static List<string> Seen(Func<Session> make)
        {
            var seen = new List<string>();
            var session = make();
            for (var undone = 0; ; undone++)
            {
                seen.Add(Look(session));
                if (session.CanErase)
                {
                    var other = make();
                    for (var i = 0; i < undone; i++) other.Undo();
                    other.Erase();
                    seen.Add($"erased: {Look(other)}");
                }
                if (!session.CanUndo) return seen;
                session.Undo();
            }
        }

        /// <summary>
        /// The game is written down after every step and read again. What was read looks like the live game, takes back like
        /// it, and goes on like it to the end of the script.
        /// </summary>
        static void AssertReadsBackAtEveryStep(GameState start, Side? computer, Item[]? items, IReadOnlyList<string> steps)
        {
            Session Live(int count) => After(new Session(start, computer, items), steps.Take(count));
            var end = Seen(() => Live(steps.Count));
            for (var count = 0; count <= steps.Count; count++)
            {
                var line = Live(count).Write();
                var point = $"after {count} steps: \"{line}\"";
                Session Read() => Session.Read(line, start.Setup, computer, items);
                Assert.That(line, Does.Not.Contain("\n").And.Not.Contain("\r"), point);
                Assert.That((Read().Pending, Read().Message), Is.EqualTo(((Pending?)null, "")), point);
                Assert.That(Seen(Read), Is.EqualTo(Seen(() => Live(count))), point);
                Assert.That(Seen(() => After(Read(), steps.Skip(count))), Is.EqualTo(end), $"going on {point}");
            }
        }

        /// <summary>The player is X, with two boards to play from the start.</summary>
        static readonly string[] Script =
        {
            "0 0 0 0", "1 0 0 0", "0 1 1 1", "1 1 1 1",
            "0 2 1 0", "undo", "1 2 2 0 expand", "0 2 2 0", "0 3 -1 -1", "1 3 -1 -1",
            "advice",
            // Back in time: the new timeline is the only board to play, so the turn is this one stone.
            "0 2 -2 0", "2 3 0 1",
            "2 4 3 3", "erase",
            "0 4 0 1", "undo", "0 4 3 3", "1 4 0 2 rot90", "0 5 -2 -2", "1 5 -2 -2",
        };

        [Test]
        public void TheScript_HasEverythingInIt()
        {
            var session = After(Run(TwoTimelines, Side.O, Both), Script);
            Assert.That(session.State.Timelines, Has.Count.EqualTo(2), "the jump was erased");
            Assert.That(session.State.History.Select(m => m.Card), Is.SupersetOf(new[] { Card.Expand, Card.Rotate90 }));
            Assert.That((session.CanErase, session.CanAdvise), Is.EqualTo((false, false)), "both were used");

            var jumped = After(Run(TwoTimelines, Side.O, Both), Script.Take(13));
            Assert.That(jumped.State.Timelines, Has.Count.EqualTo(3));
            Assert.That((jumped.State.PlayableTimelines.Count, jumped.CanErase), Is.EqualTo((3, true)));
        }

        [Test]
        public void AGameOfARun_IsWrittenOnOneLine_AndReadAgain_AtEveryStep() =>
            AssertReadsBackAtEveryStep(GameState.Start(TwoTimelines), Side.O, Both, Script);

        [Test]
        public void AsO_AndWithoutItems_AGameOfARunReadsAgainToo()
        {
            // The computer moves first, and its second turn comes with a card.
            var start = new[] { "0 0 0 0", "1 0 0 0", "0 1 1 1", "undo", "1 1 1 1", "0 1 2 2", "0 2 1 0", "1 2 2 0 expand" };
            AssertReadsBackAtEveryStep(GameState.Start(TwoTimelines), Side.X, new Item[0],
                start.Concat(new[] { "1 3 -1 -1", "erase", "advice", "0 3 -1 -1", "0 4 0 1", "1 4 0 1" }).ToList());
            AssertReadsBackAtEveryStep(GameState.Start(TwoTimelines), Side.X, Both,
                start.Concat(new[] { "advice", "1 3 -1 -1", "erase", "0 1 1 1", "1 1 2 2", "0 2 1 0", "1 2 1 0" }).ToList());
        }

        [Test]
        public void OutsideARun_AGameReadsAgainToo()
        {
            // Against the computer every stone of the player comes back, and taking back an answer makes it a practice game.
            AssertReadsBackAtEveryStep(GameState.Start(TestGame.OneTimeline), Side.O, null,
                new[] { "0 0 0 0", "0 1 1 1", "0 2 1 0", "undo", "0 2 2 0", "0 3 2 2", "undo", "0 2 1 0", "0 3 2 2", "0 4 3 0 expand" });
            AssertReadsBackAtEveryStep(GameState.Start(TestGame.OneTimeline), Side.X, null,
                new[] { "0 0 0 0", "0 1 1 1", "undo", "0 1 2 2", "0 2 1 0", "0 3 3 3", "0 4 2 0", "undo", "undo", "erase", "advice" });
        }

        [Test]
        public void BetweenTwoPeople_AGameReadsAgainToo()
        {
            // Once O has played, the stone of X stays, also when O takes its own back.
            var steps = new[] { "0 0 0 0", "0 1 1 1", "undo", "0 1 2 2", "0 2 1 0", "undo", "undo" };
            AssertReadsBackAtEveryStep(GameState.Start(TestGame.OneTimeline), null, null, steps);
            AssertReadsBackAtEveryStep(GameState.Start(TwoTimelines), null, null, Script.Where(s => s != "erase" && s != "advice").ToList());
        }

        [Test]
        public void AGameThatWasOpened_ReadsAgainAsOpened([Values] bool isRun)
        {
            // What was played before the session began never comes back, and no turn of it is erased.
            var opened = TestGame.Play("0 0 0 0", "0 1 1 1", "0 2 1 0");
            var steps = new[] { "0 3 2 2", "0 4 2 0", "undo", "0 4 -1 0", "0 5 -2 0", "erase", "0 4 3 3" };
            AssertReadsBackAtEveryStep(opened, Side.O, isRun ? Both : null, steps);
        }

        /// <summary>Random legal stones, with jumps and cards, and now and then something is taken back or asked.</summary>
        [Test]
        public void RandomGames_ReadAgain([Values(null, Side.X, Side.O)] Side? computer, [Values] bool isRun, [Range(0, 7)] int seed)
        {
            var random = new Random(seed);
            var items = isRun ? Both : null;
            var start = GameState.Start(seed % 2 == 0 ? TwoTimelines : TestGame.OneTimeline);
            var session = new Session(start, computer, items);
            var steps = new List<string>();
            while (session.State.Result == GameResult.InProgress && steps.Count < 40)
            {
                var roll = random.Next(12);
                var step = roll == 0 && session.CanUndo ? "undo" : roll == 1 && session.CanErase ? "erase" : roll == 2 && session.CanAdvise ? "advice"
                    : RandomPlayTests.Pick(session.State, random).ToString();
                Do(session, step);
                steps.Add(step);
            }
            AssertReadsBackAtEveryStep(start, computer, items, steps);
        }

        /// <summary>Lines that players have saved must still read after an update, so this is how one looks.</summary>
        [Test]
        public void ALine_IsTheStones_AndTheHelpThatWasUsed()
        {
            var session = Run(TestGame.OneTimeline, Side.O, Both);
            Play(session, "0 0 0 0");
            Assert.That(session.Write(), Is.EqualTo("0 0 0 0"));
            Play(session, "0 1 1 1, 0 2 1 0 expand, 0 3 2 2");
            Assert.That(session.Write(), Is.EqualTo("0 0 0 0, 0 1 1 1, stays, 0 2 1 0 expand, 0 3 2 2"), "the first turn cannot come back any more");
            session.TakeAdvice();
            Assert.That(session.Write(), Is.EqualTo("0 0 0 0, 0 1 1 1, stays, 0 2 1 0 expand, 0 3 2 2, advised"));
            session.Erase();
            Assert.That(session.Write(), Is.EqualTo("0 0 0 0, 0 1 1 1, stays, erased, advised"));

            var free = new Session(GameState.Start(TestGame.OneTimeline), Side.O);
            Play(free, "0 0 0 0, 0 1 1 1");
            free.Undo();
            Assert.That(free.Write(), Is.EqualTo("practice"));
        }

        [Test]
        public void AnEmptyLine_IsAGameWithoutStones()
        {
            var session = Session.Read("", TwoTimelines, Side.O, Both);
            Assert.That(session.State.History, Is.Empty);
            Assert.That((session.Computer, session.IsRun, session.State.Setup), Is.EqualTo(((Side?)Side.O, true, TwoTimelines)));
            Assert.That(Run(TwoTimelines, Side.O, Both).Write(), Is.Empty);
        }

        [TestCase("nonsense")]
        [TestCase("0 0 0", TestName = "ALineThatIsNotAGame_IsRefused(a stone cut short)")]
        [TestCase("0 0 0 0, 0 1 1 1 wild", TestName = "ALineThatIsNotAGame_IsRefused(a card that does not exist)")]
        [TestCase("0 0 0 0,, 0 1 1 1", TestName = "ALineThatIsNotAGame_IsRefused(nothing between two commas)")]
        [TestCase("0 0 0 0\n0 1 1 1", TestName = "ALineThatIsNotAGame_IsRefused(two lines)")]
        [TestCase("0 0 0 0, 0 0 1 1", TestName = "ALineThatIsNotAGame_IsRefused(a board of the other side)")]
        [TestCase("0 0 0 0, 0 1 0 0", TestName = "ALineThatIsNotAGame_IsRefused(a cell that is taken)")]
        [TestCase("0 0 0 0, 1 0 0 0", TestName = "ALineThatIsNotAGame_IsRefused(a game with two timelines)")]
        public void ALineThatIsNotAGame_IsRefused(string line) =>
            Assert.Throws<FormatException>(() => Session.Read(line, TestGame.OneTimeline, Side.O, Both));
    }
}
