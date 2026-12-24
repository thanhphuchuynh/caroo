using System;
using System.Globalization;

namespace Caro5D.Rules
{
    /// <summary>
    /// One stone played on one board. It is a jump to the past when the board is older than the timeline's latest one.
    /// </summary>
    public sealed class Move
    {
        // Indexed by Card.
        static readonly string[] CardCodes =
            { "", "expand", "rot90", "rot180", "rot270", "fliph", "flipv", "flipd", "flipa" };

        public int Timeline { get; }
        public int Board { get; }
        public Cell Cell { get; }
        public Card Card { get; }

        public Move(int timeline, int board, Cell cell, Card card = Card.None)
        {
            Timeline = timeline;
            Board = board;
            Cell = cell;
            Card = card;
        }

        /// <summary>Reads "timeline board x y" with an optional card code, for example "0 4 -2 0 rot90".</summary>
        public static Move Parse(string text)
        {
            var parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 4 && parts.Length != 5)
                throw new FormatException($"Expected \"timeline board x y [card]\" but got \"{text}\".");

            var card = parts.Length == 5 ? Array.IndexOf(CardCodes, parts[4]) : 0;
            if (card < 0) throw new FormatException($"Unknown card \"{parts[4]}\".");

            return new Move(Number(parts[0]), Number(parts[1]), new Cell(Number(parts[2]), Number(parts[3])), (Card)card);
        }

        public override string ToString()
        {
            var text = string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3}", Timeline, Board, Cell.X, Cell.Y);
            return Card == Card.None ? text : text + " " + CardCodes[(int)Card];
        }

        internal static int Number(string text) =>
            int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
                ? number
                : throw new FormatException($"\"{text}\" is not a whole number.");
    }
}
