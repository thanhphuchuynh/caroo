using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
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

        static string Hand(PlayerSetup hand) => FormattableString.Invariant($"{hand.Jumps},{hand.ExpandCards},{hand.RotateCards}");

        /// <summary>
        /// Level A against level B, this many games with each colour, and with the same stones at the start in both. Game i uses
        /// the seeds 2i+1 and 2i+2, so the result does not depend on the number of threads.
        /// </summary>
        public static DuelResult Duel(GameSetup setup, Level a, Level b, int games, int threads)
        {
            var played = new DuelGame[2 * games];
            Parallel.For(0, 2 * games, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
            {
                var aIsX = i < games;
                played[i] = new DuelGame(Opening.On(setup, i % games), new Bot(2 * i + 1, aIsX ? a : b), new Bot(2 * i + 2, aIsX ? b : a), aIsX ? Side.X : Side.O);
            });
            return new DuelResult(a, b, played);
        }
    }

    /// <summary>
    /// Somebody who is good at the trick of the game: looks for a win by force, also with stones that go back in time, five times
    /// as hard as the levels do, and plays like the normal level otherwise. People who beat the computer do it this way.
    /// </summary>
    static class Attacker
    {
        const long Budget = 100_000;

        static Move Choose(GameState state, Bot usual)
        {
            var search = new StrikeSearch(Budget);
            return state.History.Count >= 3 && search.Attack(state, 2) == Verdict.Win ? search.FirstMove! : usual.Choose(state);
        }

        /// <summary>How often this level loses against it, with each colour half of the time.</summary>
        public static string Beats(Level level, int games, int threads)
        {
            int lost = 0, drawn = 0, late = 0;
            var turns = new int[games];
            var slowest = new double[games];
            Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
            {
                var side = i % 2 == 0 ? Side.X : Side.O;
                var (usual, bot) = (new Bot(2 * i + 1), new Bot(2 * i + 2, level));
                var state = GameState.Start(Opening.On(GameSetup.Default, i / 2));
                Side? last = null;
                var jumped = -10;
                while (state.Result == GameResult.InProgress)
                {
                    if (state.ToMove != last) turns[i]++;
                    last = state.ToMove;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var move = last == side ? Choose(state, usual) : bot.Choose(state);
                    if (last != side) slowest[i] = Math.Max(slowest[i], watch.Elapsed.TotalSeconds);
                    else if (state.IsOld(move.Timeline, move.Board)) jumped = turns[i];
                    state = state.TryApply(move).State;
                }
                if (state.WinningLine == null) Interlocked.Increment(ref drawn);
                else if (state.WinningLine.Side == side)
                {
                    Interlocked.Increment(ref lost);
                    if (jumped >= turns[i] - 2) Interlocked.Increment(ref late);
                }
            });
            return FormattableString.Invariant($"{level} against an attacker | {games} games | lost {100.0 * lost / games:F0}%, drawn {100.0 * drawn / games:F0}% | ")
                + FormattableString.Invariant($"the attacker went back in time at the end of {100.0 * late / Math.Max(1, lost):F0}% of its wins | ")
                + FormattableString.Invariant($"turns: median {turns.OrderBy(t => t).ElementAt(games / 2)} | slowest move {slowest.Max():F1} s");
        }
    }

    /// <summary>One game of a duel, and what happened in it.</summary>
    sealed class DuelGame
    {
        const long BlockBudget = 400_000;

        /// <summary>The side that level A played.</summary>
        public Side A { get; }
        public GameState End { get; }
        public int Turns { get; }

        /// <summary>By side.</summary>
        public int[] Jumps { get; } = new int[2];

        public bool WinnerJumpedLate { get; }

        /// <summary>True when the loser could have stopped the last win with ordinary stones.</summary>
        public bool LostWithABlockAtHand { get; }

        public DuelGame(GameSetup setup, Bot x, Bot o, Side a)
        {
            A = a;
            var state = GameState.Start(setup);
            Side? last = null;
            var starts = new List<GameState>();
            var jumpTurns = new List<(int Turn, Side Side)>();
            while (state.Result == GameResult.InProgress)
            {
                var side = state.ToMove!.Value;
                if (side != last) starts.Add(state);
                last = side;

                var move = (side == Side.X ? x : o).Choose(state);
                if (state.IsOld(move.Timeline, move.Board))
                {
                    Jumps[(int)side]++;
                    jumpTurns.Add((starts.Count, side));
                }
                state = state.TryApply(move).State;
            }

            End = state;
            Turns = starts.Count;
            if (!(state.WinningLine?.Side is Side winner)) return;

            // The winner's last turn is the last one of the game, and its turn before that is two earlier.
            WinnerJumpedLate = jumpTurns.Any(j => j.Side == winner && j.Turn >= Turns - 2);
            var before = starts.LastOrDefault(s => s.ToMove == winner.Opponent());
            LostWithABlockAtHand = before != null && new StrikeSearch(BlockBudget).Hold(before, winner, 1) == Verdict.No;
        }
    }

    sealed class DuelResult
    {
        readonly IReadOnlyList<DuelGame> games;

        public Level A { get; }
        public Level B { get; }

        /// <summary>The number of turns of every game.</summary>
        public IReadOnlyList<int> Turns { get; }

        public DuelResult(Level a, Level b, IReadOnlyList<DuelGame> games)
        {
            (A, B, this.games) = (a, b, games);
            Turns = games.Select(g => g.Turns).ToList();
        }

        /// <summary>How many games ended although ordinary stones could have stopped the last win.</summary>
        public int LostWithABlockAtHand => games.Count(g => g.LostWithABlockAtHand);

        public int WonByA => games.Count(g => g.End.WinningLine?.Side == g.A);

        public string Summary
        {
            get
            {
                bool WonByA(DuelGame g) => g.End.WinningLine?.Side == g.A;
                bool LostByA(DuelGame g) => g.End.WinningLine != null && !WonByA(g);
                double Percent(IEnumerable<DuelGame> of, Func<DuelGame, bool> counts) => of.Any() ? 100.0 * of.Count(counts) / of.Count() : 0;
                double PerGame(Func<DuelGame, int> count) => games.Sum(count) / (double)games.Count;

                var asX = games.Where(g => g.A == Side.X).ToList();
                var asO = games.Where(g => g.A == Side.O).ToList();
                var sorted = Turns.OrderBy(t => t).ToList();
                return FormattableString.Invariant($"{A} vs {B} | {games.Count} games | ")
                    + FormattableString.Invariant($"A wins {Percent(games, WonByA):F0}% (as X {Percent(asX, WonByA):F0}%, as O {Percent(asO, WonByA):F0}%) | ")
                    + FormattableString.Invariant($"draws {Percent(games, g => g.End.Result == GameResult.Draw):F0}% | ")
                    + FormattableString.Invariant($"jumps per game A {PerGame(g => g.Jumps[(int)g.A]):F2} B {PerGame(g => g.Jumps[(int)g.A.Opponent()]):F2} | ")
                    + FormattableString.Invariant($"A's wins with a jump in its last two turns {Percent(games.Where(WonByA), g => g.WinnerJumpedLate):F0}% | ")
                    + $"lost with a block at hand: A {games.Count(g => LostByA(g) && g.LostWithABlockAtHand)} B {games.Count(g => WonByA(g) && g.LostWithABlockAtHand)} | "
                    + $"turns: median {sorted[sorted.Count / 2]}, longest tenth {sorted[sorted.Count * 9 / 10]}";
            }
        }
    }
}
