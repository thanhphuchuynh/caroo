using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class GeometryTests
    {
        [TestCase(Card.Rotate90, -2, 1)]
        [TestCase(Card.Rotate180, -1, -2)]
        [TestCase(Card.Rotate270, 2, -1)]
        [TestCase(Card.FlipHorizontal, -1, 2)]
        [TestCase(Card.FlipVertical, 1, -2)]
        [TestCase(Card.FlipMainDiagonal, 2, 1)]
        [TestCase(Card.FlipAntiDiagonal, -2, -1)]
        public void Rotate_MapsOneTwo(Card card, int x, int y) =>
            Assert.That(card.Rotate(new Cell(1, 2)), Is.EqualTo(new Cell(x, y)));

        [TestCase(Card.None)]
        [TestCase(Card.Expand)]
        public void Rotate_RejectsCardsThatDoNotRotate(Card card)
        {
            Assert.That(card.IsRotation(), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => card.Rotate(new Cell(1, 2)));
        }

        [Test]
        public void Rotate_KeepsEveryFiveCellLine([Values(3, 4, 5)] int radius)
        {
            var lines = FiveCellLines(radius);
            var before = lines.Select(Key).ToHashSet();
            var rotations = Enum.GetValues<Card>().Where(card => card.IsRotation()).ToList();
            Assert.That(rotations, Has.Count.EqualTo(7));

            foreach (var card in rotations)
            {
                var after = lines.Select(line => Key(line.Select(cell => card.Rotate(cell)))).ToHashSet();
                Assert.That(after.SetEquals(before), Is.True, $"{card} on radius {radius}");
            }
        }

        static List<Cell[]> FiveCellLines(int radius)
        {
            var directions = new[] { (1, 0), (0, 1), (1, 1), (1, -1) };
            var lines = new List<Cell[]>();
            foreach (var (dx, dy) in directions)
                for (var x = -radius; x <= radius; x++)
                    for (var y = -radius; y <= radius; y++)
                    {
                        var endX = x + 4 * dx;
                        var endY = y + 4 * dy;
                        if (endX > radius || endY > radius || endY < -radius) continue;
                        lines.Add(Enumerable.Range(0, 5).Select(i => new Cell(x + i * dx, y + i * dy)).ToArray());
                    }
            return lines;
        }

        static string Key(IEnumerable<Cell> cells) =>
            string.Join(";", cells.OrderBy(c => c.X).ThenBy(c => c.Y).Select(c => $"{c.X},{c.Y}"));
    }
}
