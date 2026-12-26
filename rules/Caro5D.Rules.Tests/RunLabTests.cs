using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Caro5D.Lab;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>The lab plays whole runs: the games, the shops, and what it says about them afterwards.</summary>
    [Parallelizable(ParallelScope.All)]
    public class RunLabTests
    {
        static readonly Item[] All = (Item[])Enum.GetValues(typeof(Item));

        /// <summary>An ordinary stone on the first cell of this kind that is free, on a board of now.</summary>
        static Move First(GameState state, Func<Cell, bool> where) => state.LegalMoves().First(move => where(move.Cell));

        /// <summary>
        /// Never wins: every five cells in a line hold one where x + 2y divides by 5, and this player leaves those free. It
        /// starts in a corner and stops nothing but by chance.
        /// </summary>
        static readonly Runs.Chooser Hopeless = (run, state, seed) => First(state, cell => (cell.X + 2 * cell.Y) % 5 != 0);

        /// <summary>
        /// Fills the lowest row from the left, where no stone lies at the start. Against a hopeless one that is five in a row
        /// with the fifth stone.
        /// </summary>
        static readonly Runs.Chooser Straight = (run, state, seed) => First(state, cell => cell.Y == 3);

        static Run Won(Run run, int points) => run.AfterGame(run.Player == Side.X ? GameResult.XWins : GameResult.OWins, points);

        static Run Lost(Run run) => run.AfterGame(run.Player == Side.X ? GameResult.OWins : GameResult.XWins, 0);

        static string Summary(params PlayedRun[] runs) => Runs.Summary(runs, TimeSpan.Zero);

        [Test]
        public void TheSameSeeds_GiveTheSameSummary_WhateverTheThreads()
        {
            string Played(int threads) => Summary(Runs.Play(3, Level.Easy, All, null, threads));

            var one = Played(1);
            Assert.That(Played(3), Is.EqualTo(one));
            Assert.That(one, Does.StartWith("3 runs | "));
        }

        [Test]
        public void ARunLostAtTheFirstOpponent_OneThatGetsFurther_AndOneThatIsCleared_AreCountedWhereTheyBelong()
        {
            var lost = Runs.Play(0, All, null, Hopeless);
            var further = Runs.Play(1, All, null, (run, state, seed) => (run.Stage < 2 ? Straight : Hopeless)(run, state, seed),
                (run, state, seed) => run.Stage < 2 ? Hopeless(run, state, seed) : run.Opponent!.Choose(state, seed));
            var cleared = Runs.Play(2, All, null, Straight, Hopeless);

            Assert.That(new[] { lost, further, cleared }.Select(played => (played.End.Phase, played.End.Stage)),
                Is.EqualTo(new[] { (RunPhase.Over, 0), (RunPhase.Over, 2), (RunPhase.Cleared, 8) }));
            foreach (var played in new[] { lost, further, cleared })
            {
                var stage = played.End.Stage;
                Assert.That(played.Paid, Has.Count.EqualTo(stage), "every won game paid");
                Assert.That(played.Paid, Has.All.GreaterThan(0), "also the one where the player moved second");
                Assert.That(played.Paid.Sum(), Is.EqualTo(played.End.Score), "and the run got what the game paid");
                Assert.That(played.Held, Has.Count.EqualTo(Math.Min(stage + 1, 8)), "one hand for every opponent that was played");
                Assert.That(played.Shops, Has.Count.EqualTo(Math.Min(stage, 7)), "a shop after every win but the last");
                Assert.That(played.Held.Last(), Is.EqualTo(played.End.Items), "nothing is dropped");
            }

            Assert.That(Summary(lost, further, cleared), Does.StartWith(string.Join("\n",
                "3 runs | cleared 1 (33%)",
                "opponent             1     2     3     4     5     6     7     8",
                "ended here           1     0     1     0     0     0     0     0",
                "reached it        100%   67%   67%   33%   33%   33%   33%   33%",
                "games                3     2     2     1     1     1     1     1",
                "won                  2     2     1     1     1     1     1     1",
                "share won          67%  100%   50%  100%  100%  100%  100%  100%",
                "coins of a win ")));
        }

        /// <summary>The numbers of the summary, from three runs that are written down here and were never played.</summary>
        [Test]
        public void TheSummary_Counts()
        {
            var lost = new PlayedRun(Lost(Run.Start(0, All))) { Held = { new Item[0] } };

            var two = new[] { Item.Stamp, Item.Tape };
            var further = new PlayedRun(Lost(Won(Won(Run.Start(1, All), 200).LeaveShop().Holding(Item.Stamp), 300).LeaveShop().Holding(Item.Tape)))
            {
                Paid = { 200, 300 },
                Held = { new Item[0], new[] { Item.Stamp }, two },
                Shops =
                {
                    new[] { (Item.Stamp, true, true), (Item.Eraser, false, false), (Item.Tape, true, false) },
                    new[] { (Item.Tape, true, true), (Item.Compass, false, false), (Item.Hourglass, false, false) },
                },
            };

            var end = Won(Run.Start(2, All), 100).LeaveShop().Holding(Item.Tape);
            var cleared = new PlayedRun(end) { Paid = { 100 }, Held = { new Item[0] }, Shops = { new[] { (Item.Tape, true, true), (Item.Stamp, true, false) } } };
            for (var game = 2; game <= 8; game++)
            {
                cleared.Held.Add(end.Items);
                cleared.Paid.Add(100 * game);
                end = Won(end, 100 * game);
                if (end.Phase != RunPhase.Shop) break;
                cleared.Shops.Add(new[] { (Item.Eraser, false, false) });
                end = end.LeaveShop();
            }
            cleared.End = end;
            Assert.That((lost.End.Phase, further.End.Phase, cleared.End.Phase), Is.EqualTo((RunPhase.Over, RunPhase.Over, RunPhase.Cleared)));
            Assert.That(further.End.Items, Is.EqualTo(two));

            Assert.That(Runs.Summary(new[] { lost, further, cleared }, TimeSpan.FromSeconds(83.4)), Is.EqualTo(string.Join("\n",
                "3 runs | cleared 1 (33%)",
                "opponent             1     2     3     4     5     6     7     8",
                "ended here           1     0     1     0     0     0     0     0",
                "reached it        100%   67%   67%   33%   33%   33%   33%   33%",
                "games                3     2     2     1     1     1     1     1",
                "won                  2     2     1     1     1     1     1     1",
                "share won          67%  100%   50%  100%  100%  100%  100%  100%",
                "coins of a win     150   250   300   400   500   600   700   800",
                "shops 9 | the coins were enough for an item in 3 (33%) | items at the end 1.0 | of cleared runs 1.0",
                "item            in reach  bought | in game 2 held by  beat | not held by  beat",
                "Stamp                  2       1 |                 1   2.0 |           1   8.0",
                "Tape                   3       2 |                 1   8.0 |           1   2.0",
                "Compass                0       0 |                 0     - |           2   5.0",
                "Eraser                 0       0 |                 0     - |           2   5.0",
                "Hourglass              0       0 |                 0     - |           2   5.0",
                "In reach: the shops that showed the item at a price the player had. After the line: the runs that got to game 2,",
                "by whether they held the item there, and how many opponents they beat on average. That only watches. A run that",
                "wins more coins buys more and gets further, so it does not say what an item is worth: run-with does.",
                "took 83 s")));

            Assert.That(Summary(lost), Does.Contain("\nshare won           0%     -     -     -     -     -     -     -\n"), "no game, no share");
            Assert.That(Summary(lost), Does.Contain("\ncoins of a win       -     -"));
            Assert.That(Summary(lost), Does.Contain("\nshops 0 | the coins were enough for an item in 0 (-) | items at the end 0.0 | of cleared runs -\n"));
        }

        /// <summary>The first shop of a run where only these are unlocked, so they all lie there.</summary>
        static Run Shop(int coins, params Item[] unlocked) => Won(Run.Start(7, unlocked), coins);

        [Test]
        public void TheBuyer_TakesTheFirstPlaceItCan_UntilNothingCanBeBought()
        {
            var three = new[] { Item.Stamp, Item.Tape, Item.Eraser };
            var prices = three.Select(Run.PriceOf).ToList();
            foreach (var coins in new[] { 0, prices.Min() - 1, prices.Min(), prices.Max(), prices.Sum() - prices.Max(), prices.Sum() - 1, prices.Sum() })
            {
                var shop = Shop(coins, three);
                var left = Runs.Buy(shop);
                Assert.That(left.Phase, Is.EqualTo(RunPhase.Shop), "leaving is not the buyer's");
                Assert.That(Enumerable.Range(0, 3).Any(left.CanBuy), Is.False, $"{coins} coins: something is left to buy");

                // What somebody buys who goes along the places again and again.
                var (expected, purse) = (new List<Item>(), coins);
                while (shop.Offers.FirstOrDefault(item => item != null && !expected.Contains(item.Value) && Run.PriceOf(item.Value) <= purse) is Item next)
                {
                    expected.Add(next);
                    purse -= Run.PriceOf(next);
                }
                Assert.That(left.Items, Is.EqualTo(expected), $"{coins} coins");
                Assert.That(left.Coins, Is.EqualTo(purse), $"{coins} coins");
            }
            Assert.That(Runs.Buy(Shop(prices.Sum(), three)).Items, Is.EquivalentTo(three));
            Assert.That(Runs.Buy(Shop(prices.Min(), three)).Items, Has.Count.EqualTo(1));
        }

        [Test]
        public void TheBuyer_StopsAtFive_AndNeverDropsOrAsksForOtherThree()
        {
            var run = Runs.Buy(Shop(100_000, All));
            Assert.That(run.Items, Has.Count.EqualTo(3));
            run = Runs.Buy(Won(run.LeaveShop(), 0));
            Assert.That(run.Items, Has.Count.EqualTo(5));
            Assert.That(run.Offers.Count(item => item != null), Is.EqualTo(1), "the third one stays: there is no room");

            var full = Won(run.LeaveShop(), 0);
            var after = Runs.Buy(full);
            Assert.That(after.Items, Is.EqualTo(full.Items));
            Assert.That((after.Coins, after.RerollPrice), Is.EqualTo((full.Coins, full.RerollPrice)));
            Assert.That(after.Offers, Is.EqualTo(full.Offers));
        }

        [Test]
        public void AShop_IsNotedAsItOpened_WithWhatWasInReachAndWhatWasBought()
        {
            var cleared = Runs.Play(2, All, null, Straight, Hopeless);
            Assert.That(cleared.Shops, Has.All.Length.EqualTo(3), "sixteen items: three lie in every shop");
            Assert.That(cleared.Shops.SelectMany(shop => shop).Where(offer => offer.Bought).Select(offer => offer.Item), Is.EquivalentTo(cleared.End.Items), "what was bought is what is held");
            Assert.That(cleared.End.Items, Has.Count.InRange(1, Run.MostItems));

            // The first shop again, by hand.
            var first = Won(Run.Start(2, All), cleared.Paid[0]);
            Assert.That(cleared.Shops[0].Select(offer => (Item?)offer.Item), Is.EqualTo(first.Offers));
            Assert.That(cleared.Shops[0].Select(offer => offer.InReach), Is.EqualTo(first.Offers.Select(item => Run.PriceOf(item!.Value) <= cleared.Paid[0])));
            Assert.That(cleared.Held[1], Is.EqualTo(Runs.Buy(first).Items));
        }

        [Test]
        public void AGameThatIsTooLong_CountsAsDrawn_AndADrawnGameIsPlayedAgainFiveTimes_ThenItIsLost()
        {
            var firstSeeds = new List<int>();
            Move Counting(Run run, GameState state, int seed)
            {
                if (state.History.Count == 0) firstSeeds.Add(seed);
                return Straight(run, state, seed);
            }

            // The first game has one board, so the fifth stone in the row is the ninth of the game.
            var played = Runs.Play(0, All, null, Counting, Hopeless, mostStones: 8);
            Assert.That((played.End.Phase, played.End.Stage, played.End.Score), Is.EqualTo((RunPhase.Over, 0, 0)));
            Assert.That(firstSeeds, Has.Count.EqualTo(6), "the game, and five more");
            Assert.That(firstSeeds, Is.Unique, "each with other seeds");
            Assert.That(played.Held, Has.Count.EqualTo(1), "it is one opponent all the time");
            Assert.That(played.Paid, Is.Empty);

            Assert.That(Runs.Play(0, All, null, Straight, Hopeless, mostStones: 9).End.Stage, Is.GreaterThan(0), "with room for that stone the game is won");
        }

        [Test]
        public void RunWith_HoldsTheItem_FromTheFirstGame()
        {
            foreach (var played in Runs.Play(2, Level.Easy, All, Item.Stamp, 2))
            {
                Assert.That(played.Held[0], Is.EqualTo(new[] { Item.Stamp }));
                Assert.That(played.End.Items[0], Is.EqualTo(Item.Stamp), "and it stays");
                Assert.That(played.Shops.SelectMany(shop => shop).Select(offer => offer.Item), Has.None.EqualTo(Item.Stamp), "no shop shows what is held");
            }

            // The first game is played and paid with the item: the clean sheet pays for a win without a card.
            var without = Runs.Play(2, All, null, Straight, Hopeless);
            var with = Runs.Play(2, All, Item.CleanSheet, Straight, Hopeless);
            Assert.That(with.Paid[0], Is.EqualTo(without.Paid[0] + Scoring.CleanSheet));

            var stones = new List<int>();
            Runs.Play(2, All, Item.Stamp, (run, state, seed) =>
            {
                if (run.Stage == 0 && state.History.Count == 0) stones.Add(state.Setup.X.Stones.Count);
                return Hopeless(run, state, seed);
            });
            Assert.That(stones.Distinct(), Is.EqualTo(new[] { 3 }));
        }

        static string Printed(params string[] arguments)
        {
            var console = Console.Out;
            var printed = new StringWriter();
            Console.SetOut(printed);
            try
            {
                Assert.That(Lab.Program.Main(arguments), Is.EqualTo(0));
            }
            finally
            {
                Console.SetOut(console);
            }
            return printed.ToString();
        }

        /// <summary>The last line says how long it took, and that is another number every time.</summary>
        static string WithoutTheTime(string summary) => summary.Substring(0, summary.LastIndexOf("took ", StringComparison.Ordinal));

        [Test, NonParallelizable]
        public void TheCommands_PrintTheSummary_OfTheRunsTheyWereAskedFor()
        {
            string Expected(IReadOnlyCollection<Item> unlocked, Item? held) => WithoutTheTime(Summary(Runs.Play(2, Level.Easy, unlocked, held, 2)));

            Assert.That(WithoutTheTime(Printed("run", "2", "easy")), Is.EqualTo(Expected(All, null)));
            Assert.That(WithoutTheTime(Printed("run", "2", "Easy", "first")), Is.EqualTo(Expected(RunBook.New.Unlocked, null)), "the eight of a first run");
            Assert.That(WithoutTheTime(Printed("run-with", "correctionpen", "2", "easy")), Is.EqualTo(Expected(All, Item.CorrectionPen)));
            Assert.That(Printed("run", "1", "easy"), Does.Match(@"\ntook \d+ s\r?\n$"));
        }
    }
}
