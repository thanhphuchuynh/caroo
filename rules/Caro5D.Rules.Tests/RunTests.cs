using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>A run: eight opponents in a row, a shop after every win, and one loss ends it.</summary>
    [Parallelizable(ParallelScope.All)]
    public class RunTests
    {
        static readonly Item[] All = (Item[])Enum.GetValues(typeof(Item));
        static readonly Item?[] NoOffers = new Item?[3];

        static Run Won(Run run, int points = 0) => run.AfterGame(run.Player == Side.X ? GameResult.XWins : GameResult.OWins, points);

        /// <summary>The points of a lost game are worth nothing, so they are given to see that.</summary>
        static Run Lost(Run run) => run.AfterGame(run.Player == Side.X ? GameResult.OWins : GameResult.XWins, 999);

        /// <summary>A run in the game against the opponent after this many wins. Every win paid 100 and nothing was bought.</summary>
        static Run AtStage(int stage)
        {
            var run = Run.Start(7, All);
            for (var won = 0; won < stage; won++) run = Won(run, 100).LeaveShop();
            Assert.That((run.Phase, run.Stage), Is.EqualTo((RunPhase.Game, stage)));
            return run;
        }

        static (int, int, int) Hand(PlayerSetup hand) => (hand.Jumps, hand.ExpandCards, hand.RotateCards);

        /// <summary>The table that the lab tunes. When a number changes there, it changes here, and nowhere else in the tests.</summary>
        [Test]
        public void TheLadder_HasEightOpponents_WithABossAtFourAndAtEight() =>
            Assert.That(Run.Ladder.Select(o => (o.Number, o.Level, o.Slips, Hand(o.Hand), o.Twist, o.IsBoss)), Is.EqualTo(new[]
            {
                (1, Level.Easy, 0.30, (PlayerSetup.NoLimit, 0, 0), Twist.NobodyHasCards, false),
                (2, Level.Easy, 0.10, (PlayerSetup.NoLimit, 1, 1), Twist.None, false),
                (3, Level.Normal, 0.25, (PlayerSetup.NoLimit, 0, 0), Twist.None, false),
                (4, Level.Normal, 0.20, (PlayerSetup.NoLimit, 1, 1), Twist.YouMoveSecond, true),
                (5, Level.Normal, 0.15, (PlayerSetup.NoLimit, 1, 1), Twist.None, false),
                (6, Level.Hard, 0.08, (PlayerSetup.NoLimit, 0, 0), Twist.None, false),
                (7, Level.Hard, 0.22, (PlayerSetup.NoLimit, 1, 1), Twist.None, false),
                (8, Level.Hard, 0.12, (PlayerSetup.NoLimit, 2, 2), Twist.None, true),
            }));

        /// <summary>What must stay true however the ladder is tuned: the player is told everything that an opponent holds.</summary>
        [Test]
        public void TheLadder_HidesNothing()
        {
            Assert.That(Run.Ladder.Select(o => o.Number), Is.EqualTo(Enumerable.Range(1, 8)));
            foreach (var opponent in Run.Ladder)
            {
                Assert.That(opponent.Slips, Is.InRange(0, 1), $"opponent {opponent.Number}");
                Assert.That((opponent.Hand.Jumps, opponent.Hand.GoesAnywhere), Is.EqualTo((PlayerSetup.NoLimit, false)), $"opponent {opponent.Number}: no text says that it is different");
                if (opponent.Twist == Twist.NobodyHasCards)
                    Assert.That((opponent.Hand.ExpandCards, opponent.Hand.RotateCards), Is.EqualTo((0, 0)), $"opponent {opponent.Number}: nobody has cards");
            }
        }

        [Test]
        public void ARun_StartsWithTheFirstGame_AndNothingElse()
        {
            var run = Run.Start(7, All);
            Assert.That((run.Phase, run.Stage, run.Coins, run.Score, run.Game), Is.EqualTo((RunPhase.Game, 0, 0, 0, "")));
            Assert.That(run.Items, Is.Empty);
            Assert.That(run.Offers, Is.EqualTo(NoOffers), "no shop comes before the first game");
            Assert.That(run.Opponent, Is.SameAs(Run.Ladder[0]));
            Assert.That(run.Player, Is.EqualTo(Side.X));
        }

        [Test]
        public void AWonGame_PaysItsPoints_AndOpensTheShop()
        {
            var run = Won(Run.Start(7, All).Playing("0 0 0 0"), 240);
            Assert.That((run.Phase, run.Stage, run.Coins, run.Score, run.Game), Is.EqualTo((RunPhase.Shop, 1, 240, 240, "")));
            Assert.That(run.Opponent, Is.SameAs(Run.Ladder[1]), "the one to play next");

            run = Won(run.LeaveShop(), 310);
            Assert.That((run.Phase, run.Stage, run.Coins, run.Score), Is.EqualTo((RunPhase.Shop, 2, 550, 550)));
        }

        [Test]
        public void LeavingTheShop_LeadsToTheNextOpponent()
        {
            var run = Won(Run.Start(7, All), 240).LeaveShop();
            Assert.That((run.Phase, run.Stage, run.Coins, run.Score), Is.EqualTo((RunPhase.Game, 1, 240, 240)));
            Assert.That(run.Opponent, Is.SameAs(Run.Ladder[1]));
            Assert.That(run.Offers, Is.EqualTo(NoOffers));
        }

        [Test]
        public void ALostGame_EndsTheRun_WhereItStood()
        {
            var run = Lost(AtStage(2).Playing("0 0 0 0"));
            Assert.That((run.Phase, run.Stage, run.Coins, run.Score, run.Game), Is.EqualTo((RunPhase.Over, 2, 200, 200, "")));
            Assert.That(run.Opponent, Is.SameAs(Run.Ladder[2]), "the one that ended it");
        }

        [Test]
        public void ADrawnGame_IsPlayedAgain()
        {
            var run = AtStage(2).Playing("0 0 0 0").AfterGame(GameResult.Draw, 999);
            Assert.That((run.Phase, run.Stage, run.Coins, run.Score, run.Game), Is.EqualTo((RunPhase.Game, 2, 200, 200, "")));
            Assert.That(run.Opponent, Is.SameAs(Run.Ladder[2]));
        }

        [Test]
        public void TheEighthWin_ClearsTheRun()
        {
            var run = Won(AtStage(7), 500);
            Assert.That((run.Phase, run.Stage, run.Coins, run.Score), Is.EqualTo((RunPhase.Cleared, 8, 1200, 1200)));
            Assert.That(run.Opponent, Is.Null);
            Assert.That(run.Offers, Is.EqualTo(NoOffers), "no shop comes after the last game");
        }

        [Test]
        public void AGameThatGoesOn_OrPaysLessThanNothing_IsNoResult()
        {
            var run = Run.Start(7, All);
            Assert.Throws<ArgumentException>(() => run.AfterGame(GameResult.InProgress, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => run.AfterGame(GameResult.XWins, -1), "the coins of a run are never below nothing");
        }

        [Test]
        public void WhenTheTwistSaysSo_ThePlayerIsO_AndOWinsForIt()
        {
            var second = Run.Ladder.First(o => o.Twist == Twist.YouMoveSecond);
            var run = AtStage(second.Number - 1);
            Assert.That((run.Opponent, run.Player), Is.EqualTo((second, Side.O)));
            Assert.That(run.AfterGame(GameResult.OWins, 100).Phase, Is.EqualTo(RunPhase.Shop));
            Assert.That(run.AfterGame(GameResult.XWins, 100).Phase, Is.EqualTo(RunPhase.Over));
            Assert.That(AtStage(second.Number).Player, Is.EqualTo(Side.X), "only against that one");
        }

        [Test]
        public void GivingUp_EndsTheRun_WhereItStood()
        {
            var inAGame = AtStage(3).Playing("0 0 0 0").GiveUp();
            Assert.That((inAGame.Phase, inAGame.Stage, inAGame.Coins, inAGame.Score, inAGame.Game), Is.EqualTo((RunPhase.Over, 3, 300, 300, "")));

            var inAShop = Won(AtStage(3), 100).GiveUp();
            Assert.That((inAShop.Phase, inAShop.Stage, inAShop.Coins, inAShop.Score), Is.EqualTo((RunPhase.Over, 4, 400, 400)));
            Assert.That(inAShop.Offers, Is.EqualTo(NoOffers));
        }

        [Test]
        public void TheGameThatGoesOn_IsRemembered_AsOneLine()
        {
            var run = Run.Start(7, All);
            Assert.That(run.Playing("0 0 0 0, 1 0 1 1").Game, Is.EqualTo("0 0 0 0, 1 0 1 1"));
            Assert.That(run.Game, Is.Empty, "a run never changes");
            Assert.That(run.Playing("0 0 0 0").Playing("").Game, Is.Empty);
            Assert.Throws<ArgumentException>(() => run.Playing("0 0 0 0\n1 0 1 1"));
            Assert.Throws<ArgumentException>(() => run.Playing("0 0 0 0\r"));
        }

        [Test]
        public void AStepThatDoesNotFitThePhase_IsRefused()
        {
            var game = AtStage(1);
            var shop = Won(game, 1000);
            var over = Lost(game);
            var cleared = Won(AtStage(7));
            Assert.That(new[] { game.Phase, shop.Phase, over.Phase, cleared.Phase }, Is.EqualTo(new[] { RunPhase.Game, RunPhase.Shop, RunPhase.Over, RunPhase.Cleared }));

            foreach (var run in new[] { game, over, cleared })
            {
                Assert.Throws<InvalidOperationException>(() => run.Buy(0), $"{run.Phase}");
                Assert.Throws<InvalidOperationException>(() => run.Drop(Item.Stamp), $"{run.Phase}");
                Assert.Throws<InvalidOperationException>(() => run.Reroll(), $"{run.Phase}");
                Assert.Throws<InvalidOperationException>(() => run.LeaveShop(), $"{run.Phase}");
                Assert.That(run.CanBuy(0) || run.CanReroll, Is.False, $"{run.Phase}");
            }
            foreach (var run in new[] { shop, over, cleared })
            {
                Assert.Throws<InvalidOperationException>(() => run.AfterGame(GameResult.XWins, 0), $"{run.Phase}");
                Assert.Throws<InvalidOperationException>(() => run.Playing("0 0 0 0"), $"{run.Phase}");
            }
            foreach (var run in new[] { over, cleared })
                Assert.Throws<InvalidOperationException>(() => run.GiveUp(), $"{run.Phase}");
        }

        /// <summary>The first shop of a run, with this many coins. Only these items are unlocked, so up to three of them all lie there.</summary>
        static Run Shop(int coins, params Item[] unlocked) => Won(Run.Start(7, unlocked), coins);

        static Run BuyAll(Run run)
        {
            for (var place = 0; place < 3; place++)
                if (run.CanBuy(place)) run = run.Buy(place);
            return run;
        }

        static int PlaceOf(Run run, Item item) => run.Offers.ToList().IndexOf(item);

        /// <summary>The prices that the lab tunes. When one changes there, it changes here, and nowhere else in the tests.</summary>
        [Test]
        public void EveryItem_HasItsPrice()
        {
            var prices = new[]
            {
                (Item.Stamp, 300), (Item.Tape, 200), (Item.Compass, 200), (Item.CorrectionPen, 350),
                (Item.Highlighter, 200), (Item.TimeCard, 150), (Item.RedPen, 200), (Item.Stopwatch, 150),
                (Item.CleanSheet, 150), (Item.PiggyBank, 250), (Item.Sticker, 200), (Item.Eraser, 450),
                (Item.Magnifier, 150), (Item.Hourglass, 400), (Item.BigSheet, 300), (Item.SecondNotebook, 350),
            };
            Assert.That(prices.Select(p => p.Item1), Is.EqualTo(All));
            foreach (var (item, price) in prices) Assert.That(Run.PriceOf(item), Is.EqualTo(price), $"{item}");
        }

        [Test]
        public void EveryShop_ShowsThreeDifferentItems_ThatAreUnlockedAndNotHeld([Range(0, 9)] int seed)
        {
            var unlocked = All.Where(item => (int)item % 2 == 0).ToArray();
            Assert.That(unlocked, Has.Length.EqualTo(8));
            var run = Run.Start(seed, unlocked);
            for (var stage = 1; stage < 8; stage++)
            {
                run = Won(run, 1000);
                Assert.That(run.Offers, Has.Count.EqualTo(3));
                Assert.That(run.Offers, Has.None.Null, $"stage {stage}");
                Assert.That(run.Offers, Is.Unique, $"stage {stage}");
                Assert.That(run.Offers, Is.SubsetOf(unlocked), $"stage {stage}");
                Assert.That(run.Offers.Intersect(run.Items.Cast<Item?>()), Is.Empty, $"stage {stage}");
                run = BuyAll(run).LeaveShop();
            }
            Assert.That(run.Items, Has.Count.EqualTo(Run.MostItems), "with coins like that the hand fills up, and the shops go on with the three that are left");
        }

        [Test]
        public void WhenFewerThanThreeItemsAreLeft_PlacesStayEmpty()
        {
            var shop = Shop(1000, Item.Tape, Item.Eraser);
            Assert.That(shop.Offers.Take(2), Is.EquivalentTo(new[] { Item.Tape, Item.Eraser }));
            Assert.That(shop.Offers, Has.Count.EqualTo(3));
            Assert.That(shop.Offers[2], Is.Null);
            Assert.That(shop.CanBuy(2), Is.False);
            Assert.That(Shop(1000).Offers, Is.EqualTo(NoOffers), "nothing is unlocked");
        }

        [Test]
        public void Buying_TakesTheCoins_AddsTheItem_AndLeavesItsPlaceEmpty()
        {
            var shop = Shop(10_000, Item.Stamp, Item.Hourglass, Item.TimeCard);
            var place = PlaceOf(shop, Item.Hourglass);
            var price = Run.PriceOf(Item.Hourglass);
            Assert.That((shop.Price(place), shop.CanBuy(place)), Is.EqualTo((price, true)));

            var bought = shop.Buy(place);
            Assert.That((bought.Phase, bought.Stage, bought.Coins, bought.Score), Is.EqualTo((RunPhase.Shop, 1, 10_000 - price, 10_000)), "what is spent stays in the score");
            Assert.That(bought.Items, Is.EqualTo(new[] { Item.Hourglass }));
            Assert.That(bought.Offers, Is.EqualTo(shop.Offers.Select((item, at) => at == place ? null : item)), "the other two stay where they are");
            Assert.That(bought.CanBuy(place), Is.False);
            Assert.Throws<InvalidOperationException>(() => bought.Buy(place));
            Assert.Throws<InvalidOperationException>(() => bought.Price(place), "nothing lies there");
            Assert.That((shop.Coins, shop.Items.Count, shop.Offers[place]), Is.EqualTo((10_000, 0, (Item?)Item.Hourglass)), "a run never changes");

            Assert.That(bought.Buy(PlaceOf(bought, Item.TimeCard)).Items, Is.EqualTo(new[] { Item.Hourglass, Item.TimeCard }), "in the order they were bought");
        }

        [Test]
        public void ThereAreThreePlaces_AndNoOthers([Values(-1, 3)] int place)
        {
            var shop = Shop(1000, All);
            Assert.That(shop.CanBuy(place), Is.False);
            Assert.Throws<InvalidOperationException>(() => shop.Buy(place));
            Assert.Throws<InvalidOperationException>(() => shop.Price(place));
        }

        [Test]
        public void WithoutEnoughCoins_NothingIsBought()
        {
            var price = Run.PriceOf(Item.Eraser);
            var poor = Shop(price - 1, Item.Eraser);
            Assert.That(poor.CanBuy(0), Is.False);
            Assert.Throws<InvalidOperationException>(() => poor.Buy(0));
            Assert.That(Shop(price, Item.Eraser).Buy(0).Coins, Is.EqualTo(0), "the price to the coin is enough");
        }

        [Test]
        public void FiveItemsAreTheMost_AndDroppingOneMakesRoom()
        {
            var run = BuyAll(Shop(10_000, All.Take(6).ToArray()));
            run = BuyAll(Won(run.LeaveShop()));
            Assert.That(run.Items, Has.Count.EqualTo(5), "three from the first shop, and two of the three others");
            var place = Enumerable.Range(0, 3).Single(at => run.Offers[at] != null);
            var sixth = run.Offers[place]!.Value;
            Assert.That(run.CanBuy(place), Is.False, "the coins are there, the room is not");
            Assert.Throws<InvalidOperationException>(() => run.Buy(place));
            Assert.Throws<ArgumentException>(() => run.Drop(sixth), "it is not held");

            var dropped = run.Items[0];
            var lighter = run.Drop(dropped);
            Assert.That((lighter.Phase, lighter.Coins), Is.EqualTo((RunPhase.Shop, run.Coins)), "nothing comes back for it");
            Assert.That(lighter.Items, Is.EqualTo(run.Items.Skip(1)));
            Assert.That(lighter.Offers, Is.EqualTo(run.Offers), "and it does not lie in the shop now");
            Assert.That(run.Items, Has.Count.EqualTo(5), "a run never changes");

            Assert.That(lighter.CanBuy(place));
            var full = lighter.Buy(place);
            Assert.That(full.Items, Is.EqualTo(run.Items.Skip(1).Append(sixth)));
            Assert.That(Won(full.LeaveShop()).Offers, Is.EqualTo(new Item?[] { dropped, null, null }), "in a later shop it can be bought again");
        }

        [Test]
        public void OtherThree_CostsFifty_AndFiftyMoreEachTimeInTheSameShop()
        {
            var shop = Shop(1000, All);
            Assert.That((shop.RerollPrice, shop.CanReroll), Is.EqualTo((50, true)));

            var once = shop.Reroll();
            Assert.That((once.Phase, once.Stage, once.Coins, once.Score, once.RerollPrice), Is.EqualTo((RunPhase.Shop, 1, 950, 1000, 100)));
            var twice = once.Reroll();
            Assert.That((twice.Coins, twice.RerollPrice), Is.EqualTo((850, 150)));
            Assert.That(twice.Reroll().Coins, Is.EqualTo(700));
            Assert.That((shop.Coins, shop.RerollPrice), Is.EqualTo((1000, 50)), "a run never changes");

            Assert.That(Won(twice.LeaveShop()).RerollPrice, Is.EqualTo(50), "the next shop starts again");
        }

        [Test]
        public void OtherThree_NeedsItsPrice()
        {
            var poor = Shop(49, All);
            Assert.That(poor.CanReroll, Is.False);
            Assert.Throws<InvalidOperationException>(() => poor.Reroll());
            Assert.That(Shop(50, All).Reroll().Coins, Is.EqualTo(0), "the price to the coin is enough");

            var once = Shop(149, All).Reroll();
            Assert.That((once.Coins, once.CanReroll), Is.EqualTo((99, false)), "the second time costs 100");
            Assert.Throws<InvalidOperationException>(() => once.Reroll());
        }

        [Test]
        public void OtherThree_AreOthers([Range(0, 9)] int seed)
        {
            var shop = Won(Run.Start(seed, All), 1000);
            var again = shop.Reroll();
            Assert.That(again.Offers, Has.None.Null);
            Assert.That(again.Offers, Is.Unique);
            Assert.That(again.Offers.Intersect(shop.Offers), Is.Empty, "none of the three that lay there");
            Assert.That(again.Reroll().Offers.Intersect(again.Offers), Is.Empty);
        }

        [Test]
        public void OtherThree_IsDrawnAnewEveryTime()
        {
            var backToTheFirst = Enumerable.Range(0, 20).Count(seed =>
            {
                var shop = Won(Run.Start(seed, All), 1000);
                return shop.Reroll().Reroll().Offers.OrderBy(item => item).SequenceEqual(shop.Offers.OrderBy(item => item));
            });
            Assert.That(backToTheFirst, Is.LessThan(3), "asking twice does not lead back to the first three: how often it was asked counts too");
        }

        [Test]
        public void OtherThree_NeverShowsWhatThePlayerHolds_AndFillsUpWithWhatLayThere()
        {
            var four = new[] { Item.Stamp, Item.Tape, Item.Compass, Item.Eraser };
            var bought = Shop(10_000, four).Buy(0);
            Assert.That(bought.CanReroll, "one of the four did not lie there");
            Assert.That(bought.Reroll().Offers, Is.EquivalentTo(four.Except(bought.Items)), "that one, and the two that were not bought");
        }

        [Test]
        public void OtherThree_IsNotSold_WhenTheSameThreeWouldComeBack()
        {
            var shop = Shop(10_000, Item.Stamp, Item.Tape, Item.Compass);
            Assert.That(shop.CanReroll, Is.False);
            Assert.Throws<InvalidOperationException>(() => shop.Reroll());
            Assert.That(Shop(10_000).CanReroll, Is.False, "nothing is unlocked");
        }

        [Test]
        public void ADroppedItem_CanComeBackWithOtherThree()
        {
            var four = new[] { Item.Stamp, Item.Tape, Item.Compass, Item.Eraser };
            var run = Won(BuyAll(Shop(10_000, four)).LeaveShop());
            var last = four.Single(item => !run.Items.Contains(item));
            Assert.That(run.Offers, Is.EqualTo(new Item?[] { last, null, null }));
            Assert.That(run.CanReroll, Is.False);

            var dropped = run.Items[1];
            run = run.Drop(dropped);
            Assert.That(run.Offers, Is.EqualTo(new Item?[] { last, null, null }), "it does not lie in the shop at once");
            Assert.That(run.Reroll().Offers.Where(item => item != null), Is.EquivalentTo(new[] { last, dropped }));
        }

        [TestCase(0, 0)]
        [TestCase(95, 9)]
        [TestCase(300, 30)]
        [TestCase(1000, 30)]
        public void ThePiggyBank_PaysBeforeAGame_OneCoinForEveryTenHeld_AtMostThirty(int coins, int paid)
        {
            var shop = Shop(coins + Run.PriceOf(Item.PiggyBank), Item.PiggyBank).Buy(0);
            var run = shop.LeaveShop();
            Assert.That((shop.Coins, run.Coins - shop.Coins, run.Score), Is.EqualTo((coins, paid, shop.Score)), "what it pays is no score");
            Assert.That(Shop(coins, Item.PiggyBank).LeaveShop().Coins, Is.EqualTo(coins), "and without it nothing is paid");
        }

        [Test]
        public void WithTheSticker_TheFirstPlaceCostsHalf()
        {
            int Full(Run run, int place) => Run.PriceOf(run.Offers[place]!.Value);

            var run = Shop(10_000, Item.Sticker, Item.Stamp, Item.Eraser, Item.Hourglass);
            Assert.That(Enumerable.Range(0, 3).Select(run.Price), Is.EqualTo(Enumerable.Range(0, 3).Select(place => Full(run, place))), "without it every place costs its price");

            // The Sticker is the only one that can come when it does not lie there.
            if (PlaceOf(run, Item.Sticker) < 0) run = run.Reroll();
            run = Won(run.Buy(PlaceOf(run, Item.Sticker)).LeaveShop());
            Assert.That(run.Offers, Has.None.Null, "the three others");
            Assert.That(Enumerable.Range(0, 3).Select(run.Price), Is.EqualTo(new[] { Full(run, 0) / 2, Full(run, 1), Full(run, 2) }));
            Assert.That(run.Buy(0).Coins, Is.EqualTo(run.Coins - Full(run, 0) / 2));
            Assert.That(run.Drop(Item.Sticker).Price(0), Is.EqualTo(Full(run, 0)), "it has to be held");
        }

        [Test]
        public void TheShops_DoNotDependOnHowTheUnlockedItemsWereHandedIn()
        {
            Assert.That(Won(Run.Start(7, All.Reverse().ToArray())).Offers, Is.EqualTo(Won(Run.Start(7, All)).Offers));
            Assert.That(Shop(0, Item.Tape, Item.Tape, Item.Tape).Offers, Is.EqualTo(new Item?[] { Item.Tape, null, null }), "an item is there once");
        }

        /// <summary>A run must not be decided by what the shops happen to show, so no item may come up more often than the others.</summary>
        [Test]
        public void EveryItem_ComesUpAboutAsOftenAsAnyOther()
        {
            var eight = All.Take(8).ToArray();
            var shown = Enumerable.Range(0, 2000).SelectMany(seed => Won(Run.Start(seed, eight)).Offers).GroupBy(item => item).ToDictionary(group => group.Key!.Value, group => group.Count());
            Assert.That(shown.Keys, Is.EquivalentTo(eight));
            Assert.That(shown.Values, Is.All.InRange(650, 850), "three of eight in 2000 shops are 750 times");

            var first = Enumerable.Range(0, 2000).GroupBy(seed => Won(Run.Start(seed, eight)).Offers[0]).Select(group => group.Count());
            Assert.That(first, Is.All.InRange(180, 320), "and 250 times in the first place, which the Sticker makes cheap");
        }

        [Test]
        public void TheSameSeed_MeetsTheSameShops_AndAnotherSeedMostlyOthers()
        {
            // What the seven shops of a run show, each one before and after "other three".
            static List<string> Shops(int seed)
            {
                var seen = new List<string>();
                var run = Run.Start(seed, All);
                for (var stage = 1; stage < 8; stage++)
                {
                    run = Won(run, 100);
                    seen.Add(string.Join(",", run.Offers));
                    run = run.Reroll();
                    seen.Add(string.Join(",", run.Offers));
                    run = run.LeaveShop();
                }
                return seen;
            }

            Assert.That(Shops(3), Is.EqualTo(Shops(3)));
            Assert.That(Shops(3).Distinct().Count(), Is.GreaterThan(10), "the fourteen of one run are not alike");
            Assert.That(Enumerable.Range(0, 50).Select(seed => Shops(seed)[0]).Distinct().Count(), Is.GreaterThan(40), "the first shops of fifty seeds");
            Assert.That(Enumerable.Range(0, 50).Count(seed => Shops(seed)[0] == Shops(seed + 1)[0]), Is.LessThan(5), "seeds next to each other");
        }

        /// <summary>Everything of a run that can be seen, for comparing two of them.</summary>
        static string Dump(Run run) => string.Join(" | ", run.Phase, run.Stage, run.Opponent?.Number, run.Player, run.Coins, run.Score,
            string.Join(",", run.Items),
            string.Join(",", run.Offers.Select((item, place) => item == null ? "-" : $"{item} {run.Price(place)} {run.CanBuy(place)}")),
            run.RerollPrice, run.CanReroll, run.Game);

        /// <summary>The run after it was written and read. It has to be the same in everything that can be seen.</summary>
        static Run Saved(Run run)
        {
            var read = Run.Read(run.Write());
            Assert.That(Dump(read), Is.EqualTo(Dump(run)));
            Assert.That(read.Write(), Is.EqualTo(run.Write()));
            return read;
        }

        const string OddLine = "  0 0 0 0, 1 0 -1 1 rot90 | E=1; M=0 = , Tiếng Việt: ầ ễ ự đ ơ \t end game= ";

        /// <summary>
        /// A whole run by a script: every game is begun, some are drawn first, all are won, and every shop buys, drops and asks
        /// for other three. After every step the run goes through <paramref name="between"/>, and what can be seen is noted.
        /// </summary>
        static List<string> Script(int seed, Func<Run, Run> between)
        {
            var seen = new List<string>();
            Run Step(string what, Run run)
            {
                run = between(run);
                seen.Add($"{what}: {Dump(run)}");
                return run;
            }

            var run = Step("started", Run.Start(seed, All));
            for (var game = 0; game < 8; game++)
            {
                run = Step("playing", run.Playing(OddLine + game));
                if (game % 3 == 1) run = Step("playing", Step("drawn", run.AfterGame(GameResult.Draw, 0)).Playing(OddLine));
                run = Step("won", Won(run, 2000 + 40 * game));
                if (run.Phase != RunPhase.Shop) break;

                if (run.Items.Count == Run.MostItems) run = Step("dropped", run.Drop(run.Items[game % Run.MostItems]));
                for (var place = 0; place < 3; place++)
                    if (run.CanBuy(place)) run = Step("bought", run.Buy(place));
                if (run.CanReroll) run = Step("other three", run.Reroll());
                if (game % 2 == 0 && run.CanReroll) run = Step("other three", run.Reroll());
                for (var place = 2; place >= 0; place--)
                    if (run.CanBuy(place)) run = Step("bought", run.Buy(place));
                run = Step("left", run.LeaveShop());
            }
            return seen;
        }

        [Test]
        public void ARunThatWasWrittenAndRead_IsTheSameAtEveryPoint_AndMeetsTheSameShopsLater([Range(0, 5)] int seed)
        {
            var seen = Script(seed, run => run);
            Assert.That(seen.Last(), Does.StartWith("won: Cleared | 8 | "));
            Assert.That(seen.Select(point => point.Split(':')[0]).Distinct(),
                Is.EquivalentTo(new[] { "started", "playing", "drawn", "won", "dropped", "bought", "other three", "left" }), "the script does all there is to do");
            Assert.That(seen.Count(point => point.Contains(OddLine)), Is.EqualTo(8 + 3), "every game was left in the middle, and three of them twice");

            Assert.That(Script(seed, Saved), Is.EqualTo(seen), "written and read after every step, and played on from what was read");
        }

        [Test]
        public void ARunThatHasEnded_IsWrittenAndReadToo()
        {
            var shop = Won(AtStage(2), 500);
            var ended = new[] { Lost(AtStage(3)), AtStage(3).Playing(OddLine).GiveUp(), BuyAll(shop).GiveUp(), Won(AtStage(7), 10) };
            Assert.That(ended.Select(run => Saved(run).Phase), Is.EqualTo(new[] { RunPhase.Over, RunPhase.Over, RunPhase.Over, RunPhase.Cleared }));
        }

        [Test]
        public void TheLineOfAGame_ComesBackAsItWas()
        {
            var lines = new[]
            {
                "", " ", "0 0 0 0, 1 0 -1 1 rot90, 0 1 2 2 expand", "end", "game=", "=", "phase=Shop", "caro5d run 1", "  spaces on both sides  ",
                "a tab\tinside and one at the end\t", "| , ; : = # \" ' \\ / [ ] { } < >", "Tiếng Việt: ầ ễ ự đ ơ Đ", OddLine,
                "\u2028 \u2029 \u0085 \v \f \u00A0", "a dice \U0001F3B2 and nothing \0 inside",
            };
            foreach (var line in lines)
                Assert.That(Saved(AtStage(1).Playing(line)).Game, Is.EqualTo(line));
        }

        /// <summary>
        /// The text of a run in the shop before opponent 4, line by line. This is how a saved run looks, and a change to it
        /// must not make the runs that players have saved unreadable.
        /// </summary>
        static readonly string[] SavedShop =
        {
            "caro5d run 2",
            "seed=-7",
            "unlocked=Stamp,Tape,Compass,Highlighter,TimeCard,RedPen,Stopwatch,Eraser,Hourglass",
            "phase=Shop",
            "stage=3",
            "coins=240",
            "score=1180",
            "items=Tape,TimeCard",
            "offers=Stamp,,Hourglass",
            "rerolls=1",
            "game=",
            "end",
        };

        static string Text(IEnumerable<string> lines) => string.Join("\n", lines) + "\n";

        /// <summary>The saved shop with another value in one line.</summary>
        static string With(string key, string value)
        {
            Assert.That(SavedShop.Count(line => line.StartsWith(key + "=")), Is.EqualTo(1), key);
            return Text(SavedShop.Select(line => line.StartsWith(key + "=") ? $"{key}={value}" : line));
        }

        [Test]
        public void ASavedRun_IsReadAsItWasWritten()
        {
            var run = Run.Read(Text(SavedShop));
            Assert.That((run.Phase, run.Stage, run.Coins, run.Score, run.Game), Is.EqualTo((RunPhase.Shop, 3, 240, 1180, "")));
            Assert.That(run.Items, Is.EqualTo(new[] { Item.Tape, Item.TimeCard }));
            Assert.That(run.Offers, Is.EqualTo(new Item?[] { Item.Stamp, null, Item.Hourglass }));
            Assert.That(run.RerollPrice, Is.EqualTo(100), "other three was bought once");
            Assert.That(run.Write(), Is.EqualTo(Text(SavedShop)));

            Assert.That(Run.Read(string.Join("\r\n", SavedShop)).Write(), Is.EqualTo(Text(SavedShop)), "the ends of the lines may be those of Windows, and the last one may be missing");
            Assert.That(Run.Read(With("game", "")).LeaveShop().Playing(OddLine).Write(), Does.Contain($"\ngame={OddLine}\nend\n"));
        }

        /// <summary>The stones at the start belong to the run: whoever closes the app and comes back meets the same ones.</summary>
        [Test]
        public void EveryGameOfARun_HasItsOwnStones_AndTheyStay()
        {
            string Stones(Run run) => string.Join(" ", run.Setup.X.Stones.Concat(run.Setup.O.Stones));
            Assert.That(Stones(Run.Read(Holding(3).Write())), Is.EqualTo(Stones(Holding(3))));
            Assert.That(Enumerable.Range(0, 8).Select(stage => Stones(Holding(stage))).Distinct().Count(), Is.GreaterThan(5), "another opponent, another start");
            Assert.That(Enumerable.Range(0, 20).Select(seed => Stones(Run.Start(seed, All))).Distinct().Count(), Is.GreaterThan(10), "another run, another start");
        }

        /// <summary>
        /// A run that was saved when games began on an empty board, and two items were about energy. It goes on with its
        /// coins and its items. Only the game that was going on starts again, because its stones do not fit the new board.
        /// </summary>
        [Test]
        public void ARunFromBeforeTheStones_GoesOn()
        {
            var old = Text(SavedShop).Replace("run 2", "run 1").Replace("Stamp", "Battery").Replace("items=Tape", "items=OldPhoto");
            var run = Run.Read(old);
            Assert.That((run.Phase, run.Stage, run.Coins), Is.EqualTo((RunPhase.Shop, 3, 240)));
            Assert.That(run.Items, Is.EqualTo(new[] { Item.CorrectionPen, Item.TimeCard }));
            Assert.That(run.Offers[0], Is.EqualTo(Item.Stamp));
            Assert.That(run.Write(), Does.StartWith("caro5d run 2\n"));

            var playing = Holding(3).Playing("0 0 0 0, 0 1 1 1").Write();
            Assert.That(Run.Read(playing).Game, Is.EqualTo("0 0 0 0, 0 1 1 1"));
            Assert.That(Run.Read(playing.Replace("run 2", "run 1")).Game, Is.Empty);
        }

        /// <summary>Some languages write the sign of a number in their own way, and a text that was saved in one has to be read in every other.</summary>
        [Test]
        public void TheText_DoesNotDependOnTheLanguageOfTheMachine()
        {
            var machine = CultureInfo.CurrentCulture;
            var other = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            other.NumberFormat.NegativeSign = "~";
            try
            {
                CultureInfo.CurrentCulture = other;
                Assert.That((-7).ToString(), Is.EqualTo("~7"), "this machine writes numbers in another way now");
                Assert.That(Run.Read(Text(SavedShop)).Write(), Is.EqualTo(Text(SavedShop)));
            }
            finally
            {
                CultureInfo.CurrentCulture = machine;
            }
        }

        [Test]
        public void ARunThatWasRead_ShowsOtherThreeFromItsOwnSeedAndItsOwnItems()
        {
            var run = Run.Read(With("coins", "1000"));
            var again = run.Reroll();
            Assert.That((again.Coins, again.RerollPrice), Is.EqualTo((900, 150)));
            Assert.That(again.Offers, Is.SubsetOf(new[] { Item.Compass, Item.Highlighter, Item.RedPen, Item.Stopwatch, Item.Eraser }), "unlocked, not held, and not there before");
            Assert.That(again.Offers, Has.None.Null);
            Assert.That(Run.Read(With("coins", "1000")).Reroll().Offers, Is.EqualTo(again.Offers));
            Assert.That(Enumerable.Range(0, 20).Select(seed => string.Join(",", Run.Read(With("coins", "1000").Replace("seed=-7", $"seed={seed}")).Reroll().Offers)).Distinct().Count(),
                Is.GreaterThan(5), "the seed that was read is the one that draws");
        }

        [TestCase("seed", "")]
        [TestCase("seed", "seven")]
        [TestCase("seed", "99999999999")]
        [TestCase("unlocked", "Stamp,Pencil", Description = "no such item")]
        [TestCase("unlocked", "Stamp,Tape,Stamp")]
        [TestCase("phase", "")]
        [TestCase("phase", "Lunch")]
        [TestCase("phase", "shop", Description = "a phase is written as it is named")]
        [TestCase("phase", "1")]
        [TestCase("phase", "Cleared", Description = "after three wins")]
        [TestCase("phase", "Game", Description = "items lie in a shop, and there is none")]
        [TestCase("phase", "Over", Description = "items lie in a shop, and there is none")]
        [TestCase("stage", "")]
        [TestCase("stage", "-1")]
        [TestCase("stage", "9")]
        [TestCase("stage", "8", Description = "all eight are beaten, and the run is not cleared")]
        [TestCase("stage", "three")]
        [TestCase("stage", "3.0")]
        [TestCase("coins", "-1")]
        [TestCase("coins", "")]
        [TestCase("coins", "1,000")]
        [TestCase("coins", "99999999999")]
        [TestCase("score", "-1")]
        [TestCase("score", "many")]
        [TestCase("items", "Tape,Pencil", Description = "no such item")]
        [TestCase("items", "Tape,Tape", Description = "held twice")]
        [TestCase("items", "Tape,TimeCard,Compass,RedPen,Stopwatch,Eraser", Description = "six")]
        [TestCase("items", "tape")]
        [TestCase("items", "1")]
        [TestCase("items", "Tape,")]
        [TestCase("items", " Tape")]
        [TestCase("items", "Tape, TimeCard")]
        [TestCase("items", "Stamp", Description = "it lies in the shop too")]
        [TestCase("offers", "Stamp,Hourglass", Description = "two places")]
        [TestCase("offers", "Stamp,,Hourglass,", Description = "four places")]
        [TestCase("offers", "")]
        [TestCase("offers", "Stamp,,Pencil")]
        [TestCase("offers", "Stamp,,Stamp", Description = "the same item twice")]
        [TestCase("offers", "Stamp,,Tape", Description = "it is held")]
        [TestCase("rerolls", "-1")]
        [TestCase("rerolls", "")]
        [TestCase("rerolls", "once")]
        [TestCase("rerolls", "42949672", Description = "the price of the next one is more than a number holds")]
        [TestCase("game", "0 0 0 0", Description = "no game goes on in a shop")]
        public void ATextWithAWrongValue_IsNotARun(string key, string value) =>
            Assert.Throws<FormatException>(() => Run.Read(With(key, value)), $"{key}={value}");

        [Test]
        public void ATextWithAMissingLine_OrOneTooMany_IsNotARun()
        {
            for (var at = 0; at < SavedShop.Length; at++)
            {
                var line = SavedShop[at];
                Assert.Throws<FormatException>(() => Run.Read(Text(SavedShop.Where((_, i) => i != at))), $"without \"{line}\"");
                Assert.Throws<FormatException>(() => Run.Read(Text(SavedShop.Take(at + 1).Concat(SavedShop.Skip(at)))), $"twice \"{line}\"");
                Assert.Throws<FormatException>(() => Run.Read(Text(SavedShop.Take(at).Append("more=1").Concat(SavedShop.Skip(at)))), $"a line before \"{line}\"");
                if (at > 0 && at + 2 < SavedShop.Length)
                    Assert.Throws<FormatException>(() => Run.Read(Text(SavedShop.Take(at).Append(SavedShop[at + 1]).Append(line).Concat(SavedShop.Skip(at + 2)))), $"\"{line}\" after the next line");
            }
            Assert.Throws<FormatException>(() => Run.Read(Text(SavedShop.Append("more=1"))), "a line after the end");
            Assert.Throws<FormatException>(() => Run.Read(Text(SavedShop.Select(line => line == "stage=3" ? "stage 3" : line))), "no sign between the name and the value");
            Assert.Throws<FormatException>(() => Run.Read(Text(SavedShop.Select(line => line == "stage=3" ? " stage=3" : line))));
            Assert.Throws<FormatException>(() => Run.Read(Text(SavedShop.Select(line => line == "caro5d run 2" ? "caro5d run 3" : line))), "a version that does not exist yet");
        }

        [TestCase("")]
        [TestCase(" ")]
        [TestCase("\n")]
        [TestCase("end")]
        [TestCase("caro5d run 2")]
        [TestCase("caro5d run 2\nend\n")]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\nend\n", Description = "a saved game")]
        [TestCase("not a run at all")]
        public void OtherTexts_AreNotARun(string text) => Assert.Throws<FormatException>(() => Run.Read(text));

        /// <summary>Without the last line a text that was cut while it was saved could be read as another run: fewer coins, or a shorter game.</summary>
        [Test]
        public void ATextThatWasCutShort_IsNotARun()
        {
            var text = AtStage(3).Playing("0 0 0 0, 1 0 1 1, 0 1 2 2").Write();
            Assert.That(text, Does.EndWith("\nend\n"));
            Assert.That(Run.Read(text.Substring(0, text.Length - 1)).Write(), Is.EqualTo(text), "only the end of the last line may be missing");
            for (var length = 0; length < text.Length - 1; length++)
                Assert.Throws<FormatException>(() => Run.Read(text.Substring(0, length)), $"the first {length} characters");
        }

        /// <summary>
        /// A run in the game against the opponent after this many wins, holding these items. It is read from a text: no shop
        /// comes before the first game, so no step leads to a run that holds an item there.
        /// </summary>
        static Run Holding(int stage, params Item[] items) => Run.Read(Text(new[]
        {
            "caro5d run 2", "seed=7", $"unlocked={string.Join(",", All)}", "phase=Game", $"stage={stage}", "coins=0", "score=0",
            $"items={string.Join(",", items)}", "offers=,,", "rerolls=0", "game=", "end",
        }));

        static string Held(PlayerSetup hand) => $"{(hand.GoesAnywhere ? "anywhere" : hand.Jumps == PlayerSetup.NoLimit ? "after" : $"{hand.Jumps}")},{hand.ExpandCards},{hand.RotateCards}" + (hand.Stones.Count > 0 ? $"+{hand.Stones.Count}" : "");

        /// <summary>The game of a run in a few words: what the player holds, what the computer holds, and on what they play.</summary>
        static string Game(Run run)
        {
            var setup = run.Setup;
            var (player, computer) = run.Player == Side.X ? (setup.X, setup.O) : (setup.O, setup.X);
            return $"{Held(player)} against {Held(computer)}, {setup.Timelines} timelines, radius {setup.Radius}";
        }

        const string UsualGame = "after,1,1+2 against after,1,1+2, 1 timelines, radius 3";

        /// <summary>An opponent that changes nothing about the game. The stage of a run that stands at it is one less than its number.</summary>
        static Opponent Usual => Run.Ladder.First(o => o.Twist == Twist.None && Held(o.Hand) == "after,1,1");

        [Test]
        public void WithoutItems_AGameIsTheUsualOne_ButForWhatTheOpponentSays()
        {
            foreach (var opponent in Run.Ladder)
            {
                var run = Holding(opponent.Number - 1);
                var player = opponent.Twist == Twist.NobodyHasCards ? "after,0,0+2" : "after,1,1+2";
                Assert.That(Game(run), Is.EqualTo($"{player} against {Held(opponent.Hand)}+2, 1 timelines, radius 3"), $"opponent {opponent.Number}");
                Assert.That(run.Player, Is.EqualTo(opponent.Twist == Twist.YouMoveSecond ? Side.O : Side.X), $"opponent {opponent.Number}");
            }
            Assert.That(Game(Holding(Usual.Number - 1)), Is.EqualTo(UsualGame));
        }

        [TestCase(Item.Stamp, "after,1,1+3 against after,1,1+2, 1 timelines, radius 3")]
        [TestCase(Item.Tape, "after,2,1+2 against after,1,1+2, 1 timelines, radius 3")]
        [TestCase(Item.Compass, "after,1,2+2 against after,1,1+2, 1 timelines, radius 3")]
        [TestCase(Item.CorrectionPen, "after,1,1+2 against after,1,1+1, 1 timelines, radius 3")]
        [TestCase(Item.Hourglass, "anywhere,1,1+2 against after,1,1+2, 1 timelines, radius 3")]
        [TestCase(Item.BigSheet, "after,1,1+2 against after,1,1+2, 1 timelines, radius 4")]
        [TestCase(Item.SecondNotebook, "after,1,1+2 against after,1,1+2, 2 timelines, radius 3")]
        [TestCase(Item.Highlighter, UsualGame)]
        [TestCase(Item.TimeCard, UsualGame)]
        [TestCase(Item.RedPen, UsualGame)]
        [TestCase(Item.Stopwatch, UsualGame)]
        [TestCase(Item.CleanSheet, UsualGame)]
        [TestCase(Item.PiggyBank, UsualGame)]
        [TestCase(Item.Sticker, UsualGame)]
        [TestCase(Item.Eraser, UsualGame)]
        [TestCase(Item.Magnifier, UsualGame)]
        public void SevenItems_ChangeTheGame_AndTheOthersDoNot(Item item, string game) =>
            Assert.That(Game(Holding(Usual.Number - 1, item)), Is.EqualTo(game));

        /// <summary>All seven at once are more than a player can hold, so these are the hand, the rules, and two mixed hands of five.</summary>
        [TestCase("Stamp,Tape,Compass,CorrectionPen", "after,2,2+3 against after,1,1+1, 1 timelines, radius 3")]
        [TestCase("Hourglass,BigSheet,SecondNotebook", "anywhere,1,1+2 against after,1,1+2, 2 timelines, radius 4")]
        [TestCase("Stamp,Tape,Compass,CorrectionPen,Hourglass", "anywhere,2,2+3 against after,1,1+1, 1 timelines, radius 3")]
        [TestCase("SecondNotebook,BigSheet,Hourglass,CorrectionPen,Stamp", "anywhere,1,1+3 against after,1,1+1, 2 timelines, radius 4")]
        public void Items_ChangeTheGameTogether(string items, string game) =>
            Assert.That(Game(Holding(Usual.Number - 1, items.Split(',').Select(Enum.Parse<Item>).ToArray())), Is.EqualTo(game));

        [Test]
        public void WhenNobodyHasCards_TapeAndCompassAddNone()
        {
            var stage = Run.Ladder.First(o => o.Twist == Twist.NobodyHasCards).Number - 1;
            Assert.That(Game(Holding(stage, Item.Tape, Item.Compass)), Is.EqualTo(Game(Holding(stage))));
            Assert.That(Game(Holding(stage, Item.Tape, Item.Compass, Item.Stamp)), Does.StartWith("after,0,0+3 against "), "the Stamp works as ever");
        }

        [Test]
        public void TheCorrectionPen_TakesAStoneFromEveryOpponent()
        {
            foreach (var opponent in Run.Ladder)
                Assert.That(Game(Holding(opponent.Number - 1, Item.CorrectionPen)), Does.Contain($" against {Held(opponent.Hand)}+1, "), $"opponent {opponent.Number}");
        }

        [Test]
        public void WhenThePlayerMovesSecond_ItIsTheHandOfOThatTheItemsChange()
        {
            var second = Run.Ladder.First(o => o.Twist == Twist.YouMoveSecond);
            var setup = Holding(second.Number - 1, Item.Stamp, Item.Hourglass).Setup;
            Assert.That((Held(setup.X), Held(setup.O)), Is.EqualTo((Held(second.Hand) + "+2", "anywhere,1,1+3")));

            setup = Holding(second.Number - 1, Item.CorrectionPen).Setup;
            Assert.That((setup.X.Stones.Count, setup.O.Stones.Count), Is.EqualTo((1, 2)), "and the computer's hand is the one of X");
        }

        [Test]
        public void TheGame_IsTheOneAgainstTheOpponentThatTheRunStandsAt()
        {
            var third = Holding(2);
            Assert.That(Game(third), Does.Contain($" against {Held(Run.Ladder[2].Hand)}+2, "));
            Assert.That(Game(third), Is.Not.EqualTo(Game(Holding(1))), "this test needs two opponents that do not hold the same");
            Assert.That(Game(Lost(third)), Is.EqualTo(Game(third)), "the one that ended it");
            Assert.That(Game(Won(Holding(1))), Is.EqualTo(Game(third)), "in the shop, the one to play next");
            Assert.Throws<InvalidOperationException>(() => Game(Won(Holding(7))), "a cleared run has no game");
        }

        /// <summary>No step of a run leads to an item before the first game. The lab gives one, to ask what it is worth from there on.</summary>
        [Test]
        public void TheLab_CanGiveARunAnItem_ForNothing()
        {
            var run = Run.Start(7, All).Holding(Item.Stamp);
            Assert.That((run.Phase, run.Stage, run.Coins, run.Score), Is.EqualTo((RunPhase.Game, 0, 0, 0)));
            Assert.That(run.Items, Is.EqualTo(new[] { Item.Stamp }));
            Assert.That(run.Setup.X.Stones.Count, Is.EqualTo(3), "the first game is played with it");
            Assert.That(Run.Start(7, All).Items, Is.Empty, "a run never changes");
            Saved(run);

            Assert.That(AtStage(3).Holding(Item.Tape).Holding(Item.Eraser).Items, Is.EqualTo(new[] { Item.Tape, Item.Eraser }), "in a later game too, and after what is held");
            Assert.Throws<ArgumentException>(() => run.Holding(Item.Stamp), "it is held");
            var full = All.Take(Run.MostItems).Aggregate(Run.Start(7, All), (held, item) => held.Holding(item));
            Assert.Throws<ArgumentException>(() => full.Holding(All[Run.MostItems]), "there is no room");
            Assert.Throws<InvalidOperationException>(() => Won(run).Holding(Item.Tape), "not in a shop, where it could lie as well");

            for (var stage = 1; stage < 8; stage++)
            {
                run = Won(run);
                Assert.That(run.Offers, Has.None.EqualTo(Item.Stamp), $"the shop after {stage} wins shows what is held");
                run = run.LeaveShop();
            }
        }

        /// <summary>An opponent of the easy level that slips with every stone.</summary>
        static readonly Opponent Clumsy = new Opponent(1, Level.Easy, 1, new PlayerSetup(6, 1, 1));

        /// <summary>Two timelines with four stones on each. Nobody is close to a row, and X plays both boards next.</summary>
        static readonly GameState MiddleGame = TestGame.Play(GameState.Start(TestGame.TwoTimelines),
            "0 0 0 0", "1 0 1 1", "0 1 -1 0", "1 1 2 2", "0 2 0 1", "1 2 -2 -2", "0 3 3 3", "1 3 3 -3");

        static bool IsNextToAStone(GameState state, Move move) => TestGame.Timeline(state, move.Timeline).Latest.Stones
            .Any(stone => Math.Abs(stone.Key.X - move.Cell.X) <= 1 && Math.Abs(stone.Key.Y - move.Cell.Y) <= 1);

        [Test]
        public void AnOpponent_TakesAWinAtOnce_HoweverOftenItSlips([Range(0, 9)] int seed)
        {
            var four = TestGame.PlayWith("0,0,0", "0,0,0", string.Join(",", TestGame.Missed.Split(',').Take(8)));
            Assert.That(Clumsy.Choose(four, seed).ToString(), Is.EqualTo("0 8 3 0"));

            var missed = TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed);
            Assert.That(Clumsy.Choose(missed, seed).ToString(), Is.EqualTo("0 8 3 0"), "also by going back, which the easy level does not do on its own");
            Assert.That(new Bot(seed, Level.Easy).Choose(missed).Board, Is.EqualTo(10));
        }

        [Test]
        public void ASlip_IsAnOrdinaryStone_NextToAStone()
        {
            var moves = Enumerable.Range(0, 200).Select(seed => Clumsy.Choose(MiddleGame, seed)).ToList();
            foreach (var move in moves)
            {
                Assert.That(MiddleGame.TryApply(move).Error, Is.EqualTo(MoveError.None), $"{move}");
                Assert.That((move.Card, move.Board), Is.EqualTo((Card.None, 4)), $"{move}: no card, and no going back");
                Assert.That(IsNextToAStone(MiddleGame, move), $"{move} is far from every stone");
            }
            Assert.That(moves.Select(move => move.Timeline).Distinct(), Is.EquivalentTo(new[] { 0, 1 }), "on any board to play");
            Assert.That(moves.Select(move => $"{move}").Distinct().Count(), Is.GreaterThan(20), "and it is chance where");
        }

        [Test]
        public void OnEmptyBoards_ASlipIsAnyFreeCell()
        {
            var start = GameState.Start(TestGame.TwoTimelines);
            var moves = Enumerable.Range(0, 300).Select(seed => Clumsy.Choose(start, seed)).ToList();
            Assert.That(moves.Select(move => start.TryApply(move).Error), Is.All.EqualTo(MoveError.None));
            Assert.That(moves.Select(move => (move.Card, move.Board)), Is.All.EqualTo((Card.None, 0)));
            Assert.That(moves.Select(move => move.Timeline).Distinct(), Is.EquivalentTo(new[] { 0, 1 }));
            Assert.That(moves.Select(move => move.Cell).Distinct().Count(), Is.GreaterThan(40), "of 49 cells");

            // The second stone of the turn has to go to the board that is still empty.
            var one = TestGame.Play(start, "0 0 0 0");
            moves = Enumerable.Range(0, 300).Select(seed => Clumsy.Choose(one, seed)).ToList();
            Assert.That(moves.Select(move => one.TryApply(move).Error), Is.All.EqualTo(MoveError.None));
            Assert.That(moves.Select(move => (move.Card, move.Timeline, move.Board)), Is.All.EqualTo((Card.None, 1, 0)));
            Assert.That(moves.Select(move => move.Cell).Distinct().Count(), Is.GreaterThan(40), "of 49 cells");
        }

        [Test]
        public void TheFirstOpponent_SlipsAboutAsOftenAsItSays()
        {
            var first = Run.Ladder[0];
            var slips = Enumerable.Range(0, 2000).AsParallel().Count(seed => $"{first.Choose(MiddleGame, seed)}" != $"{new Bot(seed, first.Level).Choose(MiddleGame)}");
            Assert.That(slips / 2000.0, Is.InRange(first.Slips - 0.05, first.Slips + 0.05), "a stone that is not what the level plays is a slip");
        }

        [Test]
        public void AnOpponentThatNeverSlips_PlaysWhatItsLevelPlays_WithTheSameSeed([Values(Level.Easy, Level.Normal, Level.Hard)] Level level)
        {
            // On empty boards many cells are as good as each other, so the seed decides.
            var (steady, start) = (new Opponent(1, level, 0, new PlayerSetup(6, 1, 1)), GameState.Start(TestGame.TwoTimelines));
            var stones = Enumerable.Range(0, 10).Select(seed => $"{new Bot(seed, level).Choose(start)}").ToList();
            Assert.That(stones.Distinct().Count(), Is.GreaterThan(1), "this test needs a position where the seed matters");
            Assert.That(Enumerable.Range(0, 10).Select(seed => $"{steady.Choose(start, seed)}"), Is.EqualTo(stones));
        }

        /// <summary>Whoever plays a whole game with one seed must not get an opponent that slips with every stone, or with none.</summary>
        [Test]
        public void WithOneSeedForAWholeGame_SomeStonesAreSlips([Range(0, 5)] int seed)
        {
            // Forty moments of a game that fills a board without a row, so there is never a win to take.
            var (everyFourth, moves) = (new Opponent(1, Level.Easy, 0.25, new PlayerSetup(6, 1, 1)), WinTests.FullBoardMoves());
            var slips = Enumerable.Range(0, 40).Select(stones => TestGame.Play(moves.Take(stones).ToArray()))
                .Count(state => $"{everyFourth.Choose(state, seed)}" != $"{new Bot(seed, Level.Easy).Choose(state)}");
            Assert.That(slips, Is.InRange(1, 25), "about ten of forty");
        }

        [Test]
        public void TheSameStateAndSeed_GiveTheSameStone()
        {
            // One opponent of every level, with a seed that slips and one that does not where it slips at all.
            foreach (var opponent in Run.Ladder.GroupBy(o => o.Level).Select(level => level.First()).Append(Clumsy))
                for (var seed = 0; seed < 2; seed++)
                    Assert.That($"{opponent.Choose(MiddleGame, seed)}", Is.EqualTo($"{opponent.Choose(MiddleGame, seed)}"), $"opponent {opponent.Number}, seed {seed}");
            Assert.That(Enumerable.Range(0, 20).Select(seed => $"{Clumsy.Choose(MiddleGame, seed)}").Distinct().Count(), Is.GreaterThan(5), "and another seed gives another stone");
        }

        static readonly Item[][] ItemsOfAGame =
        {
            new Item[0],
            new[] { Item.Stamp, Item.Tape, Item.Compass, Item.CorrectionPen },
            new[] { Item.Hourglass, Item.BigSheet, Item.SecondNotebook },
        };

        /// <summary>
        /// The seed of the game against every opponent, down, with every set of items, across. Any seed would do for what the
        /// test asks. These are the ones whose games were the shortest of a dozen, because a long game of the hard level on
        /// three big boards takes most of a minute. When the ladder or the computer changes, other seeds may be the quick ones.
        /// </summary>
        static readonly int[,] QuickGames =
        {
            { 1, 1, 3 },
            { 3, 3, 3 },
            { 0, 0, 2 },
            { 3, 3, 11 },
            { 0, 0, 2 },
            { 5, 5, 6 },
            { 2, 5, 8 },
            { 4, 4, 8 },
        };

        /// <summary>
        /// The rules and the computer's search have to agree on every game that a run can set up: boards of 9 by 9, three
        /// timelines, two cards of a kind, going back twice, a stone more or less at the start. One game for each, because the hard level is slow.
        /// </summary>
        [Test]
        public void AWholeGame_AgainstEveryOpponent_WithEveryKindOfItem_Ends([Range(1, 8)] int number, [Range(0, 2)] int items)
        {
            var run = Holding(number - 1, ItemsOfAGame[items]);
            var seed = QuickGames[number - 1, items];
            var (opponent, player) = (run.Opponent!, new Bot(seed, Level.Normal));
            var state = GameState.Start(run.Setup);
            while (state.Result == GameResult.InProgress)
            {
                Assert.That(state.History.Count, Is.LessThan(400), GameRecord.Write(state));
                var move = state.ToMove == run.Player ? player.Choose(state) : opponent.Choose(state, 1000 * seed + state.History.Count);
                var result = state.TryApply(move);
                Assert.That(result.Error, Is.EqualTo(MoveError.None), $"{move} after\n{GameRecord.Write(state)}");
                state = result.State;
            }
        }
    }
}
