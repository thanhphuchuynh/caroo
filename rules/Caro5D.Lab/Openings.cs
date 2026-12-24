using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Caro5D.Play;
using Caro5D.Rules;

namespace Caro5D.Lab
{
    /// <summary>
    /// Looks for a forced win from the start of a game: a few quiet moves by the attacker, any ordinary moves, then a
    /// strike. The defender never jumps and plays no cards, which only helps the attacker, so a No also holds for a
    /// defender who may.
    /// </summary>
    sealed class Openings
    {
        readonly StrikeSearch strikes;
        readonly int turns;

        /// <summary>By quiet moves left: the reply that last saved the defender. It often does so again.</summary>
        readonly Dictionary<int, Cell> savingReplies = new Dictionary<int, Cell>();

        Openings(int turns, long budget)
        {
            this.turns = turns;
            strikes = new StrikeSearch(budget);
        }

        /// <summary>
        /// Can the side to move force a win with at most this many quiet moves before a strike of this many turns?
        /// Each first quiet move is a job with its own budget, so the result does not depend on the number of threads.
        /// </summary>
        public static (Verdict Verdict, Move? FirstMove, long Used) Attack(GameState state, int quiet, int turns, long budgetPerJob, int threads)
        {
            if (state.Timelines.Count != 1) throw new ArgumentException("An opening has one timeline.", nameof(state));

            var atOnce = new StrikeSearch(budgetPerJob);
            var verdict = atOnce.Attack(state, turns);
            if (verdict != Verdict.No || quiet == 0) return (verdict, atOnce.FirstMove, atOnce.Used);

            var moves = OrdinaryMoves(state).ToList();
            var jobs = new (Verdict Verdict, long Used)[moves.Count];
            Parallel.For(0, moves.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
            {
                var search = new Openings(turns, budgetPerJob);
                jobs[i] = (search.EveryReplyLoses(state.TryApply(moves[i]).State, quiet - 1), search.strikes.Used);
            });

            var used = atOnce.Used + jobs.Sum(j => j.Used);
            var winning = Array.FindIndex(jobs, j => j.Verdict == Verdict.Win);
            if (winning >= 0) return (Verdict.Win, moves[winning], used);
            return (jobs.Any(j => j.Verdict == Verdict.OutOfBudget) ? Verdict.OutOfBudget : Verdict.No, null, used);
        }

        Verdict Attack(GameState state, int quiet)
        {
            var verdict = strikes.Attack(state, turns);
            if (verdict != Verdict.No || quiet == 0) return verdict;
            foreach (var move in OrdinaryMoves(state))
            {
                verdict = EveryReplyLoses(state.TryApply(move).State, quiet - 1);
                if (verdict != Verdict.No) return verdict;
            }
            return Verdict.No;
        }

        Verdict EveryReplyLoses(GameState state, int quiet)
        {
            var replies = OrdinaryMoves(state);
            if (savingReplies.TryGetValue(quiet, out var saving)) replies = replies.OrderBy(m => m.Cell.Equals(saving) ? 0 : 1);
            foreach (var reply in replies)
            {
                var next = state.TryApply(reply).State;
                var verdict = next.Result == GameResult.InProgress ? Attack(next, quiet) : Verdict.No;
                if (verdict == Verdict.Win) continue;
                if (verdict == Verdict.No) savingReplies[quiet] = reply.Cell;
                return verdict;
            }
            return Verdict.Win;
        }

        static IEnumerable<Move> OrdinaryMoves(GameState state)
        {
            var timeline = state.Timelines[0];
            var board = timeline.Latest;
            for (var cells = timeline.FreeCells(board); cells.Any; cells = cells.WithoutFirst())
                yield return new Move(timeline.Id, board.Number, cells.FirstCell());
        }
    }
}
