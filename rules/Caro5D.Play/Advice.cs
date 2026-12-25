using System;
using System.Collections.Generic;
using Caro5D.Rules;

namespace Caro5D.Play
{
    public enum AdviceKind { Wins, Holds, Unsure }

    /// <summary>What the Magnifier shows: the stones to play now.</summary>
    public sealed class Advice
    {
        const int Turns = 2;

        public AdviceKind Kind { get; }

        /// <summary>The rest of the turn of the side to move, in the order to play it. At least one stone.</summary>
        public IReadOnlyList<Move> Moves { get; }

        internal Advice(AdviceKind kind, IReadOnlyList<Move> moves) => (Kind, Moves) = (kind, moves);

        /// <summary>
        /// The stones of a win by force, if the search for a strike finds one. Else a turn after which the other side has no
        /// such win: the one of the hard level when it holds, because that is a turn somebody would play, or the first one
        /// that the review of a lost game would find. Else the turn of the hard level, and the kind says that nothing is known.
        /// </summary>
        /// <param name="budget">How many moves each search may try.</param>
        public static Advice For(GameState state, long budget = 600_000)
        {
            if (!(state.ToMove is Side side)) throw new ArgumentException("Nobody is to move.", nameof(state));

            // The search is asked again after every stone of the turn, because it only names the first stone of a win. That is
            // the first win it comes across, which may go back in time for nothing and put stones in a corner. The hard level
            // looks for a win that a person can follow, so its stone is shown whenever the win is still there after it.
            var winning = new List<Move>();
            for (var now = state; now.ToMove == side;)
            {
                var search = new StrikeSearch(budget);
                if (search.Attack(now, Turns) != Verdict.Win) break;
                var natural = OfHardLevel(now);
                winning.Add(StillWins(now.TryApply(natural).State, side, budget) ? natural : search.FirstMove!);
                now = now.TryApply(winning[winning.Count - 1]).State;
            }
            if (winning.Count > 0) return new Advice(AdviceKind.Wins, winning);

            var hard = new List<Move>();
            var after = state;
            while (after.ToMove == side)
            {
                hard.Add(OfHardLevel(after));
                after = after.TryApply(hard[hard.Count - 1]).State;
            }
            var holds = after.ToMove == null || new StrikeSearch(budget).Attack(after, Turns) == Verdict.No;
            if (holds) return new Advice(AdviceKind.Holds, hard);

            var better = Review.Better(state, side.Opponent(), budget);
            return better.Count > 0 ? new Advice(AdviceKind.Holds, better) : new Advice(AdviceKind.Unsure, hard);
        }

        static Move OfHardLevel(GameState state) => new Bot(state.History.Count, Level.Hard).Choose(state);

        /// <summary>True when the side has won, or still wins by force in what is left of its two turns.</summary>
        static bool StillWins(GameState state, Side side, long budget)
        {
            if (state.ToMove == null) return state.WinningLine?.Side == side;
            var search = new StrikeSearch(budget);
            return (state.ToMove == side ? search.Attack(state, Turns) : search.Hold(state, side, Turns - 1)) == Verdict.Win;
        }
    }
}
