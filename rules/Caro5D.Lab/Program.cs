using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;

namespace Caro5D.Lab
{
    static class Program
    {
        const long BudgetPerJob = 150_000_000;

        /// <summary>How many puzzles a search shows: enough to choose from by eye.</summary>
        const int Shown = 150;

        const string Usage =
            "play <games> <X hand> <O hand> [timelines]  the bot plays itself\n" +
            "record <seed> <X hand> <O hand> [timelines] prints one game of the bot against itself, as a saved game\n" +
            "duel <games> <level A> <level B> [timelines] two levels play each other, <games> times with each colour\n" +
            "attack <games> <level>                      how often a level loses against somebody who looks for forced wins and goes\n" +
            "                                            back in time for them\n" +
            "sounds <folder>                             writes every sound of the game as a file to listen to\n" +
            "film <cues> <wav> [seconds]                 the music of the trailer, with the sounds of the game where the film\n" +
            "                                            wrote them down. See game/film.sh. With seconds: no music\n" +
            "puzzles <games> <group>                     looks for puzzles of a group (join, force, past, cards) in games of the\n" +
            "                                            easy level against itself\n" +
            "openings <quiet> <turns> <X hand> <O hand>  looks for forced wins from the first move:\n" +
            "                                            up to <quiet> quiet moves, then a strike of up to <turns> turns\n" +
            "run <runs> <level> [first]                  the computer plays whole runs as a player of that level and buys what it\n" +
            "                                            can: how far it gets, what a game pays, what the shops sell. Every item\n" +
            "                                            is unlocked, or with \"first\" the eight of a first run\n" +
            "run-with <item> <runs> <level>              the same, and every run holds that item from its first game on\n" +
            "online <games> <address>                    fourteen computer players meet through the server at that address, some as\n" +
            "                                            friends and some as strangers, over a connection that breaks all the time.\n" +
            "                                            Each room plays that many games\n" +
            "A hand is jumps,expandCards,rotateCards, for example 1,1,1. A game begins with 1 timeline, or with 2, or with 2i: two and interference. A level is easy, normal or hard.\n" +
            "An item is named as in the code, for example BigSheet.";

        static readonly Item[] AllItems = (Item[])Enum.GetValues(typeof(Item));

        static readonly Cell Centre = new Cell(0, 0);

        /// <summary>With the centre, these are all the cells of a 7x7 board that differ by more than a rotation or flip.</summary>
        static readonly Cell[] OtherCells =
        {
            new Cell(1, 0), new Cell(2, 0), new Cell(3, 0), new Cell(1, 1), new Cell(2, 1),
            new Cell(3, 1), new Cell(2, 2), new Cell(3, 2), new Cell(3, 3),
        };

        static int Threads => Math.Max(1, Environment.ProcessorCount - 1);

        internal static int Main(string[] args)
        {
            var isPlay = args.Length == 4 || (args.Length == 5 && (args[4] == "1" || args[4] == "2" || args[4] == "2i"));
            var timelines = isPlay && args.Length == 5 ? args[4][0] - '0' : 1;
            var echoes = isPlay && args.Length == 5 && args[4] == "2i";
            if (isPlay && args[0] == "play" && Number(args[1], 1) is int games && Setup(args[2], args[3], timelines, echoes) is GameSetup match)
            {
                Console.WriteLine(Match.Summary(Match.Play(match, games, Threads)));
                return 0;
            }
            if (isPlay && args[0] == "record" && Number(args[1], 0) is int seed && Setup(args[2], args[3], timelines, echoes) is GameSetup hands)
            {
                Console.Write(GameRecord.Write(Match.Play(hands, seed)));
                return 0;
            }
            if (isPlay && args[0] == "duel" && Number(args[1], 1) is int each && LevelOf(args[2]) is Level a && LevelOf(args[3]) is Level b)
            {
                var full = new GameSetup(GameSetup.Default.X, GameSetup.Default.O, timelines, echoes: echoes);
                Console.WriteLine(Match.Duel(full, a, b, each, Threads).Summary);
                return 0;
            }
            if (args.Length == 3 && args[0] == "attack" && Number(args[1], 1) is int attacks && LevelOf(args[2]) is Level attacked)
            {
                Console.WriteLine(Attacker.Beats(attacked, attacks, Threads));
                return 0;
            }
            if (args.Length == 3 && args[0] == "online" && Number(args[1], 1) is int inEachRoom && Uri.TryCreate(args[2], UriKind.Absolute, out var server))
            {
                var (summary, isGood) = Online.Play(inEachRoom, server);
                Console.WriteLine(summary);
                return isGood ? 0 : 1;
            }
            if (args.Length == 3 && args[0] == "puzzles" && Number(args[1], 1) is int mined
                && Enum.TryParse<PuzzleGroup>(args[2], true, out var group) && Enum.IsDefined(typeof(PuzzleGroup), group))
            {
                var candidates = Mine.Candidates(group, mined, Threads);
                foreach (var candidate in candidates.Take(Shown))
                {
                    var (begun, position) = (candidate.Start.Setup, candidate.Start);
                    Console.WriteLine($"{candidate.Ways} first stones win | {candidate.Stones} stones | {begun.Timelines} timelines at the start | "
                        + $"X {begun.X.Jumps},{begun.X.ExpandCards},{begun.X.RotateCards} | first: {string.Join(" / ", candidate.Firsts.Take(6))}\n"
                        + $"  \"{string.Join(", ", position.History)}\"\n{Mine.Show(position)}");
                }
                Console.WriteLine($"{candidates.Count} positions fit the group {group}. The first {Shown} are shown.");
                return 0;
            }
            if ((args.Length == 3 || (args.Length == 4 && Number(args[3], 1) != null)) && args[0] == "film")
            {
                Film.Write(args[1], args[2], args.Length == 4 ? Number(args[3], 1) : null);
                return 0;
            }
            if (args.Length == 2 && args[0] == "sounds")
            {
                System.IO.Directory.CreateDirectory(args[1]);
                foreach (Sound sound in Enum.GetValues(typeof(Sound)))
                {
                    var samples = Sounds.Samples(sound);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(args[1], sound + ".wav"), Sounds.Wav(samples));
                    var loud = Math.Sqrt(samples.Sum(s => (double)s * s) / samples.Length);
                    Console.WriteLine(FormattableString.Invariant($"{sound,-9} {1000 * samples.Length / Sounds.Rate,4} ms  peak {samples.Max(Math.Abs):F2}  rms {loud:F3}"));
                }
                return 0;
            }
            if (args.Length == 5 && args[0] == "openings" && Number(args[1], 0) is int quiet && Number(args[2], 1) is int turns
                && Setup(args[3], args[4]) is GameSetup setup)
                return CheckOpenings(setup, quiet, turns);
            if ((args.Length == 3 || (args.Length == 4 && args[3] == "first")) && args[0] == "run" && Number(args[1], 1) is int runs && LevelOf(args[2]) is Level player)
                return PlayRuns(runs, player, args.Length == 4 ? RunBook.New.Unlocked : AllItems, null);
            if (args.Length == 4 && args[0] == "run-with" && Enum.TryParse<Item>(args[1], true, out var held) && Enum.IsDefined(typeof(Item), held)
                && Number(args[2], 1) is int holding && LevelOf(args[3]) is Level holder)
                return PlayRuns(holding, holder, AllItems, held);

