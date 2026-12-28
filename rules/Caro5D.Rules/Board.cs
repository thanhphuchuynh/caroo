using System;
using System.Collections.Generic;

namespace Caro5D.Rules
{
    /// <summary>A stone and the timeline it was played on. On any other timeline it is an inherited stone.</summary>
    public readonly struct Stone : IEquatable<Stone>
    {
        public Side Side { get; }
        public int Timeline { get; }

        public Stone(Side side, int timeline)
        {
            Side = side;
            Timeline = timeline;
        }

        public bool Equals(Stone other) => Side == other.Side && Timeline == other.Timeline;
        public override bool Equals(object? obj) => obj is Stone other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Side, Timeline);
        public override string ToString() => $"{Side}/{Timeline}";
    }

    /// <summary>One board at one moment. Never changes after it is created.</summary>
    public sealed class Board
    {
        // The masks make rule checks fast. The timeline of each stone, by Bits.Index, is only needed to describe it.
        readonly sbyte[] timelines = new sbyte[121];
        Bits x, o, xPlayedHere, oPlayedHere;

        /// <summary>The timeline this board is on: the one its last stone was played on.</summary>
        int timeline;

        public int Radius { get; }

        /// <summary>
        /// How many stones both sides had played in the whole game when this board came to be. 0 for the boards of the start.
        /// </summary>
        public int Born { get; private set; }

        /// <summary>Where the stone lies that made this board. Null when none did: at the start, and when it vanished in an echo.</summary>
        public Cell? Added { get; private set; }

        /// <summary>True when a card turned this board after its stone was played.</summary>
        internal bool IsTurned { get; private set; }

        /// <summary>How many moves were made to get here. X moves on even boards, O on odd ones.</summary>
        public int Number { get; }

        /// <summary>How many stones are on the board: those that were played, and those that lay there from the start.</summary>
        int count;

        public bool IsFull => count == (2 * Radius + 1) * (2 * Radius + 1);

        /// <summary>False at 11 by 11, the largest board that the masks hold. The card Expand cannot be played there.</summary>
        public bool CanGrow => Radius < Bits.MaxRadius;

        Board(int radius, int number)
        {
            Radius = radius;
            Number = number;
        }

        /// <summary>The first board of a timeline that is there from the start, with the stones that lie on it before the first move.</summary>
        public static Board Start(int radius, int timeline, IEnumerable<Cell> x, IEnumerable<Cell> o)
        {
            var board = new Board(radius, 0) { timeline = timeline };
            foreach (var cell in x) board.Add(cell, new Stone(Side.X, timeline));
            foreach (var cell in o) board.Add(cell, new Stone(Side.O, timeline));
            return board;
        }

        public bool Contains(Cell cell) =>
            cell.X >= -Radius && cell.X <= Radius && cell.Y >= -Radius && cell.Y <= Radius;

        public Stone? this[Cell cell]
        {
            get
            {
                if (!Contains(cell)) return null;
                var bit = Bits.Of(cell);
                if ((x & bit).Any) return new Stone(Side.X, timelines[Bits.Index(cell)]);
                if ((o & bit).Any) return new Stone(Side.O, timelines[Bits.Index(cell)]);
                return null;
            }
        }

        /// <summary>All stones, row by row from the top left.</summary>
        public IEnumerable<KeyValuePair<Cell, Stone>> Stones
        {
            get
            {
                for (var y = -Radius; y <= Radius; y++)
                    for (var x = -Radius; x <= Radius; x++)
                    {
                        var cell = new Cell(x, y);
                        if (this[cell] is Stone stone) yield return new KeyValuePair<Cell, Stone>(cell, stone);
                    }
            }
        }

        internal Bits Taken => x | o;
        internal Bits Of(Side side) => side == Side.X ? x : o;

        /// <summary>The side's stones that were played on this board's own timeline, not inherited.</summary>
        internal Bits PlayedHere(Side side) => side == Side.X ? xPlayedHere : oPlayedHere;

        /// <param name="born">See <see cref="Born"/>, for the new board.</param>
        public Board Place(Cell cell, Stone stone, bool expand, int born = 0)
        {
            if (!Contains(cell)) throw new ArgumentException($"{cell} is outside the board.", nameof(cell));
            if ((Taken & Bits.Of(cell)).Any) throw new ArgumentException($"{cell} is already taken.", nameof(cell));
            if (expand && !CanGrow) throw new ArgumentException("The board cannot grow any more.", nameof(expand));

            var next = Next(stone.Timeline, expand, born);
            next.Add(cell, stone);
            next.Added = cell;
            return next;
        }

        /// <summary>The next board of the same timeline when a remembered stone vanished.</summary>
        internal Board Pass(bool expand, int born) => Next(timeline, expand, born);

        Board Next(int onTimeline, bool expand, int born)
        {
            var next = new Board(expand ? Radius + 1 : Radius, Number + 1) { x = x, o = o, count = count, timeline = onTimeline, Born = born };
            if (onTimeline == timeline)
            {
                next.xPlayedHere = xPlayedHere;
                next.oPlayedHere = oPlayedHere;
            }
            Array.Copy(timelines, next.timelines, timelines.Length);
            return next;
        }

        public Board Rotate(Card card)
        {
            var next = new Board(Radius, Number) { timeline = timeline, Born = Born, IsTurned = true, Added = Added is Cell cell ? card.Rotate(cell) : (Cell?)null };
            foreach (var placed in Stones) next.Add(card.Rotate(placed.Key), placed.Value);
            return next;
        }

        void Add(Cell cell, Stone stone)
        {
            count++;
            var bit = Bits.Of(cell);
            var here = stone.Timeline == timeline ? bit : default;
            timelines[Bits.Index(cell)] = checked((sbyte)stone.Timeline);
            if (stone.Side == Side.X)
            {
                x |= bit;
                xPlayedHere |= here;
            }
            else
            {
                o |= bit;
                oPlayedHere |= here;
            }
        }
    }
}
