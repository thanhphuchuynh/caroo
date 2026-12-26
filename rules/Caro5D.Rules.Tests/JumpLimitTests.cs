using System.Linq;
using System.Threading.Tasks;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>
    /// Each player can go back in time once in a game. Every jump makes a timeline, and with many of them a turn was
    /// playing ten boards one after the other. So a turn never has more than three.
    /// </summary>
    [Parallelizable(ParallelScope.All)]
    public class JumpLimitTests
    {
        static GameState Ten(int jumpsOfX, int jumpsOfO = 1, bool flat = false) => TestGame.Play(GameState.Start(
            new GameSetup(new PlayerSetup(6, 1, 1, flat, jumpsOfX), new PlayerSetup(6, 1, 1, jumps: jumpsOfO))), TestGame.Ten);

        [Test]
        public void EveryUsualGame_LetsEachPlayerGoBackOnce()
        {
            foreach (var setup in new[] { GameSetup.Default, GameSetup.First })
                Assert.That((setup.X.Jumps, setup.O.Jumps), Is.EqualTo((1, 1)));
            foreach (var stage in Enumerable.Range(0, 8))
            {
                var run = Run.Start(1, RunBook.New.Unlocked);
                for (var i = 0; i < stage; i++) run = run.AfterGame(run.Player == Side.X ? GameResult.XWins : GameResult.OWins, 0).LeaveShop();
                Assert.That((run.Setup.X.Jumps, run.Setup.O.Jumps), Is.EqualTo((1, 1)), $"opponent {stage + 1}");
            }
        }

        [Test]
        public void TheSecondTime_IsNotAllowed_ForThatPlayerOnly()
        {
            var state = Ten(1);
            Assert.That((state.JumpsLeft(Side.X), state.JumpsLeft(Side.O)), Is.EqualTo((1, 1)));
            state = TestGame.Play(state, "0 8 3 0");
            Assert.That((state.JumpsLeft(Side.X), state.JumpsLeft(Side.O)), Is.EqualTo((0, 1)));

            state = TestGame.Play(state, "1 9 3 1");
            Assert.That(TestGame.Try(state, "0 6 3 1"), Is.EqualTo(MoveError.NoJumpLeft));
            Assert.That(Threats.Past(state, Side.X), Is.Empty, "nothing looks for a win on an old board any more");
            Assert.That(state.LegalMoves().All(m => state.JumpCost(m.Timeline, m.Board) == 0));

            state = TestGame.Play(state, "0 10 3 1", "1 10 3 2");
            Assert.That(TestGame.Try(state, "0 7 3 3"), Is.EqualTo(MoveError.None), "O has not gone back yet");
        }

        /// <summary>The first problem is named: with energy and without a jump, it is the jump.</summary>
        [Test]
        public void WhatIsWrong_IsSaid()
        {
            var state = TestGame.Play(Ten(1), "0 8 3 0", "1 9 3 1");
            Assert.That(Texts.Of(MoveError.NoJumpLeft, state, Move.Parse("0 6 3 1")), Is.EqualTo("You can go back in time once in a game."));
            Assert.That(Texts.Price(state, 0, 6), Is.EqualTo("already went back"));
            Assert.That(Texts.JumpsLeft(1), Is.EqualTo("Back in time: 1 left"));
            Assert.That(Texts.JumpsLeft(0), Is.EqualTo("Back in time: used"));
            Assert.That(Texts.Rules, Does.Contain("Each player can go back once in a game."));
        }

        [Test]
        public void WithTheHourglass_ThePlayerGoesBackTwice_ForOneEnergyEach()
        {
            var state = TestGame.Play(Ten(2, flat: true), "0 2 3 0", "1 3 3 1");
            Assert.That((state.JumpsLeft(Side.X), state.Energy(Side.X)), Is.EqualTo((1, 5)));
            state = TestGame.Play(state, "0 4 3 3");
            Assert.That((state.JumpsLeft(Side.X), state.Energy(Side.X)), Is.EqualTo((0, 4)));
            Assert.That(Texts.Of(MoveError.NoJumpLeft, state, Move.Parse("0 6 3 1")), Is.EqualTo("You can go back in time 2 times in a game."));
        }

        [Test]
        public void ASavedGame_SaysTheLimit_AndAnOldOneHasNone()
        {
            var state = TestGame.Play(Ten(1), "0 8 3 0");
            var text = GameRecord.Write(state);
            Assert.That(text, Does.StartWith("caro5d 1\nX 6 1 1 jumps 1\nO 6 1 1 jumps 1\n"));
            Assert.That(GameRecord.Write(GameRecord.Read(text)), Is.EqualTo(text));
            Assert.That(GameRecord.Read(text).JumpsLeft(Side.X), Is.EqualTo(0));

            var both = GameRecord.Write(Ten(2, flat: true));
            Assert.That(both, Does.StartWith("caro5d 1\nX 6 1 1 flat jumps 2\n"));
            Assert.That(GameRecord.Write(GameRecord.Read(both)), Is.EqualTo(both));

            var old = GameRecord.Read("caro5d 1\nX 6 1 1\nO 6 1 1\nend\n");
            Assert.That(old.JumpsLeft(Side.X), Is.EqualTo(PlayerSetup.AnyNumber));
            Assert.That(GameRecord.Write(old), Is.EqualTo("caro5d 1\nX 6 1 1\nO 6 1 1\nend\n"));
        }

        [TestCase("X 6 1 1 jumps")]
        [TestCase("X 6 1 1 jumps -1")]
        [TestCase("X 6 1 1 jumps 1 flat")]
        [TestCase("X 6 1 1 jumps x")]
        public void ABrokenLimit_IsNotAGame(string line) =>
            Assert.Throws<System.FormatException>(() => GameRecord.Read($"caro5d 1\n{line}\nO 6 1 1\nend\n"));

        /// <summary>Whole games of the computer: nobody goes back twice, and no turn has more than three boards.</summary>
        [Test]
        public void NoTurn_HasMoreThanThreeBoards([Values(Level.Normal, Level.Hard)] Level level)
        {
            var jumped = 0;
            Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 4 }, seed =>
            {
                var (x, o) = (new Bot(2 * seed + 1, level), new Bot(2 * seed + 2, level));
                var state = GameState.Start(GameSetup.Default);
                while (state.Result == GameResult.InProgress)
                {
                    Assert.That(state.PlayableTimelines.Count, Is.LessThanOrEqualTo(3));
                    state = state.TryApply((state.ToMove == Side.X ? x : o).Choose(state)).State;
                }
                Assert.That(state.Timelines.Count, Is.LessThanOrEqualTo(3));
                if (state.Timelines.Count > 1) System.Threading.Interlocked.Increment(ref jumped);
            });
            Assert.That(jumped, Is.GreaterThanOrEqualTo(6), "the computer still goes back in time");
        }
    }
}
