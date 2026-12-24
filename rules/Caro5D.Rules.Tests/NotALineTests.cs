using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class NotALineTests
    {
        /// <summary>O blocks the row on the timeline where the row is not.</summary>
        public const string BlockedAbove = TestGame.Trick + "1 3 2 0, 1 4 -1 0, 0 4 2 0";

        public const string BlockedBelow = TestGame.Trick + "1 3 3 3, 0 4 2 0, 1 4 3 -3, 0 5 -1 0, 1 5 3 2, 1 6 -1 0";

        public const string WithInheritedStone = "0 0 -2 0, 0 1 3 3, 0 2 0 0, 0 3 3 2, 0 2 -1 0, 1 3 3 -3, 0 4 1 0, 1 4 3 1, " +
            "0 5 3 -3, 1 5 3 -2, 0 6 2 0";

        public const string FourAndOne = TestGame.Trick + "1 3 3 3, 0 4 2 0, 1 4 3 -3, 0 5 3 3, 1 5 3 2, 0 6 -1 0";

        internal static GameState Play(string moves) => TestGame.PlayWith("6,1,1", "6,1,1", moves);

        /// <summary>Asks about the stone that was just played.</summary>
        internal static NotALine? AtLastStone(GameState state)
        {
            var move = state.History[state.History.Count - 1];
            return NotALine.At(state, new Spot(move.Timeline, move.Board + 1, move.Cell));
        }

        [TestCase(BlockedAbove, Obstacle.Blocked, 1)]
        [TestCase(BlockedBelow, Obstacle.Blocked, 0)]
        [TestCase(WithInheritedStone, Obstacle.Inherited, 1)]
        public void SaysWhatIsInTheWay(string moves, Obstacle obstacle, int timeline)
        {
            var state = Play(moves);
            var line = AtLastStone(state)!;
            Assert.That((line.Side, line.Obstacle, line.Timeline), Is.EqualTo((Side.X, obstacle, timeline)));
            LooksLikeARow(state, line);
        }

        [Test]
        public void FourAndOne_IsNotTheRightSplit()
        {
            var state = Play(FourAndOne);
            var line = AtLastStone(state)!;
            Assert.That(line.Obstacle, Is.EqualTo(Obstacle.Split));
            Assert.That(line.Cells.GroupBy(c => c.Timeline).Select(g => g.Count()), Is.EquivalentTo(new[] { 1, 4 }));
            LooksLikeARow(state, line);
        }

        static void LooksLikeARow(GameState state, NotALine line)
        {
            Assert.That(line.Cells, Has.Count.EqualTo(5));
            Assert.That(line.Cells.Select(c => TestGame.Timeline(state, c.Timeline).Latest[c.Cell]?.Side), Is.All.EqualTo(line.Side));
            var steps = line.Cells.Zip(line.Cells.Skip(1), (a, b) => (b.Cell.X - a.Cell.X, b.Cell.Y - a.Cell.Y)).Distinct();
            Assert.That(steps.Count(), Is.EqualTo(1));
        }

        [TestCase(TestGame.Trick + "1 3 3 3")]
        [TestCase(TestGame.Trick + "1 3 3 3, 1 4 -1 0, 0 4 2 0")]
        public void NothingToExplain(string moves) => Assert.That(AtLastStone(Play(moves)), Is.Null);

        /// <summary>A row of 4 and 1 is only worth a word when nothing else is wrong with it.</summary>
        [Test]
        public void TheSplitIsTheLastReason()
        {
            int splits = 0, others = 0;
            Parallel.ForEach(NearWinTests.Positions.Value, state =>
            {
                foreach (var timeline in state.Timelines)
                    foreach (var stone in timeline.Latest.Stones)
                    {
                        if (!(NotALine.At(state, new Spot(timeline.Id, timeline.Latest.Number, stone.Key)) is NotALine line)) continue;
                        var isFourAndOne = line.Cells.GroupBy(c => c.Timeline).Any(g => g.Count() == 1);
                        if (isFourAndOne != (line.Obstacle == Obstacle.Split)) Assert.Fail($"{line.Obstacle} at {stone.Key}\n{GameRecord.Write(state)}");
                        Interlocked.Increment(ref isFourAndOne ? ref splits : ref others);
                        if (!isFourAndOne) continue;

                        var boards = line.Cells.Select(c => c.Timeline).Distinct().Select(id => TestGame.Timeline(state, id)).ToList();
                        if (line.Cells.Any(c => boards.Any(b => b.Latest[c.Cell] is Stone s && s.Side != line.Side))) Assert.Fail($"blocked at {stone.Key}\n{GameRecord.Write(state)}");
                        if (line.Cells.Any(c => TestGame.Timeline(state, c.Timeline).Latest[c.Cell]!.Value.Timeline != c.Timeline)) Assert.Fail($"inherited at {stone.Key}\n{GameRecord.Write(state)}");
                    }
            });
            Assert.That(splits, Is.GreaterThan(20));
            Assert.That(others, Is.GreaterThan(20));
        }

        [TestCase(0, 5, 3, 3)]
        [TestCase(0, 5, 9, 9)]
        [TestCase(0, 4, 0, 0)]
        [TestCase(7, 5, 0, 0)]
        public void NoStoneThere_IsNull(int timeline, int board, int x, int y)
        {
            var state = Play(BlockedAbove);
            Assert.That(NotALine.At(state, new Spot(0, 5, new Cell(0, 0))), Is.Not.Null, "the row can be asked about from any of its stones");
            Assert.That(NotALine.At(state, new Spot(timeline, board, new Cell(x, y))), Is.Null);
        }
    }
}
