using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>The quick look and the look ahead, against the rules themselves.</summary>
    public class GlanceTests
    {
        /// <summary>Positions of random games with two or three timelines, cards and jumps.</summary>
        static IEnumerable<GameState> Positions(int seed, int most = 40)
        {
            var random = new Random(seed);
            var state = GameState.Start(seed % 2 == 0 ? TestGame.TwoTimelines : GameSetup.Default);
            for (var i = 0; i < most && state.Result == GameResult.InProgress; i++)
            {
                yield return state;
                state = state.TryApply(RandomPlayTests.Pick(state, random)).State;
            }
        }

        [Test]
        public void ACellWins_ExactlyWhenTheRulesSaySo()
        {
            var (wins, acrossWins) = (0, 0);
            for (var seed = 0; seed < 250; seed++)
                foreach (var state in Positions(seed))
                {
                    var glance = new Glance();
                    foreach (var timeline in state.Timelines.Where(t => state.PlayableTimelines.Contains(t.Id)))
                    {
                        var worth = glance.Cells(state, timeline, timeline.Latest).ToArray();
                        for (var cells = timeline.FreeCells(timeline.Latest); cells.Any; cells = cells.WithoutFirst())
                        {
                            var line = state.TryApply(new Move(timeline.Id, timeline.Latest.Number, cells.FirstCell())).State.WinningLine;
                            if (line != null != worth[cells.FirstIndex()] >= Glance.Wins) Assert.Fail($"{timeline.Id}: {cells.FirstCell()}\n{GameRecord.Write(state)}");
                            if (line == null) continue;
                            wins++;
                            if (line.IsCross) acrossWins++;
                        }
                    }
                }
            Assert.That(wins, Is.GreaterThan(50));
            Assert.That(acrossWins, Is.GreaterThan(10));
        }

        /// <summary>The slow sum that the levels have always used says the same.</summary>
        [Test]
        public void APosition_IsWorthWhatItsRowsAre()
        {
            for (var seed = 0; seed < 60; seed++)
                foreach (var state in Positions(seed))
                    foreach (var side in new[] { Side.X, Side.O })
                        Assert.That(Glance.Of(state, side), Is.EqualTo(1.1 * Bot.Worth(state, side) - Bot.Worth(state, side.Opponent())).Within(1e-6).Percent, GameRecord.Write(state));
        }

        static int Best(GameState state, int turns, params string[] moves) =>
            Lookahead.Best(moves.Select(m => TestGame.Play(state, m)).ToList(), state.ToMove!.Value, turns);

        [Test]
        public void AWinComesFirst()
        {
            var state = TestGame.Play(TestGame.FourToBlock.Split(',').Append("0 7 3 3").ToArray());
            Assert.That(Best(state, 2, "0 8 -3 -3", "0 8 3 0", "0 8 -3 3"), Is.EqualTo(1));
        }

        /// <summary>O has to stop a four. Only looking at the answer shows that.</summary>
        [Test]
        public void AStoneThatLosesAtOnce_IsNotTaken([Values(2, 4)] int turns)
        {
            var state = TestGame.Play(TestGame.FourToBlock.Split(','));
            Assert.That(Best(state, turns, "0 7 0 1", "0 7 0 -1", "0 7 3 0"), Is.EqualTo(2));
        }

        /// <summary>X at the crossing would have two open threes, which wins two turns later. O sees that only when it thinks that far.</summary>
        [Test]
        public void ThinkingFurther_SeesAForkComing()
        {
            var state = TestGame.Play(TestGame.Fork.Split(',').Append("0 8 -3 0").ToArray());
            Assert.That(Best(state, 4, "0 9 3 0", "0 9 0 0"), Is.EqualTo(1));
        }

        [Test]
        public void ItIsRepeatable()
        {
            foreach (var state in Positions(4).Skip(8).Take(6))
            {
                var after = state.LegalMoves().Take(12).Select(m => state.TryApply(m).State).ToList();
                Assert.That(Enumerable.Range(0, 5).Select(_ => Lookahead.Best(after, state.ToMove!.Value, 3)).Distinct().Count(), Is.EqualTo(1));
            }
        }
    }
}
