using System.Collections.Generic;
using System.Linq;

namespace Caro5D.Rules
{
    /// <summary>A chain of boards. X's timelines have positive ids, O's have negative ids, the first one is 0.</summary>
    public sealed class Timeline
    {
        // playedFrom[i] holds the cells already played from Boards[i], by a normal move or a jump, as they were
        // when played. The next board cannot tell us, because it may have been rotated.
        readonly Cell[][] playedFrom;

        public int Id { get; }

        /// <summary>Number of the first board. A jump to board 4 creates a timeline that starts at board 5.</summary>
        public int FirstNumber { get; }

        public IReadOnlyList<Board> Boards { get; }
        public Board Latest => Boards[Boards.Count - 1];
        public bool IsOpen => !Latest.IsFull;

        internal Timeline(int id, Board first)
            : this(id, first.Number, new[] { first }, new[] { new Cell[0] })
        {
        }

        Timeline(int id, int firstNumber, IReadOnlyList<Board> boards, Cell[][] playedFrom)
        {
            Id = id;
            FirstNumber = firstNumber;
            Boards = boards;
            this.playedFrom = playedFrom;
        }

        public Board? BoardAt(int number) =>
            number >= FirstNumber && number <= Latest.Number ? Boards[number - FirstNumber] : null;

        internal bool WasPlayed(int number, Cell cell) => playedFrom[number - FirstNumber].Contains(cell);

        /// <summary>Remembers that a jump played this cell from an old board.</summary>
        internal Timeline WithPlayed(int number, Cell cell)
        {
            var played = (Cell[][])playedFrom.Clone();
            var index = number - FirstNumber;
            played[index] = played[index].Append(cell).ToArray();
            return new Timeline(Id, FirstNumber, Boards, played);
        }

        /// <summary>Adds the board made by playing this cell on the latest board.</summary>
        internal Timeline WithNext(Cell cell, Board next)
        {
            var marked = WithPlayed(Latest.Number, cell);
            return new Timeline(Id, FirstNumber,
                Boards.Append(next).ToArray(), marked.playedFrom.Append(new Cell[0]).ToArray());
        }
    }
}
