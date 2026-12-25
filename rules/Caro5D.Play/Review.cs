using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>Where a lost game slipped away.</summary>
    public sealed class Slip
    {
        /// <summary>The start of the loser's turn that let the game go.</summary>
        public GameState Before { get; }

        /// <summary>A whole turn that would have held, one stone for each board to play, or nothing when none was found.</summary>
        public IReadOnlyList<Move> Better { get; }

        /// <summary>The number of the boards that were played in that turn.</summary>
        public int Board => Before.PresentNumber!.Value;

        internal Slip(GameState before, IReadOnlyList<Move> better) => (Before, Better) = (before, better);
    }

    /// <summary>
    /// Looks at a game that somebody lost: from which of the loser's turns on could the winner force the win? It is the
    /// search for a strike that says so, and that sees two turns ahead. Before that turn the game may have been worse than it
    /// looked, but nothing was decided as far as this search can tell.
    /// </summary>
    public static class Review
    {
        /// <summary>No game is looked at further back than this many turns of the loser.</summary>
        const int MostTurns = 6;
        const int Turns = 2;

        /// <summary>Null when nobody won, or when the loser never had a turn.</summary>
        /// <param name="budget">How many moves each search may try.</param>
        public static Slip? Find(GameState end, long budget = 600_000)
        {
            if (!(end.WinningLine?.Side is Side winner)) return null;

            var starts = new List<GameState>();
            var state = GameState.Start(end.Setup);
            Side? mover = null;
            foreach (var move in end.History)
            {
                if (state.ToMove != mover && state.ToMove != winner) starts.Add(state);
                mover = state.ToMove;
                state = state.TryApply(move).State;
            }
            if (starts.Count == 0) return null;

            // Back from the end, past every turn that began with the game already lost.
            var slipped = starts.Count - 1;
            var oldest = System.Math.Max(0, starts.Count - MostTurns);
            while (slipped > oldest && new StrikeSearch(budget).Hold(starts[slipped], winner, Turns) == Verdict.Win) slipped--;
            return new Slip(starts[slipped], Better(starts[slipped], winner, budget));
        }

        /// <summary>
        /// One stone after the other: the first ordinary one after which the winner has no strike. Cells on the winner's
        /// threats are tried first, because that is where a stone can stop something.
        /// </summary>
        internal static IReadOnlyList<Move> Better(GameState before, Side winner, long budget)
        {
            var search = new StrikeSearch(budget);
            var turn = new List<Move>();
            var state = before;
            while (state.ToMove == winner.Opponent())
            {
                Bits threatened = default;
                foreach (var threat in Threats.Of(state, winner)) threatened |= threat.Cells;

                GameState? held = null;
                foreach (var onThreat in new[] { true, false })
                {
                    foreach (var timeline in state.Timelines)
                    {
                        if (held != null || !state.PlayableTimelines.Contains(timeline.Id)) continue;
                        var free = timeline.FreeCells(timeline.Latest);
                        for (var cells = onThreat ? free & threatened : free.Without(threatened); cells.Any && held == null; cells = cells.WithoutFirst())
                        {
                            var next = state.TryApply(new Move(timeline.Id, timeline.Latest.Number, cells.FirstCell()));
                            if (next.Error != MoveError.None) continue;
                            var verdict = next.State.ToMove == null ? Verdict.No
                                : next.State.ToMove == winner ? search.Attack(next.State, Turns) : search.Hold(next.State, winner, Turns);
                            if (verdict == Verdict.OutOfBudget) return new Move[0];
                            if (verdict == Verdict.No) held = next.State;
                        }
                    }
                }
                if (held == null) return new Move[0];
                turn.Add(held.History[held.History.Count - 1]);
                state = held;
            }
            return turn;
        }
    }
}
