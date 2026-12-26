using System;
using System.Collections.Generic;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>
    /// The stones that lie on the board before the first move. On an empty board the first ten turns are about nothing,
    /// and every game begins the same way.
    /// </summary>
    public static class Opening
    {
        /// <summary>How far from the centre they lie at most.</summary>
        const int Reach = 2;

        /// <summary>How many each side has when nothing else is said.</summary>
        const int Usual = 2;

        /// <summary>
        /// The game with stones on its first boards. O has the stones of X turned around the centre by half a turn, so
        /// neither side begins better than the other. A third stone lies anywhere near the centre. The same seed gives the
        /// same stones.
        /// </summary>
        /// <param name="x">How many stones X has, 0 to 3.</param>
        /// <param name="o">How many stones O has, 0 to 3.</param>
        public static GameSetup On(GameSetup setup, int seed, int x = Usual, int o = Usual)
        {
            var dice = new Dice(seed);
            var (ofX, ofO) = (new List<Cell>(), new List<Cell>());
            while (ofX.Count < Usual)
            {
                var cell = Near();
                var turned = Card.Rotate180.Rotate(cell);
                if (cell.Equals(turned) || IsTaken(cell)) continue;
                ofX.Add(cell);
                ofO.Add(turned);
            }
            Fill(ofX, x);
            Fill(ofO, o);
            return new GameSetup(setup.X.With(ofX), setup.O.With(ofO), setup.Timelines, setup.Radius);

            Cell Near() => new Cell(dice.Below(2 * Reach + 1) - Reach, dice.Below(2 * Reach + 1) - Reach);

            bool IsTaken(Cell cell) => ofX.Contains(cell) || ofO.Contains(cell);

            void Fill(List<Cell> stones, int count)
            {
                if (count < 0 || count > Usual + 1) throw new ArgumentOutOfRangeException(nameof(count), count, "A side has 0 to 3 stones.");
                if (count < stones.Count) stones.RemoveRange(count, stones.Count - count);
                while (stones.Count < count)
                {
                    var cell = Near();
                    if (!IsTaken(cell)) stones.Add(cell);
                }
            }
        }
    }
}
