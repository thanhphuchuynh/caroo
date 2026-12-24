using System;
using System.Collections.Generic;
using System.Linq;

namespace Caro5D.Rules
{
    public readonly struct LineCell
    {
        public int Timeline { get; }
        public Cell Cell { get; }

        public LineCell(int timeline, Cell cell)
        {
            Timeline = timeline;
            Cell = cell;
        }
    }

    /// <summary>A finished line, cell by cell from one end to the other.</summary>
    public sealed class Line
    {
        public Side Side { get; }
        public IReadOnlyList<LineCell> Cells { get; }

        /// <summary>True when the line runs over two adjacent timelines.</summary>
        public bool IsCross { get; }

        internal Line(Side side, IReadOnlyList<LineCell> cells, bool isCross)
        {
            Side = side;
            Cells = cells;
            IsCross = isCross;
        }
    }

    /// <summary>
    /// Finds winning lines on the latest boards. Cells on two boards match when they have the same coordinates;
    /// rotated boards need nothing special, because rotating a board moves its stones once and for all.
    /// </summary>
    public static class LineFinder
    {
        const int Length = 5;
        internal static readonly (int x, int y)[] Directions = { (1, 0), (0, 1), (1, 1), (1, -1) };

        public static Line? Find(IReadOnlyList<Timeline> timelines, Side side)
        {
            if (!Exists(timelines, side)) return null;

            foreach (var timeline in timelines)
                if (FindOnOneBoard(timeline, side) is Line line) return line;

            for (var i = 0; i + 1 < timelines.Count; i++)
            {
                var line = FindAcross(timelines[i], timelines[i + 1], side) ?? FindAcross(timelines[i + 1], timelines[i], side);
                if (line != null) return line;
            }
            return null;
        }

        /// <summary>Quick check with masks. Almost every move makes no line, so the search below rarely runs.</summary>
        static bool Exists(IReadOnlyList<Timeline> timelines, Side side)
        {
            var lines = LineTable.Lines;
            for (var i = 0; i < timelines.Count; i++)
            {
                var board = timelines[i].Latest;
                var own = board.Of(side);
                var count = LineTable.CountFor(board.Radius);
                for (var l = 0; l < count; l++)
                    if (!lines[l].All.Without(own).Any) return true;

                if (i + 1 == timelines.Count) break;
                var other = timelines[i + 1].Latest;
                var here = board.PlayedHere(side);
                var there = other.PlayedHere(side);
                if (!here.Any || !there.Any) continue;

                var enemies = board.Of(side.Opponent()) | other.Of(side.Opponent());
                var both = here | there;
                count = LineTable.CountFor(Math.Max(board.Radius, other.Radius));
                for (var l = 0; l < count; l++)
                {
                    ref readonly var line = ref lines[l];
                    if (line.All.Without(both).Any || (line.All & enemies).Any) continue;
                    if (Split(line.First3, line.Last2) || Split(line.First2, line.Last3)
                        || Split(line.Last3, line.First2) || Split(line.Last2, line.First3)) return true;
                }

                bool Split(Bits onBoard, Bits onOther) => !onBoard.Without(here).Any && !onOther.Without(there).Any;
            }
            return false;
        }

        static Line? FindOnOneBoard(Timeline timeline, Side side)
        {
            var board = timeline.Latest;
            foreach (var start in board.Stones.Where(s => s.Value.Side == side).Select(s => s.Key))
                foreach (var direction in Directions)
                {
                    if (board[Step(start, direction, -1)]?.Side == side) continue; // not the end of the row
                    var length = 1;
                    while (board[Step(start, direction, length)]?.Side == side) length++;
                    if (length < Length) continue;
                    return new Line(side, Enumerable.Range(0, length)
                        .Select(i => new LineCell(timeline.Id, Step(start, direction, i))).ToArray(), isCross: false);
                }
            return null;
        }

        /// <summary>Finds a line that starts on the first timeline and ends on the second one.</summary>
        static Line? FindAcross(Timeline first, Timeline second, Side side)
        {
            var own = new Stone(side, first.Id);
            foreach (var start in first.Latest.Stones.Where(s => s.Value.Equals(own)).Select(s => s.Key))
                foreach (var direction in Directions)
                {
                    var cells = Enumerable.Range(0, Length).Select(i => Step(start, direction, i)).ToArray();
                    if (cells.Any(c => IsEnemy(first.Latest[c]) || IsEnemy(second.Latest[c]))) continue;

                    for (var onFirst = 2; onFirst <= 3; onFirst++)
                    {
                        var line = cells.Select((c, i) => new LineCell(i < onFirst ? first.Id : second.Id, c)).ToArray();
                        if (line.All(IsPlayedThere)) return new Line(side, line, isCross: true);
                    }
                }
            return null;

            bool IsEnemy(Stone? stone) => stone is Stone found && found.Side != side;

            bool IsPlayedThere(LineCell c) =>
                (c.Timeline == first.Id ? first : second).Latest[c.Cell] is Stone found
                && found.Equals(new Stone(side, c.Timeline));
        }

        static Cell Step(Cell from, (int x, int y) direction, int count) =>
            new Cell(from.X + direction.x * count, from.Y + direction.y * count);
    }
}
