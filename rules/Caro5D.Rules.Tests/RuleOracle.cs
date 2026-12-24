using System.Collections.Generic;
using System.Linq;

namespace Caro5D.Rules.Tests
{
    /// <summary>Slow answers that only use the public rules, to check the fast searches against.</summary>
    static class RuleOracle
    {
        /// <summary>
        /// Can the side to move win before its turn ends? Cards never help with that: expanding only adds empty cells,
        /// and a rotation may not finish a line and must hand the turn over.
        /// </summary>
        public static bool CanWinThisTurn(GameState state) =>
            WinsByPlacing(state, state.ToMove!.Value)
            || state.Timelines.Any(t => t.Boards.Take(t.Boards.Count - 1)
                .Any(b => Placings(state, t, b).Any(next => next.WinningLine != null)));

        /// <summary>
        /// Can the side to move win on its second turn, whatever ordinary move the opponent answers? Only for one timeline.
        /// </summary>
        public static bool WinsInTwo(GameState state)
        {
            var side = state.ToMove!.Value;
            return CanWinThisTurn(state)
                || state.LegalMoves().Any(move => FirstBoard(state.TryApply(move).State)
                    .All(reply => reply.ToMove == side && CanWinThisTurn(reply)));
        }

        // Every playable board is played before the turn ends, so their order does not matter.
        static bool WinsByPlacing(GameState state, Side side) =>
            FirstBoard(state).Any(next => next.WinningLine != null || (next.ToMove == side && WinsByPlacing(next, side)));

        static IEnumerable<GameState> FirstBoard(GameState state)
        {
            var timeline = TestGame.Timeline(state, state.PlayableTimelines[0]);
            return Placings(state, timeline, timeline.Latest);
        }

        static IEnumerable<GameState> Placings(GameState state, Timeline timeline, Board board)
        {
            for (var y = -board.Radius; y <= board.Radius; y++)
                for (var x = -board.Radius; x <= board.Radius; x++)
                {
                    var result = state.TryApply(new Move(timeline.Id, board.Number, new Cell(x, y)));
                    if (result.Error == MoveError.None) yield return result.State;
                }
        }
    }
}
