using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Caro5D.Play;
using NUnit.Framework;

namespace Caro5D.Rules.Tests
{
    public class SessionTests
    {
        static Session After(string moves) => new Session(TestGame.PlayWith("6,1,1", "6,1,1", moves));

        static Spot At(int timeline, int board, int x, int y) => new Spot(timeline, board, new Cell(x, y));

        static string Last(Session session) => session.State.History[session.State.History.Count - 1].ToString();

        [Test]
        public void ClickOnABoardToPlay_PlaysAtOnce()
        {
            var session = new Session(GameState.Start(GameSetup.Default));
            session.Click(At(0, 0, 1, 2));
            Assert.That(session.State.History, Has.Count.EqualTo(1));
            Assert.That(Last(session), Is.EqualTo("0 0 1 2"));
            Assert.That(session.Pending, Is.Null);
            Assert.That(session.Shown, Is.SameAs(session.State));
            Assert.That(session.Message, Is.Empty);
        }

        [Test]
        public void SecondClickOnTheSameCell_DoesNothing()
        {
            var session = new Session(GameState.Start(GameSetup.Default));
            session.Click(At(0, 0, 1, 2));
            var state = session.State;
            session.Click(At(0, 0, 1, 2));
            Assert.That(session.State, Is.SameAs(state));
            Assert.That(session.Pending, Is.Null);
            Assert.That(session.Message, Is.Not.Empty);

            session.Click(At(0, 1, 0, 0));
            Assert.That(session.Message, Is.Empty, "a good move clears the message");
        }

        [Test]
        public void WantsCard_PreviewsAnOrdinaryMove()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            var state = session.State;
            session.WantsCard = true;
            session.Click(At(0, 2, 2, 0));
            Assert.That(session.State, Is.SameAs(state));
            Assert.That(session.Pending!.Move.ToString(), Is.EqualTo("0 2 2 0"));
            Assert.That(session.Pending.Choices.Select(c => c.Card), Is.EqualTo(Enum.GetValues(typeof(Card))));
        }

