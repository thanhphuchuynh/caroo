using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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

        /// <summary>Three boards of 9 by 9, and X holds what the items of a run give: two of each card, and flat jumps.</summary>
        static readonly GameSetup WithItems = new GameSetup(new PlayerSetup(6, 2, 2, flatJumps: true), Hand, 3, radius: 4);

        static readonly GameSetup ThreeExpandCardsEach = new GameSetup(new PlayerSetup(6, 3, 1), new PlayerSetup(6, 3, 1), 3);

        /// <summary>The old boards that the rules let the side pay for.</summary>
        static IEnumerable<(int Timeline, int Board)> Affordable(GameState state, Side side) =>
            from timeline in state.Timelines
            from board in timeline.Boards.Take(timeline.Boards.Count - 1)
            where GameState.MoverOf(board.Number) == side && state.JumpCost(timeline.Id, board.Number) <= state.Energy(side)
            select (timeline.Id, board.Number);

        /// <summary>Whole games of the computer, so that the search and every helper have seen what a run can make of a game.</summary>
        [Test]
        public void HelpersAndBot_ManageWholeGames()
        {
            var starts = new[]
            {
                GameState.Start(WithItems),
                // Both sides play one of their cards on timeline 0 at once. From then on it cannot grow, and they hold two more each.
                TestGame.Play(GameState.Start(ThreeExpandCardsEach), "0 0 0 0 expand", "1 0 0 0", "2 0 0 0", "0 1 1 1 expand", "1 1 1 1", "2 1 1 1"),
            };
            var games = (from start in starts
                         from levels in new[] { (X: Level.Normal, O: Level.Normal), (X: Level.Hard, O: Level.Easy) }
                         from seed in Enumerable.Range(0, 3)
                         select (start, levels, seed)).ToList();
            int jumps = 0, expansions = 0, rotations = 0, atTheLimit = 0;

            Parallel.ForEach(games, game =>
            {
                var (x, o) = (new Bot(2 * game.seed + 1, game.levels.X), new Bot(2 * game.seed + 2, game.levels.O));
                var state = game.start;
                while (state.Result == GameResult.InProgress)
                {
                    foreach (var side in new[] { Side.X, Side.O })
                    {
                        var lab = Threats.Of(state, side).Where(t => Threats.IsReady(state, t, 0, state.PresentNumber!.Value + 1)).ToList();
                        if (NearWins.Of(state, side).Count > 0) Assert.That(lab, Is.Not.Empty, GameRecord.Write(state));
                        Assert.That(Threats.Past(state, side).Select(p => (p.Timeline.Id, p.Board.Number)), Is.EquivalentTo(Affordable(state, side)), GameRecord.Write(state));
                    }
                    Assert.That(() => (Texts.Chance(state), Texts.Danger(state), Overlay.Of(state).Count, new Table(state).Arrows.Count), Throws.Nothing, GameRecord.Write(state));

                    var mover = state.ToMove!.Value;
                    if (state.ExpandCards(mover) > 0 && state.Timelines.Any(t => state.PlayableTimelines.Contains(t.Id) && !t.Latest.CanGrow))
                        Interlocked.Increment(ref atTheLimit);
                    var move = (mover == Side.X ? x : o).Choose(state);
                    if (state.JumpCost(move.Timeline, move.Board) > 0) Interlocked.Increment(ref jumps);
                    if (move.Card == Card.Expand) Interlocked.Increment(ref expansions);
                    if (move.Card.IsRotation()) Interlocked.Increment(ref rotations);
                    state = TestGame.Play(state, move.ToString());
                }

                Assert.That(TestGame.Dump(GameRecord.Read(GameRecord.Write(state))), Is.EqualTo(TestGame.Dump(state)));
                var arrows = new Table(state).Arrows;
                foreach (var (side, hand) in new[] { (Side.X, state.Setup.X), (Side.O, state.Setup.O) })
                    Assert.That(arrows.Where(a => a.Jumper == side).Sum(a => a.Cost), Is.EqualTo(hand.Energy - state.Energy(side)), GameRecord.Write(state));
            });

            // Guards against games that never reach the rules they are here for: at the limit, the side to move holds
            // the card Expand and has a board to play that cannot grow.
            TestContext.Out.WriteLine($"{jumps} jumps, {expansions} expansions, {rotations} rotations, {atTheLimit} positions at the limit");
            Assert.That(new[] { jumps, expansions, rotations, atTheLimit }, Is.All.GreaterThan(0));
        }
    }
}
