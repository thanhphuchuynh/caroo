using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Caro5D.Lab;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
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

        [Test]
        public void FullDefence_AJumpBuysOneTurn()
        {
            var state = TestGame.PlayWith("0,0,0", "1,0,0", TestGame.OpenThree);
            Assert.That(Attack(state, 2), Is.EqualTo(Verdict.Win), "without jumps");
            Assert.That(Attack(state, 2, Defence.Full), Is.EqualTo(Verdict.No));
            Assert.That(Attack(state, 3, Defence.Full), Is.EqualTo(Verdict.Win));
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

        [Test]
        public void TwoTurnStrike_MatchesBruteForce([Values("0,0,0", "1,0,0", "1,0,1")] string hand)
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
                var state = GameState.Start(GameSetup.Default);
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
