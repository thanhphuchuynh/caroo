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

            // The search is asked again after every stone of the turn: it only names the first stone of a win.
            var winning = new List<Move>();
            for (var now = state; now.ToMove == side;)
            {
                var search = new StrikeSearch(budget);
                if (search.Attack(now, Turns) != Verdict.Win) break;
                winning.Add(search.FirstMove!);
                now = now.TryApply(search.FirstMove!).State;
            }
            if (winning.Count > 0) return new Advice(AdviceKind.Wins, winning);

            var hard = new List<Move>();
            var after = state;
            while (after.ToMove == side)
            {
                hard.Add(new Bot(after.History.Count, Level.Hard).Choose(after));
                after = after.TryApply(hard[hard.Count - 1]).State;
            }
            if (after.ToMove == null || new StrikeSearch(budget).Attack(after, Turns) == Verdict.No) return new Advice(AdviceKind.Holds, hard);

            var better = Review.Better(state, side.Opponent(), budget);
            return better.Count > 0 ? new Advice(AdviceKind.Holds, better) : new Advice(AdviceKind.Unsure, hard);
        }
    }
}
