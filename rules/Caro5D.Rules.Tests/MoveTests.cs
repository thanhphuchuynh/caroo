using System;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class MoveTests
    {
        [TestCase("0 4 -2 0", 0, 4, -2, 0, Card.None)]
        [TestCase("-1 12 3 -3 expand", -1, 12, 3, -3, Card.Expand)]
        [TestCase("1 5 0 0 rot90", 1, 5, 0, 0, Card.Rotate90)]
        [TestCase("1 5 0 0 rot180", 1, 5, 0, 0, Card.Rotate180)]
        [TestCase("1 5 0 0 rot270", 1, 5, 0, 0, Card.Rotate270)]
        [TestCase("1 5 0 0 fliph", 1, 5, 0, 0, Card.FlipHorizontal)]
        [TestCase("1 5 0 0 flipv", 1, 5, 0, 0, Card.FlipVertical)]
        [TestCase("1 5 0 0 flipd", 1, 5, 0, 0, Card.FlipMainDiagonal)]
        [TestCase("1 5 0 0 flipa", 1, 5, 0, 0, Card.FlipAntiDiagonal)]
        public void Text_RoundTrips(string text, int timeline, int board, int x, int y, Card card)
        {
            var move = Move.Parse(text);

            Assert.That(move.Timeline, Is.EqualTo(timeline));
            Assert.That(move.Board, Is.EqualTo(board));
            Assert.That(move.Cell, Is.EqualTo(new Cell(x, y)));
            Assert.That(move.Card, Is.EqualTo(card));
            Assert.That(move.ToString(), Is.EqualTo(text));
        }

        [TestCase("")]
        [TestCase("0 0 0")]
        [TestCase("0 0 0 x")]
        [TestCase("0 0 0 99999999999")]
        [TestCase("0 0 0 0 spin")]
        [TestCase("0 0 0 0 expand rot90")]
        public void Parse_RejectsBadText(string text) =>
            Assert.Throws<FormatException>(() => Move.Parse(text));

        [TestCase(-1, 1, 1)]
        [TestCase(100, 1, 1)]
        [TestCase(6, 4, 1)]
        [TestCase(6, 1, 4)]
        [TestCase(6, 1, -1)]
        public void PlayerSetup_RejectsValuesOutsideTheRules(int energy, int expandCards, int rotateCards) =>
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerSetup(energy, expandCards, rotateCards));
    }
}
