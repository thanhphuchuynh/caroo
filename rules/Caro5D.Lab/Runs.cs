using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Caro5D.Play;
using Caro5D.Rules;
using static System.FormattableString;

namespace Caro5D.Lab
{
    /// <summary>One run that the lab played to its end, and what the summary asks about it.</summary>
    sealed class PlayedRun
    {
        /// <summary>The run when it was over or cleared.</summary>
        public Run End { get; set; }

        /// <summary>What every won game paid, in the order of the ladder.</summary>
        public List<int> Paid { get; } = new List<int>();

        /// <summary>What the player held against every opponent that it played, in the order of the ladder.</summary>
        public List<IReadOnlyList<Item>> Held { get; } = new List<IReadOnlyList<Item>>();

        /// <summary>
        /// Every shop as it opened: the items that lay there, whether the coins were enough for each of them then, and
        /// whether it was bought.
        /// </summary>
        public List<(Item Item, bool InReach, bool Bought)[]> Shops { get; } = new List<(Item, bool, bool)[]>();

        public PlayedRun(Run end) => End = end;
    }

    /// <summary>Lets the computer play whole runs, to see how hard the ladder is and what the shops sell.</summary>
    static class Runs
    {
        /// <summary>A game that has this many stones and no winner counts as drawn.</summary>
        const int MostStones = 400;

        /// <summary>A drawn game is played again this often. Then it counts as lost.</summary>
        const int MostDraws = 5;

        /// <summary>Whoever plays one side in the games of a run. Every stone comes with a seed of its own.</summary>
        public delegate Move Chooser(Run run, GameState state, int seed);

        /// <summary>Run i uses seed i, so the result does not depend on the number of threads.</summary>
        /// <param name="held">An item that every run holds from its first game on, or none.</param>
        public static PlayedRun[] Play(int runs, Level level, IReadOnlyCollection<Item> unlocked, Item? held, int threads)
        {
            var played = new PlayedRun[runs];
            Parallel.For(0, runs, new ParallelOptions { MaxDegreeOfParallelism = threads },
                i => played[i] = Play(i, unlocked, held, (run, state, seed) => new Bot(seed, level).Choose(state)));
            return played;
        }

        /// <summary>
        /// One run from its first game to its end. The seed decides the shops and every stone, so the same seed plays the
        /// same run. A won game pays what <see cref="Scoring"/> says, and in every shop the player buys what it can.
        /// </summary>
        /// <param name="computer">Who plays the other side. Left out, it is the opponent that the run stands at.</param>
        public static PlayedRun Play(int seed, IReadOnlyCollection<Item> unlocked, Item? held, Chooser player, Chooser? computer = null, int mostStones = MostStones)
        {
            computer ??= (at, state, stone) => at.Opponent!.Choose(state, stone);
            var run = Run.Start(seed, unlocked);
            if (held is Item item) run = run.Holding(item);

            var played = new PlayedRun(run);
            for (var draws = 0; run.Phase == RunPhase.Game;)
            {
                if (draws == 0) played.Held.Add(run.Items);
                var dice = new Dice(seed, run.Stage, draws);
                var state = GameState.Start(run.Setup);
                while (state.Result == GameResult.InProgress && state.History.Count < mostStones)
                {
                    var move = (state.ToMove == run.Player ? player : computer)(run, state, dice.Below(int.MaxValue));
                    var next = state.TryApply(move);
                    if (next.Error != MoveError.None) throw new InvalidOperationException($"\"{move}\" after {state.History.Count} stones: {next.Error}");
                    state = next.State;
                }

                var won = state.WinningLine?.Side == run.Player;
                var isDrawn = state.WinningLine == null && draws < MostDraws;
                draws = isDrawn ? draws + 1 : 0;
                // Nothing is worked out for a game that was not won: it pays nothing, and it may be a long one.
                var points = won ? Scoring.Total(Scoring.Of(state, run.Player, run.Items)) : 0;
                if (won) played.Paid.Add(points);
                run = run.AfterGame(isDrawn ? GameResult.Draw : won == (run.Player == Side.X) ? GameResult.XWins : GameResult.OWins, points);
                if (run.Phase != RunPhase.Shop) continue;

                var shop = run;
                run = Buy(run);
                played.Shops.Add(Enumerable.Range(0, shop.Offers.Count).Where(place => shop.Offers[place] != null)
                    .Select(place => (shop.Offers[place]!.Value, shop.Coins >= shop.Price(place), run.Items.Contains(shop.Offers[place]!.Value))).ToArray());
                run = run.LeaveShop();
            }
            played.End = run;
            return played;
        }

