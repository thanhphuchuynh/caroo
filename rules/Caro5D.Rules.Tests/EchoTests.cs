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

        /// <summary>X can go back to board 0 of timeline 0 and win with what happens again. It is O's turn, one round earlier.</summary>
        static GameState Threatened() =>
            After(Setup(), Both("3 3, 0 2, -1 2, 3 0, -2 2, 0 -3", "0 2, -3 -3, 1 2, 3 -3, 2 2, 0 -1").Take(10).ToArray());

        /// <summary>All stones that were tried on every open old board: what a search without any shortcut finds.</summary>
        static bool CanWinByAnEcho(GameState state) => state.LegalMoves().Any(m => state.IsOld(m.Timeline, m.Board) && m.Card == Card.None
            && state.TryApply(m).State is GameState next && next.WinningLine is Line line && line.IsCross);

        static bool CanWinByAStoneAndAnEcho(GameState state)
        {
            var beside = state.NextToJump(state.ToMove!.Value);
            return state.LegalMoves().Where(m => m.Timeline == beside.Id && m.Board == beside.Latest.Number && m.Card == Card.None)
                .Select(m => state.TryApply(m).State).Any(next => next.ToMove == state.ToMove && CanWinByAnEcho(next));
        }

        [Test]
        public void AWinByAnEchoIsSeenATurnAhead()
        {
            var state = Threatened();
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
            Assert.That(state.EchoWins(Side.X).Select(w => w.Jump.ToString()), Does.Contain("0 0 0 2"));
            Assert.That(state.EchoWins(Side.O), Is.Empty);
        }

        [Test]
        public void TheWarningNamesTheBoardAndMarksTheRow()
        {
            var state = Threatened();
            var near = NearWins.Of(state, Side.X).Single(n => n.IsEcho);
            Assert.That(near.Missing.Single(), Is.EqualTo(new Spot(0, 0, new Cell(0, 2))));
            Assert.That(near.Cells.Where(c => c.Timeline == 1).Select(c => c.Board).Distinct(), Is.EqualTo(new[] { 5 }));
            var said = Enumerable.Range(0, NearWins.Closest(state, Side.X).Count).Select(i => Texts.Danger(state, i)).ToList();
            Assert.That(Overlay.Of(state).SelectMany(o => o.Rows), Has.None.Matches<NearWin>(n => n.IsEcho));
            Assert.That(said, Has.Some.Contains("X can win next turn, back on board 0 of timeline 0: older moves happen again"));
        }

        [Test]
        public void AStoneOnTheRowBesideItStopsAnEcho()
        {
            var state = Threatened().TryApply(Move.Parse("0 5 0 -3")).State;
            Assert.That(state.EchoWins(Side.X), Is.Not.Empty);
            // Off the row, and on it. Three stones of X lie there already, so only the cells next to them are left.
            Assert.That(state.TryApply(Move.Parse("1 5 0 -1")).State.EchoWins(Side.X), Is.Not.Empty);
            Assert.That(state.TryApply(Move.Parse("1 5 -1 2")).State.EchoWins(Side.X).Select(w => w.Line.Cells.Min(c => c.Cell.X)), Has.None.EqualTo(-2));
        }

        // From games of a computer that did not know the rule. It is about to lose to a jump, and nothing else shows it.
        [Test]
        public void TheComputerDoesNotLeaveAnEchoOpen([Values(Level.Normal, Level.Hard)] Level level, [Values(
            "0|0 0 1 0, 1 0 2 0, 0 1 -1 -1, 1 1 2 2, 1 2 1 1, 0 2 -1 1, 0 3 1 1, 0 3 -2 -2",
            "9|0 0 -1 1, 1 0 -1 1, 0 1 -1 -1, 1 1 0 0, 1 2 -1 -1, 0 2 0 0, 1 3 -1 0, 0 3 1 2, 1 4 -2 -1",
            "2|0 0 0 0, 1 0 2 0, 0 1 1 -1, 1 1 2 1, 0 2 1 1, 1 2 -1 -2, 1 3 1 2, 0 3 -2 -1, 0 4 0 1, 1 4 0 -1, 0 5 0 -1, 0 1 -3 -1, -1 4 -1 -1, -1 5 -2 -2",
            "24|1 0 -2 -1, 0 0 -2 -3, 1 1 -2 1, 0 1 0 -1, 0 2 2 -1, 1 2 2 0, 0 3 0 0, 0 1 0 -2, -1 2 0 -1, 1 3 2 -2, -1 3 1 0, 1 4 0 0, 0 4 2 0, -1 4 2 -2, 0 5 0 -2, -1 5 2 0, 0 5 0 2")] string game)
        {
            for (var seed = 1; seed <= 2; seed++)
            {
                var (state, bot) = (After(Opening.On(Setup(), int.Parse(game.Split('|')[0])), game.Split('|')[1].Split(", ")), new Bot(seed, level));
                var side = state.ToMove;
                while (state.ToMove == side) state = state.TryApply(bot.Choose(state)).State;
                Assert.That(state.WinningLine != null || !CanWinByAnEcho(state) && !CanWinByAStoneAndAnEcho(state), $"seed {seed}: {state.History[^2]}, {state.History[^1]}");
            }
        }

        [Test]
        public void TheComputerWinsByAnEcho()
        {
            var state = Threatened();
            foreach (var move in new[] { "0 5 0 -3", "1 5 0 -1" }) state = state.TryApply(Move.Parse(move)).State;
            Assert.That(state.TryApply(new Bot(1).Choose(state)).State.Result, Is.EqualTo(GameResult.XWins));
        }

        [Test]
        public void TheShortcutsMissNoWinByAnEcho()
        {
            var (found, prepared) = (0, 0);
            for (var seed = 1; seed <= 150; seed++)
            {
                var random = new Random(seed);
                var state = GameState.Start(Setup(seed % 3 == 0 ? 1 : 0));
                for (var i = 0; i < 90 && state.ToMove is Side side; i++)
                {
                    // Close together, so that rows come to be.
                    var due = state.Timelines.First(t => t.Id == state.PlayableTimelines[0]);
                    var jumps = state.Timelines.SelectMany(t => t.Boards.Where(b => state.IsOpen(side, t.Id, b.Number)).Select(b => (t.Id, b.Number))).ToList();
                    var (timeline, board) = jumps.Count > 0 && random.Next(15) == 0 ? jumps[random.Next(jumps.Count)] : (due.Id, due.Latest.Number);
                    var result = state.TryApply(new Move(timeline, board, new Cell(random.Next(-2, 3), random.Next(-2, 3)), random.Next(20) == 0 ? Card.Rotate90 : Card.None));
                    if (result.Error != MoveError.None) continue;
                    state = result.State;
                    if (state.ToMove == null || i % 3 != 0) continue;
                    var wins = state.EchoWins(state.ToMove.Value).ToList();
                    foreach (var win in wins)
                    {
                        var ready = win.First == null ? state : state.TryApply(win.First).State;
                        Assert.That(ready.TryApply(win.Jump).State.WinningLine?.IsCross, Is.True, $"seed {seed}: {win.First}, {win.Jump}");
                    }
                    if (i % 15 == 0 && state.PlayableTimelines.Contains(state.NextToJump(state.ToMove.Value).Id) && !CanWinByAnEcho(state))
                    {
                        var can = CanWinByAStoneAndAnEcho(state);
                        Assert.That(wins.Count > 0, Is.EqualTo(can), $"seed {seed}, stone {i}, with a stone before");
                        if (can) prepared++;
                    }
                    wins.RemoveAll(w => w.First != null);
                    Assert.That(wins.Count > 0, Is.EqualTo(CanWinByAnEcho(state)), $"seed {seed}, stone {i}");
                    if (wins.Count > 0) found++;
                }
            }
            Assert.That((found > 5, prepared > 5), Is.EqualTo((true, true)), $"{found}, {prepared}");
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
