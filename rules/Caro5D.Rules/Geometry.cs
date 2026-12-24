using System;

namespace Caro5D.Rules
{
    public enum Side { X, O }

    public static class Sides
    {
        public static Side Opponent(this Side side) => side == Side.X ? Side.O : Side.X;
    }

    /// <summary>A cell measured from the board centre. X grows to the right, Y grows downwards.</summary>
    public readonly struct Cell : IEquatable<Cell>
    {
        public int X { get; }
        public int Y { get; }

        public Cell(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(Cell other) => X == other.X && Y == other.Y;
        public override bool Equals(object? obj) => obj is Cell other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => $"({X}, {Y})";
    }

    /// <summary>The card played with a move. One value per move, so a move can never carry two cards.</summary>
    public enum Card
    {
        None,
        Expand,
        Rotate90,
        Rotate180,
        Rotate270,
        FlipHorizontal,
        FlipVertical,
        FlipMainDiagonal,
        FlipAntiDiagonal,
    }

    public static class Cards
    {
        public static bool IsRotation(this Card card) => card >= Card.Rotate90 && card <= Card.FlipAntiDiagonal;

        public static Cell Rotate(this Card card, Cell cell)
        {
            var x = cell.X;
            var y = cell.Y;
            return card switch
            {
                Card.Rotate90 => new Cell(-y, x),
                Card.Rotate180 => new Cell(-x, -y),
                Card.Rotate270 => new Cell(y, -x),
                Card.FlipHorizontal => new Cell(-x, y),
                Card.FlipVertical => new Cell(x, -y),
                Card.FlipMainDiagonal => new Cell(y, x),
                Card.FlipAntiDiagonal => new Cell(-y, -x),
                _ => throw new ArgumentOutOfRangeException(nameof(card), card, "This card does not rotate the board."),
            };
        }
    }
}
