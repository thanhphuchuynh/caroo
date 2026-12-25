using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>
    /// What a game pays a player, turn by turn. A payment is written as its turn, its points and its kind: "4: +10 Threat".
    /// Every game here was looked at with NearWins.Of before a number was written down.
    /// </summary>
    [Parallelizable(ParallelScope.All)]
    public class ScoringTests
    {
        /// <summary>
        /// Two timelines. X has two stones on timeline 0 and the next two of the same row on timeline 1. That makes four rows
        /// that X can finish in its next turn, and a stone of O on (1, 0) of timeline 0 lies on all of them. O moves.
        /// </summary>
        const string FourRows = "0 0 -1 0, 1 0 1 0, 0 1 -3 3, 1 1 -3 3, 0 2 0 0, 1 2 2 0";

        /// <summary>
        /// O does not stop the four rows. It goes back twice, the first time to the cell that would have stopped them, and X
        /// can only play the new board each time, so the rows wait and are still there when its turn ends. Then O plays its
        /// four boards, with a stone on all four rows.
        /// </summary>
        const string OGoesBack = FourRows + ", 0 1 1 0, -1 2 0 -3, 0 1 3 -3, -2 2 0 -3, 0 3 1 0, 1 3 3 -3, -1 3 2 2, -2 3 2 2";

        /// <summary>
        /// Two timelines. O has two rows over both boards. In its third turn X puts a stone on both of them, and then goes
        /// back to board 2 of timeline 1 with the card Expand, which makes a row over timeline 1 and the new one.
        /// </summary>
        const string BlockThenGoBack = "0 0 3 0, 1 0 -1 -2, 0 1 -1 3, 1 1 1 3, 0 2 -3 1, 1 2 0 -2, 0 3 -3 -3, 1 3 2 3, 0 4 0 3, 1 2 1 -2 expand";

        /// <summary>X goes back in its third turn, and wins with a row over two boards in its fourth.</summary>
        const string TrickWon = TestGame.Trick + "1 3 3 3, 0 4 2 0, 1 4 -1 0";

        /// <summary>X makes four in a row with both ends free in its fourth turn, and wins in its fifth.</summary>
        const string OpenFourWon = TestGame.OpenThree + ", 0 6 2 0, 0 7 -2 0, 0 8 3 0";

        /// <summary>
        /// After the four rows O makes a row of its own and stops nothing, so X can win with one stone when its third turn
        /// begins. It does not: it puts a stone on the row of O and makes a fifth row. A turn later it wins.
        /// </summary>
        const string PassedUp = FourRows + ", 0 3 -2 3, 1 3 0 3, 0 4 -1 3, 1 4 1 1, 0 5 3 -3, 1 5 3 -3, 0 6 -2 0";

        /// <summary>The same game, but in its third turn X stops the row of O with the card Expand, and takes the win.</summary>
        const string TookIt = FourRows + ", 0 3 -2 3, 1 3 0 3, 1 4 1 3 expand, 0 4 -2 0";

        /// <summary>
        /// Two timelines. X makes two rows in its second turn, and O does not stop them. X passes up the win in turn 3, and
        /// then O stops both. In turn 4 and in turn 5 X makes two new rows. O stops the first two and not the last two, and X
        /// wins in turn 6, three turns after the one that passed up the win. X plays no card.
        /// </summary>
        const string StoppedThenWon =
            "0 0 -1 -3, 1 0 1 -3, 0 1 -3 -2, 1 1 -2 -2, 0 2 -1 1, 1 2 2 -3, 0 3 2 -2, 1 3 3 -2, " +
            "0 4 -2 3, 1 4 1 1, 0 5 0 -3, 1 5 -2 2, 0 6 -1 3, 1 6 2 1, 1 7 0 1, 0 7 -2 0, " +
            "0 8 3 0, 1 8 1 3, 0 9 2 2, 1 9 3 2, 0 10 0 3, 1 10 2 3";

        /// <summary>
        /// Two timelines. X made four in a row with both ends free on timeline 0 in its fourth turn, O closed one end, and X
        /// moves: a stone on (-3, 0) wins.
        /// </summary>
        const string OneStoneFromWinning =
            "0 0 -2 0, 1 0 1 -2, 0 1 -3 -3, 1 1 -3 -3, 0 2 -1 0, 1 2 1 2, 0 3 3 -3, 1 3 3 -3, " +
            "0 4 0 0, 1 4 -2 1, 0 5 -3 3, 1 5 -3 3, 0 6 1 0, 1 6 -2 -1, 0 7 2 0, 1 7 3 3";

        /// <summary>
        /// From there X does not win. O closes the other end, but going back to board 8 would still finish the row. X keeps
        /// that in hand for two turns, makes two new rows in each of them, which O stops, and then goes back and wins.
        /// </summary>
        const string KeptInHand = "0 8 -1 -2, 1 8 3 1, 0 9 -3 0, 1 9 0 0, 0 10 -1 2, 1 10 2 -2, 0 11 0 -2, 1 11 -3 0, 0 12 3 3, 1 12 2 2, 0 13 0 2, 1 13 3 0, 0 8 -3 0";

        /// <summary>
        /// Two timelines, eight turns. In every second turn X gets its third stone on a line of cells where O has none: one on
        /// timeline 0 and two on timeline 1. That makes two rows that X can finish next turn, and O puts one stone on both.
        /// Nobody ever has a win at hand.
        /// </summary>
        const string EightRows =
            "0 0 -1 -3, 1 0 1 -3, 0 1 -3 -2, 1 1 -2 -2, 0 2 -1 -1, 1 2 2 -3, 0 3 0 -3, 1 3 3 -2, " +
            "0 4 -1 1, 1 4 1 -1, 0 5 2 -2, 1 5 -2 2, 0 6 -1 3, 1 6 2 -1, 1 7 0 -1, 0 7 -2 0, " +
            "0 8 3 -2, 1 8 1 1, 0 9 -3 2, 1 9 3 2, 0 10 3 0, 1 10 2 1, 0 11 0 1, 1 11 2 0, " +
            "0 12 3 2, 1 12 1 3, 0 13 2 2, 1 13 -2 0, 0 14 0 -2, 1 14 2 3, 1 15 0 3, 0 15 -3 0";

        /// <summary>The same game, but the first stone of O already lies on one of the first two rows: one row, and then two, two and two.</summary>
        static readonly string SevenRows = EightRows.Replace("0 1 -3 -2", "0 1 -2 -3");

        static readonly Item[] AllThatChangePoints = { Item.Highlighter, Item.TimeCard, Item.RedPen, Item.Stopwatch, Item.CleanSheet };

        static GameState OneTimeline(string moves, int count = int.MaxValue) => TestGame.Play(moves.Split(',').Take(count).ToArray());

        static GameState TwoTimelines(string moves, int count = int.MaxValue) =>
            TestGame.Play(GameState.Start(TestGame.TwoTimelines), moves.Split(',').Take(count).ToArray());

        /// <summary>The game after no move, after one move, and so on.</summary>
        static List<GameState> Positions(GameState start, string moves)
        {
            var all = new List<GameState> { start };
            foreach (var move in moves.Split(',')) all.Add(TestGame.Play(all[all.Count - 1], move));
            return all;
        }

        /// <summary>
        /// One timeline. X wins in this turn with five in a row on one board, and nothing else happens: the turn before, its row
        /// needs the stone in the middle, and O plays elsewhere.
        /// </summary>
        /// <param name="card">Goes with the stone that wins, for example " expand".</param>
        static GameState WonInTurn(int turn, string card = "")
        {
            var x = new[] { "-3 -3", "-1 -3", "1 -3", "3 -3", "-3 3", "-1 3", "1 3" }.Take(turn - 5)
                .Concat(new[] { "-2 0", "-1 0", "1 0", "2 0", "0 0" + card }).ToList();
            var o = new[] { "-3 -2", "-1 -2", "1 -2", "3 -2", "-3 2", "-1 2", "1 2", "3 2", "-3 0", "3 0", "0 3" };
            return TestGame.Play(Enumerable.Range(0, 2 * turn - 1).Select(i => $"0 {i} {(i % 2 == 0 ? x[i / 2] : o[i / 2])}").ToArray());
        }

        static string[] Lines(IEnumerable<Payment> payments) => payments.Select(p => $"{p.Turn}: +{p.Points} {p.Kind}").ToArray();

        static string[] Paid(GameState game, Side player, params Item[] items) => Lines(Scoring.Of(game, player, items));

        // Block

        [Test]
        public void AStoneOnARowOfTheOpponent_IsABlock()
        {
            Assert.That(Paid(OneTimeline(TestGame.FourToBlock + ", 0 7 3 0"), Side.O), Is.EqualTo(new[] { "4: +5 Block" }));
            Assert.That(Paid(OneTimeline(TestGame.FourToBlock + ", 0 7 3 3"), Side.O), Is.Empty, "the stone is not on the row");
        }

        [Test]
        public void MoreThanThreeRowsStoppedInOneTurn_AreThreeBlocks()
        {
            Assert.That(NearWins.Of(TwoTimelines(FourRows), Side.X), Has.Count.EqualTo(4));
            Assert.That(Paid(TwoTimelines(FourRows + ", 0 3 1 0, 1 3 3 3"), Side.O), Is.EqualTo(new[] { "2: +5 Block", "2: +5 Block", "2: +5 Block" }));
        }

        /// <summary>
        /// X missed its win, so the row is near twice: on board 9, and on board 8, where X can go back. A stone can only come
        /// to the first one.
        /// </summary>
        [Test]
        public void ARowOnAnOldBoard_IsNotStoppedByAStone()
        {
            Assert.That(NearWins.Of(OneTimeline(TestGame.Missed, 9), Side.X).Select(n => n.Missing.Single().ToString()),
                Is.EqualTo(new[] { "0:8(3, 0)", "0:9(3, 0)" }));
            Assert.That(Paid(OneTimeline(TestGame.Missed), Side.O), Is.EqualTo(new[] { "4: +5 Block", "5: +5 Block" }));
        }

        // Threat

        [Test]
        public void ARowThatCanBeFinishedNextTurn_IsAThreat()
        {
            Assert.That(Paid(OneTimeline(TestGame.FourToBlock), Side.X), Is.EqualTo(new[] { "4: +10 Threat" }));
            Assert.That(Paid(OneTimeline(TestGame.OpenThree), Side.X), Is.Empty, "three in a row cannot be finished next turn");
        }

        [Test]
        public void MoreThanTwoRowsMadeInOneTurn_AreTwoThreats_AndTheOthersArePaidLater()
        {
            Assert.That(Paid(TwoTimelines(FourRows), Side.X), Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat" }));
            Assert.That(Paid(TwoTimelines(OGoesBack, 8), Side.X),
                Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat", "3: +10 Threat", "3: +10 Threat" }), "they waited, and are still there");
        }

        [Test]
        public void ARow_IsPaidAsAThreatOnlyOnce()
        {
            var game = TwoTimelines(OGoesBack, 10);
            Assert.That(NearWins.Of(game, Side.X), Has.Count.EqualTo(4), "all four are still there after the fourth turn of X");
            Assert.That(Paid(game, Side.X), Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat", "3: +10 Threat", "3: +10 Threat" }));
        }

        // Double threat

        [Test]
        public void RowsThatOrdinaryStonesCannotAllStop_AreADoubleThreat()
        {
            Assert.That(Paid(OneTimeline(OpenFourWon, 7), Side.X), Is.EqualTo(new[] { "4: +10 Threat", "4: +10 Threat", "4: +50 DoubleThreat" }));
            Assert.That(Paid(OneTimeline(TestGame.FourToBlock), Side.X), Has.None.EndsWith("DoubleThreat"), "one row, which one stone stops");
            Assert.That(Paid(TwoTimelines(FourRows), Side.X), Has.None.EndsWith("DoubleThreat"), "four rows, but one stone lies on all of them");
        }

        // Back in time, and cards

        /// <summary>
        /// X goes back as often as its energy allows, to no end. A player who does that makes a game twice as long, so it
        /// pays three times and no more.
        /// </summary>
        [Test]
        public void GoingBackInTime_IsPaidThreeTimesInAGame()
        {
            var state = GameState.Start(new GameSetup(new PlayerSetup(6, 0, 0, flatJumps: true), new PlayerSetup(0, 0, 0)));
            foreach (var move in new[] { "0 0 -3 -3", "0 1 3 3", "0 2 3 -3", "0 3 -3 3" }) state = TestGame.Play(state, move);
            for (var jump = 0; jump < 5; jump++)
            {
                state = TestGame.Play(state, $"0 0 {jump - 2} 0");
                while (state.ToMove == Side.O) state = TestGame.Play(state, state.LegalMoves().First(m => m.Card == Card.None).ToString());
            }
            Assert.That(state.Energy(Side.X), Is.EqualTo(1), "five times back");
            Assert.That(Scoring.Of(state, Side.X).Count(p => p.Kind == PointKind.BackInTime), Is.EqualTo(3));
        }

        [Test]
        public void AMoveThatGoesBackInTime_IsPaid()
        {
            Assert.That(Paid(OneTimeline(TestGame.Trick + "1 3 3 3"), Side.X), Is.EqualTo(new[] { "3: +30 BackInTime", "3: +10 Threat", "3: +10 Threat" }));
            Assert.That(Paid(OneTimeline("0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 4 -2 0"), Side.X), Is.Empty, "the same stone on the latest board");
        }

        [TestCase(" expand", "1: +20 Card")]
        [TestCase(" rot90", "1: +20 Card")]
        [TestCase("", null)]
        public void AMoveWithACard_IsPaid(string card, string? paid) =>
            Assert.That(Paid(OneTimeline("0 0 1 0" + card), Side.X), Is.EqualTo(paid == null ? new string[0] : new[] { paid }));

        /// <summary>The row is found before the board would turn, so the card stays in the hand. The card Expand is spent.</summary>
        [Test]
        public void ARotationOnTheStoneThatWins_IsNotACard()
        {
            Assert.That(Paid(WonInTurn(5, " rot90"), Side.X), Is.EqualTo(new[] { "4: +10 Threat", "5: +100 Win", "5: +70 FastWin" }));
            Assert.That(Paid(WonInTurn(5, " expand"), Side.X), Is.EqualTo(new[] { "4: +10 Threat", "5: +20 Card", "5: +100 Win", "5: +70 FastWin" }));
        }

        // Winning

        [Test]
        public void AWinOnOneBoard_AndAWinAcrossTwo()
        {
            Assert.That(Paid(OneTimeline(OpenFourWon), Side.X),
                Is.EqualTo(new[] { "4: +10 Threat", "4: +10 Threat", "4: +50 DoubleThreat", "5: +100 Win", "5: +70 FastWin" }));
            Assert.That(Paid(OneTimeline(TrickWon), Side.X),
                Is.EqualTo(new[] { "3: +30 BackInTime", "3: +10 Threat", "3: +10 Threat", "4: +250 WinAcross", "4: +80 FastWin" }));
            Assert.That(Paid(OneTimeline(OpenFourWon, 8), Side.X), Has.None.Contains("Win"), "not won yet");
        }

        [TestCase(5, "5: +70 FastWin")]
        [TestCase(9, "9: +30 FastWin")]
        [TestCase(11, "11: +10 FastWin")]
        public void AWinBeforeTheTwelfthTurn_IsFast(int turn, string fast) =>
            Assert.That(Paid(WonInTurn(turn), Side.X), Is.EqualTo(new[] { $"{turn - 1}: +10 Threat", $"{turn}: +100 Win", fast }));

        [Test]
        public void AWinInTheTwelfthTurn_IsNotFast() =>
            Assert.That(Paid(WonInTurn(12), Side.X, Item.Stopwatch), Is.EqualTo(new[] { "11: +10 Threat", "12: +100 Win" }));

        [Test]
        public void ALostGame_PaysNothing_AlsoWhenItPaidBefore()
        {
            Assert.That(Paid(OneTimeline(TestGame.Missed), Side.O), Has.Length.EqualTo(2));

            var lost = OneTimeline(TestGame.Missed + ", 0 8 3 0");
            Assert.That(lost.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(Scoring.Of(lost, Side.O), Is.Empty);
        }

        /// <summary>
        /// The board that fills up without a row, but X turns it by half with its first stone. That brings the stone to (2, 3),
        /// and X plays the cell that it left when it would have played (2, 3).
        /// </summary>
        [Test]
        public void ADrawnGame_PaysNobody()
        {
            var moves = WinTests.FullBoardMoves();
            moves[0] += " rot180";
            var later = Array.FindIndex(moves, m => m.EndsWith(" 2 3"));
            moves[later] = moves[later].Replace(" 2 3", " -2 -3");

            Assert.That(Paid(TestGame.Play(moves.Take(48).ToArray()), Side.X), Is.EqualTo(new[] { "1: +20 Card" }), "one stone before the end");
            var draw = TestGame.Play(moves);
            Assert.That(draw.Result, Is.EqualTo(GameResult.Draw));
            Assert.That(Scoring.Of(draw, Side.X), Is.Empty);
            Assert.That(Scoring.Of(draw, Side.O), Is.Empty);
        }

        // Turns

        [Test]
        public void ATurnThatStillGoesOn_PaysNothingYet()
        {
            Assert.That(Paid(TwoTimelines(FourRows + ", 0 3 1 0"), Side.O), Is.Empty, "the stone lies on the four rows, but O has another board to play");
            Assert.That(Paid(TwoTimelines(BlockThenGoBack, 9), Side.X), Is.Empty);
            Assert.That(Paid(OneTimeline(TrickWon, 7), Side.X), Is.EqualTo(Paid(OneTimeline(TrickWon, 6), Side.X)), "the first of the two stones that win");
        }

        /// <summary>A turn is every stone a side plays before the other side plays: both boards of the present, or one move back in time.</summary>
        [Test]
        public void Turns_AreCountedForThePlayerAlone()
        {
            Assert.That(Paid(TwoTimelines(OGoesBack), Side.O),
                Is.EqualTo(new[] { "2: +30 BackInTime", "3: +30 BackInTime", "4: +5 Block", "4: +5 Block", "4: +5 Block" }),
                "the stone that went back is on another timeline, so it stops nothing");
        }

        [Test]
        public void InOneTurn_PaymentsComeInTheOrderOfTheTable()
        {
            Assert.That(Paid(TwoTimelines(BlockThenGoBack), Side.X),
                Is.EqualTo(new[] { "3: +5 Block", "3: +5 Block", "3: +30 BackInTime", "3: +20 Card", "3: +10 Threat" }));
            Assert.That(Paid(OneTimeline(TrickWon), Side.X, AllThatChangePoints),
                Is.EqualTo(new[] { "3: +70 BackInTime", "3: +20 Threat", "3: +20 Threat", "4: +500 WinAcross", "4: +240 FastWin", "4: +60 CleanSheet" }));
        }

        // Items

        [TestCase(Item.Highlighter, "3: +30 BackInTime, 3: +20 Threat, 3: +20 Threat, 4: +500 WinAcross, 4: +80 FastWin")]
        [TestCase(Item.TimeCard, "3: +70 BackInTime, 3: +10 Threat, 3: +10 Threat, 4: +250 WinAcross, 4: +80 FastWin")]
        [TestCase(Item.Stopwatch, "3: +30 BackInTime, 3: +10 Threat, 3: +10 Threat, 4: +250 WinAcross, 4: +240 FastWin")]
        [TestCase(Item.CleanSheet, "3: +30 BackInTime, 3: +10 Threat, 3: +10 Threat, 4: +250 WinAcross, 4: +80 FastWin, 4: +60 CleanSheet")]
        public void AnItem_ChangesWhatAWinAcrossTwoBoardsPays(Item item, string paid) =>
            Assert.That(string.Join(", ", Paid(OneTimeline(TrickWon), Side.X, item)), Is.EqualTo(paid));

        [Test]
        public void TheHighlighter_ChangesNothingOnOneBoard() =>
            Assert.That(Paid(OneTimeline(OpenFourWon), Side.X, Item.Highlighter), Is.EqualTo(Paid(OneTimeline(OpenFourWon), Side.X)));

        [Test]
        public void TheRedPen_RaisesADoubleThreat() =>
            Assert.That(Paid(OneTimeline(OpenFourWon), Side.X, Item.RedPen),
                Is.EqualTo(new[] { "4: +10 Threat", "4: +10 Threat", "4: +100 DoubleThreat", "5: +100 Win", "5: +70 FastWin" }));

        [Test]
        public void TheCleanSheet_PaysForAWinWithoutACardOfThePlayer()
        {
            string[] With(GameState game) => Paid(game, Side.X, Item.CleanSheet);

            Assert.That(With(WonInTurn(5)), Is.EqualTo(new[] { "4: +10 Threat", "5: +100 Win", "5: +70 FastWin", "5: +60 CleanSheet" }));
            Assert.That(With(WonInTurn(5, " rot90")), Has.Member("5: +60 CleanSheet"), "the rotation was not used up");
            Assert.That(With(OneTimeline(OpenFourWon.Replace("0 1 -3 -3", "0 1 -3 -3 expand"))), Has.Member("5: +60 CleanSheet"), "the card was O's");

            Assert.That(With(WonInTurn(5, " expand")), Has.None.EndsWith("CleanSheet"));
            Assert.That(With(TestGame.Play("0 0 -2 0 expand", "0 1 -3 3", "0 2 -1 0", "0 3 -1 3", "0 4 0 0", "0 5 1 3", "0 6 1 0", "0 7 3 3", "0 8 2 0")),
                Is.EqualTo(new[] { "1: +20 Card", "4: +10 Threat", "4: +10 Threat", "4: +50 DoubleThreat", "5: +100 Win", "5: +70 FastWin" }), "a card in the first turn");
            Assert.That(With(OneTimeline(OpenFourWon, 8)), Has.None.EndsWith("CleanSheet"), "not won yet");
            Assert.That(Paid(WonInTurn(5), Side.X), Has.None.EndsWith("CleanSheet"), "without the item");
        }

        [Test]
        public void TheOtherItems_ChangeNothing()
        {
            foreach (var game in new[] { OneTimeline(TrickWon), OneTimeline(OpenFourWon) })
                foreach (var item in Enum.GetValues(typeof(Item)).Cast<Item>().Except(AllThatChangePoints))
                    Assert.That(Paid(game, Side.X, item), Is.EqualTo(Paid(game, Side.X)), item.ToString());
        }

        [Test]
        public void TheTotal_IsTheSumOfThePayments()
        {
            Assert.That(Scoring.Total(Scoring.Of(OneTimeline(TrickWon), Side.X)), Is.EqualTo(30 + 10 + 10 + 250 + 80));
            Assert.That(Scoring.Total(new Payment[0]), Is.Zero);
        }

        // Nobody earns by not finishing

        [Test]
        public void ATurnThatPassesUpAWin_PaysNothing()
        {
            var start = TwoTimelines(PassedUp, 8);
            Assert.That(Threats.WinningMove(start), Is.Not.Null, "X can win with an ordinary stone");
            Assert.That(NearWins.Of(start, Side.O), Has.Count.EqualTo(1));

            var end = TwoTimelines(PassedUp, 10);
            Assert.That((NearWins.Of(end, Side.O).Count, NearWins.Of(end, Side.X).Count), Is.EqualTo((0, 5)), "X stopped the row of O, and made a fifth row");
            Assert.That(Paid(end, Side.X), Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat" }));

            Assert.That(Paid(TwoTimelines(PassedUp), Side.X),
                Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat", "4: +250 WinAcross", "4: +80 FastWin" }), "the win a turn later is still paid");
        }

        [Test]
        public void ATurnThatTakesTheWinAtHand_IsPaidInFull()
        {
            Assert.That(Threats.WinningMove(TwoTimelines(TookIt, 8)), Is.Not.Null);
            Assert.That(Paid(TwoTimelines(TookIt), Side.X),
                Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat", "3: +5 Block", "3: +20 Card", "3: +250 WinAcross", "3: +90 FastWin" }));
        }

        [Test]
        public void AfterAWinWasPassedUp_TheGamePaysNothingButTheWin()
        {
            Assert.That(Threats.WinningMove(TwoTimelines(StoppedThenWon, 8)), Is.Not.Null, "the third turn begins with a win at hand");
            Assert.That(NearWins.Of(TwoTimelines(StoppedThenWon, 12), Side.X), Is.Empty, "O has stopped the rows that X did not finish");
            Assert.That((NearWins.Of(TwoTimelines(StoppedThenWon, 14), Side.X).Count, NearWins.Of(TwoTimelines(StoppedThenWon, 18), Side.X).Count),
                Is.EqualTo((2, 2)), "two new rows in turn 4, and two more in turn 5");

            Assert.That(Paid(TwoTimelines(StoppedThenWon, 18), Side.X), Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat" }));
            Assert.That(Paid(TwoTimelines(StoppedThenWon), Side.X),
                Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat", "6: +250 WinAcross", "6: +60 FastWin" }));
            Assert.That(Paid(TwoTimelines(StoppedThenWon), Side.X, Item.CleanSheet),
                Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat", "6: +250 WinAcross", "6: +60 FastWin", "6: +60 CleanSheet" }));
        }

        /// <summary>
        /// X did not finish its four in turn 5, and O closed it. Going back to board 8 would still win, in turn 6 and in turn 7.
        /// X does not go: it plays a card, and a turn later it puts a stone on a row of O.
        /// </summary>
        [Test]
        public void AWinByGoingBackThatIsPassedUp_PaysNothing_AndNeitherDoesTheTurnAfter()
        {
            const string moves = TestGame.Missed + ", 0 10 -3 3 expand, 0 11 -3 0, 0 12 -3 1";
            foreach (var start in new[] { OneTimeline(moves, 10), OneTimeline(moves, 12) })
                Assert.That((Threats.WinningMove(start, allowJumps: false), Threats.WinningMove(start)?.ToString()), Is.EqualTo(((Move?)null, "0 8 3 0")));
            Assert.That((NearWins.Of(OneTimeline(moves, 12), Side.O).Count, NearWins.Of(OneTimeline(moves), Side.O).Count), Is.EqualTo((2, 1)), "the stone stops a row");

            Assert.That(Paid(OneTimeline(moves), Side.X), Is.EqualTo(new[] { "4: +10 Threat", "4: +10 Threat", "4: +50 DoubleThreat" }));
        }

        /// <summary>
        /// What X is paid in all when it wins at once from the position, and when it passes up the win and wins later. Not
        /// finishing must never be worth more.
        /// </summary>
        static (int AtOnce, int Later) Totals(GameState position, string atOnce, string later, params Item[] items)
        {
            int Total(string moves)
            {
                var game = TestGame.Play(position, moves.Split(','));
                Assert.That(game.WinningLine?.Side, Is.EqualTo(Side.X), moves);
                return Scoring.Total(Scoring.Of(game, Side.X, items));
            }

            Assert.That(Threats.WinningMove(position), Is.Not.Null, "X can win in this turn");
            var totals = (AtOnce: Total(atOnce), Later: Total(later));
            Assert.That(totals.Later, Is.LessThanOrEqualTo(totals.AtOnce), "not finishing is worth more");
            return totals;
        }

        /// <summary>The row that X did not finish can still be finished by going back, and every turn that ends with another row would be a double threat.</summary>
        [Test]
        public void KeepingAWinByGoingBackInHand_IsNotWorthMoreThanWinningAtOnce()
        {
            var position = TwoTimelines(OneStoneFromWinning);
            Assert.That(Totals(position, "0 8 -3 0", KeptInHand), Is.EqualTo((240, 210)));
            Assert.That(Totals(position, "0 8 -3 0", KeptInHand, Item.RedPen), Is.EqualTo((290, 260)));
            Assert.That(Paid(TestGame.Play(position, KeptInHand.Split(',')), Side.X),
                Is.EqualTo(new[] { "4: +10 Threat", "4: +10 Threat", "4: +50 DoubleThreat", "8: +100 Win", "8: +40 FastWin" }));
        }

        /// <summary>
        /// X goes two turns back instead of winning. When the new timeline has nearly caught up, its rows are within reach again
        /// on boards that O cannot play first, which the search calls a double threat.
        /// </summary>
        [Test]
        public void PassingUpAWinByGoingFarBack_IsNotWorthMoreThanWinningAtOnce()
        {
            var position = TwoTimelines(PassedUp, 8);
            const string later = "0 0 3 3, 2 1 -3 -3, 2 2 3 -3, 2 3 -2 -2, 0 4 -2 0";
            Assert.That(Totals(position, "0 4 -2 0", later), Is.EqualTo((360, 340)));
            Assert.That(Totals(position, "0 4 -2 0", later, Item.RedPen, Item.TimeCard), Is.EqualTo((360, 340)));
            Assert.That(Paid(TestGame.Play(position, later.Split(',')), Side.X),
                Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat", "5: +250 WinAcross", "5: +70 FastWin" }));
        }

        /// <summary>X leaves its four in a row as it is, O closes it, and X goes back to board 8 to finish it there.</summary>
        [Test]
        public void GoingBackForAWinThatWasPassedUp_IsNotWorthMoreThanWinningAtOnce()
        {
            var position = OneTimeline(TestGame.Missed, 8);
            const string later = "0 8 0 3, 0 9 3 0, 0 8 3 0";
            Assert.That(Totals(position, "0 8 3 0", later), Is.EqualTo((240, 230)));
            Assert.That(Totals(position, "0 8 3 0", later, Item.TimeCard), Is.EqualTo((240, 230)));
            Assert.That(Paid(TestGame.Play(position, later.Split(',')), Side.X),
                Is.EqualTo(new[] { "4: +10 Threat", "4: +10 Threat", "4: +50 DoubleThreat", "6: +100 Win", "6: +60 FastWin" }));
        }

        [Test]
        public void AfterTheTurnThatPassedUpAWinIsTakenBack_TheGamePaysAsUsualAgain()
        {
            var game = Positions(TwoTimelines(OneStoneFromWinning), KeptInHand);
            var before = new[] { "4: +10 Threat", "4: +10 Threat", "4: +50 DoubleThreat" };
            var scorer = new Scorer(Side.X);

            Assert.That(Lines(scorer.Look(game[13])), Is.EqualTo(before.Concat(new[] { "8: +100 Win", "8: +40 FastWin" })), "the whole game");
            Assert.That(Lines(scorer.Look(game[6])), Is.EqualTo(before), "back in the turns that pay nothing");
            Assert.That(Lines(scorer.Look(game[0])), Is.EqualTo(before), "back to before the turn that passed up the win");
            Assert.That(Lines(scorer.Look(TestGame.Play(game[0], "0 8 -3 0 expand"))),
                Is.EqualTo(before.Concat(new[] { "5: +20 Card", "5: +100 Win", "5: +70 FastWin" })), "this time X takes the win, and its card is paid");
            Assert.That(Scoring.Total(scorer.Look(game[13])), Is.EqualTo(210), "and the other line again");
        }

        [Test]
        public void OnlySixThreats_ArePaidInAGame()
        {
            Assert.That((Scoring.MostThreats, Scoring.MostBlocks), Is.EqualTo((6, 6)));
            Assert.That(NearWins.Of(TwoTimelines(EightRows, 30), Side.X), Has.Count.EqualTo(2), "the seventh and the eighth row");
            Assert.That(Paid(TwoTimelines(EightRows), Side.X),
                Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat", "4: +10 Threat", "4: +10 Threat", "6: +10 Threat", "6: +10 Threat" }));
            Assert.That(Paid(TwoTimelines(SevenRows), Side.X),
                Is.EqualTo(new[] { "2: +10 Threat", "4: +10 Threat", "4: +10 Threat", "6: +10 Threat", "6: +10 Threat", "8: +10 Threat" }), "the sixth is one of two in a turn");
        }

        [Test]
        public void OnlySixBlocks_ArePaidInAGame()
        {
            Assert.That(Paid(TwoTimelines(EightRows), Side.O),
                Is.EqualTo(new[] { "2: +5 Block", "2: +5 Block", "4: +5 Block", "4: +5 Block", "6: +5 Block", "6: +5 Block" }));
            Assert.That(Paid(TwoTimelines(SevenRows), Side.O),
                Is.EqualTo(new[] { "2: +5 Block", "4: +5 Block", "4: +5 Block", "6: +5 Block", "6: +5 Block", "8: +5 Block" }), "the sixth is one of two in a turn");
        }

        [Test]
        public void AfterStonesAreTakenBack_TheScoreIsWhatTheGameOnTheTableIsWorth([Values] Side player)
        {
            var passed = Positions(GameState.Start(TestGame.TwoTimelines), PassedUp);
            var eight = Positions(GameState.Start(TestGame.TwoTimelines), EightRows);
            var scorer = new Scorer(player);
            string[] Look(GameState game)
            {
                var paid = Lines(scorer.Look(game));
                Assert.That(paid, Is.EqualTo(Paid(game, player)), string.Join(", ", game.History));
                return paid;
            }

            Look(passed[13]);
            var afterPassingUp = Look(passed[10]);
            var beforePassingUp = Look(passed[8]);
            var tookIt = Look(TwoTimelines(TookIt));
            var all = Look(eight[32]);
            var half = Look(eight[16]);
            Assert.That(Look(eight[32]), Is.EqualTo(all), "played again");

            if (player == Side.O) Assert.That((all.Length, half.Length), Is.EqualTo((6, 4)), "six blocks, and four after eight turns were taken back");
            if (player != Side.X) return;
            Assert.That((all.Length, half.Length), Is.EqualTo((6, 4)), "six threats, and four after eight turns were taken back");
            Assert.That(afterPassingUp, Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat" }));
            Assert.That(beforePassingUp, Is.EqualTo(new[] { "2: +10 Threat", "2: +10 Threat" }));
            Assert.That(tookIt, Has.Length.EqualTo(6), "this time X takes the win, and the turn is paid");
        }

        // The scorer

        [Test]
        public void AScorer_SaysWhatAFreshOneSays_WhateverItSawBefore([Values] Side player)
        {
            var missed = Positions(GameState.Start(TestGame.OneTimeline), TestGame.Missed + ", 0 8 3 0");
            var blocked = Positions(GameState.Start(TestGame.OneTimeline), TestGame.FourToBlock + ", 0 7 3 0");
            var trick = Positions(GameState.Start(TestGame.OneTimeline), TrickWon);
            var back = Positions(GameState.Start(TestGame.TwoTimelines), OGoesBack);
            var shown = new[]
            {
                missed[7], missed[10], missed[11],  // the game grew, and ended
                missed[10], missed[6],              // stones were taken back
                missed[9],                          // and others played
                blocked[8],                         // another game that begins with the same stone
                trick[8], trick[5],                 // another game from its first stone on
                back[14], back[8], back[10],        // another kind of game
                missed[11],
            };

            var scorer = new Scorer(player);
            foreach (var game in shown)
                Assert.That(Lines(scorer.Look(game)), Is.EqualTo(Paid(game, player)), string.Join(", ", game.History));
        }

        [Test]
        public void AScorer_SeesAnotherGameBehindTheSameCells()
        {
            var scorer = new Scorer(Side.X);
            scorer.Look(WonInTurn(5));
            Assert.That(Lines(scorer.Look(WonInTurn(5, " expand"))), Is.EqualTo(Paid(WonInTurn(5, " expand"), Side.X)), "the last stone came with a card");

            Assert.That(Lines(scorer.Look(OneTimeline("0 0 1 0 expand"))), Is.EqualTo(new[] { "1: +20 Card" }));
            Assert.That(scorer.Look(TwoTimelines("0 0 1 0 expand")), Is.Empty, "the same move, but with two timelines the turn still goes on");
        }

        [Test]
        public void AScorer_WorksOutATurnOnlyOnce()
        {
            var game = Positions(GameState.Start(TestGame.OneTimeline), TestGame.Missed);
            var scorer = new Scorer(Side.X);
            foreach (var position in game) scorer.Look(position);
            Assert.That(scorer.Worked, Is.EqualTo(5), "ten moves are five turns of X");

            scorer.Look(game[10]);
            scorer.Look(game[4]);
            Assert.That(scorer.Worked, Is.EqualTo(5), "looking again, or at the game after stones were taken back, is no work");

            scorer.Look(game[6]);
            Assert.That(scorer.Worked, Is.EqualTo(6), "the third turn was played again");
        }

        [Test]
        public void WholeGamesOfTheComputer_PayTheWinnerAndNotTheLoser([Range(1, 4)] int seed)
        {
            var (x, o) = (new Bot(2 * seed + 1), new Bot(2 * seed + 2));
            var positions = new List<GameState> { GameState.Start(TestGame.TwoTimelines) };
            while (positions[positions.Count - 1].Result == GameResult.InProgress)
            {
                var state = positions[positions.Count - 1];
                positions.Add(state.TryApply((state.ToMove == Side.X ? x : o).Choose(state)).State);
            }
            var game = positions[positions.Count - 1];

            foreach (var side in new[] { Side.X, Side.O })
            {
                var total = Scoring.Total(Scoring.Of(game, side));
                if (game.WinningLine?.Side == side) Assert.That(total, Is.GreaterThanOrEqualTo(100), GameRecord.Write(game));
                else Assert.That(total, Is.Zero, GameRecord.Write(game));

                // A scorer that saw the game grow, with stones taken back on the way, says what a fresh one says.
                var scorer = new Scorer(side);
                for (var i = 0; i < positions.Count; i++)
                {
                    scorer.Look(positions[i]);
                    if (i % 7 == 6) Assert.That(Lines(scorer.Look(positions[i - 4])), Is.EqualTo(Paid(positions[i - 4], side)), $"{side} after {i - 4} moves\n{GameRecord.Write(game)}");
                }
                Assert.That(Lines(scorer.Look(game)), Is.EqualTo(Paid(game, side)), GameRecord.Write(game));
            }
        }
    }
}
