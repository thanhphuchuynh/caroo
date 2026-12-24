using System;
using System.Linq;
using System.Threading.Tasks;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class BotTests
    {
        static GameState PlayGame(int seed)
        {
            var bot = new Bot(seed);
            var state = GameState.Start(TestGame.OneTimeline);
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
