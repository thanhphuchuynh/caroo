using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>What stays after runs: the records, and the items that the shops of later runs can show.</summary>
    [Parallelizable(ParallelScope.All)]
    public class RunBookTests
    {
        static readonly Item[] AtStart = { Item.Stamp, Item.Tape, Item.Compass, Item.Highlighter, Item.TimeCard, Item.RedPen, Item.Stopwatch, Item.Eraser };

        static Run Won(Run run, int points) => run.AfterGame(run.Player == Side.X ? GameResult.XWins : GameResult.OWins, points);

        /// <summary>A run that won this many games and left every shop with empty hands, in the game after them.</summary>
        static Run After(int wins, int points = 100)
        {
            var run = Run.Start(1, AtStart);
            for (var won = 0; won < wins; won++)
            {
                run = Won(run, points);
                if (run.Phase == RunPhase.Shop) run = run.LeaveShop();
            }
            Assert.That(run.Stage, Is.EqualTo(wins));
            return run;
        }

        /// <summary>A run that won this many games and lost the next one. With eight wins it is cleared.</summary>
        static Run Ended(int wins, int points = 100)
        {
            var run = After(wins, points);
            return wins == 8 ? run : run.AfterGame(run.Player == Side.X ? GameResult.OWins : GameResult.XWins, 0);
        }

        static (int, int, int) Records(RunBook book) => (book.Best, book.Furthest, book.Cleared);

        [Test]
        public void ANewBook_HasTheEightItemsOfTheStart_AndNoRecords()
        {
            Assert.That(RunBook.New.Unlocked, Is.EqualTo(AtStart));
            Assert.That(Records(RunBook.New), Is.EqualTo((0, 0, 0)));
        }

        [TestCase(0, "")]
        [TestCase(2, "")]
        [TestCase(3, "CorrectionPen,CleanSheet", Description = "opponent 4 reached")]
        [TestCase(4, "CorrectionPen,CleanSheet,PiggyBank,Sticker", Description = "the boss at 4 beaten")]
        [TestCase(6, "CorrectionPen,CleanSheet,PiggyBank,Sticker")]
        [TestCase(7, "CorrectionPen,CleanSheet,PiggyBank,Sticker,Magnifier,Hourglass", Description = "opponent 8 reached")]
        [TestCase(8, "CorrectionPen,CleanSheet,PiggyBank,Sticker,Magnifier,Hourglass,BigSheet,SecondNotebook", Description = "cleared")]
        public void ARun_UnlocksTwoItemsForEveryPlaceItGotTo(int wins, string items)
        {
            var book = RunBook.New.After(Ended(wins), out var newItems);
            Assert.That(string.Join(",", newItems), Is.EqualTo(items));
            Assert.That(book.Unlocked, Is.EqualTo(AtStart.Concat(newItems)));
            Assert.That(Records(book), Is.EqualTo((100 * wins, Math.Min(wins + 1, 8), wins == 8 ? 1 : 0)), "the score, the opponent it stood at, and whether it was cleared");
            Assert.That(RunBook.New.Unlocked, Has.Count.EqualTo(8), "a book never changes");
        }

        [Test]
        public void ARunThatWasGivenUp_CountsLikeAnyOther()
        {
            var shop = Won(After(2), 1000);
            shop = shop.Buy(0);
            Assert.That((shop.Phase, shop.Stage, shop.Score), Is.EqualTo((RunPhase.Shop, 3, 1200)));
            Assert.That(shop.Coins, Is.LessThan(1200), "an item was bought");
            var book = RunBook.New.After(shop.GiveUp(), out var newItems);
            Assert.That(newItems, Is.EqualTo(new[] { Item.CorrectionPen, Item.CleanSheet }), "it stood at opponent 4");
            Assert.That(Records(book), Is.EqualTo((1200, 4, 0)), "the score is what the games paid, also when it was spent");

            book = RunBook.New.After(After(0).GiveUp(), out newItems);
            Assert.That(newItems, Is.Empty);
            Assert.That(Records(book), Is.EqualTo((0, 1, 0)));
        }

        [Test]
        public void AnItem_IsUnlockedOnce()
        {
            var book = RunBook.New.After(Ended(4), out _);
            var again = book.After(Ended(4), out var nothing);
            Assert.That(nothing, Is.Empty, "the same place a second time");
            Assert.That(again.Unlocked, Is.EqualTo(book.Unlocked));

            var further = again.After(Ended(7), out var two);
            Assert.That(two, Is.EqualTo(new[] { Item.Magnifier, Item.Hourglass }));
            Assert.That(further.Unlocked, Is.EqualTo(book.Unlocked.Concat(two)));
            Assert.That(further.Unlocked, Is.Unique);

            var worse = further.After(Ended(1), out var none);
            Assert.That(none, Is.Empty);
            Assert.That(worse.Unlocked, Is.EqualTo(further.Unlocked), "a run that did not get far takes nothing away");
        }

        [Test]
        public void TheRecords_AreTheBestOfAllRuns()
        {
            var book = RunBook.New.After(Ended(5, points: 200), out _);
            Assert.That(Records(book), Is.EqualTo((1000, 6, 0)));

            book = book.After(Ended(2, points: 700), out _);
            Assert.That(Records(book), Is.EqualTo((1400, 6, 0)), "more points, and not as far");

            book = book.After(Ended(7, points: 10), out _);
            Assert.That(Records(book), Is.EqualTo((1400, 8, 0)), "lost against the last one");

            book = book.After(Ended(8, points: 10), out _);
            Assert.That(Records(book), Is.EqualTo((1400, 8, 1)), "cleared with few points");

            book = book.After(Ended(8, points: 300), out _).After(Ended(0), out _);
            Assert.That(Records(book), Is.EqualTo((2400, 8, 2)));
        }

        [Test]
        public void ARunThatGoesOn_IsNotForTheBook()
        {
            Assert.Throws<ArgumentException>(() => RunBook.New.After(After(3), out _), "in a game");
            Assert.Throws<ArgumentException>(() => RunBook.New.After(Won(After(3), 100), out _), "in a shop");
        }

        /// <summary>How a saved book looks. A change to it must not make the records of players unreadable.</summary>
        static readonly string[] SavedBook =
        {
            "caro5d runs 1",
            "unlocked=Stamp,Tape,Compass,Highlighter,TimeCard,RedPen,Stopwatch,Eraser,CorrectionPen,CleanSheet,PiggyBank,Sticker",
            "best=1640",
            "furthest=6",
            "cleared=0",
            "end",
        };

        static string Text(IEnumerable<string> lines) => string.Join("\n", lines) + "\n";

        static string With(string key, string value)
        {
            Assert.That(SavedBook.Count(line => line.StartsWith(key + "=")), Is.EqualTo(1), key);
            return Text(SavedBook.Select(line => line.StartsWith(key + "=") ? $"{key}={value}" : line));
        }

        [Test]
        public void ABook_IsWrittenAsText_AndReadAgain()
        {
            var book = RunBook.New.After(Ended(5, points: 328), out _);
            Assert.That(book.Write(), Is.EqualTo(Text(SavedBook)));

            var read = RunBook.Read(Text(SavedBook));
            Assert.That(read.Unlocked, Is.EqualTo(book.Unlocked));
            Assert.That(Records(read), Is.EqualTo((1640, 6, 0)));
            Assert.That(read.Write(), Is.EqualTo(Text(SavedBook)));
            Assert.That(RunBook.Read(string.Join("\r\n", SavedBook)).Write(), Is.EqualTo(Text(SavedBook)), "the ends of the lines may be those of Windows");

            foreach (var other in new[] { RunBook.New, book.After(Ended(8, points: 500), out _).After(Ended(8), out _) })
            {
                read = RunBook.Read(other.Write());
                Assert.That(read.Unlocked, Is.EqualTo(other.Unlocked));
                Assert.That(Records(read), Is.EqualTo(Records(other)));
            }
        }

        [Test]
        public void ABookThatWasRead_GoesOnWhereItWas()
        {
            var book = RunBook.Read(Text(SavedBook)).After(Ended(7, points: 300), out var newItems);
            Assert.That(newItems, Is.EqualTo(new[] { Item.Magnifier, Item.Hourglass }));
            Assert.That(Records(book), Is.EqualTo((2100, 8, 0)));
        }

        [TestCase("unlocked", "Stamp,Pencil", Description = "no such item")]
        [TestCase("unlocked", "Stamp,Tape,Stamp")]
        [TestCase("unlocked", "battery")]
        [TestCase("unlocked", "Stamp, Tape")]
        [TestCase("unlocked", "0,1")]
        [TestCase("best", "-1")]
        [TestCase("best", "")]
        [TestCase("best", "1,640")]
        [TestCase("best", "many")]
        [TestCase("best", "99999999999")]
        [TestCase("furthest", "-1")]
        [TestCase("furthest", "9")]
        [TestCase("furthest", "six")]
        [TestCase("cleared", "-1")]
        [TestCase("cleared", "")]
        [TestCase("cleared", "none")]
        public void ATextWithAWrongValue_IsNotABook(string key, string value) =>
            Assert.Throws<FormatException>(() => RunBook.Read(With(key, value)), $"{key}={value}");

        [Test]
        public void ATextWithAMissingLine_OrOneTooMany_OrCutShort_IsNotABook()
        {
            for (var at = 0; at < SavedBook.Length; at++)
            {
                var line = SavedBook[at];
                Assert.Throws<FormatException>(() => RunBook.Read(Text(SavedBook.Where((_, i) => i != at))), $"without \"{line}\"");
                Assert.Throws<FormatException>(() => RunBook.Read(Text(SavedBook.Take(at + 1).Concat(SavedBook.Skip(at)))), $"twice \"{line}\"");
                Assert.Throws<FormatException>(() => RunBook.Read(Text(SavedBook.Take(at).Append("more=1").Concat(SavedBook.Skip(at)))), $"a line before \"{line}\"");
            }
            Assert.Throws<FormatException>(() => RunBook.Read(Text(SavedBook.Append("more=1"))), "a line after the end");

            var text = Text(SavedBook);
            Assert.That(RunBook.Read(text.Substring(0, text.Length - 1)).Write(), Is.EqualTo(text), "only the end of the last line may be missing");
            for (var length = 0; length < text.Length - 1; length++)
                Assert.Throws<FormatException>(() => RunBook.Read(text.Substring(0, length)), $"the first {length} characters");
        }

        [Test]
        public void ARunIsNotABook_AndABookIsNotARun()
        {
            Assert.Throws<FormatException>(() => RunBook.Read(Run.Start(1, AtStart).Write()));
            Assert.Throws<FormatException>(() => Run.Read(RunBook.New.Write()));
            Assert.Throws<FormatException>(() => RunBook.Read(""));
            Assert.Throws<FormatException>(() => RunBook.Read("caro5d runs 2\n" + Text(SavedBook.Skip(1))), "a version that does not exist yet");
        }

        [Test]
        public void TheItemsOfABook_AreWhatTheShopsOfTheNextRunShow()
        {
            var book = RunBook.New.After(Ended(8), out _);
            Assert.That(book.Unlocked, Is.EquivalentTo((Item[])Enum.GetValues(typeof(Item))), "after a cleared run there is nothing left to unlock");

            var seen = new HashSet<Item>();
            for (var seed = 0; seed < 40; seed++)
                foreach (var item in Won(Run.Start(seed, RunBook.New.Unlocked), 0).Offers) seen.Add(item!.Value);
            Assert.That(seen, Is.EquivalentTo(AtStart), "the first run meets the eight of the start, and no other");
        }
    }
}
