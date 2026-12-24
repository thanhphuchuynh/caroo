using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    static class TestGame
    {
        /// <summary>Ten ordinary moves on the first timeline. Nobody is close to winning and X moves next.</summary>
        public static readonly string[] Ten =
        {
            "0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1", "0 4 -1 1",
            "0 5 -1 0", "0 6 2 2", "0 7 2 -2", "0 8 -3 3", "0 9 -3 -3",
        };

        public static GameState Play(params string[] moves) => Play(GameState.Start(GameSetup.Default), moves);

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
                text.AppendLine($"{side} {state.Energy(side)} {state.ExpandCards(side)} {state.RotateCards(side)}");
            foreach (var timeline in state.Timelines)
                foreach (var board in timeline.Boards)
                    text.AppendLine($"{timeline.Id}:{board.Number} r{board.Radius} " +
                                    string.Join(" ", board.Stones.Select(s => $"{s.Key}{s.Value}")));
            text.AppendLine(string.Join(", ", state.History));
            return text.ToString();
        }
    }
}
