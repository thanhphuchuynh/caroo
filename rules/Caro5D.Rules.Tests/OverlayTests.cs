using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class OverlayTests
    {
        static GameState Play(string moves) => TestGame.PlayWith("6,1,1", "6,1,1", moves);

        /// <summary>Three timelines at board 8. X needs one more stone for a row over 0 and +1, O needs two for one over -1 and 0.</summary>
        const string ThreeTimelines = "0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 2 -2 0, 1 3 3 3, 1 4 -1 0, 0 4 0 -2, 0 5 -1 -1, 1 5 2 2, 0 6 1 -2, " +
            "1 6 -2 -2, 0 5 -2 1, -1 6 2 -1, -1 7 1 2, 0 7 -1 2, 1 7 1 -1";

        [Test]
        public void OneTimeline_HasNothingToLayOver() => Assert.That(Overlay.Of(Play("0 0 0 0")), Is.Empty);

        [Test]
        public void ThePairThatNeedsTheFewestStones_ComesFirst()
        {
            var pairs = Overlay.Of(Play(ThreeTimelines));
            Assert.That(pairs.Select(p => (p.Lower, p.Upper)), Is.EqualTo(new[] { (0, 1), (-1, 0) }));
            Assert.That(pairs[0].Rows.Where(r => r.Missing.Count == 1).Select(r => r.Side), Is.EqualTo(new[] { Side.X, Side.X }));
            Assert.That(pairs[1].Rows.Select(r => (r.Side, r.Missing.Count)).Distinct(), Is.EqualTo(new[] { (Side.O, 2) }));
        }

        [Test]
        public void Rows_LieOnBothTimelinesOfThePair()
        {
            foreach (var state in NearWinTests.Positions.Value.Where(s => s.Timelines.Count > 1))
            {
                var pairs = Overlay.Of(state);
                Assert.That(pairs.Select(p => p.Lower).OrderBy(id => id), Is.EqualTo(state.Timelines.Take(state.Timelines.Count - 1).Select(t => t.Id)));
                foreach (var pair in pairs)
                    foreach (var row in pair.Rows)
                        if (!row.Cells.Select(c => c.Timeline).Distinct().OrderBy(id => id).SequenceEqual(new[] { pair.Lower, pair.Upper }))
                            Assert.Fail($"{pair.Lower} and {pair.Upper}\n{GameRecord.Write(state)}");
                var across = NearWins.Of(state, Side.X).Concat(NearWins.Of(state, Side.O)).Count(n => n.Cells.Select(c => c.Timeline).Distinct().Count() == 2);
                Assert.That(pairs.Sum(p => p.Rows.Count), Is.EqualTo(across));
            }
        }

        [Test]
        public void Texts_SayWhatIsMissing()
        {
            var state = Play(ThreeTimelines);
            var pairs = Overlay.Of(state);
            Assert.That(Texts.Of(pairs[0]), Is.EqualTo("Timelines 0 and +1: X needs 1 more stone."));
            Assert.That(Texts.Of(pairs[1]), Is.EqualTo("Timelines -1 and 0: O needs 2 more stones, one on each."));
            Assert.That(Texts.Of(Overlay.Of(Play("0 0 0 0, 0 1 3 3, 0 0 1 1"))[0]), Is.EqualTo("Timelines 0 and +1: no row between these two yet."));

            var trick = Play(TestGame.Trick.TrimEnd(' ', ','));
            Assert.That(Texts.Of(Overlay.Of(trick)[0]), Is.EqualTo("Timelines 0 and +1: X needs 2 more stones, one on each."));
        }

        /// <summary>Whoever sees five in a row on the light table and no win has to be told why.</summary>
        [Test]
        public void FiveThatDoNotCount_AreExplained()
        {
            var found = new Dictionary<Obstacle, int> { [Obstacle.Blocked] = 0, [Obstacle.Inherited] = 0, [Obstacle.Split] = 0 };
            foreach (var state in NearWinTests.Positions.Value.Where(s => s.Timelines.Count > 1))
                foreach (var pair in Overlay.Of(state))
                {
                    var boards = new[] { TestGame.Timeline(state, pair.Lower), TestGame.Timeline(state, pair.Upper) };
                    var fives = Windows.On(boards.Max(b => b.Latest.Radius)).SelectMany(w => new[] { Side.X, Side.O }.Where(s => w.All(c => boards.Any(b => b.Latest[c]?.Side == s)))).ToList();
                    Assert.That(pair.Five != null, Is.EqualTo(fives.Count > 0), GameRecord.Write(state));
                    if (!(pair.Five is Five five)) continue;
                    found[five.Obstacle]++;
                    var enemies = five.Cells.Any(c => boards.Any(b => b.Latest[c] is Stone s && s.Side != five.Side));
                    if (five.Obstacle == Obstacle.Blocked) Assert.That(enemies, GameRecord.Write(state));
                    if (five.Obstacle == Obstacle.Inherited) Assert.That(enemies, Is.False, "an enemy stone is the reason that is given first everywhere");
                    Assert.That(Texts.Of(pair), Does.Contain($"5 {five.Side} in a row"));
                }
            Assert.That(found.Values, Is.All.GreaterThan(3));
        }

        [Test]
        public void WaitingRows_AreSaidToWait()
        {
            // X is one stone from a row over both, then jumps away, so that both boards wait.
            var state = TestGame.Play(GameState.Start(TestGame.TwoTimelines), ("0 0 -3 0, 1 0 -1 0, 0 1 3 3, 1 1 3 3, 0 2 -2 0, 1 2 0 0, 0 3 3 -3, 1 3 3 -3, 0 0 3 1").Split(','));
            var pair = Overlay.Of(state).Single(p => p.Lower == 0 && p.Upper == 1);
            Assert.That(pair.Rows, Is.Empty);
            Assert.That(pair.Waiting.Select(w => w.Missing.Count).Min(), Is.EqualTo(1));
            Assert.That(Texts.Of(pair), Does.Contain("X needs 1 more stone on board 4, which is waiting"));
        }

        [Test]
        public void ARowThatWonOnOneBoard_IsNotSaidToFail()
        {
            var state = TestGame.Play(GameState.Start(TestGame.TwoTimelines), ("0 0 -2 0, 1 0 -3 -3, 0 1 -3 3, 1 1 -3 2, 0 2 -1 0, 1 2 -1 -3, 0 3 -1 3, 1 3 -1 2, " +
                "0 4 0 0, 1 4 1 -3, 0 5 1 3, 1 5 1 2, 0 6 1 0, 1 6 3 -3, 0 7 3 3, 1 7 3 -1, 0 8 2 0").Split(','));
            Assert.That(Texts.How(state), Is.EqualTo("5 in a row on timeline 0"));
            Assert.That(Texts.Of(Overlay.Of(state)[0]), Is.EqualTo("Timelines 0 and +1: no row between these two yet."));
        }

        [Test]
        public void AWin_IsShownFirst()
        {
            var state = Play(ThreeTimelines + ", 0 8 2 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.XWins));
            var first = Overlay.Of(state)[0];
            Assert.That((first.Lower, first.Rows.Count), Is.EqualTo((0, 0)));
            Assert.That(Texts.Of(first), Is.EqualTo("Timelines 0 and +1: X wins, 3 stones joined to 2."));
            Assert.That(Texts.Of(Overlay.Of(state)[1]), Is.EqualTo("Timelines -1 and 0: no row between these two yet."));
        }
    }
}
