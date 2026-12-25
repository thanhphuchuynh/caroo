using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>After a lost game: the turn where it slipped, and a turn that would have held.</summary>
    [Parallelizable(ParallelScope.All)]
    public class ReviewTests
    {
        /// <summary>Easy plays X against Normal. The games that O wins, with what the review says about them.</summary>
        static readonly System.Lazy<List<(GameState End, Slip Slip)>> Lost = new System.Lazy<List<(GameState, Slip)>>(() =>
        {
            var games = new (GameState End, Slip? Slip)[12];
            Parallel.For(0, games.Length, seed =>
            {
                var (x, o) = (new Bot(seed, Level.Easy), new Bot(seed + 50));
                var state = GameState.Start(GameSetup.Default);
                while (state.Result == GameResult.InProgress) state = state.TryApply((state.ToMove == Side.X ? x : o).Choose(state)).State;
                games[seed] = (state, state.Result == GameResult.OWins ? Review.Find(state) : null);
            });
            return games.Where(g => g.End.Result == GameResult.OWins).Select(g => (g.End, g.Slip!)).ToList();
        });

        [Test]
        public void ThereAreGamesToLookAt() => Assert.That(Lost.Value.Count, Is.GreaterThanOrEqualTo(4));

        [Test]
        public void TheSlip_IsATurnOfTheLoser_FromWhichTheGameWasNotLostYet()
        {
            foreach (var (end, slip) in Lost.Value)
            {
                Assert.That(slip, Is.Not.Null);
                Assert.That(slip.Before.ToMove, Is.EqualTo(Side.X));
                Assert.That(end.History.Take(slip.Before.History.Count).Select(m => m.ToString()), Is.EqualTo(slip.Before.History.Select(m => m.ToString())));
                Assert.That(slip.Board, Is.EqualTo(slip.Before.PresentNumber));
                Assert.That(new StrikeSearch(600_000).Hold(slip.Before, Side.O, 2), Is.Not.EqualTo(Verdict.Win), GameRecord.Write(end));
            }
        }

        [Test]
        public void TheBetterTurn_IsAWholeTurn_AndLeavesNoStrike()
        {
            var found = 0;
            foreach (var (end, slip) in Lost.Value)
            {
                if (slip.Better.Count == 0) continue;
                found++;
                var state = slip.Before;
                foreach (var move in slip.Better) state = TestGame.Play(state, move.ToString());
                Assert.That(state.ToMove, Is.Not.EqualTo(Side.X), "the turn is over");
                if (state.ToMove == Side.O) Assert.That(new StrikeSearch(600_000).Attack(state, 2), Is.Not.EqualTo(Verdict.Win), GameRecord.Write(end));
            }
            Assert.That(found, Is.GreaterThan(0));
        }

        [Test]
        public void TheBetterTurn_IsNotWhatWasPlayed()
        {
            foreach (var (end, slip) in Lost.Value.Where(l => l.Slip.Better.Count > 0))
                Assert.That(slip.Better.Select(m => m.ToString()),
                    Is.Not.EqualTo(end.History.Skip(slip.Before.History.Count).Take(slip.Better.Count).Select(m => m.ToString())));
        }

        [Test]
        public void WithoutAWinner_ThereIsNoSlip() => Assert.That(Review.Find(GameState.Start(GameSetup.Default)), Is.Null);
    }
}
