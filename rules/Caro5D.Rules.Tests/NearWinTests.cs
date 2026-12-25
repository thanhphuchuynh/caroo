using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Caro5D.Lab;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class NearWinTests
    {
        /// <summary>The missing cells of each line, for example "1:3(3, 0) 0:4(-1, 0)", lines and cells in a fixed order.</summary>
        static IEnumerable<string> Missing(GameState state, Side side) =>
            NearWins.Of(state, side).Select(n => string.Join(" ", n.Missing.Select(Name).OrderBy(m => m, StringComparer.Ordinal)))
                .OrderBy(m => m, StringComparer.Ordinal);

        static string Name(Spot spot) => $"{spot.Timeline}:{spot.Board}{spot.Cell}";

        [Test]
        public void OpenThree_IsNotNear()
        {
            var state = TestGame.PlayWith("6,1,1", "6,1,1", TestGame.OpenThree);
            Assert.That(NearWins.Of(state, Side.X), Is.Empty);
            Assert.That(NearWins.Of(state, Side.O), Is.Empty);
        }

        [Test]
        public void Four_IsNear_WhileTheOpponentMoves()
        {
            var state = TestGame.PlayWith("6,1,1", "6,1,1", TestGame.FourToBlock);
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
            Assert.That(Missing(state, Side.X), Is.EqualTo(new[] { "0:7(3, 0)" }));

            var line = NearWins.Of(state, Side.X).Single();
            Assert.That(line.Side, Is.EqualTo(Side.X));
            Assert.That(line.Cells.Select(Name), Is.EqualTo(new[] { "0:7(-1, 0)", "0:7(0, 0)", "0:7(1, 0)", "0:7(2, 0)", "0:7(3, 0)" }));
        }

        [Test]
        public void OneStoneOnEachBoard_IsNear()
        {
            var state = TestGame.Play(TestGame.Trick.TrimEnd(',', ' ').Split(','));
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
            Assert.That(Missing(state, Side.X).Count(), Is.EqualTo(2));
            Assert.That(NearWins.Of(state, Side.X).Select(n => n.Missing.Select(m => (m.Timeline, m.Board))),
                Is.All.EquivalentTo(new[] { (1, 3), (0, 4) }));
        }

        [Test]
        public void MissedWin_IsNear_WhenTheJumpCanBePaid()
        {
            Assert.That(Missing(TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed), Side.X), Is.EqualTo(new[] { "0:8(3, 0)" }));
            Assert.That(Missing(TestGame.PlayWith("0,1,1", "6,1,1", TestGame.Missed), Side.X), Is.Empty, "no energy");
        }

        /// <summary>X jumped three times in one turn. O has five boards to play, and X threatens on the last two.</summary>
        internal const string FiveTimelines = "0 0 -1 0, 1 0 -1 1, 0 1 -1 1, 1 1 0 0, 1 2 0 1, 0 2 -2 -1, 0 3 1 2, 1 3 1 1, " +
            "1 4 -1 -1, 0 4 -3 -1 rot270, 0 5 1 0, 1 5 -1 0, 0 6 -1 0, 1 6 1 0, 0 7 1 -1, 1 7 2 0, 0 8 -3 -3, 0 8 1 -3, 0 8 -1 -1, 0 8 -1 1 expand, 1 8 -3 -3";

        static string Place(NearWin line) => string.Join(" ", line.Cells.Select(c => $"{c.Timeline}:{c.Board}").Distinct().OrderBy(b => b, StringComparer.Ordinal));

        [Test]
        public void Closest_HasOneLineForEachPlace()
        {
            var state = TestGame.Play(GameState.Start(TestGame.TwoTimelines), FiveTimelines.Split(','));
            Assert.That(NearWins.Of(state, Side.X).Count, Is.EqualTo(3), "two of them on the last board");
            Assert.That(NearWins.Closest(state, Side.X).Select(Place), Is.EqualTo(new[] { "3:9", "4:9" }));
            Assert.That(NearWins.Closest(state, Side.O), Is.Empty);
        }

        /// <summary>Every place where a side can win is there once. What is easier to do comes first, and rows that wait only when there is no other.</summary>
        [Test]
        public void Closest_LeavesNoPlaceOut()
        {
            var (jumps, waiting, several) = (0, 0, 0);
            foreach (var state in Positions.Value)
                foreach (var side in new[] { Side.X, Side.O })
                {
                    var near = NearWins.Of(state, side);
                    var all = near.Count > 0 ? near : NearWins.Waiting(state, side);
                    var closest = NearWins.Closest(state, side);
                    Assert.That(closest.Select(Place), Is.EquivalentTo(all.Select(Place).Distinct()), GameRecord.Write(state));
                    var ranks = closest.Select(n => (IsJump(n) ? 10 : 0) + n.Missing.Count).ToList();
                    Assert.That(ranks, Is.Ordered, GameRecord.Write(state));
                    foreach (var line in closest)
                        Assert.That(line.Missing.Count, Is.EqualTo(all.Where(n => Place(n) == Place(line)).Min(n => n.Missing.Count)), GameRecord.Write(state));
                    if (closest.Any(IsJump)) jumps++;
                    if (near.Count == 0 && all.Count > 0) waiting++;
                    if (closest.Count > 1) several++;

                    bool IsJump(NearWin line) => state.JumpCost(line.Missing[0].Timeline, line.Missing[0].Board) > 0;
                }
            Assert.That(new[] { jumps, waiting, several }, Is.All.GreaterThan(10));
        }

        [Test]
        public void FinishedGame_HasNoNearWins()
        {
            var state = TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed + ", 0 8 3 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(NearWins.Of(state, Side.X), Is.Empty);
            Assert.That(NearWins.Of(state, Side.O), Is.Empty);
        }

        /// <summary>Every position of 60 games: the bot plays the even ones, the odd ones are random.</summary>
        internal static readonly Lazy<GameState[]> Positions = new Lazy<GameState[]>(() =>
            ParallelEnumerable.Range(0, 60).SelectMany(PositionsOfGame).ToArray());

        static IEnumerable<GameState> PositionsOfGame(int seed)
        {
            var bot = new Bot(seed);
            var random = new Random(seed);
            for (var state = GameState.Start(TestGame.OneTimeline); state.Result == GameResult.InProgress;
                state = state.TryApply(seed % 2 == 0 ? bot.Choose(state) : RandomPlayTests.Pick(state, random)).State)
                yield return state;
        }

        [Test]
        public void NearWins_MatchTheLab()
        {
            int across = 0, twoStones = 0;
            Parallel.ForEach(Positions.Value, state =>
            {
                foreach (var side in new[] { Side.X, Side.O })
                {
                    var present = state.PresentNumber!.Value;
                    var last = side == state.ToMove ? present : present + 1;
                    var expected = Threats.Of(state, side).Where(t => Threats.IsReady(state, t, present, last)).Select(t => Describe(
                        t.Second >= 0, CellsOf(t.Cells),
                        OnBoard(t.First, t.MissingOnFirst).Concat(t.Second < 0 ? new string[0] : OnBoard(t.Second, t.MissingOnSecond))));

                    var lines = NearWins.Of(state, side)
                        .Where(n => n.Missing.All(m => m.Board == TestGame.Timeline(state, m.Timeline).Latest.Number)).ToList();
                    var actual = lines.Select(n => Describe(IsAcross(n), n.Cells.Select(c => c.Cell), n.Missing.Select(Name)));

                    if (!Sorted(actual).SequenceEqual(Sorted(expected)))
                        Assert.Fail($"{side}: found {string.Join(" / ", actual)}\nbut the lab finds {string.Join(" / ", expected)}\n{GameRecord.Write(state)}");
                    Interlocked.Add(ref across, lines.Count(IsAcross));
                    Interlocked.Add(ref twoStones, lines.Count(n => n.Missing.Count == 2));
                }

                IEnumerable<string> OnBoard(int index, Bits cells) =>
                    CellsOf(cells).Select(c => Name(new Spot(state.Timelines[index].Id, state.Timelines[index].Latest.Number, c)));
            });

            // Guards against games that never reach the interesting positions.
            Assert.That(across, Is.GreaterThanOrEqualTo(200));
            Assert.That(twoStones, Is.GreaterThanOrEqualTo(100));

            static bool IsAcross(NearWin line) => line.Cells.Select(c => c.Timeline).Distinct().Count() == 2;

            static string Describe(bool isAcross, IEnumerable<Cell> cells, IEnumerable<string> missing) =>
                $"{(isAcross ? "across" : "one board")} {string.Join("", cells.OrderBy(Bits.Index))} needs {string.Join(" ", Sorted(missing))}";

            static IEnumerable<Cell> CellsOf(Bits cells)
            {
                for (; cells.Any; cells = cells.WithoutFirst()) yield return cells.FirstCell();
            }

            static IEnumerable<string> Sorted(IEnumerable<string> texts) => texts.OrderBy(t => t, StringComparer.Ordinal);
        }

        [Test]
        public void NearWins_FinishTheGame()
        {
            int now = 0, byJumping = 0;
            Parallel.ForEach(Positions.Value, state =>
            {
                var side = state.ToMove!.Value;
                foreach (var spot in NearWins.Of(state, side).Where(n => n.Missing.Count == 1).Select(n => n.Missing[0]))
                {
                    var next = state.TryApply(new Move(spot.Timeline, spot.Board, spot.Cell));
                    if (next.State.WinningLine?.Side != side) Assert.Fail($"{Name(spot)} gives {next.Error}, no win\n{GameRecord.Write(state)}");
                    if (state.JumpCost(spot.Timeline, spot.Board) > 0) Interlocked.Increment(ref byJumping);
                    else Interlocked.Increment(ref now);
                }
            });
            Assert.That(now, Is.GreaterThan(20));
            Assert.That(byJumping, Is.GreaterThan(5));
        }

        /// <summary>The lab looks only at the latest boards, so here every free cell of the old ones is tried.</summary>
        [Test]
        public void NearWins_OnOldBoards_AreAllThereForBothSides()
        {
            int ofTheOther = 0, withTheLastEnergy = 0;
            Parallel.ForEach(Positions.Value, state =>
            {
                foreach (var side in new[] { Side.X, Side.O })
                {
                    var expected = new List<string>();
                    foreach (var timeline in state.Timelines)
                        foreach (var board in timeline.Boards.Where(b => b != timeline.Latest && GameState.MoverOf(b.Number) == side))
                        {
                            var cost = state.JumpCost(timeline.Id, board.Number);
                            if (cost > state.Energy(side)) continue;
                            for (var x = -board.Radius; x <= board.Radius; x++)
                                for (var y = -board.Radius; y <= board.Radius; y++)
                                {
                                    if (board[new Cell(x, y)] != null || !MakesFive(board, x, y, side)) continue;
                                    expected.Add(Name(new Spot(timeline.Id, board.Number, new Cell(x, y))));
                                    if (side != state.ToMove) Interlocked.Increment(ref ofTheOther);
                                    if (cost == state.Energy(side)) Interlocked.Increment(ref withTheLastEnergy);
                                }
                        }
                    var actual = NearWins.Of(state, side).Select(n => n.Missing[0])
                        .Where(m => m.Board != TestGame.Timeline(state, m.Timeline).Latest.Number).Select(Name).Distinct();
                    if (!actual.OrderBy(n => n).SequenceEqual(expected.OrderBy(n => n)))
                        Assert.Fail($"{side}: found {string.Join(" ", actual)}, but these win: {string.Join(" ", expected)}\n{GameRecord.Write(state)}");
                }
            });
            Assert.That(ofTheOther, Is.GreaterThan(20));
            Assert.That(withTheLastEnergy, Is.GreaterThan(3));

            static bool MakesFive(Board board, int x, int y, Side side) => new[] { (1, 0), (0, 1), (1, 1), (1, -1) }.Any(d =>
            {
                int Count(int sign) => Enumerable.Range(1, 4).TakeWhile(i => board[new Cell(x + sign * i * d.Item1, y + sign * i * d.Item2)]?.Side == side).Count();
                return Count(1) + Count(-1) >= 4;
            });
        }

        /// <summary>After a jump the present is somewhere else, but what was nearly won stays nearly won.</summary>
        [Test]
        public void AFourOnAWaitingBoard_IsStillThere()
        {
            var state = TestGame.PlayWith("6,1,1", "6,1,1", "0 0 0 0, 0 1 -3 3, 0 2 1 0, 0 3 -2 3, 0 4 3 -3, 0 5 -1 3, 0 6 2 -3, 0 7 0 3");
            Assert.That(NearWins.Of(state, Side.O).Select(n => Name(n.Missing[0])), Is.EqualTo(new[] { "0:8(1, 3)" }));
            Assert.That(NearWins.Waiting(state, Side.O), Is.Empty);

            var after = state.TryApply(Move.Parse("0 0 3 3")).State;
            Assert.That(NearWins.Of(after, Side.O), Is.Empty);
            var waiting = NearWins.Waiting(after, Side.O).Single();
            Assert.That((Name(waiting.Missing.Single()), waiting.Due), Is.EqualTo(("0:8(1, 3)", 8)));
        }

        [Test]
        public void WaitingLines_AreExactlyTheOnesThatAreNotNear()
        {
            var fours = 0;
            Parallel.ForEach(Positions.Value, state =>
            {
                foreach (var side in new[] { Side.X, Side.O })
                {
                    var last = state.PresentNumber!.Value + (side == state.ToMove ? 0 : 1);
                    var waiting = NearWins.Waiting(state, side);
                    if (waiting.Any(n => n.Due <= last)) Assert.Fail($"not waiting\n{GameRecord.Write(state)}");
                    foreach (var timeline in state.Timelines.Where(t => t.Latest.Number > last))
                    {
                        var expected = Windows.On(timeline.Latest.Radius).Where(w => w.Count(c => timeline.Latest[c]?.Side == side) == 4 && w.Any(c => timeline.Latest[c] == null))
                            .Select(w => Name(new Spot(timeline.Id, timeline.Latest.Number, w.Single(c => timeline.Latest[c] == null))));
                        var actual = waiting.Where(n => n.Cells.All(c => c.Timeline == timeline.Id)).Select(n => Name(n.Missing.Single()));
                        if (!expected.OrderBy(n => n).SequenceEqual(actual.OrderBy(n => n))) Assert.Fail($"{side} on timeline {timeline.Id}\n{GameRecord.Write(state)}");
                        Interlocked.Add(ref fours, actual.Count());
                    }
                }
            });
            Assert.That(fours, Is.GreaterThan(20));
        }

        [Test]
        public void JumpCost_IsWhatAJumpCosts()
        {
            var state = TestGame.Play(TestGame.Ten);
            Assert.That(new[] { 0, 2, 8, 10, 11 }.Select(board => state.JumpCost(0, board)), Is.EqualTo(new int?[] { 5, 4, 1, 0, null }));
            Assert.That(state.JumpCost(1, 0), Is.Null);
        }
    }
}
