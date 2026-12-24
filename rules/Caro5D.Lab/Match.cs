using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Caro5D.Play;
using Caro5D.Rules;

namespace Caro5D.Lab
{
    /// <summary>Lets the bot play against itself.</summary>
    static class Match
    {
        /// <summary>The same seed plays the same game.</summary>
        public static GameState Play(GameSetup setup, int seed)
        {
            var bot = new Bot(seed);
            var state = GameState.Start(setup);
            while (state.Result == GameResult.InProgress) state = state.TryApply(bot.Choose(state)).State;
            return state;
        }

        /// <summary>Game i uses seed i, so the result does not depend on the number of threads.</summary>
        public static GameState[] Play(GameSetup setup, int games, int threads)
        {
            var results = new GameState[games];
            Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = threads }, i => results[i] = Play(setup, i));
            return results;
        }

        public static string Summary(IReadOnlyList<GameState> games)
        {
            double Percent(Func<GameState, bool> counts) => 100.0 * games.Count(counts) / games.Count;
            var wins = games.Count(g => g.WinningLine != null);
            var crossWins = games.Count(g => g.WinningLine is { IsCross: true });
            var lengths = games.Select(g => g.History.Count).OrderBy(n => n).ToList();
            var setup = games[0].Setup;

            return FormattableString.Invariant($"X {Hand(setup.X)} | O {Hand(setup.O)} | {games.Count} games | ")
                + FormattableString.Invariant($"X {Percent(g => g.Result == GameResult.XWins):F0}% ")
                + FormattableString.Invariant($"O {Percent(g => g.Result == GameResult.OWins):F0}% ")
                + FormattableString.Invariant($"draw {Percent(g => g.Result == GameResult.Draw):F0}% | ")
                + FormattableString.Invariant($"cross {100.0 * crossWins / Math.Max(1, wins):F0}% of wins | ")
                + FormattableString.Invariant($"moves: median {lengths[lengths.Count / 2]}, ")
                + FormattableString.Invariant($"shortest tenth {lengths[lengths.Count / 10]}, longest {lengths[lengths.Count - 1]} | ")
                + FormattableString.Invariant($"timelines {games.Average(g => g.Timelines.Count):F1} | ")
                + FormattableString.Invariant($"used jump {Percent(g => g.Timelines.Count > 1):F0}% ")
                + FormattableString.Invariant($"expand {Percent(g => g.History.Any(m => m.Card == Card.Expand)):F0}% ")
                + FormattableString.Invariant($"rotate {Percent(g => g.History.Any(m => m.Card.IsRotation())):F0}%");
        }

        static string Hand(PlayerSetup hand) => FormattableString.Invariant($"{hand.Energy},{hand.ExpandCards},{hand.RotateCards}");
    }
}
