using System;
using System.Linq;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class BoardTests
    {
        static readonly Stone XOnRoot = new Stone(Side.X, 0);

        [Test]
        public void Place_ReturnsNewBoardAndKeepsOld()
        {
            var empty = TestGame.Empty(3);
            var next = empty.Place(new Cell(1, 0), XOnRoot, expand: false);

            Assert.That(empty.Number, Is.EqualTo(0));
            Assert.That(empty[new Cell(1, 0)], Is.Null);
            Assert.That(next.Number, Is.EqualTo(1));
            Assert.That(next.Radius, Is.EqualTo(3));
            Assert.That(next[new Cell(1, 0)], Is.EqualTo(XOnRoot));
        }

        [Test]
        public void Place_WithExpand_AddsOneRingAndKeepsCells()
        {
            var board = TestGame.Empty(3)
                .Place(new Cell(-3, 2), new Stone(Side.O, 0), expand: false)
                .Place(new Cell(1, 0), XOnRoot, expand: true);

            Assert.That(board.Radius, Is.EqualTo(4));
            Assert.That(board[new Cell(1, 0)], Is.EqualTo(XOnRoot));
            Assert.That(board[new Cell(-3, 2)], Is.EqualTo(new Stone(Side.O, 0)));
            Assert.That(board.Contains(new Cell(4, -4)), Is.True);
            Assert.That(board.Contains(new Cell(5, 0)), Is.False);
        }

        [Test]
        public void Place_RejectsOccupiedAndOutside()
        {
            var board = TestGame.Empty(3).Place(new Cell(1, 0), XOnRoot, expand: false);

            Assert.Throws<ArgumentException>(() => board.Place(new Cell(1, 0), XOnRoot, expand: false));
            Assert.Throws<ArgumentException>(() => board.Place(new Cell(4, 0), XOnRoot, expand: false));
            Assert.Throws<ArgumentException>(() => board.Place(new Cell(4, 0), XOnRoot, expand: true));
        }

        [Test]
        public void Place_WithExpand_RejectsABoardOfElevenByEleven()
        {
            Assert.That(new[] { 3, 4, 5 }.Select(radius => TestGame.Empty(radius).CanGrow), Is.EqualTo(new[] { true, true, false }));
            Assert.Throws<ArgumentException>(() => TestGame.Empty(5).Place(new Cell(1, 0), XOnRoot, expand: true));
        }

        [Test]
        public void IsFull_At49StonesOnRadius3()
        {
            var board = TestGame.Empty(3);
            for (var i = 0; i < 48; i++)
                board = board.Place(new Cell(i % 7 - 3, i / 7 - 3), XOnRoot, expand: false);
            Assert.That(board.IsFull, Is.False);

            board = board.Place(new Cell(3, 3), XOnRoot, expand: false);
            Assert.That(board.IsFull, Is.True);
        }

        [Test]
        public void Rotate_MovesStonesAndKeepsOwnerAndTimeline()
        {
            var board = TestGame.Empty(3).Place(new Cell(1, 0), new Stone(Side.X, 2), expand: false);
            var rotated = board.Rotate(Card.Rotate90);

            Assert.That(rotated[new Cell(0, 1)], Is.EqualTo(new Stone(Side.X, 2)));
            Assert.That(rotated[new Cell(1, 0)], Is.Null);
            Assert.That(rotated.Number, Is.EqualTo(1));
            Assert.That(rotated.Radius, Is.EqualTo(3));
            Assert.That(board[new Cell(1, 0)], Is.EqualTo(new Stone(Side.X, 2)));
        }

        [Test]
        public void Stones_AreListedRowByRow()
        {
            var board = TestGame.Empty(3)
                .Place(new Cell(2, 1), XOnRoot, expand: false)
                .Place(new Cell(3, -3), XOnRoot, expand: false)
                .Place(new Cell(-1, 1), XOnRoot, expand: false);

            Assert.That(board.Stones.Select(s => s.Key),
                Is.EqualTo(new[] { new Cell(3, -3), new Cell(-1, 1), new Cell(2, 1) }));
        }
    }
}
