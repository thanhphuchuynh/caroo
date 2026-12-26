using System;
using System.Linq;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>A game begins with a few stones on the board, so that something is at stake from the first turns on.</summary>
    public class PlacedStonesTests
    {
        static PlayerSetup Hand(params Cell[] stones) => new PlayerSetup(1, 1, 1, stones);

        static readonly GameSetup Four = new GameSetup(
            Hand(new Cell(1, 0), new Cell(0, 2)), Hand(new Cell(-1, 0), new Cell(0, -2)));

        [Test]
        public void TheyLieOnTheFirstBoard_AndXMovesFirst()
        {
            var state = GameState.Start(Four);
            var board = state.Timelines.Single().Latest;
            Assert.That((state.ToMove, board.Number, state.History.Count), Is.EqualTo((Side.X, 0, 0)));
            Assert.That(board.Stones.Select(s => (s.Key, s.Value)), Is.EquivalentTo(new[]
            {
                (new Cell(1, 0), new Stone(Side.X, 0)), (new Cell(0, 2), new Stone(Side.X, 0)),
                (new Cell(-1, 0), new Stone(Side.O, 0)), (new Cell(0, -2), new Stone(Side.O, 0)),
            }));
            Assert.That(TestGame.Try(state, "0 0 1 0"), Is.EqualTo(MoveError.CellOccupied));
        }

        [Test]
        public void TheyCountForARow()
        {
            var state = TestGame.Play(GameState.Start(Four), "0 0 0 0", "0 1 3 3", "0 2 2 0", "0 3 -3 3", "0 4 3 0", "0 5 3 -3");
            Assert.That(state.Result, Is.EqualTo(GameResult.InProgress), "four, and O closed the other end before the first move");

            var open = new GameSetup(Hand(new Cell(1, 0), new Cell(0, 0)), Hand());
            state = TestGame.Play(GameState.Start(open), "0 0 2 0", "0 1 3 3", "0 2 3 0", "0 3 -3 3", "0 4 -1 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.XWins));
        }

        /// <summary>Every timeline of the start has them, and they were played there: they count for a row over two boards.</summary>
        [Test]
        public void WithTwoTimelines_TheyLieOnBoth()
        {
            var state = GameState.Start(new GameSetup(Four.X, Four.O, 2));
            Assert.That(state.Timelines.Select(t => t.Latest.Stones.Count(s => s.Value.Timeline == t.Id)), Is.EqualTo(new[] { 4, 4 }));
        }

        [Test]
        public void ABoardIsFull_WhenEveryCellIsTaken()
        {
            var board = Board.Start(3, 0, new[] { new Cell(0, 0) }, new Cell[0]);
            var free = Enumerable.Range(0, 49).Select(i => new Cell(i % 7 - 3, i / 7 - 3)).Where(c => !c.Equals(new Cell(0, 0))).ToList();
            foreach (var cell in free)
            {
                Assert.That(board.IsFull, Is.False);
                board = board.Place(cell, new Stone(GameState.MoverOf(board.Number), 0), expand: false);
            }
            Assert.That((board.IsFull, board.Number), Is.EqualTo((true, 48)));
            Assert.That(board.Rotate(Card.Rotate90).IsFull, Is.True);
        }

        [Test]
        public void WhatCannotLieThere_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => new GameSetup(Hand(new Cell(0, 0)), Hand(new Cell(0, 0))), "one cell for both");
            Assert.Throws<ArgumentException>(() => new GameSetup(Hand(new Cell(1, 1), new Cell(1, 1)), Hand()), "twice");
            Assert.Throws<ArgumentException>(() => new GameSetup(Hand(new Cell(4, 0)), Hand()), "outside");
            Assert.DoesNotThrow(() => new GameSetup(Hand(new Cell(4, 0)), Hand(), 1, radius: 4));
            Assert.Throws<ArgumentException>(() => new GameSetup(Hand(Enumerable.Range(-2, 5).Select(x => new Cell(x, 0)).ToArray()), Hand()), "five is a win");
        }

        [Test]
        public void ASavedGame_HasThem()
        {
            var state = TestGame.Play(GameState.Start(new GameSetup(Four.X, Hand(), 2)), "0 0 0 0");
            var text = GameRecord.Write(state);
            Assert.That(text, Is.EqualTo("caro5d 1\nX 1 1 1 stones 1 0 0 2\nO 1 1 1\ntimelines 2\n0 0 0 0\nend\n"));
            Assert.That(TestGame.Dump(GameRecord.Read(text)), Is.EqualTo(TestGame.Dump(state)));
            Assert.That(GameRecord.Write(GameRecord.Read(text)), Is.EqualTo(text));
        }

        [TestCase("X 6 1 1 stones")]
        [TestCase("X 6 1 1 stones 1")]
        [TestCase("X 6 1 1 stones 1 0 2")]
        [TestCase("X 6 1 1 stones 1 x")]
        [TestCase("X 6 1 1 stones 4 0")]
        [TestCase("X 6 1 1 stones 0 0 0 0")]
        public void ABrokenList_IsNotAGame(string line)
        {
            var error = Assert.Throws<FormatException>(() => GameRecord.Read($"caro5d 1\n{line}\nO 6 1 1\nend\n"));
            Assert.That(error!.Message, Does.StartWith("Line "));
        }

        /// <summary>X moves first, and O has the better places for it.</summary>
        [Test]
        public void TheOpening_HasTwoStonesOfEach_ThoseOfONextToTheCentre([Range(0, 40)] int seed)
        {
            static int Ring(Cell c) => Math.Max(Math.Abs(c.X), Math.Abs(c.Y));

            var setup = Opening.On(GameSetup.Default, seed);
            Assert.That(setup.X.Stones.Select(Ring), Is.EqualTo(new[] { 2, 2 }));
            Assert.That(setup.O.Stones.Select(Ring), Is.All.LessThanOrEqualTo(1).And.Exactly(2).Items);
            Assert.That((setup.X.Jumps, setup.X.ExpandCards, setup.X.RotateCards), Is.EqualTo((PlayerSetup.NoLimit, 1, 1)), "and nothing else changes");
            Assert.That(Opening.On(GameSetup.Default, seed).X.Stones, Is.EqualTo(setup.X.Stones), "the same seed, the same stones");
        }

        [Test]
        public void Openings_Differ()
        {
            var different = Enumerable.Range(0, 200).Select(seed => Opening.On(GameSetup.Default, seed)).Select(g => string.Join(" ", g.X.Stones.Concat(g.O.Stones))).Distinct().Count();
            Assert.That(different, Is.GreaterThan(180));
        }

        /// <summary>What two items of a run do: one side has a stone more, or one less.</summary>
        [Test]
        public void OneSideCanHaveMoreOrLess([Range(0, 20)] int seed)
        {
            var usual = Opening.On(GameSetup.Default, seed);
            var uneven = Opening.On(GameSetup.Default, seed, x: 3, o: 1);
            Assert.That((uneven.X.Stones.Count, uneven.O.Stones.Count), Is.EqualTo((3, 1)));
            Assert.That(uneven.X.Stones.Take(2), Is.EqualTo(usual.X.Stones));
            Assert.That(uneven.O.Stones, Is.EqualTo(usual.O.Stones.Take(1)));
        }

        [Test]
        public void ACountedGame_HasAsManyStonesForBoth()
        {
            Assert.That(new Session(GameState.Start(Opening.On(GameSetup.Default, 1)), Side.O).Counts, Is.True);
            Assert.That(new Session(GameState.Start(Opening.On(GameSetup.Default, 1, x: 3)), Side.O).Counts, Is.False);
        }
    }
}
