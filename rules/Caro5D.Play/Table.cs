using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>One move, drawn from the board it was played on to the board it made, which has the next number.</summary>
    public sealed class Arrow
    {
        public int FromTimeline { get; }
        public int FromBoard { get; }
        public int ToTimeline { get; }

        /// <summary>True when the timeline that this came from has drifted away. Then the arrow comes from nowhere.</summary>
        public bool IsFromAfar { get; }

        /// <summary>Half the width of the board it was played on, in cells.</summary>
        public float FromHalf { get; }

        /// <summary>Who jumped, or null for an ordinary move.</summary>
        public Side? Jumper { get; }

        /// <summary>The latest board of the same timeline when this was played. A jump goes back from there.</summary>
        public int LatestThen { get; }

        /// <summary>The rotation that was applied, or None.</summary>
        public Card Turn { get; }

        /// <summary>The stone that was played, where it is on the new board.</summary>
        public Spot Stone { get; }

        public IReadOnlyList<Vector2> Points { get; }

        internal Arrow(Step step, int latestThen, float fromHalf, bool isFromAfar, params Vector2[] points)
        {
            (FromHalf, IsFromAfar) = (fromHalf, isFromAfar);
            LatestThen = latestThen;
            FromTimeline = step.Move.Timeline;
            FromBoard = step.Move.Board;
            ToTimeline = step.Stone.Timeline;
            Jumper = step.IsJump ? step.Side : (Side?)null;
            Turn = step.Turn;
            Stone = step.Stone;
            Points = points;
        }
    }

    /// <summary>
    /// Where everything lies: time runs to the right, higher timelines are further up, and one cell is one unit wide.
    /// </summary>
    public sealed class Table
    {
        const float ColumnGap = 5;
        const float RowGap = 5;

        readonly Dictionary<int, Timeline> timelines;

        /// <summary>
        /// Neighbours lie next to each other, whatever their ids are: the timelines of the start in the rows from 0 on, the one of
        /// X above them and the one of O below.
        /// </summary>
        readonly Dictionary<int, int> rows;
        readonly int beyondX;
        readonly Dictionary<(int Timeline, int Board), Axes> axes = new Dictionary<(int, int), Axes>();

        /// <summary>The width of the widest board of the game, in cells.</summary>
        public float BoardSize { get; }

        public IReadOnlyList<Arrow> Arrows { get; }

        /// <summary>The timeline that drifted away with the very last move, or null. It is out of the game, but can still be seen going.</summary>
        public Timeline? Leaving { get; }

        public (Vector2 Min, Vector2 Max) Bounds { get; }

        public Table(GameState state)
        {
            timelines = state.Timelines.ToDictionary(t => t.Id);
            var below = state.Timelines.Count(t => t.Id < 0);
            rows = state.Timelines.Select((t, i) => (t.Id, Row: i - below)).ToDictionary(t => t.Id, t => t.Row);
            beyondX = state.Setup.Timelines + 1;
            var boards = state.Timelines.SelectMany(t => t.Boards.Select(b => (t.Id, Board: b))).ToList();
            BoardSize = 2 * boards.Max(b => HalfOf(b.Board));

            var min = new Vector2(float.MaxValue);
            var max = new Vector2(float.MinValue);
            foreach (var (id, board) in boards)
            {
                min = Vector2.Min(min, Centre(id, board.Number) - new Vector2(HalfOf(board)));
                max = Vector2.Max(max, Centre(id, board.Number) + new Vector2(HalfOf(board)));
            }
            Bounds = (min, max);

            var steps = new List<Step>();
            var latest = new List<int>();
            var halves = new List<float>();
            var replay = GameState.Start(state.Setup);
            foreach (var move in state.History)
            {
                var next = replay.TryApply(move).State;
                steps.Add(new Step(replay, next));
                Leaving = steps[steps.Count - 1].IsJump ? replay.LeavesWithJump(steps[steps.Count - 1].Side) : null;
                var from = replay.Timelines.Single(t => t.Id == move.Timeline);
                latest.Add(from.Latest.Number);
                halves.Add(HalfOf(from.BoardAt(move.Board)!));
                replay = next;
            }
            // Only what led to boards that are still there is drawn.
            var drawn = steps.Select((step, i) => (step, i)).Where(s => timelines.ContainsKey(s.step.Stone.Timeline)).ToList();
            var jumps = drawn.Select(s => s.step).Where(s => s.IsJump).ToList();
            Arrows = drawn.Select(s => s.step.IsJump ? Jump(s.step, latest[s.i], halves[s.i], jumps)
                : new Arrow(s.step, latest[s.i], halves[s.i], false, Start(s.step, 0), End(s.step))).ToList();

            for (var id = 0; id < state.Setup.Timelines; id++) axes[(id, 0)] = Axes.Straight;
            foreach (var step in steps)
            {
                var turned = axes[(step.Move.Timeline, step.Move.Board)].After(step.Turn);
                for (var board = step.Stone.Board; board <= step.LastBoard; board++) axes[(step.Stone.Timeline, board)] = turned;
            }
        }

        /// <summary>How the board was turned by all the cards that led to it.</summary>
        public Axes AxesOf(int timeline, int board) => axes[(timeline, board)];

        public Vector2 Centre(int timeline, int board) => new Vector2(board * (BoardSize + ColumnGap), RowOf(timeline) * (BoardSize + RowGap));

        /// <summary>A timeline that has drifted away was last seen just beyond the others.</summary>
        int RowOf(int timeline) => rows.TryGetValue(timeline, out var row) ? row : timeline < 0 ? -2 : beyondX;

        public Vector2 At(Spot spot) => Centre(spot.Timeline, spot.Board) + new Vector2(spot.Cell.X, -spot.Cell.Y);

        Board? BoardOrNull(int timeline, int board) => timelines.TryGetValue(timeline, out var found) ? found.BoardAt(board) : null;

        static float HalfOf(Board board) => board.Radius + .5f;

        Vector2 Start(Step step, float up) => Centre(step.Move.Timeline, step.Move.Board)
            + new Vector2(HalfOf(BoardOrNull(step.Move.Timeline, step.Move.Board)!) + .2f, up);

        Vector2 End(Step step) => Centre(step.Stone.Timeline, step.Stone.Board)
            - new Vector2(HalfOf(BoardOrNull(step.Stone.Timeline, step.Stone.Board)!) + .35f, 0);

        /// <summary>
        /// Out of the board, up or down between two columns, and into the new board. Jumps that share these columns get a
        /// lane each. The latest one goes furthest, so it gets the lane closest to where it starts.
        /// </summary>
        Arrow Jump(Step step, int latestThen, float half, List<Step> jumps)
        {
            var sameColumn = jumps.Where(j => j.Move.Board == step.Move.Board).ToList();
            var lane = sameColumn.Count - 1 - sameColumn.IndexOf(step);
            var x = Centre(0, step.Move.Board).X + BoardSize / 2 + 1.7f + 2f * (lane + .5f) / sameColumn.Count;

            // Leaves above or below the middle, where the arrow of the ordinary move is.
            var sameBoard = sameColumn.Where(j => j.Move.Timeline == step.Move.Timeline && j.Side == step.Side).ToList();
            var up = .9f + 2.2f * sameBoard.IndexOf(step) / sameBoard.Count;

            var end = End(step);
            if (!timelines.ContainsKey(step.Move.Timeline))
            {
                var from = new Vector2(x, end.Y + (step.Move.Timeline < 0 ? -1 : 1) * (BoardSize + RowGap) / 2);
                return new Arrow(step, latestThen, half, true, from, new Vector2(x, end.Y), end);
            }
            var start = Start(step, step.Side == Side.X ? up : -up);
            return new Arrow(step, latestThen, half, false, start, new Vector2(x, start.Y), new Vector2(x, end.Y), end);
        }
    }
}
