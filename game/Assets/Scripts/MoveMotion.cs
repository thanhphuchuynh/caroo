using System;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using UnityEngine;

namespace Caro5D.Game
{
    /// <summary>
    /// Which part of a move is shown as a movement: all of it, only what the card does, only what its confirmation does after a
    /// preview, namely to let a timeline go, or nothing.
    /// </summary>
    public enum MotionStart { Move, Card, Confirm, Skip }

    /// <summary>
    /// How the last move looks while it happens: the pen draws the stone, a copy of the board slides out to its place, and then
    /// the card grows or turns it.
    /// </summary>
    sealed class MoveMotion
    {
        const float Pen = .13f, Slide = .3f, Jump = .5f, Grow = .25f, Turn = .45f;

        /// <summary>For each board that happens again after a jump, and for all of them together at most.</summary>
        const float Echo = .24f, AllEchoes = 1.6f;

        readonly Card turn;
        readonly float travel, card, echo;
        readonly float oldHalf, newHalf;
        readonly Vector2 target;

        /// <summary>The played stone, where it is in the end.</summary>
        public Spot Stone { get; }

        /// <summary>The middle of the board that was played on.</summary>
        public Vector2 Source { get; }

        /// <summary>The timeline that this move made, if it did.</summary>
        public int? JumpedTo { get; }

        public float CardStart => Pen + travel;
        public float Length => CardStart + card + Echoes * echo;

        /// <summary>How many boards happen again after the new one.</summary>
        public int Echoes { get; }

        public MoveMotion(GameState after, Table table)
        {
            var arrow = table.Arrows[table.Arrows.Count - 1];
            var timeline = after.Timelines.Single(t => t.Id == arrow.Stone.Timeline);
            Stone = arrow.Stone;
            var board = timeline.BoardAt(Stone.Board)!;
            Echoes = timeline.Latest.Number - Stone.Board;
            echo = Mathf.Min(Echo, AllEchoes / Mathf.Max(1, Echoes));
            Source = table.Centre(arrow.FromTimeline, arrow.FromBoard).ToUnity();
            target = table.Centre(Stone.Timeline, Stone.Board).ToUnity();
            JumpedTo = arrow.Jumper != null ? Stone.Timeline : (int?)null;
            turn = arrow.Turn;
            newHalf = board.Radius + .5f;
            oldHalf = arrow.FromHalf;
            travel = JumpedTo != null ? Jump : Slide;
            card = turn != Card.None ? Turn : newHalf > oldHalf ? Grow : 0;
        }

        static float Part(float clock, float from, float length) => length <= 0 ? 1 : Mathf.SmoothStep(0, 1, Mathf.Clamp01((clock - from) / length));

        public float StoneAt(float clock) => Mathf.Clamp01(clock / Pen);
        public float WayAt(float clock) => Part(clock, Pen, travel);
        /// <summary>How far the board that happens again as number i, from 1 on, has slid out of the one before it.</summary>
        public float EchoAt(float clock, int i) => Part(clock, CardStart + card + (i - 1) * echo, echo);

        public bool IsTravellingAt(float clock) => clock < Pen + travel;
        public Vector2 PlaceAt(float clock) => Vector2.Lerp(Source, target, WayAt(clock));
        public float HalfAt(float clock) => Mathf.Lerp(oldHalf, newHalf, Part(clock, CardStart, card));

        /// <summary>
        /// Where a point of the new board is while the card turns it, or null when nothing turns. The board is drawn as it is in
        /// the end, so it starts turned back. A flip turns it over in space.
        /// </summary>
        public Func<Vector3, Vector3>? TurnAt(float clock)
        {
            var left = 1 - Part(clock, CardStart, card);
            return left == 0 ? null : turn switch
            {
                Card.Rotate90 => Rotate(90),
                Card.Rotate180 => Rotate(180),
                Card.Rotate270 => Rotate(-90),
                Card.FlipHorizontal => Flip(new Vector2(0, 1)),
                Card.FlipVertical => Flip(new Vector2(1, 0)),
                Card.FlipMainDiagonal => Flip(new Vector2(1, -1).normalized),
                Card.FlipAntiDiagonal => Flip(new Vector2(1, 1).normalized),
                _ => null,
            };

            // The card turns clockwise, so what is left of it is taken back anticlockwise.
            Func<Vector3, Vector3> Rotate(float degrees)
            {
                var back = Quaternion.Euler(0, 0, degrees * left);
                return p => back * p;
            }

            Func<Vector3, Vector3> Flip(Vector2 axis)
            {
                var across = Vector2.Perpendicular(axis);
                var (cos, sin) = (Mathf.Cos(Mathf.PI * left), Mathf.Sin(Mathf.PI * left));
                return p =>
                {
                    var away = Vector2.Dot(p, across);
                    var flat = axis * Vector2.Dot(p, axis) + across * (away * cos - p.z * sin);
                    return new Vector3(flat.x, flat.y, away * sin + p.z * cos);
                };
            }
        }
    }
}
