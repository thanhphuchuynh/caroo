using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Caro5D.Play;
using Caro5D.Rules;

namespace Caro5D.Lab
{
    /// <summary>Looks for puzzles in games of the easy level against itself, in which every fifth stone is a random one.</summary>
    static class Mine
    {
        const long QuickBudget = 60_000, WayBudget = 300_000;

        public sealed class Candidate
        {
            public GameState Start { get; }

            /// <summary>How many first stones of X still win in time. The fewer, the less there is to guess.</summary>
            public int Ways { get; }

            /// <summary>Those first stones.</summary>
            public IReadOnlyList<Move> Firsts { get; }

            public int Stones => Mine.Stones(Start);

            public Candidate(GameState start, IReadOnlyList<Move> firsts) => (Start, Firsts, Ways) = (start, firsts, firsts.Count);
        }

        static int Stones(GameState state) => state.Timelines.Sum(t => t.Latest.Stones.Count());

        /// <summary>What X holds in game i: nothing, or only what the group is about. O never has anything.</summary>
        static GameSetup SetupOf(PuzzleGroup group, int i)
        {
            var nothing = new PlayerSetup(0, 0, 0);
            var isRotate = group == PuzzleGroup.Cards && i % 2 == 1;
            var x = group == PuzzleGroup.Past ? new PlayerSetup(1 + i % 2, 0, 0)
                : group == PuzzleGroup.Cards ? new PlayerSetup(0, isRotate ? 0 : 1, isRotate ? 1 : 0)
                : nothing;
            // A row over two boards needs two, and so does a rotation.
            var timelines = group == PuzzleGroup.Join || isRotate ? 2 : 1 + i / 2 % 2;
            return new GameSetup(x, nothing, timelines);
        }

        /// <summary>The positions with 6 to 16 stones that fit the group, those with the fewest right first stones first. Game i is the same every time.</summary>
        public static IReadOnlyList<Candidate> Candidates(PuzzleGroup group, int games, int threads)
        {
            var found = new ConcurrentDictionary<string, Candidate>();
            Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
            {
                var (x, o, chance) = (new Bot(2 * i + 1, Level.Easy), new Bot(2 * i + 2, Level.Easy), new Random(i));
                var state = GameState.Start(SetupOf(group, i));
                Side? mover = null;
                while (state.Result == GameResult.InProgress)
                {
                    var side = state.ToMove!.Value;
                    if (side == Side.X && mover != Side.X && Stones(state) >= 6 && Stones(state) <= 16 && MayFit(group, state) && Puzzles.Fits(group, state))
                        found.TryAdd(string.Join(",", state.History), new Candidate(state, Ways(group, state)));
                    mover = side;

                    var move = (side == Side.X ? x : o).Choose(state);
                    if (chance.Next(5) == 0)
                    {
                        var timeline = state.Timelines.First(t => state.PlayableTimelines.Contains(t.Id));
                        var free = Enumerable.Range(0, 121).Select(Bits.CellAt).Where(c => timeline.Latest.Contains(c) && timeline.Latest[c] == null).ToList();
                        move = new Move(timeline.Id, timeline.Latest.Number, free[chance.Next(free.Count)]);
                    }
                    state = state.TryApply(move).State;
                }
            });
            return found.Values.OrderBy(c => c.Ways).ThenBy(c => c.Stones).ThenBy(c => string.Join(",", c.Start.History)).ToList();
        }

        /// <summary>A quick look that is right most of the time, before the thorough one.</summary>
        static bool MayFit(PuzzleGroup group, GameState state)
        {
            var winsNow = Threats.WinningMove(state) != null;
            return group == PuzzleGroup.Join ? winsNow : !winsNow && new StrikeSearch(QuickBudget).Attack(state, 2) == Verdict.Win;
        }

        static IReadOnlyList<Move> Ways(PuzzleGroup group, GameState state)
        {
            var turns = Puzzles.TurnsOf(group);
            var ways = new List<Move>();
            foreach (var move in state.LegalMoves())
            {
                var next = state.TryApply(move).State;
                var search = new StrikeSearch(WayBudget, Defence.Full);
                if (next.WinningLine?.Side == Side.X
                    || (next.ToMove == Side.X ? search.Attack(next, turns) : turns > 1 ? search.Hold(next, Side.X, turns - 1) : Verdict.No) == Verdict.Win) ways.Add(move);
            }
            return ways;
        }

        /// <summary>The latest boards as text, to choose by eye. Small letters are inherited stones.</summary>
        public static string Show(GameState state)
        {
            var text = new StringBuilder();
            foreach (var timeline in state.Timelines)
            {
                var board = timeline.Latest;
                text.AppendLine($"  timeline {timeline.Id}, board {board.Number}{(state.PlayableTimelines.Contains(timeline.Id) ? "" : " (waits)")}");
                for (var y = -board.Radius; y <= board.Radius; y++)
                {
                    text.Append("    ");
                    for (var x = -board.Radius; x <= board.Radius; x++)
                    {
                        var stone = board[new Cell(x, y)];
                        var mark = stone == null ? '.' : stone.Value.Side == Side.X ? 'X' : 'O';
                        text.Append(stone != null && stone.Value.Timeline != timeline.Id ? char.ToLowerInvariant(mark) : mark).Append(' ');
                    }
                    text.AppendLine();
                }
            }
            return text.ToString();
        }
    }
}
