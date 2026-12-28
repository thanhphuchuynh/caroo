using System;
using System.Collections.Generic;
using System.Linq;

namespace Caro5D.Rules
{
    /// <summary>What one player starts with.</summary>
    public sealed class PlayerSetup
    {
        /// <summary>As many jumps as anybody can use in a game.</summary>
        public const int NoLimit = 99;

        /// <summary>
        /// How often this player can go back in time in one game. The games that people play have <see cref="NoLimit"/>. A puzzle
        /// may have few or none.
        /// </summary>
        public int Jumps { get; }

        /// <summary>True for a player whose time machine also goes back to before its last journey.</summary>
        public bool GoesAnywhere { get; }

        public int ExpandCards { get; }
        public int RotateCards { get; }

        /// <summary>Where stones of this player lie before the first move, on every board that the game starts with.</summary>
        public IReadOnlyList<Cell> Stones { get; }

        public PlayerSetup(int jumps, int expandCards, int rotateCards, IReadOnlyList<Cell>? stones = null, bool goesAnywhere = false)
        {
            GoesAnywhere = goesAnywhere;
            Jumps = InRange(jumps, NoLimit, nameof(jumps));
            ExpandCards = InRange(expandCards, 3, nameof(expandCards));
            RotateCards = InRange(rotateCards, 3, nameof(rotateCards));
            Stones = stones ?? new Cell[0];
        }

        /// <summary>The same hand with these stones on the board.</summary>
        public PlayerSetup With(IReadOnlyList<Cell> stones) => new PlayerSetup(Jumps, ExpandCards, RotateCards, stones, GoesAnywhere);

        static int InRange(int value, int max, string name) => Limits.InRange(value, 0, max, name);
    }

    static class Limits
    {
        public static int InRange(int value, int min, int max, string name) =>
            value >= min && value <= max
                ? value
                : throw new ArgumentOutOfRangeException(name, value, $"Must be between {min} and {max}.");
    }

    public sealed class GameSetup
    {
        /// <summary>The full game: all cards, and one board. Each player can go back in time as often as wanted.</summary>
        public static GameSetup Default { get; } = new GameSetup(new PlayerSetup(PlayerSetup.NoLimit, 1, 1), new PlayerSetup(PlayerSetup.NoLimit, 1, 1));

        /// <summary>The first game of somebody new: no cards yet.</summary>
        public static GameSetup First { get; } = new GameSetup(new PlayerSetup(PlayerSetup.NoLimit, 0, 0), new PlayerSetup(PlayerSetup.NoLimit, 0, 0));

        public PlayerSetup X { get; }
        public PlayerSetup O { get; }

        /// <summary>How many timelines there are before the first move, numbered from 0. They belong to nobody.</summary>
        public int Timelines { get; }

        /// <summary>The size of the boards that the game starts with: 3 is 7 by 7, 4 is 9 by 9.</summary>
        public int Radius { get; }

        /// <summary>
        /// A rule on trial, called interference in the game: going back in time changes one move, and the moves after it happen
        /// again on the new timeline. Only for games that begin with two timelines or more, because with one it is too strong.
        /// </summary>
        public bool Echoes { get; }

        public GameSetup(PlayerSetup x, PlayerSetup o, int timelines = 1, int radius = 3, bool echoes = false)
        {
            X = x;
            O = o;
            Timelines = Limits.InRange(timelines, echoes ? 2 : 1, 3, nameof(timelines));
            Echoes = echoes;
            Radius = Limits.InRange(radius, 3, 4, nameof(radius));

            var stones = x.Stones.Concat(o.Stones).ToList();
            if (stones.Distinct().Count() != stones.Count) throw new ArgumentException("Two stones lie on one cell.");
            if (stones.Any(c => Math.Max(Math.Abs(c.X), Math.Abs(c.Y)) > radius)) throw new ArgumentException("A stone lies outside the board.");
            // Nobody has to look for a win that is there before the first move.
            if (x.Stones.Count > MostStones || o.Stones.Count > MostStones) throw new ArgumentException($"More than {MostStones} stones of one side.");
        }

        /// <summary>One less than a row, so that no game is won before it begins.</summary>
        const int MostStones = 4;
    }
}
