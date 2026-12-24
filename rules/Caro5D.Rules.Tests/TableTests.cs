using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class TableTests
    {
        static readonly GameState Trick = TestGame.Play(TestGame.Trick.TrimEnd(',', ' ').Split(','));

        /// <summary>The end and the middle of 40 random games, one with two expanded boards, and one with many jumps from one board.</summary>
        static readonly Lazy<GameState[]> Games = new Lazy<GameState[]>(() => ParallelEnumerable.Range(0, 40).SelectMany(seed =>
        {
            var random = new Random(seed);
            var states = new List<GameState> { GameState.Start(GameSetup.Default) };
            while (states[states.Count - 1].Result == GameResult.InProgress)
            {
                var state = states[states.Count - 1];
                states.Add(state.TryApply(RandomPlayTests.Pick(state, random)).State);
            }
            return new[] { states[states.Count / 2], states[states.Count - 1] };
        }).Append(TestGame.Play("0 0 0 0 expand", "0 1 4 4 expand", "0 2 5 5", "0 3 1 1")).Append(Fan()).ToArray());

        /// <summary>Both sides spend all their energy on jumps from the first two boards.</summary>
        static GameState Fan()
        {
            var state = TestGame.Play("0 0 0 0", "0 1 1 1");
            while (state.Energy(Side.X) > 0 || state.Energy(Side.O) > 0)
                state = state.TryApply(state.LegalMoves().FirstOrDefault(m => m.Timeline == 0 && m.Board < 2) ?? state.LegalMoves().First()).State;
            Assert.That(state.Timelines, Has.Count.EqualTo(13));
            return state;
        }

        static IEnumerable<(int Timeline, Board Board)> Boards(GameState state) =>
            state.Timelines.SelectMany(t => t.Boards.Select(b => (t.Id, b)));

        [Test]
        public void EveryCell_IsHitWhereItIsDrawn()
        {
            foreach (var state in Games.Value)
            {
                var table = new Table(state);
                foreach (var (timeline, board) in Boards(state))
                    for (var y = -board.Radius; y <= board.Radius; y++)
                        for (var x = -board.Radius; x <= board.Radius; x++)
                        {
                            var spot = new Spot(timeline, board.Number, new Cell(x, y));
                            var at = table.At(spot);
                            foreach (var off in new[] { Vector2.Zero, new Vector2(.49f, .49f), new Vector2(-.49f, .49f), new Vector2(.49f, -.49f), new Vector2(-.49f, -.49f) })
                                if (!spot.Equals(table.Hit(at + off))) Assert.Fail($"{spot} is drawn at {at}, but {at + off} hits {table.Hit(at + off)}");
                            if (table.BoardAt(at) != (timeline, board.Number)) Assert.Fail($"{spot} is on {table.BoardAt(at)}");
                        }
            }
        }

        [Test]
        public void BetweenBoards_IsNothing()
        {
            var table = new Table(Trick);
            var half = table.BoardSize / 2;
            foreach (var (timeline, board) in Boards(Trick))
                foreach (var direction in new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY })
                {
                    var outside = table.Centre(timeline, board.Number) + direction * (half + .1f);
                    Assert.That(table.Hit(outside), Is.Null);
                    Assert.That(table.BoardAt(outside), Is.Null);
                }
            Assert.That(table.Hit(table.Centre(0, 9)), Is.Null, "no such board");
            Assert.That(table.Hit(table.Centre(5, 0)), Is.Null, "no such timeline");
            Assert.That(table.Hit(table.Centre(1, 2)), Is.Null, "the timeline starts later");
        }

        /// <summary>Half the side of a board.</summary>
        static float Half(Board board) => board.Radius + .5f;

        [Test]
        public void Boards_DoNotOverlap()
        {
            Assert.That(Games.Value.Max(g => new Table(g).BoardSize), Is.EqualTo(11), "a game with the largest board");
            foreach (var state in Games.Value)
            {
                var table = new Table(state);
                var boards = Boards(state).Select(b => (At: table.Centre(b.Timeline, b.Board.Number), Half: Half(b.Board))).ToList();
                for (var i = 0; i < boards.Count; i++)
                    for (var j = 0; j < i; j++)
                    {
                        var apart = Vector2.Abs(boards[i].At - boards[j].At) - new Vector2(boards[i].Half + boards[j].Half);
                        if (Math.Max(apart.X, apart.Y) < 2) Assert.Fail($"{boards[i]} and {boards[j]} are {apart} apart");
                    }
            }
        }

        [Test]
        public void HigherTimelines_AreDrawnAbove()
        {
            var table = new Table(Trick);
            Assert.That(table.Centre(1, 3).Y, Is.GreaterThan(table.Centre(0, 3).Y));
            Assert.That(table.Centre(1, 3).X, Is.EqualTo(table.Centre(0, 3).X));
            Assert.That(table.Centre(0, 4).X, Is.GreaterThan(table.Centre(0, 3).X), "time runs to the right");
            Assert.That(table.At(new Spot(0, 3, new Cell(1, 1))) - table.Centre(0, 3), Is.EqualTo(new Vector2(1, -1)), "y grows downwards");
        }

        [Test]
        public void Bounds_HoldEveryBoard()
        {
            foreach (var state in Games.Value)
            {
                var table = new Table(state);
                var (min, max) = table.Bounds;
                var boards = Boards(state).Select(b => (At: table.Centre(b.Timeline, b.Board.Number), Half: Half(b.Board))).ToList();
                Assert.That(min, Is.EqualTo(new Vector2(boards.Min(b => b.At.X - b.Half), boards.Min(b => b.At.Y - b.Half))));
                Assert.That(max, Is.EqualTo(new Vector2(boards.Max(b => b.At.X + b.Half), boards.Max(b => b.At.Y + b.Half))));
            }
        }

        [Test]
        public void Arrows_FollowTheHistory()
        {
            var arrows = new Table(Trick).Arrows;
            Assert.That(arrows.Select(a => (a.FromTimeline, a.FromBoard, a.ToTimeline, a.Jumper, a.Turn)), Is.EqualTo(new (int, int, int, Side?, Card)[]
            {
                (0, 0, 0, null, Card.None), (0, 1, 0, null, Card.None), (0, 2, 0, null, Card.None), (0, 3, 0, null, Card.None),
                (0, 2, 1, Side.X, Card.None),
            }));
            Assert.That(arrows.Select(a => a.Stone), Is.EqualTo(new[]
            {
                new Spot(0, 1, new Cell(0, 0)), new Spot(0, 2, new Cell(0, 1)), new Spot(0, 3, new Cell(1, 0)), new Spot(0, 4, new Cell(1, 1)),
                new Spot(1, 3, new Cell(-2, 0)),
            }));
        }

        [Test]
        public void Arrow_CarriesTheRotationThatHappened()
        {
            Arrow Last(GameState state) => new Table(state).Arrows.Last();

            var turned = Last(TestGame.Play(TestGame.Play(TestGame.Ten), "0 8 3 0 rot90"));
            Assert.That((turned.Turn, turned.Stone), Is.EqualTo((Card.Rotate90, new Spot(1, 9, new Cell(0, 3)))));

            var won = Last(TestGame.PlayWith("6,1,1", "6,1,1", TestGame.Missed + ", 0 8 3 0 rot90"));
            Assert.That((won.Turn, won.Stone), Is.EqualTo((Card.None, new Spot(1, 9, new Cell(3, 0)))), "a win does not rotate");
        }

        static IEnumerable<(Vector2 From, Vector2 To)> Segments(Arrow arrow) => arrow.Points.Zip(arrow.Points.Skip(1), (a, b) => (a, b));

        [Test]
        public void Arrows_GoFromBoardToBoard_AndDoNotCrossOthers()
        {
            foreach (var state in Games.Value)
            {
                var table = new Table(state);
                var boards = Boards(state).ToDictionary(b => (b.Timeline, b.Board.Number), b => (At: table.Centre(b.Timeline, b.Board.Number), Half: Half(b.Board)));
                foreach (var arrow in table.Arrows)
                {
                    Assert.That(Gap(arrow.Points.First(), boards[(arrow.FromTimeline, arrow.FromBoard)]), Is.InRange(0f, .5f), "starts at its board");
                    Assert.That(Gap(arrow.Points.Last(), boards[(arrow.ToTimeline, arrow.FromBoard + 1)]), Is.InRange(0f, .5f), "ends at its board");
                    foreach (var (from, to) in Segments(arrow))
                    {
                        Assert.That(from.X == to.X || from.Y == to.Y, "arrows run straight");
                        var min = Vector2.Min(from, to);
                        var max = Vector2.Max(from, to);
                        foreach (var (at, half) in boards.Values)
                            if (max.X > at.X - half && min.X < at.X + half && max.Y > at.Y - half && min.Y < at.Y + half)
                                Assert.Fail($"the arrow to {arrow.ToTimeline}:{arrow.FromBoard + 1} runs over a board\n{GameRecord.Write(state)}");
                    }
                }
            }

            static float Gap(Vector2 point, (Vector2 At, float Half) board)
            {
                var apart = Vector2.Abs(point - board.At) - new Vector2(board.Half);
                return Math.Max(apart.X, apart.Y);
            }
        }

        [Test]
        public void Arrows_DoNotLieOnEachOther()
        {
            foreach (var state in Games.Value)
            {
                var segments = new Table(state).Arrows.SelectMany((a, i) => Segments(a).Select(s => (Arrow: i, s.From, s.To))).ToList();
                for (var i = 0; i < segments.Count; i++)
                    for (var j = 0; j < i; j++)
                        if (segments[i].Arrow != segments[j].Arrow && Overlap(segments[i], segments[j]))
                            Assert.Fail($"{segments[i]} lies on {segments[j]}\n{GameRecord.Write(state)}");
            }

            static bool Overlap((int, Vector2 From, Vector2 To) a, (int, Vector2 From, Vector2 To) b)
            {
                bool Same(float p, float q) => Math.Abs(p - q) < .05f;
                bool Meet(float a1, float a2, float b1, float b2) => Math.Min(Math.Max(a1, a2), Math.Max(b1, b2)) - Math.Max(Math.Min(a1, a2), Math.Min(b1, b2)) > .05f;
                return Same(a.From.X, a.To.X) && Same(b.From.X, b.To.X) && Same(a.From.X, b.From.X) && Meet(a.From.Y, a.To.Y, b.From.Y, b.To.Y)
                    || Same(a.From.Y, a.To.Y) && Same(b.From.Y, b.To.Y) && Same(a.From.Y, b.From.Y) && Meet(a.From.X, a.To.X, b.From.X, b.To.X);
            }
        }
    }
}
