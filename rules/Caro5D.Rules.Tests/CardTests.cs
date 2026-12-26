using System.Linq;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class CardTests
    {
        /// <summary>X needs (0,-1) turned 90 degrees on timeline 1 to finish the row that starts on timeline 0.</summary>
        static readonly string[] ReadyToRotate =
            { "0 0 -2 0", "0 1 -3 -3", "0 2 -1 0", "0 3 3 -3", "0 4 0 0", "0 5 3 3", "0 0 0 -2", "1 1 -3 -3" };

        static int[] Radii(GameState state, int timeline) =>
            TestGame.Timeline(state, timeline).Boards.Select(b => b.Radius).ToArray();

        static string Stones(Board board) =>
            string.Join(" ", board.Stones.Select(s => $"{s.Value}:{s.Key.X},{s.Key.Y}"));

        // Expand

        [Test]
        public void Expand_GrowsNewBoardOnly_AndOpponentReachesRingFirst()
        {
            var state = TestGame.Play("0 0 0 0", "0 1 0 1");
            Assert.That(TestGame.Try(state, "0 2 4 0 expand"), Is.EqualTo(MoveError.CellOutside));

            state = TestGame.Play(state, "0 2 1 0 expand");
            Assert.That(Radii(state, 0), Is.EqualTo(new[] { 3, 3, 3, 4 }));
            Assert.That(state.ExpandCards(Side.X), Is.EqualTo(0));
            Assert.That(state.ExpandCards(Side.O), Is.EqualTo(1));
            Assert.That(state.RotateCards(Side.X), Is.EqualTo(1));
            Assert.That(state.ToMove, Is.EqualTo(Side.O));

            state = TestGame.Play(state, "0 3 4 0");
            Assert.That(Radii(state, 0), Is.EqualTo(new[] { 3, 3, 3, 4, 4 }));
            Assert.That(TestGame.Try(state, "0 4 -4 0 expand"), Is.EqualTo(MoveError.NoCardLeft));
            Assert.That(TestGame.Try(state, "0 4 -4 0"), Is.EqualTo(MoveError.None));
        }

        [Test]
        public void EveryCardOfAHand_CanBePlayed()
        {
            var state = TestGame.PlayWith("6,2,2", "6,1,1",
                "0 0 0 0 expand, 0 1 0 1, 0 2 1 0 expand, 0 3 1 1, 0 4 2 2 rot90, 0 5 4 4, 0 6 3 -3 rot180, 0 7 5 5");
            Assert.That(Radii(state, 0), Is.EqualTo(new[] { 3, 4, 4, 5, 5, 5, 5, 5, 5 }));
            Assert.That(Stones(state.Timelines[0].Latest), Is.EqualTo("O/0:-4,-4 X/0:2,-2 X/0:0,-1 O/0:1,-1 X/0:0,0 O/0:1,0 X/0:-3,3 O/0:5,5"));
            Assert.That((state.ExpandCards(Side.X), state.RotateCards(Side.X)), Is.EqualTo((0, 0)));
            Assert.That((state.ExpandCards(Side.O), state.RotateCards(Side.O)), Is.EqualTo((1, 1)));
            Assert.That(TestGame.Try(state, "0 8 5 -5 rot90"), Is.EqualTo(MoveError.NoCardLeft));
        }

        /// <summary>Timeline 0 has grown twice, and X is to move on board 6 with what is left of this hand.</summary>
        static GameState AtElevenByEleven(string x) =>
            TestGame.PlayWith(x, "6,1,1", "0 0 0 0 expand, 0 1 0 1, 0 2 1 0 expand, 0 3 1 1, 0 4 2 2, 0 5 2 1");

        [Test]
        public void Expand_StopsAtElevenByEleven()
        {
            var state = AtElevenByEleven("6,3,1");
            Assert.That(Radii(state, 0), Is.EqualTo(new[] { 3, 4, 4, 5, 5, 5, 5 }));

            var result = state.TryApply(Move.Parse("0 6 5 5 expand"));
            Assert.That(result.Error, Is.EqualTo(MoveError.BoardAtMax));
            Assert.That(result.State, Is.SameAs(state));
            Assert.That(state.ExpandCards(Side.X), Is.EqualTo(1), "the card stays in the hand");
            Assert.That(TestGame.Try(state, "0 6 5 5"), Is.EqualTo(MoveError.None));

            Assert.That(TestGame.Try(state, "0 4 3 3 expand"), Is.EqualTo(MoveError.BoardAtMax), "going back to a board of that size");
            Assert.That(Radii(TestGame.Play(state, "0 2 3 3 expand"), 1), Is.EqualTo(new[] { 5 }), "an older board is smaller");
            Assert.That(state.LegalMoves().Where(m => m.Card == Card.Expand).Select(m => m.Board).Distinct(), Is.EqualTo(new[] { 0, 2 }));
        }

        [TestCase("6,2,1", "0 6 5 5 expand", MoveError.NoCardLeft)]
        [TestCase("0,3,1", "0 4 3 3 expand", MoveError.NoJumpLeft)]
        public void BoardAtMax_ComesAfterWhatTheHandLacks(string x, string move, MoveError expected) =>
            Assert.That(TestGame.Try(AtElevenByEleven(x), move), Is.EqualTo(expected));

        [Test]
        public void ExpandOnJump_KeepsOldTimelineSize_AndLinesStillMatch()
        {
            var state = TestGame.Play("0 0 0 0", "0 1 -3 -3", "0 2 1 0", "0 3 3 -3", "0 4 2 0", "0 5 3 3",
                "0 0 3 0 expand");
            Assert.That(Radii(state, 0), Is.All.EqualTo(3));
            Assert.That(Radii(state, 1), Is.EqualTo(new[] { 4 }));

            state = TestGame.Play(state, "1 1 -3 -3", "1 2 4 0");
            Assert.That(state.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(state.WinningLine!.IsCross, Is.True);
        }

        [Test]
        public void WaitingBoard_StaysWaitingAfterExpand()
        {
            var state = TestGame.Play(TestGame.Play(TestGame.Ten),
                "0 4 3 0", "1 5 3 1", "1 6 3 3", "1 7 3 -3", "1 8 -3 1", "1 9 -3 0", "0 10 3 0 expand");
            Assert.That(state.ToMove, Is.EqualTo(Side.X));
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { 1 }));
            Assert.That(TestGame.Try(state, "0 11 4 0"), Is.EqualTo(MoveError.OpponentsBoard));
        }

        [Test]
        public void ClosedTimeline_IsSkippedButItsPastCanBeReached()
        {
            var state = TestGame.Play(TestGame.Play(WinTests.FullBoardMoves().Take(48).ToArray()),
                "0 46 1 3 expand", "1 47 4 4", "0 48 3 3");
            Assert.That(TestGame.Timeline(state, 0).IsOpen, Is.False);
            Assert.That(state.ToMove, Is.EqualTo(Side.X));
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { 1 }));

            state = TestGame.Play(state, "1 48 -4 4");
            Assert.That(state.PresentNumber, Is.EqualTo(49));
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
            Assert.That(state.PlayableTimelines, Is.EqualTo(new[] { 1 }), "timeline 0 is also at 49, but full");

            // O has not gone back yet, so it reaches every board of its own there.
            state = TestGame.Play(state, "0 45 1 3");
            Assert.That(TestGame.Ids(state), Is.EqualTo(new[] { -1, 0, 1 }));
            Assert.That(state.JumpsLeft(Side.O), Is.EqualTo(5));
        }

        [Test]
        public void FullBoardLeftBehind_IsReportedAsOccupiedNotWaiting()
        {
            var state = TestGame.Play(TestGame.Play(WinTests.FullBoardMoves().Take(48).ToArray()),
                "0 46 1 3 expand", "1 47 4 4", "0 48 3 3", "1 48 -4 4", "1 49 4 -4", "1 50 -4 -4");
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
            Assert.That(TestGame.Try(state, "0 49 0 0"), Is.EqualTo(MoveError.CellOccupied));
        }

        // Rotate

        [Test]
        public void Rotate_TurnsNewBoard_AndPastKeepsOldDirection()
        {
            var state = TestGame.Play("0 0 1 0 rot90", "0 1 3 3");
            Assert.That(Stones(state.Timelines[0].BoardAt(1)!), Is.EqualTo("X/0:0,1"));
            Assert.That(Stones(state.Timelines[0].BoardAt(2)!), Is.EqualTo("X/0:0,1 O/0:3,3"));
            Assert.That(state.RotateCards(Side.X), Is.EqualTo(0));
            Assert.That(state.RotateCards(Side.O), Is.EqualTo(1));

            Assert.That(TestGame.Try(state, "0 2 2 0 rot180"), Is.EqualTo(MoveError.NoCardLeft));
            Assert.That(TestGame.Try(state, "0 0 1 0"), Is.EqualTo(MoveError.CellAlreadyPlayed));
            Assert.That(TestGame.Try(state, "0 0 0 1"), Is.EqualTo(MoveError.None));
        }

        [Test]
        public void RotateOnJump_TurnsOnlyNewTimeline()
        {
            var state = TestGame.Play("0 0 1 0", "0 1 0 3", "0 2 2 0", "0 3 1 3", "0 2 3 0 rot90");
            Assert.That(Stones(TestGame.Timeline(state, 1).Latest), Is.EqualTo("O/0:-3,0 X/0:0,1 X/1:0,3"));
            Assert.That(Stones(TestGame.Timeline(state, 0).BoardAt(2)!), Is.EqualTo("X/0:1,0 O/0:0,3"));
        }

        [TestCase("1 2 0 -1 rot90", MoveError.RotationMakesLine)]
        [TestCase("1 2 0 -1 rot180", MoveError.None)]
        [TestCase("1 2 0 -1", MoveError.None)]
        public void Rotation_MayNotCompleteOwnLine(string move, MoveError expected) =>
            Assert.That(TestGame.Try(TestGame.Play(ReadyToRotate), move), Is.EqualTo(expected));

        [Test]
        public void Rotation_MayPrepareLine()
        {
            var state = TestGame.Play("0 0 -2 0", "0 1 -3 -3", "0 2 -1 0", "0 3 3 -3", "0 0 0 -2", "1 1 -3 -3",
                "1 2 0 -1 rot90");
            Assert.That(Stones(TestGame.Timeline(state, 1).Latest), Is.EqualTo("O/1:3,-3 X/1:1,0 X/1:2,0"));
            Assert.That(state.Result, Is.EqualTo(GameResult.InProgress));
            Assert.That(state.ToMove, Is.EqualTo(Side.O));
        }

        [TestCase("1 4 -3 1 rot90", MoveError.RotationMakesLine)]
        [TestCase("1 4 -3 1 rot180", MoveError.None)]
        public void Rotation_MayNotCompleteOpponentLine(string move, MoveError expected)
        {
            var state = TestGame.Play("0 0 -3 -3", "0 1 -2 0", "0 2 3 -3", "0 3 -1 0", "0 4 3 3", "0 5 0 0",
                "0 0 -3 3", "1 1 0 -2", "1 2 3 3", "1 3 0 -1");
            Assert.That(TestGame.Try(state, move), Is.EqualTo(expected));
        }

        [Test]
        public void Rotation_MustHandTurnOver()
        {
            var state = TestGame.Play("0 0 0 0", "0 1 0 1", "0 2 1 0", "0 3 1 1", "0 2 3 3", "1 3 -3 3");
            Assert.That(TestGame.Try(state, "0 4 -3 -3 rot90"), Is.EqualTo(MoveError.RotationKeepsTurn));

            state = TestGame.Play(state, "0 4 -3 -3");
            Assert.That(TestGame.Try(state, "1 4 -3 -3 rot90"), Is.EqualTo(MoveError.None));
        }

        [Test]
        public void RejectedRotation_ChangesNothing()
        {
            var state = TestGame.Play(ReadyToRotate);
            var before = TestGame.Dump(state);

            var result = state.TryApply(Move.Parse("1 2 0 -1 rot90"));

            Assert.That(result.Error, Is.EqualTo(MoveError.RotationMakesLine));
            Assert.That(result.State, Is.SameAs(state));
            Assert.That(TestGame.Dump(state), Is.EqualTo(before));
            Assert.That(state.RotateCards(Side.X), Is.EqualTo(1));
        }

        [Test]
        public void WinningStone_EndsGameBeforeRotation()
        {
            var state = TestGame.Play("0 0 -2 0", "0 1 -3 3", "0 2 -1 0", "0 3 -1 3", "0 4 0 0", "0 5 1 3",
                "0 6 1 0", "0 7 3 3", "0 8 2 0 rot90");
            Assert.That(state.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(state.Timelines[0].Latest[new Cell(2, 0)], Is.EqualTo(new Stone(Side.X, 0)));
        }
    }
}
