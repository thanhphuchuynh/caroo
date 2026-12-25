using System;
using System.Collections.Generic;

namespace Caro5D.Rules
{
    /// <summary>A chain of boards. A game starts with up to three of them, numbered from 0. X adds timelines after the highest id, O before the lowest.</summary>
    public sealed class Timeline
    {
        // playedFrom[i] holds the cells already played from Boards[i], by a normal move or a jump, as they were
        // when played. The next board cannot tell us, because it may have been rotated.
        readonly Bits[] playedFrom;
        readonly Board[] boards;

        public int Id { get; }

        /// <summary>Number of the first board. A jump to board 4 creates a timeline that starts at board 5.</summary>
        public int FirstNumber { get; }

        public IReadOnlyList<Board> Boards => boards;
        public Board Latest => boards[boards.Length - 1];
        public bool IsOpen => !Latest.IsFull;

        internal Timeline(int id, Board first)
            : this(id, first.Number, new[] { first }, new Bits[1])
        {
        }

        Timeline(int id, int firstNumber, Board[] boards, Bits[] playedFrom)
        {
            Id = id;
            FirstNumber = firstNumber;
            this.boards = boards;
            this.playedFrom = playedFrom;
        }

        public Board? BoardAt(int number) =>
            number >= FirstNumber && number <= Latest.Number ? boards[number - FirstNumber] : null;

        internal Bits PlayedFrom(int number) => playedFrom[number - FirstNumber];

        /// <summary>Remembers that a jump played this cell from an old board.</summary>
        internal Timeline WithPlayed(int number, Cell cell)
        {
            var played = (Bits[])playedFrom.Clone();
            played[number - FirstNumber] |= Bits.Of(cell);
            return new Timeline(Id, FirstNumber, boards, played);
        }

        /// <summary>Adds the board made by playing this cell on the latest board.</summary>
        internal Timeline WithNext(Cell cell, Board next)
        {
            var count = boards.Length;
            var longer = new Board[count + 1];
            var played = new Bits[count + 1];
            Array.Copy(boards, longer, count);
            Array.Copy(playedFrom, played, count);
            longer[count] = next;
            played[count - 1] |= Bits.Of(cell);
            return new Timeline(Id, FirstNumber, longer, played);
        }
    }
}
