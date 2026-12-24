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

        /// <summary>Who jumped, or null for an ordinary move.</summary>
        public Side? Jumper { get; }

        /// <summary>The latest board of the same timeline when this was played. A jump goes back from there, and is paid from there.</summary>
        public int LatestThen { get; }

        /// <summary>The energy that was spent.</summary>
        public int Cost { get; }

        /// <summary>The rotation that was applied, or None.</summary>
        public Card Turn { get; }

        /// <summary>The stone that was played, where it is on the new board.</summary>
        public Spot Stone { get; }

        public IReadOnlyList<Vector2> Points { get; }

        internal Arrow(Step step, (int LatestThen, int Cost) origin, params Vector2[] points)
        {
            (LatestThen, Cost) = origin;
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
        readonly Dictionary<(int Timeline, int Board), Axes> axes = new Dictionary<(int, int), Axes>();

        /// <summary>The width of the widest board of the game, in cells.</summary>
        public float BoardSize { get; }

        public IReadOnlyList<Arrow> Arrows { get; }
        public (Vector2 Min, Vector2 Max) Bounds { get; }

        public Table(GameState state)
        {
            timelines = state.Timelines.ToDictionary(t => t.Id);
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
            var origins = new List<(int, int)>();
            var replay = GameState.Start(state.Setup);
            foreach (var move in state.History)
            {
                var next = replay.TryApply(move).State;
                steps.Add(new Step(replay, next));
                origins.Add((replay.Timelines.Single(t => t.Id == move.Timeline).Latest.Number, replay.JumpCost(move.Timeline, move.Board)!.Value));
                replay = next;
            }
            var jumps = steps.Where(s => s.IsJump).ToList();
            Arrows = steps.Select((s, i) => s.IsJump ? Jump(s, origins[i], jumps) : new Arrow(s, origins[i], Start(s, 0), End(s))).ToList();

            for (var id = 0; id < state.Setup.Timelines; id++) axes[(id, 0)] = Axes.Straight;
            foreach (var step in steps)
                axes[(step.Stone.Timeline, step.Stone.Board)] = axes[(step.Move.Timeline, step.Move.Board)].After(step.Turn);
        }

        /// <summary>How the board was turned by all the cards that led to it.</summary>
        public Axes AxesOf(int timeline, int board) => axes[(timeline, board)];

        public Vector2 Centre(int timeline, int board) => new Vector2(board * (BoardSize + ColumnGap), timeline * (BoardSize + RowGap));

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
        Arrow Jump(Step step, (int, int) origin, List<Step> jumps)
        {
            var sameColumn = jumps.Where(j => j.Move.Board == step.Move.Board).ToList();
            var lane = sameColumn.Count - 1 - sameColumn.IndexOf(step);
            var x = Centre(0, step.Move.Board).X + BoardSize / 2 + 1.7f + 2f * (lane + .5f) / sameColumn.Count;

            // Leaves above or below the middle, where the arrow of the ordinary move is.
            var sameBoard = sameColumn.Where(j => j.Move.Timeline == step.Move.Timeline && j.Side == step.Side).ToList();
            var up = .9f + 2.2f * sameBoard.IndexOf(step) / sameBoard.Count;

            var start = Start(step, step.Side == Side.X ? up : -up);
            var end = End(step);
            return new Arrow(step, origin, start, new Vector2(x, start.Y), new Vector2(x, end.Y), end);
        }
    }
}
