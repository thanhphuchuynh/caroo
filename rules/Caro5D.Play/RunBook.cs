using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Caro5D.Play
{
    /// <summary>
    /// What stays after runs: the records, and the items that the shops of later runs can show. Never changes; a run that
    /// has ended gives a new one.
    /// </summary>
    public sealed class RunBook
    {
        const string Header = "caro5d runs 1";

        /// <summary>
        /// How far a run has to get, in opponents beaten, for two more items. Getting somewhere for the first time is what
        /// unlocks them: opponent 4 reached, the boss at 4 beaten, opponent 8 reached, the run cleared.
        /// </summary>
        static readonly (int Stage, Item First, Item Second)[] Milestones =
        {
            (3, Item.CorrectionPen, Item.CleanSheet),
            (4, Item.PiggyBank, Item.Sticker),
            (7, Item.Magnifier, Item.Hourglass),
            (8, Item.BigSheet, Item.SecondNotebook),
        };

        /// <summary>The eight items of the start, and no records.</summary>
        public static RunBook New { get; } = new RunBook(new[]
        {
            Item.Stamp, Item.Tape, Item.Compass, Item.Highlighter, Item.TimeCard, Item.RedPen, Item.Stopwatch, Item.Eraser,
        }, 0, 0, 0);

        /// <summary>In the order they were unlocked.</summary>
        public IReadOnlyCollection<Item> Unlocked { get; }

        /// <summary>The best score of a run.</summary>
        public int Best { get; }

        /// <summary>The highest opponent number that a run stood at, 0 before the first run has ended.</summary>
        public int Furthest { get; }

        /// <summary>How many runs were cleared.</summary>
        public int Cleared { get; }

        /// <summary>How many opponents a run has to beat for the next two items, or null when everything is unlocked.</summary>
        public int? NextMilestone => Milestones.Where(m => !Unlocked.Contains(m.First) || !Unlocked.Contains(m.Second)).Select(m => (int?)m.Stage).FirstOrDefault();

        RunBook(Item[] unlocked, int best, int furthest, int cleared) => (Unlocked, Best, Furthest, Cleared) = (unlocked, best, furthest, cleared);

        /// <summary>The book with a run that is over or cleared. A run that was given up counts like any other.</summary>
        /// <param name="newItems">What this run unlocked, and was not unlocked before.</param>
        public RunBook After(Run ended, out IReadOnlyList<Item> newItems)
        {
            if (ended.Phase != RunPhase.Over && ended.Phase != RunPhase.Cleared) throw new ArgumentException($"The run goes on: {ended.Phase}.", nameof(ended));

            var found = Milestones.Where(m => ended.Stage >= m.Stage).SelectMany(m => new[] { m.First, m.Second }).Except(Unlocked).ToArray();
            newItems = found;
            return new RunBook(Unlocked.Concat(found).ToArray(), Math.Max(Best, ended.Score),
                Math.Max(Furthest, Math.Min(ended.Stage + 1, Run.Ladder.Count)), Cleared + (ended.Phase == RunPhase.Cleared ? 1 : 0));
        }

        public string Write() => SavedText.Write(Header,
            ("unlocked", string.Join(",", Unlocked)),
            ("best", Best.ToString(CultureInfo.InvariantCulture)),
            ("furthest", Furthest.ToString(CultureInfo.InvariantCulture)),
            ("cleared", Cleared.ToString(CultureInfo.InvariantCulture)));

        /// <exception cref="FormatException">The text is not a book.</exception>
        public static RunBook Read(string text)
        {
            var saved = new SavedText(text, Header);
            var book = new RunBook(SavedText.Items(saved.Next("unlocked")), saved.Number("best"), saved.Number("furthest"), saved.Number("cleared"));
            saved.End();
            // Nothing is asked about how the records fit the items: the places that unlock items may change one day, and the
            // book of a player must still be read then.
            SavedText.Check(book.Best >= 0 && book.Cleared >= 0, "A record is never below nothing.");
            SavedText.Check(book.Furthest >= 0 && book.Furthest <= Run.Ladder.Count, $"There is no opponent {book.Furthest}.");
            return book;
        }
    }
}
