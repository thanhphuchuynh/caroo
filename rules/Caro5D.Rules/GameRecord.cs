using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Caro5D.Rules
{
    /// <summary>
    /// Saves a game as its starting setup and its moves. Reading plays the moves again, so a record can never
    /// describe a position the rules do not allow.
    /// </summary>
    public static class GameRecord
    {
        const string Header = "caro5d 1";

        // Without a last line, a file cut short while saving could read as a different, shorter game.
        const string Footer = "end";
        const int FirstMoveLine = 3;

        // The first number of a player was once energy, and every turn back cost at least one. So whoever had six could go
        // back six times at most, or as often as the number after "jumps" said. Every game that was allowed then still is.
        const string OldFlatWord = "flat";
        const string OldJumpsWord = "jumps";

        /// <summary>After the numbers of a player whose time machine goes back to before its last journey.</summary>
        const string AnywhereWord = "anywhere";

        /// <summary>Ends the line of a player who has stones on the board before the first move: x and y of each.</summary>
        const string StonesWord = "stones";
        static readonly Cell[] NoStones = new Cell[0];

        // These lines come before the first move, in this order, and only when the number is not the usual one. So a
        // game without them is written as it was before they existed, and the games saved back then still read.
        const string TimelinesWord = "timelines ";
        const string RadiusWord = "radius ";
        const string EchoesWord = "echoes ";
        const int UsualTimelines = 1;
        const int UsualRadius = 3;

        public static string Write(GameState state)
        {
            var text = new StringBuilder();
            text.Append(Header).Append('\n');
            text.Append(PlayerLine(Side.X, state.Setup.X)).Append('\n');
            text.Append(PlayerLine(Side.O, state.Setup.O)).Append('\n');
            if (state.Setup.Timelines != UsualTimelines) text.Append(TimelinesWord).Append(state.Setup.Timelines).Append('\n');
            if (state.Setup.Radius != UsualRadius) text.Append(RadiusWord).Append(state.Setup.Radius).Append('\n');
            if (state.Setup.Echoes) text.Append(EchoesWord).Append(1).Append('\n');
            foreach (var move in state.History) text.Append(move).Append('\n');
            text.Append(Footer).Append('\n');
            return text.ToString();
        }

        /// <exception cref="FormatException">The text is not a valid game. The message starts with "Line N: ".</exception>
        public static GameState Read(string text)
        {
            var lines = text.Replace("\r\n", "\n").TrimEnd().Split('\n');
            if (lines[0] != Header) throw Bad(0, $"expected \"{Header}\" but got \"{lines[0]}\".");

            var (x, o) = (ReadPlayer(lines, 1, Side.X), ReadPlayer(lines, 2, Side.O));
            var first = FirstMoveLine;
            var setup = new GameSetup(x.With(NoStones), o.With(NoStones), UsualTimelines, UsualRadius);
            setup = ReadOption(lines, ref first, TimelinesWord, setup, timelines => new GameSetup(setup.X, setup.O, timelines, setup.Radius));
            setup = ReadOption(lines, ref first, RadiusWord, setup, radius => new GameSetup(setup.X, setup.O, setup.Timelines, radius));
            setup = ReadOption(lines, ref first, EchoesWord, setup,
                echoes => new GameSetup(setup.X, setup.O, setup.Timelines, setup.Radius, Limits.InRange(echoes, 1, 1, nameof(echoes)) == 1));
            // Where a stone can lie is only known with the size of the board.
            try
            {
                setup = new GameSetup(x, o, setup.Timelines, setup.Radius, setup.Echoes);
            }
            catch (ArgumentException e)
            {
                throw Bad(1, e.Message, e);
            }
            var state = GameState.Start(setup);
            for (var i = first; i < lines.Length; i++)
            {
                if (lines[i] == Footer)
                    return i == lines.Length - 1 ? state : throw Bad(i + 1, $"unexpected text after \"{Footer}\".");
                var result = state.TryApply(ReadMove(lines, i));
                if (result.Error != MoveError.None) throw Bad(i, $"\"{lines[i]}\" is not allowed: {result.Error}.");
                state = result.State;
            }
            throw Bad(lines.Length, $"the file is cut short, \"{Footer}\" is missing.");
        }

        static string PlayerLine(Side side, PlayerSetup setup)
        {
            var line = string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3}", side, setup.Jumps, setup.ExpandCards, setup.RotateCards);
            if (setup.GoesAnywhere) line += $" {AnywhereWord}";
            if (setup.Stones.Count > 0) line += $" {StonesWord}";
            foreach (var cell in setup.Stones) line += string.Format(CultureInfo.InvariantCulture, " {0} {1}", cell.X, cell.Y);
            return line;
        }

        static PlayerSetup ReadPlayer(string[] lines, int index, Side side)
        {
            var parts = index < lines.Length ? lines[index].Split(' ') : new string[0];
            var at = 4;
            bool Next(string word) => at < parts.Length && parts[at] == word && ++at > 0;
            try
            {
                if (parts.Length >= at && parts[0] == side.ToString())
                {
                    var jumps = Move.Number(parts[1]);
                    Next(OldFlatWord);
                    if (Next(OldJumpsWord) && at < parts.Length) jumps = Math.Min(jumps, Move.Number(parts[at++]));
                    var anywhere = Next(AnywhereWord);
                    var stones = new List<Cell>();
                    if (Next(StonesWord) && at < parts.Length)
                        for (; at + 1 < parts.Length; at += 2) stones.Add(new Cell(Move.Number(parts[at]), Move.Number(parts[at + 1])));
                    if (at == parts.Length && parts[at - 1] != OldJumpsWord && parts[at - 1] != StonesWord)
                        return new PlayerSetup(jumps, Move.Number(parts[2]), Move.Number(parts[3]), stones, anywhere);
                }
            }
            catch (Exception e) when (e is FormatException || e is ArgumentOutOfRangeException)
            {
                throw Bad(index, e.Message, e);
            }
            throw Bad(index, $"expected \"{side} jumps expandCards rotateCards [{AnywhereWord}] [{StonesWord} x y ...]\".");
        }

        /// <summary>
        /// The setup with the number of a line like "timelines 2", when that is the next line. The moves then begin one
        /// line later. Without the line the setup stays as it is.
        /// </summary>
        static GameSetup ReadOption(string[] lines, ref int index, string word, GameSetup setup, Func<int, GameSetup> with)
        {
            if (index >= lines.Length || !lines[index].StartsWith(word.TrimEnd(), StringComparison.Ordinal)) return setup;
            var line = lines[index++];
            try
            {
                return with(Move.Number(line.StartsWith(word, StringComparison.Ordinal) ? line.Substring(word.Length) : line));
            }
            catch (Exception e) when (e is FormatException || e is ArgumentOutOfRangeException)
            {
                throw Bad(index - 1, e.Message, e);
            }
        }

        static Move ReadMove(string[] lines, int index)
        {
            try
            {
                return Move.Parse(lines[index]);
            }
            catch (FormatException e)
            {
                throw Bad(index, e.Message, e);
            }
        }

        static FormatException Bad(int index, string problem, Exception? cause = null) =>
            new FormatException($"Line {index + 1}: {problem}", cause);
    }
}
