using System;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>
    /// What a quick look says: which cells of a board matter, and how good a position is. Everything comes from one pass over the
    /// lines, so a search can afford it a hundred thousand times. It keeps its own numbers, so every thread needs its own.
    /// </summary>
    sealed class Glance
    {
        /// <summary>A cell with this much or more wins at once. All other rows through a cell together are worth less.</summary>
        public const int Wins = 100_000_000;

        /// <summary>
        /// What a cell gets for each row through it, by how many stones the row has already: to go on with an own row, and to
        /// stop one of the other side. A row that wins next turn has to be stopped, whatever else there is.
        /// </summary>
        static readonly int[] own = { 1, 7, 52, 840, Wins }, enemy = { 0, 1, 9, 66, 100_000 };

        /// <summary>For a stone that wins together with another one in the same turn, on the board beside it.</summary>
        const int WinsWithAnother = 500_000;

        /// <summary>The least that a cell gets that makes a row of four.</summary>
        public const int MakesFour = 840;

        /// <summary>What the rows of a position are worth, by how many stones they have.</summary>
        static readonly double[] rows = { 0, 1, 8, 60, 900, 1e6 };

        readonly int[] worth = new int[121];

        /// <summary>
        /// What every free cell is worth for the side whose turn it is on this board, by the index of the cell. The next call
        /// writes over it. On an old board only the rows of that board count: a new timeline has nothing across yet.
        /// </summary>
        public int[] Cells(GameState state, Timeline timeline, Board board)
        {
            var side = GameState.MoverOf(board.Number);
            var (mine, theirs) = (board.Of(side), board.Of(side.Opponent()));
            var free = timeline.FreeCells(board);
            Array.Clear(worth, 0, worth.Length);
            var count = LineTable.CountFor(board.Radius);
            for (var l = 0; l < count; l++)
            {
                var line = LineTable.Lines[l].All;
                var (its, others) = (line & mine, line & theirs);
                if (!others.Any) Add(line & free, own[Math.Min(4, its.Count())]);
                else if (!its.Any) Add(line & free, enemy[Math.Min(4, others.Count())]);
            }
            if (board != timeline.Latest) return worth;

            var timelines = state.Timelines;
            for (var i = 0; i < timelines.Count; i++)
                if (timelines[i] == timeline)
                {
                    if (i > 0) AddAcross(board, timelines[i - 1].Latest, side, free);
                    if (i + 1 < timelines.Count) AddAcross(board, timelines[i + 1].Latest, side, free);
                }
            return worth;
        }

        void Add(Bits cells, int points)
        {
            for (; cells.Any; cells = cells.WithoutFirst()) worth[cells.FirstIndex()] += points;
        }

        void AddAcross(Board board, Board beside, Side side, Bits free)
        {
            var (mine, mineThere) = (board.PlayedHere(side), beside.PlayedHere(side));
            var (theirs, theirsThere) = (board.PlayedHere(side.Opponent()), beside.PlayedHere(side.Opponent()));
            var (allMine, allTheirs) = (board.Of(side) | beside.Of(side), board.Of(side.Opponent()) | beside.Of(side.Opponent()));
            var freeThere = LineTable.Inside(beside.Radius).Without(beside.Taken);
            var isDueToo = beside.Number == board.Number;
            var count = LineTable.CountFor(Math.Max(board.Radius, beside.Radius));
            for (var l = 0; l < count; l++)
            {
                ref readonly var line = ref LineTable.Lines[l];
                if (!(line.All & allTheirs).Any)
                {
                    if ((line.All & (mine | mineThere)).Count() < 2) continue;
                    Own(line.First3, line.Last2);
                    Own(line.First2, line.Last3);
                    Own(line.Last3, line.First2);
                    Own(line.Last2, line.First3);
                }
                else if (!(line.All & allMine).Any && (line.All & (theirs | theirsThere)).Count() >= 3)
                {
                    var stones = Math.Max(Math.Max(Enemy(line.First3, line.Last2), Enemy(line.First2, line.Last3)),
                        Math.Max(Enemy(line.Last3, line.First2), Enemy(line.Last2, line.First3)));
                    // A stone on any of the five cells stops it.
                    if (stones >= 3) Add(line.All & free, stones == 4 ? enemy[4] : enemy[3] / 2);
                }
            }

            void Own(Bits here, Bits there)
            {
                var (gaps, gapsThere) = (here.Without(mine), there.Without(mineThere));
                if (!gaps.Any || gaps.Without(free).Any || gapsThere.Without(freeThere).Any) return;
                var missing = gaps.Count() + gapsThere.Count();
                if (missing == 1) Add(gaps, Wins);
                // One stone here and one there win together when both boards are played in this turn.
                else if (missing == 2 && gapsThere.Any && isDueToo) Add(gaps, WinsWithAnother);
                else if (missing <= 3) Add(gaps, own[5 - missing] / 2);
            }

            int Enemy(Bits here, Bits there)
            {
                var (gaps, gapsThere) = (here.Without(theirs), there.Without(theirsThere));
                return gaps.Without(free).Any || gapsThere.Without(freeThere).Any ? 0 : 5 - gaps.Count() - gapsThere.Count();
            }
        }

        /// <summary>
        /// How good a position is for the side to move: its rows against those of the other side, on the latest boards and across
        /// neighbours. It has the next stone, so its own rows count a little more.
        /// </summary>
        public static double Of(GameState state, Side side)
        {
            double mine = 0, theirs = 0;
            var timelines = state.Timelines;
            for (var i = 0; i < timelines.Count; i++)
            {
                var board = timelines[i].Latest;
                var (its, others) = (board.Of(side), board.Of(side.Opponent()));
                var count = LineTable.CountFor(board.Radius);
                for (var l = 0; l < count; l++)
                {
                    var line = LineTable.Lines[l].All;
                    var (a, b) = (line & its, line & others);
                    if (!b.Any) mine += rows[a.Count()];
                    else if (!a.Any) theirs += rows[b.Count()];
                }
                if (i + 1 == timelines.Count) break;
                mine += .5 * Across(board, timelines[i + 1].Latest, side);
                theirs += .5 * Across(board, timelines[i + 1].Latest, side.Opponent());
            }
            return 1.1 * mine - theirs;
        }

        static double Across(Board first, Board second, Side side)
        {
            var (here, there) = (first.PlayedHere(side), second.PlayedHere(side));
            if (!here.Any || !there.Any) return 0;
            var (inherited, inheritedThere) = (first.Of(side).Without(here), second.Of(side).Without(there));
            var enemies = first.Of(side.Opponent()) | second.Of(side.Opponent());
            var both = here | there;
            var count = LineTable.CountFor(Math.Max(first.Radius, second.Radius));
            var sum = 0.0;
            for (var l = 0; l < count; l++)
            {
                ref readonly var line = ref LineTable.Lines[l];
                if ((line.All & enemies).Any || !(line.All & both).Any) continue;
                Split(line.First3, line.Last2);
                Split(line.First2, line.Last3);
                Split(line.Last3, line.First2);
                Split(line.Last2, line.First3);
            }
            return sum;

            void Split(Bits on, Bits other)
            {
                if (!(on & inherited).Any && !(other & inheritedThere).Any) sum += rows[(on & here).Count() + (other & there).Count()];
            }
        }
    }
}
