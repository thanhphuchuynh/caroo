using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>Every five cells in a row that fit on a board.</summary>
    static class Windows
    {
        public const int Length = 5;
        static readonly (int x, int y)[] directions = { (1, 0), (0, 1), (1, 1), (1, -1) };
        static readonly Dictionary<int, IReadOnlyList<Cell[]>> byRadius = new Dictionary<int, IReadOnlyList<Cell[]>>();

        public static IReadOnlyList<Cell[]> On(int radius)
        {
            lock (byRadius)
            {
                if (!byRadius.TryGetValue(radius, out var windows)) byRadius[radius] = windows = Build(radius).ToArray();
                return windows;
            }
        }

        static IEnumerable<Cell[]> Build(int radius)
        {
            bool Fits(int c) => c >= -radius && c <= radius;

            for (var y = -radius; y <= radius; y++)
                for (var x = -radius; x <= radius; x++)
                    foreach (var (dx, dy) in directions)
                        if (Fits(x + (Length - 1) * dx) && Fits(y + (Length - 1) * dy))
                            yield return Enumerable.Range(0, Length).Select(i => new Cell(x + i * dx, y + i * dy)).ToArray();
        }
    }
}
