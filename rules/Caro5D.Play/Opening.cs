using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>
    /// The stones that lie on the board before the first move. On an empty board the first ten turns are about nothing,
    /// and every game begins the same way.
    /// </summary>
    public static class Opening
    {
        /// <summary>
        /// The game with stones on its first boards. X moves first, so O has the better places: its stones lie next to the
        /// centre, and those of X in the ring around that. The lab found this fairer than the same places for both. The same
        /// seed gives the same stones, and a side with one more or one less has the others where they would be.
        /// </summary>
        /// <param name="x">How many stones X has.</param>
        /// <param name="o">How many stones O has.</param>
        public static GameSetup On(GameSetup setup, int seed, int x = 2, int o = 2)
        {
            var dice = new Dice(seed);
            var near = Enumerable.Range(0, 25).Select(i => new Cell(i % 5 - 2, i / 5 - 2)).Select(cell => (Cell: cell, Order: dice.Next())).OrderBy(c => c.Order)
                .ToLookup(c => Math.Max(Math.Abs(c.Cell.X), Math.Abs(c.Cell.Y)) == 2, c => c.Cell);
            return new GameSetup(setup.X.With(near[true].Take(x).ToArray()), setup.O.With(near[false].Take(o).ToArray()), setup.Timelines, setup.Radius, setup.Echoes);
        }
    }
}
