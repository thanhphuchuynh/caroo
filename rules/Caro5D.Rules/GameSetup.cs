using System;

namespace Caro5D.Rules
{
    /// <summary>What one player starts with.</summary>
    public sealed class PlayerSetup
    {
        public int Energy { get; }
        public int ExpandCards { get; }
        public int RotateCards { get; }

        /// <summary>Going back in time costs this player 1 energy, however far.</summary>
        public bool FlatJumps { get; }

        public PlayerSetup(int energy, int expandCards, int rotateCards, bool flatJumps = false)
        {
            Energy = InRange(energy, 99, nameof(energy));
            ExpandCards = InRange(expandCards, 3, nameof(expandCards));
            RotateCards = InRange(rotateCards, 3, nameof(rotateCards));
            FlatJumps = flatJumps;
        }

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
        /// <summary>The full game: all cards, and two timelines from the start, so that rows over both come early.</summary>
        public static GameSetup Default { get; } = new GameSetup(new PlayerSetup(6, 1, 1), new PlayerSetup(6, 1, 1), 2);

        /// <summary>The first game of somebody new: no cards yet, but two timelines, or it would be plain caro on a small board.</summary>
        public static GameSetup First { get; } = new GameSetup(new PlayerSetup(6, 0, 0), new PlayerSetup(6, 0, 0), 2);

        public PlayerSetup X { get; }
        public PlayerSetup O { get; }

        /// <summary>How many timelines there are before the first move, numbered from 0. They belong to nobody.</summary>
        public int Timelines { get; }

        /// <summary>The size of the boards that the game starts with: 3 is 7 by 7, 4 is 9 by 9.</summary>
        public int Radius { get; }

        public GameSetup(PlayerSetup x, PlayerSetup o, int timelines = 1, int radius = 3)
        {
            X = x;
            O = o;
            Timelines = Limits.InRange(timelines, 1, 3, nameof(timelines));
            Radius = Limits.InRange(radius, 3, 4, nameof(radius));
        }
    }
}
