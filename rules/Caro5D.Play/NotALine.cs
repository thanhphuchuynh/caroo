using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>Why a row over two boards does not count. When there are several reasons, the first one here is given.</summary>
    public enum Obstacle
    {
        /// <summary>An enemy stone lies on one of the five cells, on either board.</summary>
        Blocked,

        /// <summary>One of the five stones was not played on its own timeline.</summary>
        Inherited,

        /// <summary>Four stones and one, instead of three and two.</summary>
        Split,
    }

    /// <summary>Five stones of one side that look like a line over two boards but do not win.</summary>
    public sealed class NotALine
    {
        public Side Side { get; }

        /// <summary>The five stones, in order.</summary>
        public IReadOnlyList<Spot> Cells { get; }

        public Obstacle Obstacle { get; }

        /// <summary>Where the blocking or the inherited stone is.</summary>
        public int Timeline { get; }

        NotALine(Side side, IReadOnlyList<Spot> cells, Obstacle obstacle, int timeline)
        {
            Side = side;
            Cells = cells;
            Obstacle = obstacle;
            Timeline = timeline;
        }

        /// <summary>A row through this stone, or null when there is none. Only stones on latest boards are looked at.</summary>
        public static NotALine? At(GameState state, Spot stone)
        {
            var timelines = state.Timelines;
            var index = Enumerable.Range(0, timelines.Count).FirstOrDefault(i => timelines[i].Id == stone.Timeline);
            var own = timelines[index];
            if (state.WinningLine != null || own.Id != stone.Timeline || own.Latest.Number != stone.Board
                || !(own.Latest[stone.Cell] is Stone played)) return null;

            var rows = new List<NotALine>();
            if (index > 0) AddRows(timelines[index - 1]);
            if (index + 1 < timelines.Count) AddRows(timelines[index + 1]);
            return rows.OrderBy(r => r.Obstacle).FirstOrDefault();

            void AddRows(Timeline other)
            {
                foreach (var cells in Windows.On(Math.Max(own.Latest.Radius, other.Latest.Radius)))
                {
                    var at = Array.IndexOf(cells, stone.Cell);
                    if (at < 0) continue;

                    // The first cells are on one timeline and the rest on the other one, and the stone is on its own.
                    for (var first = 1; first < Windows.Length; first++)
                        AddRow(cells, first, at < first ? own : other, at < first ? other : own);
                }
            }

            void AddRow(Cell[] cells, int first, Timeline a, Timeline b)
            {
                Timeline On(int i) => i < first ? a : b;
                bool IsOwnSide(int i) => On(i).Latest[cells[i]]?.Side == played.Side;
                bool IsInherited(int i) => On(i).Latest[cells[i]]!.Value.Timeline != On(i).Id;
                bool HasEnemy(Timeline timeline) => cells.Any(c => timeline.Latest[c] is Stone s && s.Side != played.Side);

                var five = Enumerable.Range(0, cells.Length);
                if (!five.All(IsOwnSide)) return;

                var blocked = HasEnemy(a) ? a : HasEnemy(b) ? b : null;
                var inherited = five.Where(IsInherited).Select(On).FirstOrDefault();
                var isSplit = first == 1 || first == Windows.Length - 1;
                if (isSplit && (blocked != null || inherited != null)) return;

                rows.Add(new NotALine(played.Side, five.Select(i => new Spot(On(i).Id, On(i).Latest.Number, cells[i])).ToArray(),
                    blocked != null ? Obstacle.Blocked : inherited != null ? Obstacle.Inherited : Obstacle.Split,
                    (blocked ?? inherited ?? own).Id));
            }
        }
    }
}
