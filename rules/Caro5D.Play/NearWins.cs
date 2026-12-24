using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>A line that needs one more stone, or one more on each of two boards.</summary>
    public sealed class NearWin
    {
        public Side Side { get; }

        /// <summary>The five cells, in order.</summary>
        public IReadOnlyList<Spot> Cells { get; }

        /// <summary>One cell, or one on each of two boards.</summary>
        public IReadOnlyList<Spot> Missing { get; }

        /// <summary>The number of the board that has to be played last.</summary>
        public int Due => Missing.Max(m => m.Board);

        internal NearWin(Side side, IReadOnlyList<Spot> cells, IReadOnlyList<Spot> missing)
        {
            Side = side;
            Cells = cells;
            Missing = missing;
        }
    }

    public static class NearWins
    {
        /// <summary>Every line the side can finish in its next turn if nobody stops it. Empty when the game is over.</summary>
        public static IReadOnlyList<NearWin> Of(GameState state, Side side)
        {
            return Reach(state, side) is int last ? Find(state, side, last, canJump: true) : new List<NearWin>();
        }

        /// <summary>
        /// The lines on boards that the present has not reached yet. They cannot be finished next turn, but they do not go away
        /// either.
        /// </summary>
        public static IReadOnlyList<NearWin> Waiting(GameState state, Side side) =>
            Reach(state, side) is int last ? Find(state, side, int.MaxValue, canJump: false).Where(n => n.Due > last).ToList() : new List<NearWin>();

        /// <summary>
        /// Where the side is closest to winning: for each board, or pair of boards, the line that needs the fewest stones. The
        /// lines that it can finish in its next turn, those that need a jump last, or else the ones that wait.
        /// </summary>
        public static IReadOnlyList<NearWin> Closest(GameState state, Side side)
        {
            var near = Of(state, side);
            return (near.Count > 0 ? near : Waiting(state, side)).OrderBy(n => IsJump(state, n)).ThenBy(n => n.Missing.Count).ThenBy(n => n.Due)
                .GroupBy(n => (First: n.Cells.Min(c => (c.Timeline, c.Board)), Last: n.Cells.Max(c => (c.Timeline, c.Board)))).Select(g => g.First()).ToList();
        }

        /// <summary>True when the line is finished on an old board.</summary>
        internal static bool IsJump(GameState state, NearWin line) => state.JumpCost(line.Missing[0].Timeline, line.Missing[0].Board) > 0;

        /// <summary>True when the present has not reached the line yet. An old board never waits, also when it is ahead of the present.</summary>
        internal static bool IsWaiting(GameState state, NearWin line) => !IsJump(state, line) && line.Due > Reach(state, line.Side);

        /// <summary>The highest number of a board that this side can play in its next turn, or null when the game is over.</summary>
        static int? Reach(GameState state, Side side)
        {
            if (!(state.PresentNumber is int present) || state.ToMove == null) return null;

            // The other side plays after the boards that are due now have moved on, so it reaches one number further.
            return side == state.ToMove ? present : present + 1;
        }

        static List<NearWin> Find(GameState state, Side side, int last, bool canJump)
        {
            var found = new List<NearWin>();

            for (var i = 0; i < state.Timelines.Count; i++)
            {
                var timeline = state.Timelines[i];
                foreach (var board in timeline.Boards)
                    if (board == timeline.Latest ? board.Number <= last : canJump && CanJumpTo(timeline.Id, board.Number))
                        AddOnOneBoard(timeline.Id, board);

                if (i + 1 == state.Timelines.Count) break;
                AddAcross(timeline, state.Timelines[i + 1]);
                AddAcross(state.Timelines[i + 1], timeline);
            }
            return found;

            bool CanJumpTo(int timeline, int board) =>
                GameState.MoverOf(board) == side && state.JumpCost(timeline, board) <= state.Energy(side);

            void AddOnOneBoard(int timeline, Board board)
            {
                foreach (var cells in Windows.On(board.Radius))
                {
                    if (cells.Count(c => board[c]?.Side == side) != Windows.Length - 1) continue;
                    var gap = cells.Single(c => board[c]?.Side != side);
                    if (board[gap] == null) Add(cells.Select(c => new Spot(timeline, board.Number, c)), new Spot(timeline, board.Number, gap));
                }
            }

            // Lines that start on the first timeline and end on the second one.
            void AddAcross(Timeline first, Timeline second)
            {
                foreach (var cells in Windows.On(Math.Max(first.Latest.Radius, second.Latest.Radius)))
                {
                    if (cells.Any(c => IsEnemy(first.Latest[c]) || IsEnemy(second.Latest[c]))) continue;
                    AddSplit(first, second, cells, 2);
                    AddSplit(first, second, cells, 3);
                }
            }

            void AddSplit(Timeline first, Timeline second, Cell[] cells, int onFirst)
            {
                var missing = new List<Spot>();
                for (var i = 0; i < cells.Length; i++)
                {
                    var timeline = i < onFirst ? first : second;
                    if (timeline.Latest[cells[i]] is Stone stone)
                    {
                        if (stone.Timeline != timeline.Id) return; // inherited, and in the way of a stone that would count
                        continue;
                    }
                    if (!timeline.Latest.Contains(cells[i]) || timeline.Latest.Number > last) return;
                    if (missing.Any(m => m.Timeline == timeline.Id)) return;
                    missing.Add(On(timeline, cells[i]));
                }
                Add(cells.Select((c, i) => On(i < onFirst ? first : second, c)), missing.ToArray());
            }

            bool IsEnemy(Stone? stone) => stone is Stone other && other.Side != side;

            static Spot On(Timeline timeline, Cell cell) => new Spot(timeline.Id, timeline.Latest.Number, cell);

            void Add(IEnumerable<Spot> cells, params Spot[] missing) => found.Add(new NearWin(side, cells.ToArray(), missing));
        }
    }
}