            Console.Error.WriteLine(Usage);
            return 2;
        }

        static int PlayRuns(int runs, Level level, IReadOnlyCollection<Item> unlocked, Item? held)
        {
            var watch = Stopwatch.StartNew();
            Console.WriteLine(Runs.Summary(Runs.Play(runs, level, unlocked, held, Threads), watch.Elapsed));
            return 0;
        }

        static int? Number(string text, int min) => int.TryParse(text, out var number) && number >= min ? number : (int?)null;

        static Level? LevelOf(string text) => Enum.TryParse<Level>(text, true, out var level) && Enum.IsDefined(typeof(Level), level) ? level : (Level?)null;

        static GameSetup? Setup(string x, string o, int timelines = 1, bool echoes = false) =>
            Hand(x) is PlayerSetup handX && Hand(o) is PlayerSetup handO ? new GameSetup(handX, handO, timelines, echoes: echoes) : null;

        static PlayerSetup? Hand(string text)
        {
            var parts = text.Split(',').Select(part => Number(part, 0)).ToList();
            if (parts.Count != 3 || parts.Contains(null)) return null;
            try
            {
                return new PlayerSetup(parts[0]!.Value, parts[1]!.Value, parts[2]!.Value);
            }
            catch (ArgumentOutOfRangeException)
            {
                return null;
            }
        }

        /// <summary>0 when nobody has a forced win from the first move, 1 when somebody does or when the search was cut short.</summary>
        static int CheckOpenings(GameSetup setup, int quiet, int turns)
        {
            var start = GameState.Start(setup);
            var clean = true;

            var centre = Play(start, Centre);
            foreach (var reply in OtherCells) clean &= Search(centre, reply) == Verdict.No;

            // X could still force a win by starting elsewhere, but only if every reply loses.
            foreach (var first in OtherCells)
            {
                var opened = Play(start, first);
                var board = opened.Timelines[0].Latest;
                var replies = Enumerable.Range(0, 121).Select(Bits.CellAt)
                    .Where(c => board.Contains(c) && board[c] == null).OrderBy(c => c.Equals(Centre) ? 0 : 1);
                clean &= replies.Any(reply => Search(opened, reply) == Verdict.No);
            }

            // And O, against the most natural first move. One first move that is safe for X is enough.
            clean &= Report("X opens 0,0, O attacks", centre) == Verdict.No;

            Console.WriteLine($"{(clean ? "No forced win found" : "NOT CLEAN, see above")}: up to {quiet} quiet moves, then up to {turns} turns "
                + "of threats. The defender was not allowed to jump or play cards.");
            return clean ? 0 : 1;

            Verdict Search(GameState opened, Cell reply)
            {
                var first = opened.History[0].Cell;
                return Report($"X opens {first.X},{first.Y}, O answers {reply.X},{reply.Y}", Play(opened, reply));
            }

            Verdict Report(string name, GameState state)
            {
                var watch = Stopwatch.StartNew();
                var (verdict, move, used) = Openings.Attack(state, quiet, turns, BudgetPerJob, Threads);
                var found = verdict == Verdict.Win ? $" with {move} after {string.Join(", ", state.History)}" : "";
                Console.WriteLine($"{name}: {verdict}{found} ({used / 1_000_000}M moves tried, {watch.Elapsed.TotalSeconds:F0} s)");
                return verdict;
            }
        }

        static GameState Play(GameState state, Cell cell) =>
            state.TryApply(new Move(0, state.PresentNumber!.Value, cell)).State;
    }
}