        /// <summary>
        /// The player of the lab in a shop: it buys at the first place where it can, and again, until nothing can be bought.
        /// It never asks for other three and never drops an item.
        /// </summary>
        internal static Run Buy(Run run)
        {
            for (var place = First(); place >= 0; place = First()) run = run.Buy(place);
            return run;

            int First() => Enumerable.Range(0, run.Offers.Count).FirstOrDefault(run.CanBuy, -1);
        }

        /// <summary>How far the runs got, what the games paid, and what the shops sold.</summary>
        public static string Summary(IReadOnlyList<PlayedRun> runs, TimeSpan took)
        {
            static string Share(int part, int of) => of == 0 ? "-" : Invariant($"{100.0 * part / of:F0}%");
            static string Mean(IEnumerable<int> of, string format = "F0") => of.Any() ? of.Average().ToString(format, CultureInfo.InvariantCulture) : "-";
            static string Beaten(IReadOnlyCollection<PlayedRun> by) => Mean(by.Select(run => run.End.Stage), "F1");

            var lines = new List<string>();
            void Row(string name, Func<int, object> of) => lines.Add($"{name,-16}" + string.Concat(Run.Ladder.Select((_, stage) => Invariant($"{of(stage),6}"))));
            int Reached(int stage) => runs.Count(run => run.End.Stage >= stage);

            var cleared = runs.Where(run => run.End.Phase == RunPhase.Cleared).ToList();
            lines.Add($"{runs.Count} runs | cleared {cleared.Count} ({Share(cleared.Count, runs.Count)})");
            Row("opponent", stage => stage + 1);
            Row("ended here", stage => runs.Count(run => run.End.Phase == RunPhase.Over && run.End.Stage == stage));
            Row("reached it", stage => Share(Reached(stage), runs.Count));
            Row("games", stage => Reached(stage));
            Row("won", stage => Reached(stage + 1));
            Row("share won", stage => Share(Reached(stage + 1), Reached(stage)));
            Row("coins of a win", stage => Mean(runs.Where(run => run.Paid.Count > stage).Select(run => run.Paid[stage])));

            var shops = runs.SelectMany(run => run.Shops).ToList();
            var inReach = shops.Count(shop => shop.Any(offer => offer.InReach));
            lines.Add($"shops {shops.Count} | the coins were enough for an item in {inReach} ({Share(inReach, shops.Count)}) | "
                + $"items at the end {Mean(runs.Select(run => run.End.Items.Count), "F1")} | of cleared runs {Mean(cleared.Select(run => run.End.Items.Count), "F1")}");

            lines.Add("item            in reach  bought | in game 2 held by  beat | not held by  beat");
            var second = runs.Where(run => run.Held.Count > 1).ToList();
            foreach (Item item in Enum.GetValues(typeof(Item)))
            {
                var offers = shops.SelectMany(shop => shop).Where(offer => offer.Item == item).ToList();
                if (offers.Count == 0 && !runs.Any(run => run.End.Items.Contains(item))) continue;
                var with = second.Where(run => run.Held[1].Contains(item)).ToList();
                var without = second.Except(with).ToList();
                lines.Add($"{item,-16}{offers.Count(offer => offer.InReach),8}{offers.Count(offer => offer.Bought),8} |"
                    + $"{with.Count,18}{Beaten(with),6} |{without.Count,12}{Beaten(without),6}");
            }
            lines.Add("In reach: the shops that showed the item at a price the player had. After the line: the runs that got to game 2,");
            lines.Add("by whether they held the item there, and how many opponents they beat on average. That only watches. A run that");
            lines.Add("wins more coins buys more and gets further, so it does not say what an item is worth: run-with does.");
            lines.Add(Invariant($"took {took.TotalSeconds:F0} s"));
            return string.Join("\n", lines);
        }
    }
}
