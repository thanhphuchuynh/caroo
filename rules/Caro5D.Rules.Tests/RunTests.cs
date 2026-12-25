using System;
using System.Collections.Generic;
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

        static (int, int, int) Hand(PlayerSetup hand) => (hand.Energy, hand.ExpandCards, hand.RotateCards);

        /// <summary>The table that the lab tunes. When a number changes there, it changes here, and nowhere else in the tests.</summary>
        [Test]
        public void TheLadder_HasEightOpponents_WithABossAtFourAndAtEight() =>
            Assert.That(Run.Ladder.Select(o => (o.Number, o.Level, o.Slips, Hand(o.Hand), o.Twist, o.IsBoss)), Is.EqualTo(new[]
            {
                (1, Level.Easy, 0.25, (6, 0, 0), Twist.NobodyHasCards, false),
                (2, Level.Easy, 0.10, (6, 1, 1), Twist.None, false),
                (3, Level.Normal, 0.0, (3, 0, 0), Twist.None, false),
                (4, Level.Normal, 0.0, (6, 1, 1), Twist.YouMoveSecond, true),
                (5, Level.Normal, 0.0, (6, 1, 1), Twist.None, false),
                (6, Level.Hard, 0.0, (6, 0, 0), Twist.None, false),
                (7, Level.Hard, 0.0, (6, 1, 1), Twist.None, false),
                (8, Level.Hard, 0.0, (9, 2, 2), Twist.None, true),
            }));

        /// <summary>What must stay true however the ladder is tuned: the player is told everything that an opponent holds.</summary>
        [Test]
        public void TheLadder_HidesNothing()
        {
            Assert.That(Run.Ladder.Select(o => o.Number), Is.EqualTo(Enumerable.Range(1, 8)));
            foreach (var opponent in Run.Ladder)
            {
                Assert.That(opponent.Slips, Is.InRange(0, 1), $"opponent {opponent.Number}");
                Assert.That(opponent.Hand.FlatJumps, Is.False, $"opponent {opponent.Number}: no text says that it jumps for 1 energy");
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
                Assert.Throws<InvalidOperationException>(() => run.Drop(Item.Battery), $"{run.Phase}");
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
                (Item.Battery, 250), (Item.Tape, 200), (Item.Compass, 200), (Item.OldPhoto, 300),
                (Item.Highlighter, 200), (Item.TimeCard, 150), (Item.RedPen, 200), (Item.Stopwatch, 150),
                (Item.CleanSheet, 150), (Item.PiggyBank, 250), (Item.Sticker, 200), (Item.Eraser, 450),
                (Item.Magnifier, 150), (Item.Hourglass, 400), (Item.BigSheet, 300), (Item.ThirdNotebook, 350),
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
            var shop = Shop(1000, Item.Battery, Item.Hourglass, Item.TimeCard);
            var place = PlaceOf(shop, Item.Hourglass);
            var price = Run.PriceOf(Item.Hourglass);
            Assert.That((shop.Price(place), shop.CanBuy(place)), Is.EqualTo((price, true)));

            var bought = shop.Buy(place);
            Assert.That((bought.Phase, bought.Stage, bought.Coins, bought.Score), Is.EqualTo((RunPhase.Shop, 1, 1000 - price, 1000)), "what is spent stays in the score");
            Assert.That(bought.Items, Is.EqualTo(new[] { Item.Hourglass }));
            Assert.That(bought.Offers, Is.EqualTo(shop.Offers.Select((item, at) => at == place ? null : item)), "the other two stay where they are");
            Assert.That(bought.CanBuy(place), Is.False);
            Assert.Throws<InvalidOperationException>(() => bought.Buy(place));
            Assert.Throws<InvalidOperationException>(() => bought.Price(place), "nothing lies there");
            Assert.That((shop.Coins, shop.Items.Count, shop.Offers[place]), Is.EqualTo((1000, 0, (Item?)Item.Hourglass)), "a run never changes");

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
        public void OtherThree_NeverShowsWhatThePlayerHolds_AndFillsUpWithWhatLayThere()
        {
            var four = new[] { Item.Battery, Item.Tape, Item.Compass, Item.Eraser };
            var bought = Shop(10_000, four).Buy(0);
            Assert.That(bought.CanReroll, "one of the four did not lie there");
            Assert.That(bought.Reroll().Offers, Is.EquivalentTo(four.Except(bought.Items)), "that one, and the two that were not bought");
        }

        [Test]
        public void OtherThree_IsNotSold_WhenTheSameThreeWouldComeBack()
        {
            var shop = Shop(10_000, Item.Battery, Item.Tape, Item.Compass);
            Assert.That(shop.CanReroll, Is.False);
            Assert.Throws<InvalidOperationException>(() => shop.Reroll());
            Assert.That(Shop(10_000).CanReroll, Is.False, "nothing is unlocked");
        }

        [Test]
        public void ADroppedItem_CanComeBackWithOtherThree()
        {
            var four = new[] { Item.Battery, Item.Tape, Item.Compass, Item.Eraser };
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

            var run = Shop(10_000, Item.Sticker, Item.Battery, Item.Eraser, Item.Hourglass);
            Assert.That(Enumerable.Range(0, 3).Select(run.Price), Is.EqualTo(Enumerable.Range(0, 3).Select(place => Full(run, place))), "without it every place costs its price");

            // The Sticker is the only one that can come when it does not lie there.
            if (PlaceOf(run, Item.Sticker) < 0) run = run.Reroll();
            run = Won(run.Buy(PlaceOf(run, Item.Sticker)).LeaveShop());
            Assert.That(run.Offers, Has.None.Null, "the three others");
            Assert.That(Enumerable.Range(0, 3).Select(run.Price), Is.EqualTo(new[] { Full(run, 0) / 2, Full(run, 1), Full(run, 2) }));
            Assert.That(run.Buy(0).Coins, Is.EqualTo(run.Coins - Full(run, 0) / 2));
            Assert.That(run.Drop(Item.Sticker).Price(0), Is.EqualTo(Full(run, 0)), "it has to be held");
        }
    }
}
