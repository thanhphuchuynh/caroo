using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>Who is ahead on one timeline, so that two timelines can be compared at a glance.</summary>
    public static class Leads
    {
        const int Enough = 3;

        /// <summary>
        /// The side with the longer open row on the latest board, when it has three stones or more, or null. A row is open when it still
        /// can become five. Rows over two timelines belong to neither, and are marked on their own.
        /// </summary>
        public static Side? Of(Timeline timeline)
        {
            var (x, o) = (Longest(timeline.Latest, Side.X), Longest(timeline.Latest, Side.O));
            return x >= Enough && x > o ? Side.X : o >= Enough && o > x ? Side.O : (Side?)null;
        }

        static int Longest(Board board, Side side) =>
            Windows.On(board.Radius).Where(row => row.All(cell => board[cell]?.Side != side.Opponent())).Select(row => row.Count(cell => board[cell] != null)).DefaultIfEmpty(0).Max();
    }
}
