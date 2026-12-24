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

        /// <summary>Comes before the first move, but only when there is more than one timeline.</summary>
        const string TimelinesWord = "timelines ";

        public static string Write(GameState state)
        {
            var text = new StringBuilder();
            text.Append(Header).Append('\n');
            text.Append(PlayerLine(Side.X, state.Setup.X)).Append('\n');
            text.Append(PlayerLine(Side.O, state.Setup.O)).Append('\n');
            if (state.Setup.Timelines > 1) text.Append(TimelinesWord).Append(state.Setup.Timelines).Append('\n');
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
            var saysTimelines = lines.Length > FirstMoveLine && lines[FirstMoveLine].StartsWith(TimelinesWord.TrimEnd(), StringComparison.Ordinal);
            var state = GameState.Start(saysTimelines ? ReadTimelines(x, o, lines[FirstMoveLine]) : new GameSetup(x, o));
            for (var i = saysTimelines ? FirstMoveLine + 1 : FirstMoveLine; i < lines.Length; i++)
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
            "{0} {1} {2} {3}", side, setup.Energy, setup.ExpandCards, setup.RotateCards);

        static PlayerSetup ReadPlayer(string[] lines, int index, Side side)
        {
            var parts = index < lines.Length ? lines[index].Split(' ') : new string[0];
            if (parts.Length != 4 || parts[0] != side.ToString())
                throw Bad(index, $"expected \"{side} energy expandCards rotateCards\".");
            try
            {
                return new PlayerSetup(Move.Number(parts[1]), Move.Number(parts[2]), Move.Number(parts[3]));
            }
            catch (Exception e) when (e is FormatException || e is ArgumentOutOfRangeException)
            {
                throw Bad(index, e.Message, e);
            }
        }

        static GameSetup ReadTimelines(PlayerSetup x, PlayerSetup o, string line)
        {
            try
            {
                return new GameSetup(x, o, Move.Number(line.StartsWith(TimelinesWord, StringComparison.Ordinal) ? line.Substring(TimelinesWord.Length) : line));
            }
            catch (Exception e) when (e is FormatException || e is ArgumentOutOfRangeException)
            {
                throw Bad(FirstMoveLine, e.Message, e);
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
