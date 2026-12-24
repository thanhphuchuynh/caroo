using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>
    /// The latest boards of two neighbouring timelines, laid over each other. A row over both of them is then one straight row.
    /// </summary>
    public sealed class Overlay
    {
        public int Lower { get; }
        public int Upper => Lower + 1;

        /// <summary>The rows over both boards that a side can finish in its next turn.</summary>
        public IReadOnlyList<NearWin> Rows { get; }

        /// <summary>The row over both boards that won the game, or null.</summary>
        public Line? Win { get; }

        Overlay(GameState state, int lower, IEnumerable<NearWin> rows)
        {
            Lower = lower;
            Rows = rows.Where(r => LiesOn(r.Cells.Select(c => c.Timeline))).ToList();
            Win = state.WinningLine is Line win && LiesOn(win.Cells.Select(c => c.Timeline)) ? win : null;
        }

        bool LiesOn(IEnumerable<int> timelines) => timelines.Distinct().OrderBy(id => id).SequenceEqual(new[] { Lower, Upper });

        /// <summary>Every pair of neighbours. A row that won comes first, then the ones that need the fewest stones.</summary>
        public static IReadOnlyList<Overlay> Of(GameState state)
        {
            var rows = NearWins.Of(state, Side.X).Concat(NearWins.Of(state, Side.O)).ToList();
            return state.Timelines.Take(state.Timelines.Count - 1).Select(t => new Overlay(state, t.Id, rows))
                .OrderBy(o => o.Win != null ? 0 : o.Rows.Select(r => r.Missing.Count).DefaultIfEmpty(3).Min()).ToList();
        }
    }
}
