using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;

[assembly: Parallelizable(ParallelScope.Fixtures)]

namespace Caro5D.Rules.Tests
{
    static class TestGame
    {
        /// <summary>All cards, but only one timeline at the start: enough for most rules, and easier to follow.</summary>
        public static GameSetup OneTimeline { get; } = new GameSetup(new PlayerSetup(6, 1, 1), new PlayerSetup(6, 1, 1));

        /// <summary>Two boards from the first turn on, as the start screen can set it: rows over both come early.</summary>
        public static GameSetup TwoTimelines { get; } = new GameSetup(new PlayerSetup(6, 1, 1), new PlayerSetup(6, 1, 1), 2);

        /// <summary>The same, and each side goes back once, as in every game that people play: for whole games of the computer.</summary>
        public static GameSetup TwoTimelinesOneJump { get; } = new GameSetup(new PlayerSetup(1, 1, 1), new PlayerSetup(1, 1, 1), 2);

        public static GameSetup TwoTimelinesNoCards { get; } = new GameSetup(new PlayerSetup(6, 0, 0), new PlayerSetup(6, 0, 0), 2);

        /// <summary>Ten ordinary moves on the first timeline. Nobody is close to winning and X moves next.</summary>
        public static readonly string[] Ten =
        {
            "0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1", "0 4 -1 1",
            "0 5 -1 0", "0 6 2 2", "0 7 2 -2", "0 8 -3 3", "0 9 -3 -3",
        };

        /// <summary>X jumped to board 2. A row over two boards needs one more stone on each, and O moves on the new board.</summary>
        public const string Trick = "0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 2 -2 0, ";

        /// <summary>X had four in a row on board 8 and played elsewhere, then O closed the row.</summary>
        public const string Missed = "0 0 -1 0, 0 1 -3 -3, 0 2 0 0, 0 3 -3 -2, 0 4 1 0, 0 5 -3 -1, 0 6 2 0, 0 7 -2 0, 0 8 0 3, 0 9 3 0";

        /// <summary>X has three in a row with both ends free, and X moves next.</summary>
        public const string OpenThree = "0 0 0 0, 0 1 -3 -3, 0 2 1 0, 0 3 3 -3, 0 4 -1 0, 0 5 -3 3";

        /// <summary>X at (0, 0) next would make two open threes at once.</summary>
        public const string Fork = "0 0 -1 0, 0 1 -3 -3, 0 2 1 0, 0 3 3 3, 0 4 0 -1, 0 5 -3 3, 0 6 0 1, 0 7 3 -3";

        /// <summary>X has four in a row with one free end, and O moves next.</summary>
        public const string FourToBlock = "0 0 -1 0, 0 1 -2 0, 0 2 0 0, 0 3 3 -2, 0 4 1 0, 0 5 -3 2, 0 6 2 0";

        public static Board Empty(int radius) => Board.Start(radius, 0, new Cell[0], new Cell[0]);

        /// <summary>Plays comma-separated moves. Each hand is "jumps,expandCards,rotateCards".</summary>
        public static GameState PlayWith(string x, string o, string moves) =>
            Play(GameState.Start(new GameSetup(Hand(x), Hand(o))), moves.Split(','));

        static PlayerSetup Hand(string text)
        {
            var parts = text.Split(',').Select(int.Parse).ToArray();
            return new PlayerSetup(parts[0], parts[1], parts[2]);
        }

        public static GameState Play(params string[] moves) => Play(GameState.Start(TestGame.OneTimeline), moves);

        public static GameState Play(GameState from, params string[] moves)
        {
            var state = from;
            foreach (var move in moves)
            {
                var result = state.TryApply(Move.Parse(move));
                Assert.That(result.Error, Is.EqualTo(MoveError.None), $"move \"{move}\"");
                state = result.State;
            }
            return state;
        }

        public static MoveError Try(GameState state, string move) => state.TryApply(Move.Parse(move)).Error;

        public static IEnumerable<int> Ids(GameState state) => state.Timelines.Select(t => t.Id);

        public static Timeline Timeline(GameState state, int id) => state.Timelines.Single(t => t.Id == id);

        /// <summary>Everything a player can see, as text, for comparing two games.</summary>
        public static string Dump(GameState state)
        {
            var text = new StringBuilder();
            text.AppendLine($"{state.Result} present {state.PresentNumber} to move {state.ToMove} " +
                            $"on [{string.Join(" ", state.PlayableTimelines)}]");
            foreach (var side in new[] { Side.X, Side.O })
                text.AppendLine($"{side} {state.JumpsLeft(side)} {state.ExpandCards(side)} {state.RotateCards(side)}");
            foreach (var timeline in state.Timelines)
                foreach (var board in timeline.Boards)
                    text.AppendLine($"{timeline.Id}:{board.Number} r{board.Radius} " +
                                    string.Join(" ", board.Stones.Select(s => $"{s.Key}{s.Value}")));
            text.AppendLine(string.Join(", ", state.History));
            return text.ToString();
        }
    }
}
