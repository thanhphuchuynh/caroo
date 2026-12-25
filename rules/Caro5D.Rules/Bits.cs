using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

// Here and not in the project file, because Unity does not read that one.
[assembly: InternalsVisibleTo("Caro5D.Play")]

namespace Caro5D.Rules
{
    /// <summary>
    /// A set of cells, one bit each. Every board uses the numbering of the largest one, 11x11, so the same bit is the
    /// same cell on boards of different sizes.
    /// </summary>
    internal readonly struct Bits
    {
        public const int MaxRadius = 5;
        const int Width = 2 * MaxRadius + 1;

        public readonly ulong Lo;
        public readonly ulong Hi;

        public Bits(ulong lo, ulong hi)
        {
            Lo = lo;
            Hi = hi;
        }

        public static int Index(Cell cell) => (cell.Y + MaxRadius) * Width + cell.X + MaxRadius;
        public static Cell CellAt(int index) => new Cell(index % Width - MaxRadius, index / Width - MaxRadius);

        public static Bits At(int index) => index < 64 ? new Bits(1UL << index, 0) : new Bits(0, 1UL << (index - 64));
        public static Bits Of(Cell cell) => At(Index(cell));

        public bool Any => (Lo | Hi) != 0;
        public bool AtMostOne => Lo == 0 ? (Hi & (Hi - 1)) == 0 : Hi == 0 && (Lo & (Lo - 1)) == 0;

        public Bits Without(Bits other) => new Bits(Lo & ~other.Lo, Hi & ~other.Hi);
        public static Bits operator &(Bits a, Bits b) => new Bits(a.Lo & b.Lo, a.Hi & b.Hi);
        public static Bits operator |(Bits a, Bits b) => new Bits(a.Lo | b.Lo, a.Hi | b.Hi);
    }

    /// <summary>Five cells in a row, and the two ways to split them over two boards.</summary>
    internal readonly struct LineMask
    {
        public readonly Bits All;
        public readonly Bits First2;
        public readonly Bits First3;
        public readonly Bits Last2;
        public readonly Bits Last3;

        public LineMask(Bits a, Bits b, Bits c, Bits d, Bits e)
        {
            First2 = a | b;
            First3 = First2 | c;
            Last2 = d | e;
            Last3 = c | Last2;
            All = First3 | Last2;
        }
    }

    internal static class LineTable
    {
        const int MaxRadius = Bits.MaxRadius;
        static readonly int[] counts = new int[MaxRadius + 1];
        static readonly Bits[] inside = new Bits[MaxRadius + 1];

        /// <summary>Sorted by the smallest board they fit on, so each board size uses the first part of the list.</summary>
        public static readonly LineMask[] Lines = Build();

        public static int CountFor(int radius) => counts[radius];
        public static Bits Inside(int radius) => inside[radius];

        static LineMask[] Build()
        {
            var lines = new List<LineMask>();
            for (var radius = 0; radius <= MaxRadius; radius++)
            {
                for (var y = -radius; y <= radius; y++)
                    for (var x = -radius; x <= radius; x++)
                    {
                        inside[radius] |= Bits.Of(new Cell(x, y));
                        foreach (var (dx, dy) in LineFinder.Directions)
                        {
                            var smallest = Math.Max(Reach(x, y), Reach(x + 4 * dx, y + 4 * dy));
                            if (smallest != radius) continue;
                            Bits At(int step) => Bits.Of(new Cell(x + step * dx, y + step * dy));
                            lines.Add(new LineMask(At(0), At(1), At(2), At(3), At(4)));
                        }
                    }
                counts[radius] = lines.Count;
            }
            return lines.ToArray();
        }

        static int Reach(int x, int y) => Math.Max(Math.Abs(x), Math.Abs(y));
    }
}
