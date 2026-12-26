using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>After a lost game: the turn where it slipped, and a turn that would have held.</summary>
    [Parallelizable(ParallelScope.All)]
    public class ReviewTests
    {
        /// <summary>
        /// Easy plays X and loses: on one board against Normal, and the first game against Easy, where every turn has two
        /// boards to play. The games that O wins, with what the review says about them.
        /// </summary>
        static readonly GameSetup OneBoard = new GameSetup(new PlayerSetup(1, 1, 1), new PlayerSetup(1, 1, 1));

        static readonly System.Lazy<List<(GameState End, Slip Slip)>> Lost = new System.Lazy<List<(GameState, Slip)>>(() =>
        {
            var games = new (GameState End, Slip? Slip)[24];
            Parallel.For(0, games.Length, game =>
            {
                var (seed, setup, computer) = game < 12 ? (game, OneBoard, Level.Normal) : (game - 12, TestGame.TwoTimelinesNoCards, Level.Easy);
                var (x, o) = (new Bot(seed, Level.Easy), new Bot(seed + 50, computer));
                var state = GameState.Start(setup);
                while (state.Result == GameResult.InProgress) state = state.TryApply((state.ToMove == Side.X ? x : o).Choose(state)).State;
                games[game] = (state, state.Result == GameResult.OWins ? Review.Find(state) : null);
            });
            return games.Where(g => g.End.Result == GameResult.OWins).Select(g => (g.End, g.Slip!)).ToList();
        });

        /// <summary>The start of every turn of X.</summary>
        static List<GameState> TurnsOfX(GameState end)
        {
            var turns = new List<GameState>();
            var state = GameState.Start(end.Setup);
            Side? mover = null;
            foreach (var move in end.History)
            {
                if (state.ToMove == Side.X && mover != Side.X) turns.Add(state);
                mover = state.ToMove;
                state = state.TryApply(move).State;
            }
            return turns;
        }

        /// <summary>The stones X played in the turn that begins here.</summary>
        static List<string> PlayedFrom(GameState end, GameState turn)
        {
            var played = new List<string>();
            for (var state = turn; state.ToMove == Side.X; state = state.TryApply(end.History[state.History.Count]).State)
                played.Add(end.History[state.History.Count].ToString());
            return played;
        }

        /// <summary>The states after every whole turn of ordinary stones of X.</summary>
        static IEnumerable<GameState> WholeTurns(GameState state)
        {
            if (state.ToMove != Side.X)
            {
                yield return state;
                yield break;
            }
            var id = state.PlayableTimelines[0];
            var board = TestGame.Timeline(state, id).Latest;
            for (var y = -board.Radius; y <= board.Radius; y++)
                for (var x = -board.Radius; x <= board.Radius; x++)
                {
                    var next = state.TryApply(new Move(id, board.Number, new Cell(x, y)));
                    if (next.Error != MoveError.None) continue;
                    foreach (var after in WholeTurns(next.State)) yield return after;
                }
        }

        [Test]
        public void ThereAreGamesToLookAt() => Assert.That(Lost.Value.Count, Is.GreaterThanOrEqualTo(12));

        /// <summary>
        /// What a slip is: from the next turn of X on the game was lost, and at the slip it was not. Lost means that every
        /// whole turn of ordinary stones lets O win by force within two turns, but for the turn that was played, which lost in
        /// the game. Where X has one or two boards to play, that is tried here turn by turn.
        /// </summary>
        [Test]
        public void TheSlip_IsTheLastTurnOfTheLoser_FromWhichTheGameWasNotLostYet()
        {
            var tried = 0;
            foreach (var (end, slip) in Lost.Value)
            {
                var turns = TurnsOfX(end);
                var slipped = turns.FindIndex(t => t.History.Count == slip.Before.History.Count);
                Assert.That(slipped, Is.GreaterThanOrEqualTo(0), "the slip is the start of a turn of X");
                Assert.That(end.History.Take(slip.Before.History.Count).Select(m => m.ToString()),
                    Is.EqualTo(slip.Before.History.Select(m => m.ToString())));
                Assert.That(slip.Board, Is.EqualTo(slip.Before.PresentNumber));

                // No game is looked at further back than six turns, and the oldest one is given whatever the search says.
                if (slipped == System.Math.Max(0, turns.Count - 6)) continue;
                if (slip.Better.Count > 0)
                    Assert.That(new StrikeSearch(600_000).Hold(slip.Before, Side.O, 2), Is.Not.EqualTo(Verdict.Win), GameRecord.Write(end));

                if (slipped + 1 == turns.Count || turns[slipped + 1].PlayableTimelines.Count > 2) continue;
                tried++;
                var next = turns[slipped + 1];
                var played = PlayedFrom(end, next);
                foreach (var after in WholeTurns(next))
                {
                    var stones = after.History.Skip(next.History.Count).Select(m => m.ToString()).ToList();
                    if (stones.Count == played.Count && !stones.Except(played).Any()) continue;
                    Assert.That(after.ToMove, Is.EqualTo(Side.O), "the game goes on");
                    Assert.That(new StrikeSearch(600_000).Attack(after, 2), Is.EqualTo(Verdict.Win),
                        string.Join(", ", stones) + "\n" + GameRecord.Write(next));
                }
            }
            TestContext.Out.WriteLine($"{tried} of {Lost.Value.Count} games tried turn by turn");
            Assert.That(tried, Is.GreaterThanOrEqualTo(6));
        }

        [Test]
        public void TheBetterTurn_IsAWholeTurn_AndLeavesNoStrike()
        {
            var found = 0;
            foreach (var (end, slip) in Lost.Value)
            {
                if (slip.Better.Count == 0) continue;
                found++;
                var state = slip.Before;
                foreach (var move in slip.Better) state = TestGame.Play(state, move.ToString());
                Assert.That(state.ToMove, Is.Not.EqualTo(Side.X), "the turn is over");
                if (state.ToMove == Side.O) Assert.That(new StrikeSearch(600_000).Attack(state, 2), Is.EqualTo(Verdict.No), GameRecord.Write(end));
            }
            TestContext.Out.WriteLine($"{found} of {Lost.Value.Count} games with a better turn");
            Assert.That(found, Is.GreaterThanOrEqualTo(6));
        }

        [Test]
        public void TheBetterTurn_IsNotWhatWasPlayed()
        {
            foreach (var (end, slip) in Lost.Value.Where(l => l.Slip.Better.Count > 0))
                Assert.That(slip.Better.Select(m => m.ToString()), Is.Not.EquivalentTo(PlayedFrom(end, slip.Before)), GameRecord.Write(end));
        }

        /// <summary>
        /// X has two boards to play, and O one line, which a stone at (1, -1) of the first board stops. After that stone O
        /// threatens nothing and still wins whatever comes on the second board, so that stone has to be taken back.
        /// </summary>
        static readonly string[] StoppingTheLineLeadsNowhere =
        {
            "0 0 0 -1", "1 0 0 0", "1 1 0 -1", "0 1 -1 0", "1 2 -1 1", "0 2 2 -2",
            "1 3 1 -1", "0 3 0 1", "1 4 -1 -1", "0 4 2 2", "1 5 1 1", "0 5 1 2",
        };

        [Test]
        public void TheBetterTurn_IsFound_WhenTheStoneThatStopsTheLineLeadsNowhere()
        {
            var before = TestGame.Play(GameState.Start(TestGame.TwoTimelinesNoCards), StoppingTheLineLeadsNowhere);
            var better = Review.Better(before, Side.O, 600_000);
            Assert.That(better.Count, Is.EqualTo(2), "a stone for each board");
            var after = TestGame.Play(before, better.Select(m => m.ToString()).ToArray());
            Assert.That(new StrikeSearch(600_000).Attack(after, 2), Is.EqualTo(Verdict.No));
            Assert.That(Review.Better(before, Side.O, 600_000).Select(m => m.ToString()), Is.EqualTo(better.Select(m => m.ToString())),
                "the same game, the same turn");
        }

        [Test]
        public void TheBetterTurn_CanBeAskedForInTheMiddleOfATurn()
        {
            var before = TestGame.Play(GameState.Start(TestGame.TwoTimelinesNoCards), StoppingTheLineLeadsNowhere);
            var first = Review.Better(before, Side.O, 600_000)[0].ToString();

            var rest = Review.Better(TestGame.Play(before, first), Side.O, 600_000);
            Assert.That(rest.Count, Is.EqualTo(1), "the stone that is left");
            var after = TestGame.Play(before, first, rest[0].ToString());
            Assert.That(new StrikeSearch(600_000).Attack(after, 2), Is.EqualTo(Verdict.No));
            Assert.That(Review.Better(after, Side.O, 600_000), Is.Empty, "the loser is not to move");
        }

        /// <summary>
        /// On board 24 X stopped a row with the only stone that holds for two turns, and lost all the same. That stone is
        /// known to lose, so it is not offered again: the review goes back to a turn where something else holds.
        /// </summary>
        [Test]
        public void WhatWasPlayed_IsNotOfferedAgain()
        {
            var end = TestGame.Play("0 0 0 1", "0 1 0 -1", "0 2 -1 1", "0 3 -2 1", "0 4 2 1", "0 5 -1 0", "0 6 1 1", "0 7 3 1", "0 8 1 -2", "0 9 1 0",
                "0 10 0 0", "0 11 -1 -1", "0 12 1 -1", "0 13 -2 2", "0 14 2 -2", "0 15 3 -3", "0 16 2 0", "0 17 2 -1", "0 18 0 -2", "0 19 -1 -2",
                "0 20 3 -1", "0 21 0 2", "0 22 -1 2", "0 23 -2 -3 expand", "0 24 -3 -4", "0 25 -1 -3", "0 26 -1 -4", "0 25 -4 3 flipv",
                "-1 26 1 4", "-1 27 -3 -2");
            Assert.That(end.Result, Is.EqualTo(GameResult.OWins));

            var slip = Review.Find(end)!;
            Assert.That(slip.Better.Select(m => m.ToString()), Is.Not.EquivalentTo(PlayedFrom(end, slip.Before)));
            Assert.That(slip.Board, Is.LessThan(24));
            Assert.That(slip.Better, Is.Not.Empty);
        }

        [Test]
        public void WithoutAWinner_ThereIsNoSlip() => Assert.That(Review.Find(GameState.Start(TestGame.TwoTimelines)), Is.Null);

        /// <summary>
        /// Not part of the suite: how many lost games get a hint, and how long the review takes. In each row the first level
        /// plays X with the seed and the computer plays O with the seed plus fifty, and only the games that O wins count.
        /// The reviews run one after the other, so the times mean something only when nothing else runs. The lines show
        /// with --logger:"console;verbosity=detailed".
        /// </summary>
        [Test, Explicit]
        public void HowManyLostGames_GetAHint_AndHowLongItTakes()
        {
            var rows = new (string Name, Level Loser, Level Computer, GameSetup Setup, int Games, bool OneBoardOnly)[]
            {
                ("Easy vs Easy, first game", Level.Easy, Level.Easy, TestGame.TwoTimelinesNoCards, 60, false),
                ("Easy vs Normal, first game", Level.Easy, Level.Normal, TestGame.TwoTimelinesNoCards, 60, false),
                ("Easy vs Normal, full", Level.Easy, Level.Normal, TestGame.TwoTimelinesOneJump, 100, false),
                ("Easy vs Hard, full", Level.Easy, Level.Hard, TestGame.TwoTimelinesOneJump, 30, false),
                ("Normal vs Hard, full", Level.Normal, Level.Hard, TestGame.TwoTimelinesOneJump, 100, false),
                ("Easy vs Normal, one timeline, one board at the slip", Level.Easy, Level.Normal, TestGame.OneTimeline, 60, true),
            };
            foreach (var row in rows)
            {
                var ends = new GameState[row.Games];
                Parallel.For(0, row.Games, seed =>
                {
                    var (x, o) = (new Bot(seed, row.Loser), new Bot(seed + 50, row.Computer));
                    var state = GameState.Start(row.Setup);
                    while (state.Result == GameResult.InProgress) state = state.TryApply((state.ToMove == Side.X ? x : o).Choose(state)).State;
                    ends[seed] = state;
                });

                var reviewed = new List<(Slip Slip, double Seconds)>();
                foreach (var end in ends.Where(e => e.Result == GameResult.OWins))
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var slip = Review.Find(end)!;
                    if (!row.OneBoardOnly || slip.Before.PlayableTimelines.Count == 1) reviewed.Add((slip, watch.Elapsed.TotalSeconds));
                }

                // The number of boards to play at the slip says most about the chance of a hint.
                var byBoards = reviewed.GroupBy(r => r.Slip.Before.PlayableTimelines.Count).OrderBy(g => g.Key)
                    .Select(g => $"{g.Key}: {g.Count(r => r.Slip.Better.Count > 0)} of {g.Count()}");
                var hints = reviewed.Count(r => r.Slip.Better.Count > 0);
                TestContext.Out.WriteLine(System.FormattableString.Invariant(
                    $"{row.Name} | lost {reviewed.Count} of {row.Games} | with a hint {hints} | mean {reviewed.Average(r => r.Seconds):F2} s, ")
                    + System.FormattableString.Invariant($"slowest {reviewed.Max(r => r.Seconds):F2} s | by boards to play at the slip: ")
                    + string.Join(", ", byBoards));
            }
        }
    }
}
