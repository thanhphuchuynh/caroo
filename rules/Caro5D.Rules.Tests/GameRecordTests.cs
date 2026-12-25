using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class GameRecordTests
    {
        const string TwoMoves = "caro5d 1\nX 6 1 1\nO 6 1 1\n0 0 1 0 rot90\n0 1 3 3\nend\n";

        [Test]
        public void Write_ProducesExactText() =>
            Assert.That(GameRecord.Write(TestGame.Play("0 0 1 0 rot90", "0 1 3 3")), Is.EqualTo(TwoMoves));

        static IEnumerable<TestCaseData> Games()
        {
            yield return new TestCaseData(
                GameState.Start(new GameSetup(new PlayerSetup(3, 0, 1), new PlayerSetup(9, 1, 0)))).SetArgDisplayNames("own setup");
            yield return new TestCaseData(
                TestGame.Play(TestGame.Play(TestGame.Ten), "0 4 3 0")).SetArgDisplayNames("jump");
            yield return new TestCaseData(TestGame.Play("0 0 0 0", "0 1 -3 -3", "0 2 1 0", "0 3 3 -3", "0 4 2 0",
                "0 5 3 3", "0 0 3 0 expand", "1 1 -3 -3", "1 2 4 0")).SetArgDisplayNames("expand and win");
            yield return new TestCaseData(
                TestGame.Play("0 0 1 0", "0 1 0 3", "0 2 2 0", "0 3 1 3", "0 2 3 0 rot90")).SetArgDisplayNames("jump and rotate");
        }

        [TestCaseSource(nameof(Games))]
        public void ReadOfWrite_GivesSameGame(GameState state)
        {
            var read = GameRecord.Read(GameRecord.Write(state));

            Assert.That(TestGame.Dump(read), Is.EqualTo(TestGame.Dump(state)));
            Assert.That(read.Setup.X.Energy, Is.EqualTo(state.Setup.X.Energy));
            Assert.That(read.Setup.O.RotateCards, Is.EqualTo(state.Setup.O.RotateCards));
        }

        [Test]
        public void Read_AcceptsWindowsLineEndingsAndTrailingBlankLines()
        {
            var read = GameRecord.Read(TwoMoves.Replace("\n", "\r\n") + "\r\n\r\n");
            Assert.That(GameRecord.Write(read), Is.EqualTo(TwoMoves));
        }

        [TestCase("", 1)]
        [TestCase("caro5d 2\nX 6 1 1\nO 6 1 1\n", 1)]
        [TestCase("caro5d 1\nX 6 1 1\n", 3)]
        [TestCase("caro5d 1\nO 6 1 1\nX 6 1 1\n", 2)]
        [TestCase("caro5d 1\nX 6 1\nO 6 1 1\n", 2)]
        [TestCase("caro5d 1\nX 6 4 1\nO 6 1 1\n", 2)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 one 1\n", 3)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\n0 0 0 zero\n", 4)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\n0 0 0 0\n0 1 0 0\n", 5)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\n\n0 0 0 0\n", 4)]
        public void Read_ReportsBadLine(string text, int line)
        {
            var error = Assert.Throws<FormatException>(() => GameRecord.Read(text));
            Assert.That(error!.Message, Does.StartWith($"Line {line}: "));
        }

        [Test]
        public void Read_RejectsAFileThatWasCutShortAnywhere()
        {
            var text = GameRecord.Write(TestGame.Play("0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1", "0 4 -1 1 rot90", "0 5 3 3"));
            Assert.That(() => GameRecord.Read(text.TrimEnd()), Throws.Nothing, "only the last line break is missing");

            for (var length = 0; length < text.TrimEnd().Length; length++)
            {
                var cut = text.Substring(0, length);
                Assert.That(() => GameRecord.Read(cut),
                    Throws.TypeOf<FormatException>().With.Message.StartsWith("Line "), $"cut after \"{cut}\"");
            }
        }

        [Test]
        public void Read_RejectsTextAfterTheEnd()
        {
            var error = Assert.Throws<FormatException>(() => GameRecord.Read(TwoMoves + "0 2 0 0\n"));
            Assert.That(error!.Message, Does.StartWith("Line 7: "));
        }

        [Test]
        public void Read_SaysWhyAMoveIsIllegal()
        {
            var error = Assert.Throws<FormatException>(
                () => GameRecord.Read("caro5d 1\nX 6 1 1\nO 6 1 1\n0 0 0 0\n0 1 0 0\n"));
            Assert.That(error!.Message, Does.Contain(nameof(MoveError.CellOccupied)));
        }
    }
}
