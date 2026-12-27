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

        /// <summary>The end and the middle of 40 random games, one with two expanded boards, and one where both sides go back all the time.</summary>
        static readonly Lazy<GameState[]> Games = new Lazy<GameState[]>(() => ParallelEnumerable.Range(0, 40).SelectMany(seed =>
        {
            var random = new Random(seed);
            var states = new List<GameState> { GameState.Start(TestGame.OneTimeline) };
            while (states[states.Count - 1].Result == GameResult.InProgress)
            {
                var state = states[states.Count - 1];
                states.Add(state.TryApply(RandomPlayTests.Pick(state, random)).State);
            }
            return new[] { states[states.Count / 2], states[states.Count - 1] };
        }).Append(TestGame.Play("0 0 0 0 expand", "0 1 4 4 expand", "0 2 5 5", "0 3 1 1")).Append(Fan()).ToArray());

        /// <summary>Both sides go back whenever they can. Most of what they make drifts away again.</summary>
        static GameState Fan()
        {
            var state = TestGame.Play("0 0 0 0", "0 1 1 1");
            while (state.JumpsLeft(Side.X) > 0 || state.JumpsLeft(Side.O) > 0)
                state = state.TryApply(state.LegalMoves().FirstOrDefault(m => state.IsOld(m.Timeline, m.Board)) ?? state.LegalMoves().First()).State;
            Assert.That((state.Timelines.Count, state.DriftedAway), Is.EqualTo((3, 10)));
            return state;
        }

        static IEnumerable<(int Timeline, Board Board)> Boards(GameState state) =>
            state.Timelines.SelectMany(t => t.Boards.Select(b => (t.Id, b)));

        /// <summary>Half the side of a board.</summary>
        static float Half(Board board) => board.Radius + .5f;

        /// <summary>The timeline that has just drifted away can still be drawn while it goes: beyond the one that took its place.</summary>
        [Test]
        public void WhatHasJustDriftedAway_IsStillKnown()
        {
            var before = TestGame.Play(GameState.Start(GameSetup.Default), TimeMachineTests.Once);
            Assert.That(new Table(before).Leaving, Is.Null, "the first jump sends nothing away");
            var after = before.TryApply(Move.Parse("1 6 2 1")).State;
            var table = new Table(after);
            Assert.That(table.Leaving!.Boards.Select(b => b.Number), Is.EqualTo(before.Timelines.Last().Boards.Select(b => b.Number)));
            Assert.That((table.Leaving.Id, after.Timelines.Last().Id), Is.EqualTo((1, 2)));
            Assert.That(table.Centre(1, 6).Y - table.Centre(2, 6).Y, Is.EqualTo(table.Centre(2, 6).Y - table.Centre(0, 6).Y).And.GreaterThan(0));
            foreach (var board in table.Leaving.Boards) Assert.That(() => table.AxesOf(1, board.Number), Throws.Nothing);
            Assert.That(new Table(after.TryApply(after.LegalMoves().First()).State).Leaving, Is.Null, "one move later it is gone");
        }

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

        /// <summary>A jump goes back from the latest board of its timeline.</summary>
        [Test]
        public void Jumps_KnowWhereTheyCameFrom()
        {
            var jump = new Table(Trick).Arrows.Single(a => a.Jumper != null);
            Assert.That((jump.FromBoard, jump.LatestThen), Is.EqualTo((2, 4)));

            var (jumps, fromAfar) = (0, 0);
            foreach (var state in Games.Value)
            {
                var spent = new Dictionary<Side, int> { [Side.X] = 0, [Side.O] = 0 };
                foreach (var arrow in new Table(state).Arrows)
                {
                    if (arrow.Jumper is Side side)
                    {
                        spent[side]++;
                        jumps++;
                        Assert.That(arrow.LatestThen, Is.GreaterThan(arrow.FromBoard));
                        if (!arrow.IsFromAfar) Assert.That(TestGame.Timeline(state, arrow.FromTimeline).BoardAt(arrow.LatestThen), Is.Not.Null);
                        if (arrow.IsFromAfar) fromAfar++;
                    }
                    else Assert.That(arrow.LatestThen, Is.EqualTo(arrow.FromBoard));
                }
                foreach (var side in new[] { Side.X, Side.O })
                    Assert.That(spent[side], Is.EqualTo(state.HasJumped(side) ? 1 : 0), "only the newest timeline of a side is there");
            }
            Assert.That((jumps > 100, fromAfar > 10), Is.EqualTo((true, true)), $"{jumps} jumps, {fromAfar} from afar");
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

        [Test]
        public void Axes_TurnWithTheBoard()
        {
            static (Cell, Cell, bool) AxesAfter(string card)
            {
                var axes = new Table(TestGame.Play(TestGame.Play(TestGame.Ten), "0 8 3 0 " + card)).AxesOf(1, 9);
                return (axes.X, axes.Y, axes.IsFlipped);
            }

            // Straight: x to the right, y down.
            Cell right = new Cell(1, 0), down = new Cell(0, 1), left = new Cell(-1, 0), up = new Cell(0, -1);
            Assert.That(AxesAfter("expand"), Is.EqualTo((right, down, false)));
            Assert.That(AxesAfter("rot90"), Is.EqualTo((down, left, false)));
            Assert.That(AxesAfter("rot180"), Is.EqualTo((left, up, false)));
            Assert.That(AxesAfter("fliph"), Is.EqualTo((left, down, true)));
            Assert.That(AxesAfter("flipv"), Is.EqualTo((right, up, true)));
        }

        /// <summary>The axes say where every old stone went, over many rotations and jumps.</summary>
        [Test]
        public void Axes_MoveTheStonesToWhereTheyAre()
        {
            var turned = 0;
            foreach (var state in Games.Value)
            {
                var table = new Table(state);
                Assert.That(table.AxesOf(0, 0), Is.EqualTo(new Axes(new Cell(1, 0), new Cell(0, 1))));
                foreach (var arrow in table.Arrows.Where(a => !a.IsFromAfar))
                {
                    var (from, to) = (table.AxesOf(arrow.FromTimeline, arrow.FromBoard), table.AxesOf(arrow.Stone.Timeline, arrow.Stone.Board));
                    var after = TestGame.Timeline(state, arrow.Stone.Timeline).BoardAt(arrow.Stone.Board)!;
                    foreach (var stone in TestGame.Timeline(state, arrow.FromTimeline).BoardAt(arrow.FromBoard)!.Stones)
                    {
                        // How far the stone is along the old axes, and then the same way along the new ones.
                        int x = stone.Key.X * from.X.X + stone.Key.Y * from.X.Y, y = stone.Key.X * from.Y.X + stone.Key.Y * from.Y.Y;
                        var cell = new Cell(x * to.X.X + y * to.Y.X, x * to.X.Y + y * to.Y.Y);
                        if (after[cell]?.Side != stone.Value.Side) Assert.Fail($"the stone at {stone.Key} is not at {cell} after {arrow.Turn}\n{GameRecord.Write(state)}");
                    }
                    if (!to.Equals(from)) turned++;
                }
            }
            Assert.That(turned, Is.GreaterThan(20));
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
                    if (arrow.IsFromAfar) Assert.That(state.Timelines.All(t => t.Id != arrow.FromTimeline), "the board that it came from has drifted away");
                    else Assert.That(Gap(arrow.Points.First(), boards[(arrow.FromTimeline, arrow.FromBoard)]), Is.InRange(0f, .5f), "starts at its board");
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
