using System;

namespace Caro5D.Rules
{
    /// <summary>What one player starts with.</summary>
    public sealed class PlayerSetup
    {
        public int Energy { get; }
        public int ExpandCards { get; }
        public int RotateCards { get; }

        public PlayerSetup(int energy, int expandCards, int rotateCards)
        {
            Energy = InRange(energy, 99, nameof(energy));
            ExpandCards = InRange(expandCards, 1, nameof(expandCards));
            RotateCards = InRange(rotateCards, 1, nameof(rotateCards));
        }

        static int InRange(int value, int max, string name) =>
            value >= 0 && value <= max
                ? value
                : throw new ArgumentOutOfRangeException(name, value, $"Must be between 0 and {max}.");
    }

    public sealed class GameSetup
    {
        public static GameSetup Default { get; } = new GameSetup(new PlayerSetup(6, 1, 1), new PlayerSetup(6, 1, 1));

        public PlayerSetup X { get; }
        public PlayerSetup O { get; }

        public GameSetup(PlayerSetup x, PlayerSetup o)
        {
            X = x;
            O = o;
        }
    }
}
