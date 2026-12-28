using System;
using System.Collections.Generic;
using System.Linq;
using Caro5D.Play;
using Caro5D.Rules;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    /// <summary>Interference: after a jump the remembered moves happen again on the new timeline.</summary>
    public class EchoTests
    {
        static GameSetup Setup(int cards = 0, bool echoes = true) =>
            new GameSetup(new PlayerSetup(PlayerSetup.NoLimit, cards, cards), new PlayerSetup(PlayerSetup.NoLimit, cards, cards), 2, echoes: echoes);

        static GameState After(GameSetup setup, params string[] moves) => moves.Aggregate(GameState.Start(setup), (state, move) =>
        {
            var result = state.TryApply(Move.Parse(move));
            Assert.That(result.Error, Is.EqualTo(MoveError.None), move);
            return result.State;
        });

        /// <summary>Both timelines played board by board: the cells of timeline 0 and those of timeline 1.</summary>
        static string[] Both(string zero, string one)
        {
            var (a, b) = (zero.Split(", "), one.Split(", "));
            return a.SelectMany((cell, n) => new[] { $"0 {n} {cell}", $"1 {n} {b[n]}" }).ToArray();
        }

        static readonly string[] Short = Both("0 0, 0 1, 1 0, 1 1", "-3 -3, -3 3, 3 -3, 3 3");

        static Timeline Made(GameState state) => state.Timelines[state.Timelines.Count - 1];

        static string Stones(Board board) => string.Join(" ", board.Stones.Select(s => $"{s.Value}@{s.Key.X},{s.Key.Y}"));

        [Test]
        public void LaterMovesHappenAgainUpToTheLastOneOfTheOpponent()
        {
            var state = After(Setup(), Short.Append("0 0 2 2").ToArray());
            Assert.That(Made(state).Boards.Select(b => b.Number), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(Stones(Made(state).Latest), Is.EqualTo("X/2@1,0 O/2@0,1 X/2@2,2"));
            Assert.That((state.ToMove, state.PresentNumber), Is.EqualTo(((Side?)Side.O, (int?)3)));
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void WithoutTheRuleNothingHappensAgain() =>
            Assert.That(Made(After(Setup(echoes: false), Short.Append("0 0 2 2").ToArray())).Boards.Count, Is.EqualTo(1));

        [Test]
        public void AStoneWhoseCellIsTakenVanishes()
        {
            var made = Made(After(Setup(), Short.Append("0 0 0 1").ToArray()));
            Assert.That(Stones(made.Latest), Is.EqualTo("X/2@1,0 X/2@0,1"));
            Assert.That(made.Boards.Select(b => b.Added), Is.EqualTo(new Cell?[] { new Cell(0, 1), null, new Cell(1, 0) }));
        }

        [Test]
        public void NoEchoFinishesARowOnItsBoard()
        {
            // X would have -1 to 3 in a row once the stone of O at -1 is gone.
            var state = After(Setup(), Both("0 0, 3 3, -3 -3, -1 0, 1 0, 3 2, 2 0, -3 3, 3 0, -3 2",
                "0 0, 1 1, 2 0, 3 1, 0 2, 1 -1, 2 2, 3 -1, -2 -3, -3 0").Append("0 2 -1 0").ToArray());
            Assert.That(state.Result, Is.EqualTo(GameResult.InProgress));
            Assert.That(Made(state).Latest.Number, Is.EqualTo(9));
            Assert.That((Made(state).Latest[new Cell(2, 0)]?.Side, Made(state).Latest[new Cell(3, 0)]), Is.EqualTo(((Side?)Side.X, (Stone?)null)));
        }

        [Test]
        public void NoEchoFinishesARowOfTheOpponentOverTwoTimelines()
        {
            // Only the first stone of X keeps the row of O apart, and it is the one that X changes.
            var state = After(Setup(), Both("0 2, -1 2, 3 0, -2 2, 3 1, 0 -3",
                "-3 -3, 0 2, 3 -3, 1 2, 0 -1, 2 2").Append("0 0 3 -3").ToArray());
            Assert.That(state.Result, Is.EqualTo(GameResult.InProgress));
            Assert.That((Made(state).Latest[new Cell(-1, 2)]?.Side, Made(state).Latest[new Cell(-2, 2)]), Is.EqualTo(((Side?)Side.O, (Stone?)null)));
            Assert.That(LineFinder.Find(state.Timelines, Side.O), Is.Null);
        }

        [Test]
        public void AnEchoThatJoinsTheTimelineBesideItWins()
        {
            // O keeps the row of X apart with a stone on timeline 0. X goes back to before it and takes its cell.
            var state = After(Setup(), Both("3 3, 0 2, -1 2, 3 0, -2 2, 0 -3", "0 2, -3 -3, 1 2, 3 -3, 2 2, 0 -1").Append("0 0 0 2").ToArray());
            Assert.That((state.Result, state.WinningLine?.IsCross), Is.EqualTo((GameResult.XWins, (bool?)true)));
            Assert.That(Made(state).Latest.Number, Is.EqualTo(5));
            Assert.That(state.WinningLine!.Cells.Select(c => c.Timeline).Distinct(), Is.EquivalentTo(new[] { 1, 2 }));
            Assert.That(GameRecord.Read(GameRecord.Write(state)).Result, Is.EqualTo(GameResult.XWins));
        }

        [Test]
        public void ARotationEndsTheEcho()
        {
            var moves = Both("0 0, 0 1, 1 0, 1 1", "-3 -3, -3 3, 3 -3, 0 0");
            // The last stone of a turn may turn its board: that of X on timeline 1.
            moves[5] += " rot90";
            var state = After(Setup(1), moves.Append("1 0 2 2").ToArray());
            Assert.That(Made(state).Latest.Number, Is.EqualTo(1));
        }

        [Test]
        public void OnlyTheOpponentReachesTheBoardsThatHappenedAgain()
        {
            var state = After(Setup(), Short.Concat(new[] { "0 0 2 2", "2 3 -1 -1", "0 4 -2 -2", "1 4 -1 0", "2 4 -2 1" }).ToArray());
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
            Assert.That((state.IsOpen(Side.O, 2, 3), state.IsOpen(Side.X, 2, 2), state.IsOpen(Side.X, 2, 4)), Is.EqualTo((true, false, true)));
        }

        [Test]
        public void TheRuleNeedsTwoTimelines() =>
            Assert.Throws<ArgumentOutOfRangeException>(() => new GameSetup(GameSetup.First.X, GameSetup.First.O, 1, echoes: true));

        [Test]
        public void ARecordKeepsTheRule()
        {
            var state = After(Setup(), Short.Append("0 0 2 2").ToArray());
            var text = GameRecord.Write(state);
            Assert.That(text, Does.Contain("\ntimelines 2\nechoes 1\n"));
            Assert.That(GameRecord.Write(GameRecord.Read(text)), Is.EqualTo(text));
            Assert.That(GameRecord.Read(text).Timelines[2].Latest.Number, Is.EqualTo(3));
            Assert.Throws<FormatException>(() => GameRecord.Read(text.Replace("timelines 2\n", "")));
            Assert.Throws<FormatException>(() => GameRecord.Read(text.Replace("echoes 1", "echoes 2")));
        }

        [Test]
        public void StonesAtTheStartKeepTheRule() => Assert.That(Opening.On(Setup(), 1).Echoes, Is.True);

        [Test]
        public void EveryBoardThatHappenedAgainHasAPlaceOnTheTable()
        {
            var state = After(Setup(), Short.Append("0 0 2 2").ToArray());
            var table = new Table(state);
            foreach (var board in Made(state).Boards) Assert.That(table.AxesOf(2, board.Number), Is.EqualTo(Axes.Straight));
            Assert.That(table.Bounds.Max.X, Is.GreaterThan(table.Centre(2, 3).X));
        }

        [Test]
        public void ThePreviewSaysWhatHappensAgain()
        {
            var session = new Session(After(Setup(), Short));
            session.Click(new Spot(0, 0, new Cell(0, 1)));
            Assert.That(Texts.Preview(session.State, session.Pending!), Has.Some.EqualTo("Happens again: 1 stone, 1 vanishes"));
            session.Click(new Spot(2, 3, new Cell(3, 3)));
            Assert.That(session.Message, Is.EqualTo(Texts.OnlyPreviewed));
        }

        [Test]
        public void RandomGamesKeepTheRules() => Assert.That(Enumerable.Range(1, 200).Sum(Echoes), Is.GreaterThan(500));

        /// <summary>Plays a game of random moves, checks every jump, and counts the boards that happened again.</summary>
        static int Echoes(int seed)
        {
            var random = new Random(seed);
            var state = GameState.Start(Setup(1));
            var echoes = 0;
            for (var i = 0; i < 200 && state.ToMove is Side side; i++)
            {
                var old = state.Timelines.SelectMany(t => t.Boards.Where(b => state.IsOpen(side, t.Id, b.Number)).Select(b => (t.Id, b))).ToList();
                var due = state.Timelines.Where(t => state.PlayableTimelines.Contains(t.Id)).Select(t => (t.Id, t.Latest)).ToList();
                var from = old.Count > 0 && random.Next(12) == 0 ? old : due;
                var (timeline, board) = from[random.Next(from.Count)];
                var card = random.Next(12) == 0 ? (Card)random.Next(9) : Card.None;
                var result = state.TryApply(new Move(timeline, board.Number, new Cell(random.Next(-3, 4), random.Next(-3, 4)), card));
                if (result.Error != MoveError.None) continue;
                var next = result.State;
                if (from == old && next.Result == GameResult.InProgress)
                {
                    var made = side == Side.X ? next.Timelines[next.Timelines.Count - 1] : next.Timelines[0];
                    echoes += made.Boards.Count - 1;
                    Assert.That(made.Latest.IsFull, Is.False);
                    if (made.Boards.Count > 1) Assert.That((next.ToMove, made.Latest.Number), Is.EqualTo(((Side?)side.Opponent(), next.PresentNumber!.Value)));
                }
                if (next.WinningLine == null)
                    foreach (var any in new[] { Side.X, Side.O }) Assert.That(LineFinder.Find(next.Timelines, any), Is.Null, $"{next.History.Count}: {any}");
                state = next;
            }
            Assert.That(GameRecord.Write(GameRecord.Read(GameRecord.Write(state))), Is.EqualTo(GameRecord.Write(state)));
            return echoes;
        }
    }
}
