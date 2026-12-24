using System;
using System.Collections.Generic;

namespace Caro5D.Rules
{
    /// <summary>A stone and the timeline it was played on. On any other timeline it is an inherited stone.</summary>
    public readonly struct Stone : IEquatable<Stone>
    {
        public Side Side { get; }
        public int Timeline { get; }

        public Stone(Side side, int timeline)
        {
            Side = side;
            Timeline = timeline;
        }

        public bool Equals(Stone other) => Side == other.Side && Timeline == other.Timeline;
        public override bool Equals(object? obj) => obj is Stone other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Side, Timeline);
        public override string ToString() => $"{Side}/{Timeline}";
    }

    /// <summary>One board at one moment. Never changes after it is created.</summary>
    public sealed class Board
    {
        readonly Stone?[] cells;

        public int Radius { get; }

        /// <summary>How many stones are on the board. X moves on even boards, O on odd ones.</summary>
        public int Number { get; }

        public bool IsFull => Number == cells.Length;

        Board(int radius, int number)
        {
            Radius = radius;
            Number = number;
            cells = new Stone?[(2 * radius + 1) * (2 * radius + 1)];
        }

        public static Board Empty(int radius) => new Board(radius, 0);

        public bool Contains(Cell cell) =>
            cell.X >= -Radius && cell.X <= Radius && cell.Y >= -Radius && cell.Y <= Radius;

        public Stone? this[Cell cell] => Contains(cell) ? cells[IndexOf(cell)] : null;

        /// <summary>All stones, row by row from the top left.</summary>
        public IEnumerable<KeyValuePair<Cell, Stone>> Stones
        {
            get
            {
                for (var y = -Radius; y <= Radius; y++)
                    for (var x = -Radius; x <= Radius; x++)
                    {
                        var cell = new Cell(x, y);
                        if (cells[IndexOf(cell)] is Stone stone) yield return new KeyValuePair<Cell, Stone>(cell, stone);
                    }
            }
        }

        public Board Place(Cell cell, Stone stone, bool expand)
        {
            if (!Contains(cell)) throw new ArgumentException($"{cell} is outside the board.", nameof(cell));
            if (this[cell] != null) throw new ArgumentException($"{cell} is already taken.", nameof(cell));

            var next = new Board(expand ? Radius + 1 : Radius, Number + 1);
            foreach (var placed in Stones) next.cells[next.IndexOf(placed.Key)] = placed.Value;
            next.cells[next.IndexOf(cell)] = stone;
            return next;
        }

        public Board Rotate(Card card)
        {
            var next = new Board(Radius, Number);
            foreach (var placed in Stones) next.cells[next.IndexOf(card.Rotate(placed.Key))] = placed.Value;
            return next;
        }

        int IndexOf(Cell cell) => (cell.Y + Radius) * (2 * Radius + 1) + cell.X + Radius;
    }
}
