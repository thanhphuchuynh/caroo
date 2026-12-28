using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>
    /// Thinks some turns ahead: a stone is as good as what is left of it after the best answer, which may also go back in time. It
    /// looks at the few cells of a board that matter most, and at a position that goes on it takes a quick look.
    /// </summary>
    sealed class Lookahead
    {
        /// <summary>More than any position that is still open is worth.</summary>
        const double Won = 1e9;

        /// <summary>
        /// How many cells of a board are tried, and how many jumps. A jump comes after the best plain cells: mostly one of those
        /// is right, and then the jumps need no long look.
        /// </summary>
        const int Cells = 8, Jumps = 2, JumpsAfter = 3;

        /// <summary>A stone that takes longer than this many positions is looked at less deeply. Counted, so results repeat.</summary>
        const long MostPositions = 60_000;

        /// <summary>One processor is left for everything else that goes on in the app.</summary>
        static readonly ParallelOptions threads = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) };

        readonly Glance glance = new Glance();
        long left;

        Lookahead()
        {
        }

        /// <summary>The best of these stones. The same ones give the same answer, however many threads there are.</summary>
        /// <param name="after">The game after each of them, the most promising first.</param>
        /// <param name="turns">How many turns to think, with the one of these stones.</param>
        /// <returns>The place in the list.</returns>
        public static int Best(IReadOnlyList<GameState> after, Side side, int turns)
        {
            // The first one is worked out. Of the others it is only asked whether they are better, which is much quicker.
            var values = new double[after.Count];
            var first = values[0] = new Lookahead().Value(after[0], side, turns, double.NegativeInfinity);
            Parallel.For(1, after.Count, threads, i => values[i] = new Lookahead().Value(after[i], side, turns, first));

            var best = 0;
            for (var i = 1; i < values.Length; i++)
                if (values[i] > values[best]) best = i;
            return best;
        }

        /// <param name="least">What is not better than this may be said to be anything up to it.</param>
        double Value(GameState after, Side side, int turns, double least)
        {
            if (after.ToMove == null) return after.WinningLine == null ? 0 : Won + turns;
            left = MostPositions;
            var value = Look(turns - 1);
            if (left > 0) return value;
            left = MostPositions / 4;
            return Look(Math.Min(turns - 1, 2));

            double Look(int more) => after.ToMove == side ? Search(after, more, least, double.PositiveInfinity) : -Search(after, more, double.NegativeInfinity, -least);
        }

        /// <summary>What the position is worth for the side to move, when both sides play the best of what is looked at.</summary>
        double Search(GameState state, int turns, double least, double most)
        {
            left--;
            var side = state.ToMove!.Value;
            // A win that comes sooner is worth more, and a loss that comes later costs less.
            if (Threats.WinningMove(state) != null) return Won + turns;
            if (turns == 0 || left <= 0) return Glance.Of(state, side);

            var best = double.NegativeInfinity;
            foreach (var move in Moves(state, side))
            {
                var result = state.TryApply(move);
                if (result.Error != MoveError.None) continue;
                var next = result.State;
                var value = next.ToMove == null ? 0 : next.ToMove == side ? Search(next, turns, least, most) : -Search(next, turns - 1, -most, -least);
                best = Math.Max(best, value);
                least = Math.Max(least, value);
                if (least >= most || left <= 0) break;
            }
            return best;
        }

        /// <summary>The order of the boards of a turn does not matter, so only the first one is looked at, and the old boards.</summary>
        List<Move> Moves(GameState state, Side side)
        {
            var due = state.Timelines.First(t => t.Id == state.PlayableTimelines[0]);
            var moves = Promising(due, due.Latest, 0).OrderByDescending(m => m.Worth).Take(Cells).Select(m => m.Move).ToList();
            // What stops a row that a jump of the other side finishes by moves that happen again. No glance at the boards shows it.
            if (due == state.NextToJump(side.Opponent()))
            {
                var free = due.FreeCells(due.Latest);
                foreach (var cell in state.EchoWins(side.Opponent()).SelectMany(w => w.Line.Cells).Select(c => c.Cell).Distinct())
                    if ((free & Bits.Of(cell)).Any) moves.Insert(0, new Move(due.Id, due.Latest.Number, cell));
            }
            var jumps = new List<(Move Move, int Worth)>();
            foreach (var (timeline, board) in Threats.Past(state, side)) jumps.AddRange(Promising(timeline, board, Glance.MakesFour));
            if (jumps.Count > 0) moves.InsertRange(Math.Min(JumpsAfter, moves.Count), jumps.OrderByDescending(m => m.Worth).Take(Jumps).Select(m => m.Move));
            return moves;

            List<(Move Move, int Worth)> Promising(Timeline timeline, Board board, int atLeast)
            {
                var worth = glance.Cells(state, timeline, board);
                var found = new List<(Move, int)>();
                for (var cells = timeline.FreeCells(board); cells.Any; cells = cells.WithoutFirst())
                    if (worth[cells.FirstIndex()] >= atLeast) found.Add((new Move(timeline.Id, board.Number, cells.FirstCell()), worth[cells.FirstIndex()]));
                return found;
            }
        }
    }
}
