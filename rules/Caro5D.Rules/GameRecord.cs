using System;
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

        /// <summary>Ends the line of a player whose jumps cost one energy, however far.</summary>
        const string FlatWord = "flat";
        const string JumpsWord = "jumps";

        // These lines come before the first move, in this order, and only when the number is not the usual one. So a
        // game without them is written as it was before they existed, and the games saved back then still read.
        const string TimelinesWord = "timelines ";
        const string RadiusWord = "radius ";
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
            var setup = new GameSetup(x, o, UsualTimelines, UsualRadius);
            setup = ReadOption(lines, ref first, TimelinesWord, setup, timelines => new GameSetup(x, o, timelines, setup.Radius));
            setup = ReadOption(lines, ref first, RadiusWord, setup, radius => new GameSetup(x, o, setup.Timelines, radius));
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

        static string PlayerLine(Side side, PlayerSetup setup) => string.Format(CultureInfo.InvariantCulture,
            "{0} {1} {2} {3}{4}{5}", side, setup.Energy, setup.ExpandCards, setup.RotateCards, setup.FlatJumps ? " " + FlatWord : "",
            setup.Jumps == PlayerSetup.AnyNumber ? "" : $" {JumpsWord} {setup.Jumps.ToString(CultureInfo.InvariantCulture)}");

        static PlayerSetup ReadPlayer(string[] lines, int index, Side side)
        {
            var parts = index < lines.Length ? lines[index].Split(' ') : new string[0];
            var isFlat = parts.Length > 4 && parts[4] == FlatWord;
            var rest = isFlat ? 5 : 4;
            // Without the word there is no limit: so were the games that were saved before there was one.
            var isLimited = parts.Length == rest + 2 && parts[rest] == JumpsWord;
            if ((parts.Length != rest && !isLimited) || parts[0] != side.ToString())
                throw Bad(index, $"expected \"{side} energy expandCards rotateCards [{FlatWord}] [{JumpsWord} number]\".");
            try
            {
                return new PlayerSetup(Move.Number(parts[1]), Move.Number(parts[2]), Move.Number(parts[3]), isFlat,
                    isLimited ? Move.Number(parts[rest + 1]) : PlayerSetup.AnyNumber);
            }
            catch (Exception e) when (e is FormatException || e is ArgumentOutOfRangeException)
            {
                throw Bad(index, e.Message, e);
            }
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
