using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    [Parallelizable(ParallelScope.All)]
    public class BotTests
    {
        static GameState PlayGame(int seed, Level level = Level.Normal)
        {
            var bot = new Bot(seed, level);
            var state = GameState.Start(GameSetup.Default);
            while (state.Result == GameResult.InProgress) state = TestGame.Play(state, bot.Choose(state).ToString());
            return state;
        }

        [Test]
        public void Bot_TakesTheWin()
        {
            var firstEight = string.Join(",", TestGame.Missed.Split(',').Take(8));
            var state = TestGame.PlayWith("0,0,0", "0,0,0", firstEight);
            Assert.That(new Bot(1).Choose(state).ToString(), Is.EqualTo("0 8 3 0"));
        }

        [Test]
        public void Bot_BlocksAFour([Range(0, 7)] int seed)
        {
            var state = TestGame.PlayWith("6,1,1", "6,1,1", TestGame.FourToBlock);
            var move = new Bot(seed).Choose(state);
            Assert.That((move.Timeline, move.Board, move.Cell), Is.EqualTo((0, 7, new Cell(3, 0))));
        }

        [Test]
        public void Bot_PlaysAForcedWin([Range(0, 3)] int seed)
        {
            var state = TestGame.PlayWith("0,0,0", "0,0,0", TestGame.OpenThree);
            var next = TestGame.Play(state, new Bot(seed).Choose(state).ToString());
            Assert.That(new StrikeSearch(1_000_000).Hold(next, Side.X, 1), Is.EqualTo(Verdict.Win));
        }

        /// <summary>
        /// X can win by force on timeline 0, with the card Expand. Going back in time first wins as well, and so does wasting
        /// stones in a corner, but nobody can follow that.
        /// </summary>
        const string WonWithoutJumps = "0 0 -1 0, 1 0 -1 1, 0 1 -1 1, 1 1 0 0, 1 2 0 1, 0 2 -2 -1, 0 3 1 2, 1 3 1 1, " +
            "1 4 -1 -1, 0 4 -3 -1 rot270, 0 5 1 0, 1 5 -1 0, 0 6 -1 0, 1 6 1 0, 0 7 1 -1, 1 7 2 0";

        [Test]
        public void Bot_WinsTheSimpleWay([Range(0, 5)] int seed)
        {
            var state = TestGame.Play(GameState.Start(TestGame.TwoTimelines), WonWithoutJumps.Split(','));
            while (state.ToMove == Side.X)
            {
                var move = new Bot(seed).Choose(state);
                var board = TestGame.Timeline(state, move.Timeline).BoardAt(move.Board)!;
                Assert.That(state.IsOld(move.Timeline, move.Board), Is.False, $"{move} goes back in time");
                Assert.That(board.Stones.Any(s => Math.Abs(s.Key.X - move.Cell.X) <= 1 && Math.Abs(s.Key.Y - move.Cell.Y) <= 1), $"{move} is far from every stone");
                state = state.TryApply(move).State;
            }
            Assert.That(new StrikeSearch(1_000_000).Hold(state, Side.X, 1), Is.EqualTo(Verdict.Win));
        }

        /// <summary>X has four in a row on timeline 1. O plays both boards this turn, and only the stone on timeline 1 can stop it.</summary>
        const string FourOnOneOfTwoBoards = "1 0 0 1, 0 0 0 -1, 1 1 0 -1, 0 1 -1 0, 1 2 1 1, 0 2 -2 1, 0 3 -1 1, 1 3 -1 -2, " +
            "1 4 -1 1, 0 4 -2 -1 flipv, 0 5 -1 1, 1 5 2 1, 1 6 -3 1, 0 6 -1 -2";

        static GameState AfterTheTurnOf(Bot bot, string moves, int jumps = 6)
        {
            var state = TestGame.Play(GameState.Start(new GameSetup(new PlayerSetup(jumps, 1, 1), new PlayerSetup(jumps, 1, 1), 2)), moves.Split(','));
            var side = state.ToMove;
            while (state.ToMove == side) state = state.TryApply(bot.Choose(state)).State;
            return state;
        }

        [Test]
        public void Bot_StopsAFourWithTheBoardItIsOn([Range(0, 7)] int seed) =>
            Assert.That(Threats.WinningMove(AfterTheTurnOf(new Bot(seed), FourOnOneOfTwoBoards), allowJumps: false), Is.Null);

        /// <summary>The easy level plays each stone on its own. A threat on the other board gets past it, and a new player finds that out.</summary>
        [Test]
        public void EasyBot_CanBeBeatenWithAThreatOnTheOtherBoard() =>
            Assert.That(Enumerable.Range(0, 8).Count(seed =>
                Threats.WinningMove(AfterTheTurnOf(new Bot(seed, Level.Easy), FourOnOneOfTwoBoards, jumps: 0), allowJumps: false) != null), Is.GreaterThan(0));

        /// <summary>Twenty games of Normal against itself: the game before every jump, and the jump.</summary>
        static readonly Lazy<List<(GameState Before, Move Move)>> JumpsOfNormal = new Lazy<List<(GameState, Move)>>(() =>
        {
            var jumps = new ConcurrentBag<(GameState, Move)>();
            Parallel.For(0, 20, seed =>
            {
                var (x, o) = (new Bot(2 * seed + 1), new Bot(2 * seed + 2));
                var state = GameState.Start(TestGame.TwoTimelinesOneJump);
                while (state.Result == GameResult.InProgress)
                {
                    var move = (state.ToMove == Side.X ? x : o).Choose(state);
                    if (state.IsOld(move.Timeline, move.Board)) jumps.Add((state, move));
                    state = state.TryApply(move).State;
                }
            });
            return jumps.ToList();
        });

        /// <summary>A jump that threatens nothing looks like a whim, and nobody learns from it why to go back.</summary>
        [Test]
        public void Bot_GoesBackOnlyToThreatenOrToWin()
        {
            foreach (var (before, move) in JumpsOfNormal.Value)
            {
                var after = before.TryApply(move).State;
                var side = before.ToMove!.Value;
                // One stone short: a row that still needs two is no reason to go back.
                Assert.That(after.Result != GameResult.InProgress || Threats.MadeWith(after, side, mostMissing: 1)
                    || new StrikeSearch(1_000_000).Attack(before, 2) == Verdict.Win, $"{move} after {string.Join(", ", before.History)}");
            }
        }

        [Test]
        public void Bot_StillGoesBackOften() => Assert.That(JumpsOfNormal.Value.Count, Is.GreaterThanOrEqualTo(20));

        /// <summary>Without cards, because with one X has a forced win here, and the bot plays that first.</summary>
        [Test]
        public void Bot_DoesNotGoBackWhenNothingCanBeThreatened([Range(0, 59)] int seed)
        {
            var state = TestGame.PlayWith("6,0,0", "6,0,0", string.Join(",", TestGame.Ten));
            var move = new Bot(seed).Choose(state);
            Assert.That(state.IsOld(move.Timeline, move.Board), Is.False);
        }

        [Test]
        public void EasyBot_TakesTheWinAndBlocks([Range(0, 3)] int seed)
        {
            var firstEight = string.Join(",", TestGame.Missed.Split(',').Take(8));
            Assert.That(new Bot(seed, Level.Easy).Choose(TestGame.PlayWith("0,0,0", "0,0,0", firstEight)).ToString(), Is.EqualTo("0 8 3 0"));
            Assert.That(new Bot(seed, Level.Easy).Choose(TestGame.PlayWith("6,1,1", "6,1,1", TestGame.FourToBlock)).ToString(), Is.EqualTo("0 7 3 0"));
        }

        /// <summary>
        /// It is the first opponent of everybody, so it shows what the game is about: it goes back in time now and then, and
        /// always to threaten something, so that one can see why. Its cards it leaves alone, or there would be too much to follow.
        /// </summary>
        [Test]
        public void EasyBot_GoesBackToThreaten_AndPlaysNoCards()
        {
            var jumps = 0;
            Parallel.For(0, 40, seed =>
            {
                var easy = seed % 2 == 0 ? Side.X : Side.O;
                var (bot, other) = (new Bot(seed, Level.Easy), new Bot(seed + 100, Level.Easy));
                var state = GameState.Start(Opening.On(GameSetup.Default, seed));
                while (state.Result == GameResult.InProgress)
                {
                    var move = state.ToMove == easy ? bot.Choose(state) : other.Choose(state);
                    var next = state.TryApply(move).State;
                    if (move.Card != Card.None) Assert.Fail($"the easy bot played {move}");
                    if (state.ToMove == easy && state.IsOld(move.Timeline, move.Board))
                    {
                        Interlocked.Increment(ref jumps);
                        if (!Threats.MadeWith(next, easy, mostMissing: 1)) Assert.Fail($"{move} threatens nothing\n{GameRecord.Write(state)}");
                    }
                    state = next;
                }
            });
            TestContext.Out.WriteLine($"{jumps} jumps in 40 games");
            Assert.That(jumps, Is.InRange(25, 90));
        }

        [Test]
        public void HardBot_IsRepeatable() =>
            Assert.That(TestGame.Dump(PlayGame(3, Level.Hard)), Is.EqualTo(TestGame.Dump(PlayGame(3, Level.Hard))));

        /// <summary>
        /// X has four in a row with both ends free. Every ordinary stone loses at once, and going back in time is the only move
        /// that does not. Normal goes back only to threaten something, and here there is nothing to threaten with.
        /// </summary>
        [Test]
        public void HardBot_GoesBackWhenEveryOrdinaryTurnLoses([Range(0, 7)] int seed)
        {
            var state = TestGame.PlayWith("0,0,0", "1,0,0", TestGame.OpenThree + ", 0 6 2 0");
            Assert.That(new StrikeSearch(1_000_000).Hold(state, Side.X, 1), Is.EqualTo(Verdict.Win), "whatever O plays on the board of now");

            var move = new Bot(seed, Level.Hard).Choose(state);
            Assert.That(state.IsOld(move.Timeline, move.Board), $"{move}");
            Assert.That(new StrikeSearch(1_000_000).Attack(state.TryApply(move).State, 1), Is.Not.EqualTo(Verdict.Win), $"{move}");
            var usual = new Bot(seed).Choose(state);
            Assert.That(state.IsOld(usual.Timeline, usual.Board), Is.False, $"{usual}");
        }

        [Test]
        public void Bot_IsRepeatable() =>
            Assert.That(PlayGame(3).History.Select(m => m.ToString()), Is.EqualTo(PlayGame(3).History.Select(m => m.ToString())));

        [Test]
        public void Bot_BeatsRandomPlay()
        {
            Parallel.For(0, 20, seed =>
            {
                var bot = new Bot(seed);
                var botSide = seed % 2 == 0 ? Side.X : Side.O;
                var random = new Random(seed);
                var state = GameState.Start(TestGame.OneTimeline);
                while (state.Result == GameResult.InProgress)
                    state = state.TryApply(state.ToMove == botSide ? bot.Choose(state) : RandomPlayTests.Pick(state, random)).State;
                if (state.WinningLine?.Side != botSide) Assert.Fail($"{botSide} did not win\n{GameRecord.Write(state)}");
            });
        }

        [Test]
        public void BotGames_UseEveryTool()
        {
            var games = new GameState[24];
            Parallel.For(0, games.Length, seed => games[seed] = PlayGame(seed));

            Assert.That(games.Select(g => g.Result), Has.None.EqualTo(GameResult.InProgress));
            Assert.That(games.Any(g => g.Timelines.Count > 1), "nobody jumped");
            Assert.That(games.Any(g => g.History.Any(m => m.Card == Card.Expand)), "nobody expanded a board");
            Assert.That(games.Any(g => g.History.Any(m => m.Card.IsRotation())), "nobody rotated a board");
            Assert.That(games.Any(g => g.WinningLine is { IsCross: true }), "nobody won across timelines");
        }
    }
}
