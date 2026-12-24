using System;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>
    /// Where the right (x) and the down (y) of the very first board point on a board that was turned since then. A flip also
    /// turns the front of the board, the z axis, to the back.
    /// </summary>
    public readonly struct Axes : IEquatable<Axes>
    {
        public static readonly Axes Straight = new Axes(new Cell(1, 0), new Cell(0, 1));

        public Cell X { get; }
        public Cell Y { get; }

        public Axes(Cell x, Cell y)
        {
            X = x;
            Y = y;
        }

        public bool IsFlipped => X.X * Y.Y - X.Y * Y.X < 0;

        public Axes After(Card turn) => turn.IsRotation() ? new Axes(turn.Rotate(X), turn.Rotate(Y)) : this;

        public bool Equals(Axes other) => X.Equals(other.X) && Y.Equals(other.Y);
        public override bool Equals(object? obj) => obj is Axes other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => $"x {X}, y {Y}";
    }
}
