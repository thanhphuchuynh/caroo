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
    }
}
