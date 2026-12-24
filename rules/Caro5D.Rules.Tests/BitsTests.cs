using System;
using System.Linq;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class BitsTests
    {
        static Bits At(params (int x, int y)[] cells) =>
            cells.Aggregate(default(Bits), (bits, c) => bits | Bits.Of(new Cell(c.x, c.y)));

        [Test]
        public void Index_RoundTrips()
        {
            Assert.That(Bits.Index(new Cell(-5, -5)), Is.EqualTo(0));
            Assert.That(Bits.Index(new Cell(5, 5)), Is.EqualTo(120));
            for (var i = 0; i < 121; i++) Assert.That(Bits.Index(Bits.CellAt(i)), Is.EqualTo(i));
        }

        [Test]
        public void AtMostOne_AcrossBothHalves()
        {
            Assert.That(default(Bits).Any, Is.False);
            Assert.That(default(Bits).AtMostOne, Is.True);
            Assert.That(At((-5, -5)).AtMostOne, Is.True);
            Assert.That(At((5, 5)).AtMostOne, Is.True);
            Assert.That(At((-5, -5), (5, 5)).AtMostOne, Is.False);
            Assert.That(At((0, 0), (1, 0)).AtMostOne, Is.False);
            Assert.That(At((5, 5), (4, 5)).AtMostOne, Is.False);
        }

        [TestCase(3, 60)]
        [TestCase(4, 140)]
        [TestCase(5, 252)]
        public void LineTable_HasEveryLineOnce(int radius, int count)
        {
            Assert.That(LineTable.CountFor(radius), Is.EqualTo(count));
            var lines = LineTable.Lines.Take(count).ToList();
            Assert.That(lines.Select(l => (l.All.Lo, l.All.Hi)).Distinct().Count(), Is.EqualTo(count));
            foreach (var line in lines)
            {
                Assert.That(line.All.Without(LineTable.Inside(radius)).Any, Is.False, "a line leaves the board");
                Assert.That(Cells(line.All), Is.EqualTo(5));
                Assert.That((Cells(line.First2), Cells(line.First3), Cells(line.Last2), Cells(line.Last3)), Is.EqualTo((2, 3, 2, 3)));
                Assert.That((line.First2 & line.Last3).Any || (line.First3 & line.Last2).Any, Is.False, "the parts overlap");
                Assert.That(line.All.Without(line.First2 | line.Last3).Any || line.All.Without(line.First3 | line.Last2).Any, Is.False);
            }

            static int Cells(Bits bits) => Enumerable.Range(0, 121).Count(i => (bits & Bits.Of(Bits.CellAt(i))).Any);
        }

        [Test]
        public void BoardMasks_MatchTheCells()
        {
            var random = new Random(1);
            for (var game = 0; game < 40; game++)
            {
                var state = GameState.Start(TestGame.OneTimeline);
                while (state.Result == GameResult.InProgress)
                {
                    state = state.TryApply(RandomPlayTests.Pick(state, random)).State;
                    foreach (var timeline in state.Timelines) Check(timeline);
                }
            }

            static void Check(Timeline timeline)
            {
                var board = timeline.Latest;
                for (var i = 0; i < 121; i++)
                {
                    var cell = Bits.CellAt(i);
                    var bit = Bits.Of(cell);
                    var stone = board[cell];
                    var ok = (LineTable.Inside(board.Radius) & bit).Any == board.Contains(cell)
                        && (board.Taken & bit).Any == (stone != null);
                    foreach (var side in new[] { Side.X, Side.O })
                    {
                        ok &= (board.Of(side) & bit).Any == (stone?.Side == side);
                        ok &= (board.PlayedHere(side) & bit).Any == (stone?.Side == side && stone?.Timeline == timeline.Id);
                    }
                    if (!ok) Assert.Fail($"timeline {timeline.Id} board {board.Number} cell {cell} holds {stone}");
                }
            }
        }
    }
}
