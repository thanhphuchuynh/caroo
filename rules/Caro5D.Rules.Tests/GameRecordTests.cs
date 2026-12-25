using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class GameRecordTests
    {
        const string TwoMoves = "caro5d 1\nX 6 1 1\nO 6 1 1\n0 0 1 0 rot90\n0 1 3 3\nend\n";

        /// <summary>
        /// Everything that a run can bring into a game. Without "flat" the last move costs more than X has, without the
        /// radius the third one is outside the board, and without the timelines the second one has no board.
        /// </summary>
        const string WithItems = "caro5d 1\nX 1 2 2 flat\nO 4 1 1\ntimelines 3\nradius 4\n0 0 0 0\n1 0 0 0\n2 0 4 -4 expand\n" +
            "0 1 1 1\n1 1 1 1\n2 1 -5 5\n0 2 1 0\n1 2 1 0\n2 2 1 0\n0 3 2 2\n1 3 2 2\n2 3 2 2\n0 0 3 3\nend\n";

        static readonly PlayerSetup Usual = new PlayerSetup(6, 1, 1);

        [Test]
        public void Write_ProducesExactText() =>
            Assert.That(GameRecord.Write(TestGame.Play("0 0 1 0 rot90", "0 1 3 3")), Is.EqualTo(TwoMoves));

        [Test]
        public void WhatARunBringsIntoAGame_IsWrittenAndReadBack()
        {
            var setup = new GameSetup(new PlayerSetup(1, 2, 2, flatJumps: true), new PlayerSetup(4, 1, 1), 3, radius: 4);
            var moves = WithItems.TrimEnd().Split('\n');
            var state = TestGame.Play(GameState.Start(setup), moves.Skip(5).Take(moves.Length - 6).ToArray());
            Assert.That(GameRecord.Write(state), Is.EqualTo(WithItems));

            var read = GameRecord.Read(WithItems);
            Assert.That(TestGame.Dump(read), Is.EqualTo(TestGame.Dump(state)));
            Assert.That((read.Setup.X.FlatJumps, read.Setup.O.FlatJumps, read.Setup.Timelines, read.Setup.Radius), Is.EqualTo((true, false, 3, 4)));
            Assert.That((read.Energy(Side.X), TestGame.Ids(read).Last()), Is.EqualTo((0, 3)), "X went back for the one energy it had");
        }

        /// <summary>A line is only there when it says something else than the usual, so every game saved before reads as it was.</summary>
        [Test]
        public void WhatIsUsual_IsNotWritten()
        {
            var flatForO = new GameSetup(Usual, new PlayerSetup(6, 1, 1, flatJumps: true));
            Assert.That(GameRecord.Write(GameState.Start(flatForO)), Is.EqualTo("caro5d 1\nX 6 1 1\nO 6 1 1 flat\nend\n"));
            Assert.That(GameRecord.Write(GameState.Start(new GameSetup(Usual, Usual, 1, radius: 4))), Is.EqualTo("caro5d 1\nX 6 1 1\nO 6 1 1\nradius 4\nend\n"));
            Assert.That(GameRecord.Write(GameState.Start(new GameSetup(Usual, Usual, 3))), Is.EqualTo("caro5d 1\nX 6 1 1\nO 6 1 1\ntimelines 3\nend\n"));
            Assert.That(GameRecord.Write(GameState.Start(new GameSetup(Usual, Usual, 1, radius: 3))), Is.EqualTo("caro5d 1\nX 6 1 1\nO 6 1 1\nend\n"));
        }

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
            yield return new TestCaseData(TestGame.Play(GameState.Start(new GameSetup(Usual, new PlayerSetup(6, 3, 3, flatJumps: true), 2, radius: 4)),
                "0 0 4 4", "1 0 -4 -4 expand", "0 1 0 0 expand", "1 1 5 5")).SetArgDisplayNames("big sheet and flat jumps for O");
            yield return new TestCaseData(GameState.Start(new GameSetup(Usual, Usual, 3))).SetArgDisplayNames("three timelines");
        }

        [TestCaseSource(nameof(Games))]
        public void ReadOfWrite_GivesSameGame(GameState state)
        {
            var read = GameRecord.Read(GameRecord.Write(state));

            Assert.That(TestGame.Dump(read), Is.EqualTo(TestGame.Dump(state)));
            Assert.That(read.Setup.X.Energy, Is.EqualTo(state.Setup.X.Energy));
            Assert.That(read.Setup.O.RotateCards, Is.EqualTo(state.Setup.O.RotateCards));
            Assert.That((read.Setup.X.FlatJumps, read.Setup.O.FlatJumps, read.Setup.Timelines, read.Setup.Radius),
                Is.EqualTo((state.Setup.X.FlatJumps, state.Setup.O.FlatJumps, state.Setup.Timelines, state.Setup.Radius)));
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
        [TestCase("caro5d 1\nX 6 1 1 fast\nO 6 1 1\nend\n", 2)]
        [TestCase("caro5d 1\nX 6 1 1 flat flat\nO 6 1 1\nend\n", 2)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 flat\nend\n", 3)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\nradius 5\nend\n", 4)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\nradius\nend\n", 4)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\nradius four\nend\n", 4)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\nradius 4 4\nend\n", 4)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\ntimelines 4\nradius 4\nend\n", 4)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\ntimelines 2\nradius 2\nend\n", 5)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\nradius 4\ntimelines 2\nend\n", 5)]
        [TestCase("caro5d 1\nX 6 1 1\nO 6 1 1\nradius 4\nradius 4\nend\n", 5)]
        public void Read_ReportsBadLine(string text, int line)
        {
            var error = Assert.Throws<FormatException>(() => GameRecord.Read(text));
            Assert.That(error!.Message, Does.StartWith($"Line {line}: "));
        }

        static IEnumerable<TestCaseData> Records()
        {
            yield return new TestCaseData(GameRecord.Write(
                TestGame.Play("0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1", "0 4 -1 1 rot90", "0 5 3 3"))).SetArgDisplayNames("the usual game");
            yield return new TestCaseData(WithItems).SetArgDisplayNames("with what a run brings");
        }

        [TestCaseSource(nameof(Records))]
        public void Read_RejectsAFileThatWasCutShortAnywhere(string text)
        {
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
