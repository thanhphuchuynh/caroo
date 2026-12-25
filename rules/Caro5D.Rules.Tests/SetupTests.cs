using System;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>What the items of a run change about a game before its first move: the hands, the boards, the timelines.</summary>
    public class SetupTests
    {
        static readonly PlayerSetup Hand = new PlayerSetup(6, 1, 1);
        static readonly GameSetup Three = new GameSetup(Hand, Hand, 3);

        [Test]
        public void AHand_HoldsUpToThreeCardsOfEachKind()
        {
            var hand = new PlayerSetup(6, 3, 3);
            Assert.That((hand.ExpandCards, hand.RotateCards), Is.EqualTo((3, 3)));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerSetup(6, 4, 3));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerSetup(6, 3, 4));
        }

        [Test]
        public void TheUsualGame_StartsOnSevenBySeven() =>
            Assert.That(new[] { GameSetup.Default, GameSetup.First, Lesson.Setup, Three }.Select(s => s.Radius), Is.All.EqualTo(3));

        [Test]
        public void OnTheBigSheet_EveryTimelineStartsWithNineByNine()
        {
            var state = GameState.Start(new GameSetup(Hand, Hand, 2, radius: 4));
            Assert.That(state.Timelines.Select(t => t.Latest.Radius), Is.EqualTo(new[] { 4, 4 }));
            Assert.That(TestGame.Try(state, "0 0 5 0"), Is.EqualTo(MoveError.CellOutside));

            state = TestGame.Play(state, "0 0 4 -4", "1 0 -4 4 expand");
            Assert.That(state.Timelines.Select(t => t.Latest.Radius), Is.EqualTo(new[] { 4, 5 }));
        }

        [TestCase(2)]
        [TestCase(5)]
        public void OtherSizes_AreRefused(int radius) =>
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSetup(Hand, Hand, 1, radius));

        [Test]
        public void WithThreeTimelines_EveryTurnPlaysThreeBoards()
        {
            var state = GameState.Start(Three);
            Assert.That(state.Timelines.Select(t => (t.Id, t.FirstNumber, t.Latest.Stones.Count())), Is.EqualTo(new[] { (0, 0, 0), (1, 0, 0), (2, 0, 0) }));
            Assert.That((state.ToMove, state.PlayableTimelines), Is.EqualTo((Side.X, new[] { 0, 1, 2 })));

            state = TestGame.Play(state, "2 0 0 0", "0 0 0 0");
            Assert.That((state.ToMove, state.PlayableTimelines), Is.EqualTo((Side.X, new[] { 1 })));
            state = TestGame.Play(state, "1 0 0 0");
            Assert.That((state.ToMove, state.PlayableTimelines), Is.EqualTo((Side.O, new[] { 0, 1, 2 })));
        }

        /// <summary>X has three stones on one timeline and the next two of the row on timeline 2.</summary>
        [TestCase(1, GameResult.XWins)]
        [TestCase(0, GameResult.InProgress)]
        public void WithThreeTimelines_OnlyNeighboursMakeARow(int three, GameResult expected)
        {
            var other = 1 - three;
            var state = TestGame.Play(GameState.Start(Three),
                $"{three} 0 -2 0", $"{other} 0 3 3", "2 0 1 0", "0 1 -3 3", "1 1 -3 3", "2 1 -3 3",
                $"{three} 2 -1 0", $"{other} 2 3 2", "2 2 2 0", "0 3 -3 2", "1 3 -3 2", "2 3 -3 2", $"{three} 4 0 0");
            Assert.That(state.Result, Is.EqualTo(expected));
            Assert.That(state.WinningLine?.Cells.Select(c => c.Timeline), Is.EqualTo(expected == GameResult.XWins ? new[] { 1, 1, 1, 2, 2 } : null));
        }

        [Test]
        public void WithThreeTimelines_JumpsMakeTimelinesOutsideThem()
        {
            var opened = TestGame.Play(GameState.Start(Three), "0 0 0 0", "1 0 0 0", "2 0 0 0", "0 1 1 1", "1 1 1 1", "2 1 1 1");
            Assert.That(TestGame.Ids(TestGame.Play(opened, "1 0 2 2")), Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(TestGame.Ids(TestGame.Play(opened, "0 2 1 0", "1 2 1 0", "2 2 1 0", "1 1 2 2")), Is.EqualTo(new[] { -1, 0, 1, 2 }));
        }

        [Test]
        public void WithThreeTimelines_TheTableKnowsHowEveryBoardWasTurned()
        {
            var table = new Table(TestGame.Play(GameState.Start(Three), "0 0 0 0", "1 0 0 0", "2 0 1 0 rot90"));
            Assert.That(table.AxesOf(2, 0), Is.EqualTo(Axes.Straight));
            Assert.That(table.AxesOf(2, 1), Is.EqualTo(Axes.Straight.After(Card.Rotate90)));
        }
    }
}
