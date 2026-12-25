using System;
using System.Collections.Generic;
using Caro5D.Rules;

namespace Caro5D.Play
{
    /// <summary>What is different about the game against one opponent. The player is told before the game.</summary>
    public enum Twist { None, NobodyHasCards, YouMoveSecond }

    /// <summary>One of the eight: a level of the computer, what it holds, how often it slips, and at most one twist.</summary>
    public sealed class Opponent
    {
        /// <summary>1 to 8.</summary>
        public int Number { get; }

        public Level Level { get; }

        /// <summary>The chance that a stone is a slip, 0 to 1.</summary>
        public double Slips { get; }

        /// <summary>What the computer holds.</summary>
        public PlayerSetup Hand { get; }

        public Twist Twist { get; }
        public bool IsBoss { get; }

        internal Opponent(int number, Level level, double slips, PlayerSetup hand, Twist twist = Twist.None, bool isBoss = false) =>
            (Number, Level, Slips, Hand, Twist, IsBoss) = (number, level, slips, hand, twist, isBoss);

        public Move Choose(GameState state, int seed) => throw new NotImplementedException();
    }

    public enum RunPhase { Game, Shop, Over, Cleared }

    /// <summary>
    /// Eight opponents in a row. A win pays coins and opens a shop, one loss ends the run. This is a run at one moment: it
    /// never changes, and every step gives a new one.
    /// </summary>
    public sealed class Run
    {
        public const int MostItems = 5;

        /// <summary>Harder each time. The lab tunes how often each one slips and what it holds.</summary>
        public static IReadOnlyList<Opponent> Ladder { get; } = new[]
        {
            new Opponent(1, Level.Easy, 0.25, new PlayerSetup(6, 0, 0), Twist.NobodyHasCards),
            new Opponent(2, Level.Easy, 0.10, new PlayerSetup(6, 1, 1)),
            new Opponent(3, Level.Normal, 0, new PlayerSetup(3, 0, 0)),
            new Opponent(4, Level.Normal, 0, new PlayerSetup(6, 1, 1), Twist.YouMoveSecond, isBoss: true),
            new Opponent(5, Level.Normal, 0, new PlayerSetup(6, 1, 1)),
            new Opponent(6, Level.Hard, 0, new PlayerSetup(6, 0, 0)),
            new Opponent(7, Level.Hard, 0, new PlayerSetup(6, 1, 1)),
            new Opponent(8, Level.Hard, 0, new PlayerSetup(9, 2, 2), isBoss: true),
        };

        public static int PriceOf(Item item) => 0;

        static readonly Item?[] NoOffers = new Item?[3];

        Run()
        {
        }

        /// <summary>The first game has no shop before it.</summary>
        public static Run Start(int seed, IReadOnlyCollection<Item> unlocked) => new Run();

        public RunPhase Phase { get; private set; }

        /// <summary>How many opponents are beaten, 0 to 8.</summary>
        public int Stage { get; private set; }

        public int Coins { get; private set; }

        /// <summary>Every coin that a won game paid in this run. What is spent stays in it.</summary>
        public int Score { get; private set; }

        public IReadOnlyList<Item> Items => new Item[0];

        /// <summary>The one the run stands at: to play, or in the shop to play next, or the one that ended it. Null when the run is cleared.</summary>
        public Opponent? Opponent => Stage < Ladder.Count ? Ladder[Stage] : null;

        /// <summary>X, or O when the opponent's twist says so.</summary>
        public Side Player => Opponent?.Twist == Twist.YouMoveSecond ? Side.O : Side.X;

        public GameSetup Setup => GameSetup.Default;

        public IReadOnlyList<Item?> Offers => NoOffers;
        public int Price(int offer) => 0;
        public int RerollPrice => 0;
        public bool CanBuy(int offer) => false;
        public bool CanReroll => false;

        /// <summary>
        /// What the game against <see cref="Opponent"/> led to. A win pays its points and opens the shop, or clears the run
        /// after the last opponent. A loss ends the run. A drawn game is played again.
        /// </summary>
        public Run AfterGame(GameResult result, int points)
        {
            Need(RunPhase.Game);
            if (result == GameResult.InProgress) throw new ArgumentException("The game is not over.", nameof(result));
            // A run with coins below nothing could be written, and never read again.
            if (points < 0) throw new ArgumentOutOfRangeException(nameof(points), points, "A game pays nothing, or more.");

            var next = Copy();
            next.Game = "";
            if (result == GameResult.Draw) return next;
            if (result != (Player == Side.X ? GameResult.XWins : GameResult.OWins))
            {
                next.Phase = RunPhase.Over;
                return next;
            }

            next.Coins = checked(Coins + points);
            next.Score = checked(Score + points);
            next.Stage++;
            next.Phase = next.Stage == Ladder.Count ? RunPhase.Cleared : RunPhase.Shop;
            return next;
        }

        public Run Buy(int offer)
        {
            Need(RunPhase.Shop);
            return this;
        }

        public Run Drop(Item item)
        {
            Need(RunPhase.Shop);
            return this;
        }

        public Run Reroll()
        {
            Need(RunPhase.Shop);
            return this;
        }

        /// <summary>On to the next opponent.</summary>
        public Run LeaveShop()
        {
            Need(RunPhase.Shop);
            var next = Copy();
            next.Phase = RunPhase.Game;
            return next;
        }

        /// <summary>The run ends where it stood, and counts for the records like any other.</summary>
        public Run GiveUp()
        {
            if (Phase != RunPhase.Game && Phase != RunPhase.Shop) throw new InvalidOperationException($"The run has ended: {Phase}.");
            var next = Copy();
            next.Phase = RunPhase.Over;
            next.Game = "";
            return next;
        }

        /// <summary>
        /// The game against <see cref="Opponent"/> as far as it was played: one line of text that somebody else writes and
        /// reads, so that a game is continued and not started again when the app was closed. Empty before its first stone.
        /// </summary>
        public string Game { get; private set; } = "";

        /// <summary>Remembers that line.</summary>
        public Run Playing(string game)
        {
            Need(RunPhase.Game);
            if (game.IndexOfAny(new[] { '\n', '\r' }) >= 0) throw new ArgumentException("A game is one line of text.", nameof(game));
            var next = Copy();
            next.Game = game;
            return next;
        }

        public string Write() => "";
        public static Run Read(string text) => new Run();

        void Need(RunPhase phase)
        {
            if (Phase != phase) throw new InvalidOperationException($"This needs the run to be in {phase}, and it is in {Phase}.");
        }

        /// <summary>The run again, to change into the next one. Nothing that it points to is ever changed, only replaced.</summary>
        Run Copy() => (Run)MemberwiseClone();
    }
}
