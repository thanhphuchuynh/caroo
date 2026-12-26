using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class WinTests
    {
        static readonly string[] Four =
            { "0 0 -2 0", "0 1 -3 3", "0 2 -1 0", "0 3 -1 3", "0 4 0 0", "0 5 1 3", "0 6 1 0", "0 7 3 3" };

        static readonly string[] Three = { "0 0 -2 0", "0 1 -3 -3", "0 2 -1 0", "0 3 3 -3", "0 4 0 0" };

        static readonly string[] Filler = { "-3 -3", "3 -3", "3 3", "-3 3", "-3 0", "3 0" };

        static GameState After(string[] start, params string[] more) => TestGame.Play(TestGame.Play(start), more);

        static string Cells(GameState state) =>
            string.Join(" ", state.WinningLine!.Cells.Select(c => $"{c.Timeline}:{c.Cell.X},{c.Cell.Y}"));

        // One board

        [Test]
        public void FiveInARow_Wins()
        {
            var state = After(Four, "0 8 2 0");

            Assert.That(state.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(state.ToMove, Is.Null);
            Assert.That(state.PlayableTimelines, Is.Empty);
            Assert.That(state.WinningLine!.Side, Is.EqualTo(Side.X));
            Assert.That(state.WinningLine.IsCross, Is.False);
            Assert.That(Cells(state), Is.EqualTo("0:-2,0 0:-1,0 0:0,0 0:1,0 0:2,0"));
            Assert.That(TestGame.Try(state, "0 9 0 -3"), Is.EqualTo(MoveError.GameOver));
        }

        [Test]
        public void FourInARow_DoesNotWin()
        {
            var state = TestGame.Play(Four);
            Assert.That(state.Result, Is.EqualTo(GameResult.InProgress));
            Assert.That(state.WinningLine, Is.Null);
        }

        [Test]
        public void SixInARow_WinsWithAllSixCells()
        {
            var state = TestGame.Play("0 0 -3 0", "0 1 -3 3", "0 2 -2 0", "0 3 -1 3", "0 4 -1 0", "0 5 1 3",
                "0 6 1 0", "0 7 3 3", "0 8 2 0", "0 9 -3 -3", "0 10 0 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(Cells(state), Is.EqualTo("0:-3,0 0:-2,0 0:-1,0 0:0,0 0:1,0 0:2,0"));
        }

        [Test]
        public void FiveBlockedAtBothEnds_StillWins()
        {
            var state = TestGame.Play("0 0 -2 0", "0 1 -3 0", "0 2 -1 0", "0 3 3 0", "0 4 0 0", "0 5 1 3",
                "0 6 1 0", "0 7 3 3", "0 8 2 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.XWins));
        }

        [Test]
        public void JumpBackToMissedWin_WinsWithInheritedStones()
        {
            var state = After(Four, "0 8 0 -3", "0 9 2 0", "0 8 2 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(state.WinningLine!.IsCross, Is.False);
            Assert.That(Cells(state), Is.EqualTo("1:-2,0 1:-1,0 1:0,0 1:1,0 1:2,0"));
            Assert.That(state.JumpsLeft(Side.X), Is.EqualTo(5));
        }

        [Test]
        public void JumpBackAfterBlockedFour_DoesNotWin()
        {
            var state = TestGame.Play("0 0 -3 0", "0 1 -3 3", "0 2 -2 0", "0 3 -1 3", "0 4 -1 0", "0 5 1 3",
                "0 6 0 0", "0 7 1 0", "0 6 1 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.InProgress));
        }

        // Across two timelines. Cell i of the line is ((i-2)*dx, (i-2)*dy).

        static GameState CrossGame(int dx, int dy, int[] baseIndexes, int[] newIndexes)
        {
            string At(int i) => $"{(i - 2) * dx} {(i - 2) * dy}";
            var moves = new List<string>();
            for (var k = 0; k < baseIndexes.Length; k++)
            {
                moves.Add($"0 {2 * k} {At(baseIndexes[k])}");
                moves.Add($"0 {2 * k + 1} {Filler[k]}");
            }
            moves.Add($"0 0 {At(newIndexes[0])}");
            for (var k = 1; k < newIndexes.Length; k++)
            {
                moves.Add($"1 {2 * k - 1} {Filler[k - 1]}");
                moves.Add($"1 {2 * k} {At(newIndexes[k])}");
            }
            return TestGame.Play(moves.ToArray());
        }

        [Test]
        public void ThreePlusTwo_Wins(
            [Values("1 0", "0 1", "1 1", "1 -1")] string direction,
            [Values("0 1 2|3 4", "2 3 4|0 1", "0 1|2 3 4", "3 4|0 1 2")] string split)
        {
            var (dx, dy, onBase, onNew) = Parse(direction, split);
            var state = CrossGame(dx, dy, onBase, onNew);

            Assert.That(state.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(state.WinningLine!.IsCross, Is.True);
            var expected = Enumerable.Range(0, 5)
                .Select(i => $"{(onNew.Contains(i) ? 1 : 0)}:{(i - 2) * dx},{(i - 2) * dy}");
            Assert.That(Cells(state), Is.EqualTo(string.Join(" ", expected)));
        }

        [Test]
        public void OtherSplits_DoNotWin(
            [Values("1 0", "0 1", "1 1", "1 -1")] string direction,
            [Values("0 1 2 3|4", "1 2 3 4|0", "0 2 4|1 3", "0 1 3|2 4")] string split)
        {
            var (dx, dy, onBase, onNew) = Parse(direction, split);
            Assert.That(CrossGame(dx, dy, onBase, onNew).Result, Is.EqualTo(GameResult.InProgress));
        }

        static (int dx, int dy, int[] onBase, int[] onNew) Parse(string direction, string split)
        {
            static int[] Numbers(string text) => text.Split(' ').Select(int.Parse).ToArray();
            var d = Numbers(direction);
            var parts = split.Split('|');
            return (d[0], d[1], Numbers(parts[0]), Numbers(parts[1]));
        }

        [Test]
        public void O_WinsAcrossTheTimelineBelow()
        {
            var state = TestGame.Play("0 0 -3 -3", "0 1 -2 0", "0 2 3 -3", "0 3 -1 0", "0 4 3 3", "0 5 0 0", "0 6 -3 3",
                "0 1 1 0", "-1 2 3 -3", "-1 3 2 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.OWins));
            Assert.That(Cells(state), Is.EqualTo("0:-2,0 0:-1,0 0:0,0 -1:1,0 -1:2,0"));
        }

        [Test]
        public void InheritedStone_DoesNotCount()
        {
            var state = TestGame.Play("0 0 1 0", "0 1 -3 -3", "0 2 -2 0", "0 3 3 -3", "0 4 -1 0", "0 5 3 3",
                "0 6 0 0", "0 7 -3 3", "0 2 2 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.InProgress));
        }

        [Test]
        public void TimelinesTwoApart_DoNotConnect()
        {
            GameState Row(int two) => TestGame.Play(GameState.Start(new GameSetup(TestGame.OneTimeline.X, TestGame.OneTimeline.O, 3)),
                "0 0 -2 0", "1 0 3 3", "2 0 3 3", "0 1 -3 -3", "1 1 -3 -3", "2 1 -3 -3", "0 2 -1 0", $"{two} 2 1 0", $"{3 - two} 2 -3 3",
                "0 3 3 -3", "1 3 3 -3", "2 3 3 -3", "0 4 0 0", $"{two} 4 2 0");
            Assert.That((Row(two: 1).Result, Row(two: 2).Result), Is.EqualTo((GameResult.XWins, GameResult.InProgress)));
        }

        [Test]
        public void EnemyOnFirstBoard_Blocks() =>
            Assert.That(After(Three, "0 5 2 0", "0 0 1 0", "1 1 -3 -3", "1 2 2 0").Result,
                Is.EqualTo(GameResult.InProgress));

        [Test]
        public void EnemyOnSecondBoard_Blocks() =>
            Assert.That(After(Three, "0 5 3 3", "0 0 1 0", "1 1 0 0", "1 2 2 0").Result,
                Is.EqualTo(GameResult.InProgress));

        [TestCase("0 0", GameResult.InProgress)]
        [TestCase("3 3", GameResult.XWins)]
        public void InheritedEnemy_Blocks(string oCell, GameResult expected) =>
            Assert.That(After(Three, $"0 1 {oCell}", "-1 2 0 3", "-1 3 0 -3", "-1 2 1 0", "1 3 -3 3", "1 4 2 0").Result,
                Is.EqualTo(expected));

        [Test]
        public void TwoBoardsInARow_IsNotAForcedWin()
        {
            var state = TestGame.Play("0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1", "0 2 -2 0", "1 3 -1 0",
                "1 4 -3 0", "0 4 -1 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.InProgress));
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
        }

        // Draw

        /// <summary>49 moves that fill the first board without five in a row.</summary>
        internal static string[] FullBoardMoves()
        {
            var cells = Enumerable.Range(0, 49).Select(i => (x: i % 7 - 3, y: i / 7 - 3)).ToList();
            static bool IsX((int x, int y) c) => (c.x + 3 + 2 * (c.y + 3) + 3) % 4 < 2;
            var xs = cells.Where(IsX).ToList();
            var os = cells.Where(c => !IsX(c)).ToList();
            return Enumerable.Range(0, 49)
                .Select(i => i % 2 == 0 ? xs[i / 2] : os[i / 2])
                .Select((cell, i) => $"0 {i} {cell.x} {cell.y}")
                .ToArray();
        }

        [Test]
        public void FullBoard_IsDrawEvenWithJumpsLeft()
        {
            var state = TestGame.Play(FullBoardMoves());
            Assert.That(state.Result, Is.EqualTo(GameResult.Draw));
            Assert.That(state.WinningLine, Is.Null);
            Assert.That(state.ToMove, Is.Null);
            Assert.That(state.PresentNumber, Is.Null);
            Assert.That(state.PlayableTimelines, Is.Empty);
            Assert.That(state.JumpsLeft(Side.X), Is.EqualTo(6));
            Assert.That(state.JumpsLeft(Side.O), Is.EqualTo(6));
            Assert.That(TestGame.Try(state, "0 44 0 3"), Is.EqualTo(MoveError.GameOver));
        }
    }
}
