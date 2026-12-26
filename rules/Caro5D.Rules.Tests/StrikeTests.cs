using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class StrikeTests
    {
        const long Plenty = 10_000_000;

        static Verdict Attack(GameState state, int turns, Defence defence = Defence.Ordinary) =>
            new StrikeSearch(Plenty, defence).Attack(state, turns);

        [Test]
        public void OpenThree_WinsInTwoTurnsNotOne()
        {
            var state = TestGame.PlayWith("0,0,0", "0,0,0", TestGame.OpenThree);
            Assert.That(Attack(state, 1), Is.EqualTo(Verdict.No));

            var search = new StrikeSearch(Plenty);
            Assert.That(search.Attack(state, 2), Is.EqualTo(Verdict.Win));
            var next = TestGame.Play(state, search.FirstMove!.ToString());
            Assert.That(new StrikeSearch(Plenty).Hold(next, Side.X, 1), Is.EqualTo(Verdict.Win));
        }

        [Test]
        public void FullDefence_CardsDoNotStopAnOpenThree()
        {
            var state = TestGame.PlayWith("0,0,0", "0,1,1", TestGame.OpenThree);
            Assert.That(Attack(state, 2, Defence.Full), Is.EqualTo(Verdict.Win));
        }

        /// <summary>One can go back as far as one likes, and the lost board waits until the new one has caught up with it.</summary>
        [Test]
        public void FullDefence_AJumpBuysTurns()
        {
            var state = TestGame.PlayWith("0,0,0", "1,0,0", TestGame.OpenThree);
            Assert.That(Attack(state, 2), Is.EqualTo(Verdict.Win), "without jumps");
            Assert.That(Attack(state, 2, Defence.Full), Is.EqualTo(Verdict.No));
            Assert.That(Attack(state, 3, Defence.Full), Is.EqualTo(Verdict.No), "back on board 1 there is one stone of X");
        }

        [Test]
        public void Fork_NeedsAQuietMoveFirst()
        {
            Assert.That(Attack(TestGame.PlayWith("0,0,0", "0,0,0", TestGame.Fork), 3), Is.EqualTo(Verdict.No));
        }

        [Test]
        public void TwoBoardTrick_IsNotAForcedWin()
        {
            var state = TestGame.Play("0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1");
            Assert.That(Attack(state, 3), Is.EqualTo(Verdict.No));

            var small = new StrikeSearch(100);
            Assert.That(small.Attack(state, 3), Is.EqualTo(Verdict.OutOfBudget));
            Assert.That(small.Used, Is.EqualTo(100));
            Assert.That(small.Attack(state, 3), Is.EqualTo(Verdict.OutOfBudget), "the budget is for the object's whole life");
        }

        /// <summary>With no room for another timeline the attacker finds just what it would find without a jump.</summary>
        [Test]
        public void WithoutRoomForATimeline_TheAttackerDoesNotJump()
        {
            int wins = 0, onlyByJumping = 0;
            Parallel.For(0, 100, seed =>
            {
                var state = DensePosition("1,0,0", new Random(seed));
                var poor = TestGame.PlayWith("0,0,0", "0,0,0", string.Join(",", state.History));
                var found = new StrikeSearch(Plenty, mostTimelines: 1).Attack(state, 2);
                if (found != Attack(poor, 2)) Assert.Fail($"found {found} in\n{GameRecord.Write(state)}");
                if (found == Verdict.Win) Interlocked.Increment(ref wins);
                else if (Attack(state, 2) == Verdict.Win) Interlocked.Increment(ref onlyByJumping);
            });
            Assert.That(wins, Is.GreaterThanOrEqualTo(5));
            Assert.That(onlyByJumping, Is.GreaterThanOrEqualTo(3));
        }

        /// <summary>
        /// On boards of 9 by 9, X went back with the card Expand, so timeline +1 is 11 by 11. X holds one more of them, and
        /// can go back to board 4 of timeline 0 while timeline +1 is still to play. Neither stone gets the card on timeline +1.
        /// </summary>
        [Test]
        public void Strike_DoesNotExpandABoardThatCannotGrow()
        {
            var big = new GameSetup(new PlayerSetup(6, 2, 0), new PlayerSetup(6, 1, 0), 1, radius: 4);
            var state = TestGame.Play(GameState.Start(big), "0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1", "0 4 -1 1", "0 5 -1 0", "0 2 3 3 expand", "1 3 4 4");
            Assert.That((state.ExpandCards(Side.X), TestGame.Timeline(state, 1).Latest.CanGrow), Is.EqualTo((1, false)));
            Assert.That(Threats.Past(state, Side.X).Select(p => (p.Timeline.Id, p.Board.Number)), Has.Member((0, 4)));
            Assert.That(Attack(state, 2), Is.EqualTo(Verdict.No));
        }

        [TestCase("0,1,0", 2, "0 0 0 -3, 0 1 -3 3, 0 2 1 -2, 0 3 3 3, 0 4 2 -1, 0 5 -3 -3",
            TestName = "Strike_UsesTheRingAnExpandCardAdds")]
        [TestCase("6,2,0", 2, "0 0 2 -1, 0 1 2 3, 0 2 2 0, 0 3 2 -3, 0 4 2 1, 0 5 3 -1, 0 6 3 3, 0 7 -2 -2, 0 8 -3 -3, 0 9 -2 2, " +
            "0 10 -3 3, 0 11 -1 0, 0 12 -3 0, 0 13 0 -3, 0 6 1 3, 1 7 -2 -3, 1 8 3 2, 1 9 -2 3, 1 10 3 3, 1 11 -3 1",
            TestName = "Strike_ExpandsANewTimelineAndItsNeighbourInOneTurn")]
        [TestCase("1,0,0", 3, "0 0 0 0, 0 1 -1 2, 0 0 1 -2, 1 1 2 -2, 1 2 -1 0, 0 2 1 -2, 1 3 0 0, 0 3 1 0, 0 4 -1 1, 1 4 1 -1, " +
            "0 5 2 0, 1 5 0 2, 1 6 -1 -2, 0 6 2 2, 1 7 1 0, 0 7 -1 -2",
            TestName = "Strike_GoesOnAfterADefenderWithTwoBoardsStopsEveryThreat")]
        [TestCase("2,0,0", 2, "0 0 0 0, 0 1 -2 1, 0 2 0 -1, 0 3 -1 2, 0 2 2 -2, 1 3 1 2, 0 4 1 -1, 1 4 1 -1, 0 3 -2 -2, -1 4 1 0, " +
            "0 5 2 -2, -1 5 -2 0, 1 5 -1 -1, 0 6 -2 2, 1 6 -2 -2, -1 6 0 2, 1 7 1 1, 0 5 0 -2",
            TestName = "Strike_PlaysABoardWhereNoStoneHelps")]
        [TestCase("1,0,1", 2, "0 0 0 0, 0 1 -1 2, 0 2 -2 2, 0 3 2 2, 0 4 0 1, 0 5 -1 0, 0 6 1 2, 0 5 -2 -1, -1 6 1 -1, -1 7 2 1, " +
            "0 7 0 2, 0 6 0 -1, 1 7 0 -2, 1 8 1 0, 0 8 0 -2, -1 8 1 -2, 1 9 2 0, -1 9 -1 -2, 0 9 2 -2, -1 10 -1 -1, 1 10 1 1",
            TestName = "Strike_RotatesWithAStoneThatHelpsOnItsOwnBoard")]
        public void Strike_IsFound(string hand, int turns, string moves)
        {
            Assert.That(Attack(TestGame.PlayWith(hand, hand, moves), turns), Is.EqualTo(Verdict.Win));
        }

        [Test]
        public void TwoTurnStrike_MatchesBruteForce([Values("0,0,0", "1,0,0", "0,1,0", "1,0,1", "0,2,0")] string hand)
        {
            int wins = 0, others = 0;
            // Brute force is slow with a rotate card: it tries every cell with every card.
            Parallel.For(0, hand == "1,0,1" ? 40 : 100, seed =>
            {
                var state = DensePosition(hand, new Random(seed));
                var found = Attack(state, 2);
                var expected = RuleOracle.WinsInTwo(state) ? Verdict.Win : Verdict.No;
                if (found != expected) Assert.Fail($"found {found}, brute force says {expected} in\n{GameRecord.Write(state)}");
                if (found == Verdict.Win) Interlocked.Increment(ref wins);
                else Interlocked.Increment(ref others);
            });
            TestContext.Out.WriteLine($"{hand}: {wins} wins, {others} others");
            Assert.That(wins, Is.GreaterThanOrEqualTo(5));
            Assert.That(others, Is.GreaterThanOrEqualTo(5));
        }

        /// <summary>5 to 16 moves on one timeline, mostly near the centre, where nobody can win at once.</summary>
        static GameState DensePosition(string hand, Random random)
        {
            while (true)
            {
                var state = TestGame.PlayWith(hand, hand, "0 0 0 0");
                var length = random.Next(5, 17);
                while (state.Result == GameResult.InProgress && state.History.Count < length)
                {
                    var reach = random.Next(4) == 0 ? 3 : 2;
                    var move = new Move(0, state.PresentNumber!.Value, new Cell(random.Next(-reach, reach + 1), random.Next(-reach, reach + 1)));
                    state = state.TryApply(move).State;
                }
                if (state.Result == GameResult.InProgress && Threats.WinningMove(state) == null) return state;
            }
        }

        [Test]
        public void Strike_BeatsEveryTriedDefence()
        {
            var strikes = 0;
            Parallel.For(0, 24, seed =>
            {
                var random = new Random(seed);
                var state = GameState.Start(TestGame.OneTimeline);
                while (state.Result == GameResult.InProgress && state.History.Count < 40)
                {
                    if (state.Timelines.Count > 1 && Threats.WinningMove(state) == null
                        && new StrikeSearch(5_000).Attack(state, 2) == Verdict.Win)
                    {
                        Interlocked.Increment(ref strikes);
                        for (var i = 0; i < 10; i++) PlayOut(state, 2, random);
                    }
                    state = state.TryApply(RandomPlayTests.Pick(state, random)).State;
                }
            });
            TestContext.Out.WriteLine($"{strikes} strikes");
            Assert.That(strikes, Is.GreaterThanOrEqualTo(20));
        }

        static void PlayOut(GameState start, int turns, Random random)
        {
            var side = start.ToMove!.Value;
            var state = start;
            while (state.Result == GameResult.InProgress)
            {
                if (state.ToMove == side)
                {
                    var search = new StrikeSearch(Plenty);
                    if (turns < 1 || search.Attack(state, turns) != Verdict.Win)
                        Assert.Fail($"{side} was winning after move {start.History.Count}, but not any more in\n{GameRecord.Write(state)}");
                    state = state.TryApply(search.FirstMove!).State;
                    if (state.ToMove != side) turns--;
                }
                else
                {
                    var id = state.PlayableTimelines[random.Next(state.PlayableTimelines.Count)];
                    var board = TestGame.Timeline(state, id).Latest;
                    var cell = new Cell(random.Next(-board.Radius, board.Radius + 1), random.Next(-board.Radius, board.Radius + 1));
                    state = state.TryApply(new Move(id, board.Number, cell)).State;
                }
            }
            if (state.WinningLine?.Side != side) Assert.Fail($"{side} did not win\n{GameRecord.Write(state)}");
        }
    }
}
