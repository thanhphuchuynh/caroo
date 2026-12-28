using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>Five stones of one side in a row on two boards that lie over each other, and why they do not win.</summary>
    public sealed class Five
    {
        public Side Side { get; }
        public IReadOnlyList<Cell> Cells { get; }
        public Obstacle Obstacle { get; }

        Five(Side side, IReadOnlyList<Cell> cells, Obstacle obstacle)
        {
            Side = side;
            Cells = cells;
            Obstacle = obstacle;
        }

        /// <summary>The one that is closest to winning, or null when there is none.</summary>
        internal static Five? On(Timeline lower, Timeline upper)
        {
            var found = new List<Five>();
            foreach (var cells in Windows.On(Math.Max(lower.Latest.Radius, upper.Latest.Radius)))
                foreach (var side in new[] { Side.X, Side.O })
                {
                    bool Has(Timeline timeline, Cell cell) => timeline.Latest[cell]?.Side == side;
                    bool IsEnemy(Timeline timeline, Cell cell) => timeline.Latest[cell]?.Side == side.Opponent();

                    // Three side by side on one board and the other two on the other one.
                    bool IsSplit(Func<Timeline, Cell, bool> counts) => new[] { 2, 3 }.Any(first =>
                        cells.Select((c, i) => counts(i < first ? lower : upper, c)).All(b => b) || cells.Select((c, i) => counts(i < first ? upper : lower, c)).All(b => b));

                    // Five on one board alone won the game, and the other board has nothing to do with it.
                    if (!cells.All(c => Has(lower, c) || Has(upper, c)) || cells.All(c => Has(lower, c)) || cells.All(c => Has(upper, c))) continue;
                    found.Add(new Five(side, cells, !IsSplit(Has) ? Obstacle.Split : cells.Any(c => IsEnemy(lower, c) || IsEnemy(upper, c)) ? Obstacle.Blocked : Obstacle.Inherited));
                }
            return found.OrderBy(f => f.Obstacle).FirstOrDefault();
        }
    }

    /// <summary>
    /// The latest boards of two neighbouring timelines, laid over each other. A row over both of them is then one straight row.
    /// </summary>
    public sealed class Overlay
    {
        public int Lower { get; }
        public int Upper { get; }

        /// <summary>The rows over both boards that a side can finish in its next turn.</summary>
        public IReadOnlyList<NearWin> Rows { get; }

        /// <summary>The ones that also need a board which the present has not reached yet.</summary>
        public IReadOnlyList<NearWin> Waiting { get; }

        /// <summary>Five in a row that everybody will ask about, or null when there is none or when they win.</summary>
        public Five? Five { get; }

        /// <summary>The row over both boards that won the game, or null.</summary>
        public Line? Win { get; }

        Overlay(GameState state, int index, IEnumerable<NearWin> rows, IEnumerable<NearWin> waiting)
        {
            (Lower, Upper) = (state.Timelines[index].Id, state.Timelines[index + 1].Id);
            // What a jump would make happen again is not on these two boards yet.
            Rows = rows.Where(r => !r.IsEcho && LiesOn(r.Cells.Select(c => c.Timeline))).ToList();
            Waiting = waiting.Where(r => LiesOn(r.Cells.Select(c => c.Timeline))).ToList();
            Win = state.WinningLine is Line win && LiesOn(win.Cells.Select(c => c.Timeline)) ? win : null;
            Five = Win != null ? null : Play.Five.On(state.Timelines[index], state.Timelines[index + 1]);
        }

        bool LiesOn(IEnumerable<int> timelines) => timelines.Distinct().OrderBy(id => id).SequenceEqual(new[] { Lower, Upper });

        /// <summary>Every pair of neighbours. A row that won comes first, then the ones that need the fewest stones.</summary>
        public static IReadOnlyList<Overlay> Of(GameState state)
        {
            var rows = NearWins.Of(state, Side.X).Concat(NearWins.Of(state, Side.O)).ToList();
            var waiting = NearWins.Waiting(state, Side.X).Concat(NearWins.Waiting(state, Side.O)).ToList();
            return Enumerable.Range(0, state.Timelines.Count - 1).Select(i => new Overlay(state, i, rows, waiting)).OrderBy(Rank).ToList();

            static int Rank(Overlay o) => o.Win != null ? 0
                : o.Rows.Count > 0 ? o.Rows.Min(r => r.Missing.Count)
                : o.Waiting.Count > 0 ? 2 + o.Waiting.Min(r => r.Missing.Count)
                : o.Five != null ? 5 : 6;
        }
    }
}
