using System;
using System.Linq;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class RandomPlayTests
    {
        static readonly GameSetup NoCards = new GameSetup(new PlayerSetup(6, 0, 0), new PlayerSetup(6, 0, 0));

        [Test]
        public void LegalMoves_AtStart()
        {
            var moves = GameState.Start(TestGame.OneTimeline).LegalMoves().ToList();
            Assert.That(moves, Has.Count.EqualTo(49 * 9), "49 cells, each with no card, expand, or one of 7 rotations");
            Assert.That(moves.Select(m => m.ToString()).Distinct().Count(), Is.EqualTo(moves.Count));
        }

        [Test]
        public void LegalMoves_AllApply_AndIncludeJumps()
        {
            var state = TestGame.Play(GameState.Start(NoCards), TestGame.Ten);
            var moves = state.LegalMoves().ToList();

            // 39 empty cells now. A jump to board k has 49 - k empty cells, minus the one already played there.
            Assert.That(moves.Count(m => m.Board == 10), Is.EqualTo(39));
            Assert.That(moves.Count(m => m.Board < 10), Is.EqualTo(48 + 46 + 44 + 42 + 40));
            Assert.That(moves.Take(39).Select(m => m.Board), Is.All.EqualTo(10), "ordinary moves come first");
            Assert.That(moves.Select(m => state.TryApply(m).Error), Is.All.EqualTo(MoveError.None));
        }

        [Test]
        public void LegalMoves_EmptyWhenOver()
        {
            var state = TestGame.Play("0 0 -2 0", "0 1 -3 3", "0 2 -1 0", "0 3 -1 3", "0 4 0 0", "0 5 1 3",
                "0 6 1 0", "0 7 3 3", "0 8 2 0");
            Assert.That(state.LegalMoves(), Is.Empty);
        }

        [Test, Parallelizable(ParallelScope.All)]
        public void RandomGames_KeepTheRulesSound([Range(0, 7)] int seed, [Values(1, 2)] int timelines) =>
            PlayRandomGames(seed, new GameSetup(TestGame.OneTimeline.X, TestGame.OneTimeline.O, timelines));

        /// <summary>The most that a run can make of a game: three cards of each kind, three boards of 9 by 9.</summary>
        [Test, Parallelizable(ParallelScope.All)]
        public void RandomGames_WithWhatARunBrings_KeepTheRulesSound([Range(0, 3)] int seed) =>
            PlayRandomGames(seed, new GameSetup(new PlayerSetup(6, 3, 3), new PlayerSetup(6, 3, 3), 3, radius: 4));

        static void PlayRandomGames(int seed, GameSetup setup)
        {
            var random = new Random(seed);
            // All that there ever were, and those that belong to the game at one time.
            var (ever, most) = (setup.Timelines + setup.X.Jumps + setup.O.Jumps, setup.Timelines + 2);
            int jumps = 0, expansions = 0, rotations = 0, crossWins = 0, singleWins = 0;

            for (var game = 0; game < 40; game++)
            {
                var state = GameState.Start(setup);
                while (state.Result == GameResult.InProgress)
                {
                    var step = state.History.Count;
                    Check(state, step < ever * 121, "the game goes on for too long");
                    Check(state, state.LegalMoves().Any(), "no legal move in an unfinished game");

                    var before = step % 10 == 0 ? TestGame.Dump(state) : null;
                    var move = Pick(state, random);
                    var isJump = move.Board < TestGame.Timeline(state, move.Timeline).Latest.Number;
                    Check(state, state.IsOld(move.Timeline, move.Board) == isJump, "IsOld says something else");
                    var mover = state.ToMove!.Value;
                    var next = state.TryApply(move).State;
                    if (before != null) Check(state, TestGame.Dump(state) == before, "an old state changed");
                    Check(next, state.JumpsLeft(mover) - next.JumpsLeft(mover) == (isJump ? 1 : 0), "going back is counted once, and nothing else is");

                    var ids = TestGame.Ids(next).ToList();
                    Check(next, ids.Count <= most, "too many timelines");
                    Check(next, ids.SequenceEqual(ids.OrderBy(id => id)) && Enumerable.Range(0, setup.Timelines).All(ids.Contains), "a timeline of the start is missing");
                    Check(next, ids.Count(id => id < 0) <= 1 && ids.Count(id => id >= setup.Timelines) <= 1, "a side has two timelines of its own");
                    var gone = TestGame.Ids(state).Except(ids).ToList();
                    Check(next, gone.SequenceEqual(isJump && state.LeavesWithJump(mover) is Timeline left ? new[] { left.Id } : new int[0]), "a timeline disappeared");
                    Check(next, next.Timelines.All(t => t.Latest.Radius >= setup.Radius && t.Latest.Radius <= 5), "wrong board size");
                    Check(next, !(isJump && next.WinningLine is { IsCross: true }), "a jump won across timelines at once");

                    if (isJump) jumps++;
                    if (move.Card == Card.Expand) expansions++;
                    if (move.Card.IsRotation()) rotations++;
                    state = next;
                }

                if (state.WinningLine is Line line)
                {
                    if (line.IsCross) crossWins++;
                    else singleWins++;
                }
                var replayed = GameRecord.Read(GameRecord.Write(state));
                Check(state, TestGame.Dump(replayed) == TestGame.Dump(state), "the replayed game is different");
            }

            // Guards against a run that never reaches the interesting rules.
            Assert.That(new[] { jumps, expansions, rotations, crossWins, singleWins }, Is.All.GreaterThan(0));
        }

        static void Check(GameState state, bool ok, string problem)
        {
            if (!ok) Assert.Fail($"{problem}\n{GameRecord.Write(state)}");
        }

        internal static Move Pick(GameState state, Random random)
        {
            for (var attempt = 0; attempt < 200; attempt++)
            {
                var jump = random.NextDouble() < 0.12;
                var id = jump
                    ? state.Timelines[random.Next(state.Timelines.Count)].Id
                    : state.PlayableTimelines[random.Next(state.PlayableTimelines.Count)];
                var timeline = TestGame.Timeline(state, id);
                var board = jump ? timeline.Boards[random.Next(timeline.Boards.Count)] : timeline.Latest;
                var cell = new Cell(random.Next(-board.Radius, board.Radius + 1), random.Next(-board.Radius, board.Radius + 1));
                var card = random.NextDouble() < 0.1 ? (Card)random.Next(1, 9) : Card.None;

                var move = new Move(id, board.Number, cell, card);
                if (state.TryApply(move).Error == MoveError.None) return move;
            }
            return state.LegalMoves().First();
        }
    }
}
