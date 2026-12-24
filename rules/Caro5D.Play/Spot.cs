using System;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>One cell of one board of one timeline.</summary>
    public readonly struct Spot : IEquatable<Spot>
    {
        public int Timeline { get; }
        public int Board { get; }
        public Cell Cell { get; }

        public Spot(int timeline, int board, Cell cell)
        {
            Timeline = timeline;
            Board = board;
            Cell = cell;
        }

        public bool Equals(Spot other) => Timeline == other.Timeline && Board == other.Board && Cell.Equals(other.Cell);
        public override bool Equals(object? obj) => obj is Spot other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Timeline, Board, Cell);
        public override string ToString() => $"{Timeline}:{Board}{Cell}";
    }
}