        [Test]
        public void ClickOnAnOldBoard_PreviewsAJump()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            var state = session.State;
            session.Click(At(0, 0, 2, 0));
            Assert.That(session.State, Is.SameAs(state));
            Assert.That(session.Shown, Is.SameAs(session.Pending!.After));
            Assert.That(TestGame.Ids(session.Shown), Is.EqualTo(new[] { 0, 1 }));
        }

        [Test]
        public void ClickWhilePreviewing_MovesThePreview()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            var state = session.State;
            session.Click(At(0, 0, 2, 0));
            session.ChooseCard(Card.Expand);
            session.Click(At(0, 2, -1, 0));
            Assert.That(session.State, Is.SameAs(state), "a board to play is only previewed now");
            Assert.That(session.Pending!.Move.ToString(), Is.EqualTo("0 2 -1 0"));
        }

        [Test]
        public void BadClickWhilePreviewing_KeepsThePreview()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            session.Click(At(0, 0, 2, 0));
            var pending = session.Pending;
            session.Click(At(0, 2, 0, 0));
            Assert.That(session.Pending, Is.SameAs(pending));
            Assert.That(session.Message, Is.EqualTo("Ô này đã có quân."));
        }

        [Test]
        public void ChooseCard_ShowsTheBoardWithTheCard()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            session.WantsCard = true;
            session.Click(At(0, 2, 2, 0));
            session.ChooseCard(Card.Rotate90);
            Assert.That(session.Pending!.Move.ToString(), Is.EqualTo("0 2 2 0 rot90"));
            Assert.That(session.Shown.Timelines[0].Latest[new Cell(0, 2)], Is.EqualTo(new Stone(Side.X, 0)));
            session.ChooseCard(Card.None);
            Assert.That(session.Shown.Timelines[0].Latest[new Cell(2, 0)], Is.EqualTo(new Stone(Side.X, 0)));
        }

        [Test]
        public void ChooseCard_KeepsThePreviewWhenTheCardIsLocked()
        {
            var session = new Session(TestGame.PlayWith("6,0,0", "6,0,0", "0 0 0 0, 0 1 1 1"));
            session.Click(At(0, 0, 2, 0));
            var pending = session.Pending;
            session.ChooseCard(Card.Expand);
            Assert.That(session.Pending, Is.SameAs(pending));
            Assert.That(session.Message, Is.EqualTo("Hết thẻ này."));
        }

        [Test]
        public void Confirm_PlaysOnce()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            session.WantsCard = true;
            session.Click(At(0, 0, 2, 0));
            session.ChooseCard(Card.FlipVertical);
            var after = session.Pending!.After;

            for (var time = 1; time <= 2; time++)
            {
                session.Confirm();
                Assert.That(session.State, Is.SameAs(after), $"confirmed {time} times");
                Assert.That(session.Pending, Is.Null);
                Assert.That(session.WantsCard, Is.False);
            }
            Assert.That(Last(session), Is.EqualTo("0 0 2 0 flipv"));
        }

        [Test]
        public void Cancel_GoesBack()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            var state = session.State;
            session.WantsCard = true;
            session.Click(At(0, 0, 2, 0));
            session.Cancel();
            Assert.That(session.State, Is.SameAs(state));
            Assert.That(session.Shown, Is.SameAs(state));
            Assert.That(session.Pending, Is.Null);
            Assert.That(session.WantsCard, Is.False);
        }

        [Test]
        public void NothingToConfirm_ChangesNothing()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            var state = session.State;
            session.Confirm();
            session.Cancel();
            session.ChooseCard(Card.Expand);
            Assert.That(session.State, Is.SameAs(state));
            Assert.That(session.Pending, Is.Null);
            Assert.That(session.Message, Is.Empty);
        }

        [Test]
        public void ARowThatDoesNotCount_IsExplained()
        {
            var moves = NotALineTests.BlockedAbove;
            var session = After(moves.Substring(0, moves.LastIndexOf(',')));
            session.Click(At(0, 4, 2, 0));
            Assert.That(session.Message, Is.EqualTo("Hàng này chưa tính: O chặn ở timeline +1."));

            session.Click(At(1, 5, -3, -3));
            Assert.That(session.Message, Is.Empty);
        }

        /// <summary>The stone lands somewhere else when its board is rotated.</summary>
        [Test]
        public void ARowMadeByRotating_IsExplained()
        {
            // The same position, but the last stone is played a quarter turn away and rotated into place.
            var moves = NotALineTests.BlockedAbove;
            var state = TestGame.PlayWith("6,1,1", "6,1,1", moves.Substring(0, moves.LastIndexOf(',')));
            var found = 0;
            foreach (var move in state.LegalMoves().Where(m => m.Card.IsRotation()))
            {
                var after = state.TryApply(move).State;
                var landed = move.Card.Rotate(move.Cell);
                var timeline = after.Timelines.Count > state.Timelines.Count ? after.Timelines[after.Timelines.Count - 1].Id : move.Timeline;
                var line = NotALine.At(after, new Spot(timeline, move.Board + 1, landed));

                var session = new Session(state) { WantsCard = true };
                session.Click(new Spot(move.Timeline, move.Board, move.Cell));
                session.ChooseCard(move.Card);
                session.Confirm();
                Assert.That(session.Message, Is.EqualTo(line == null ? "" : Texts.Of(line)), move.ToString());
                if (line != null) found++;
            }
            Assert.That(found, Is.GreaterThan(0));
        }

        [Test]
        public void ClickAfterTheEnd_SaysSo()
        {
            var session = After(TestGame.Missed + ", 0 8 3 0");
            var state = session.State;
            session.Click(At(0, 10, 0, 1));
            Assert.That(session.State, Is.SameAs(state));
            Assert.That(session.Message, Is.EqualTo("Ván đã kết thúc."));
        }

        [Test]
        public void Choices_AreWhatTheRulesSay()
        {
            int previews = 0, locked = 0;
            Parallel.For(0, 40, seed =>
            {
                var random = new Random(seed);
                var state = GameState.Start(GameSetup.Default);
                while (state.Result == GameResult.InProgress)
                {
                    var move = RandomPlayTests.Pick(state, random);
                    var session = new Session(state) { WantsCard = true };
                    session.Click(new Spot(move.Timeline, move.Board, move.Cell));
                    foreach (var (card, error) in session.Pending!.Choices)
                    {
                        var expected = state.TryApply(new Move(move.Timeline, move.Board, move.Cell, card));
                        if (error != expected.Error) Assert.Fail($"{move} with {card}: {error}, not {expected.Error}\n{GameRecord.Write(state)}");
                        if (error == MoveError.RotationMakesLine || error == MoveError.RotationKeepsTurn) Interlocked.Increment(ref locked);
                    }
                    Interlocked.Increment(ref previews);
                    state = state.TryApply(move).State;
                }
            });
            Assert.That(previews, Is.GreaterThan(1000));
            Assert.That(locked, Is.GreaterThan(100));
        }
    }
}
