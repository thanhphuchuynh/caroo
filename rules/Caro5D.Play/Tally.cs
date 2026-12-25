using System;

namespace Caro5D.Play
{
    /// <summary>What a player has won and lost against one level of the computer. Never changes; a result gives a new one.</summary>
    public readonly struct Tally
    {
        public int Wins { get; }
        public int Losses { get; }

        /// <summary>Wins in a row, up to now.</summary>
        public int Streak { get; }

        /// <summary>The longest streak there ever was.</summary>
        public int Best { get; }

        public Tally(int wins, int losses, int streak, int best) => (Wins, Losses, Streak, Best) = (wins, losses, streak, best);

        public Tally After(bool won) =>
            won ? new Tally(Wins + 1, Losses, Streak + 1, Math.Max(Best, Streak + 1)) : new Tally(Wins, Losses + 1, 0, Best);
    }
}
