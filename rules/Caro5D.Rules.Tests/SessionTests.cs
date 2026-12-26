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
            var session = new Session(GameState.Start(TestGame.OneTimeline));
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
            var session = new Session(GameState.Start(TestGame.OneTimeline));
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
        public void WantedCard_IsPreviewedWithTheNextClick()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            var state = session.State;
            session.Want(Card.Expand);
            session.Click(At(0, 2, 2, 0));
            Assert.That(session.State, Is.SameAs(state));
            Assert.That(session.Pending!.Move.ToString(), Is.EqualTo("0 2 2 0 expand"));
            Assert.That(session.Pending.Choices.Select(c => c.Card), Is.EqualTo(Enum.GetValues(typeof(Card))));
        }

        [Test]
        public void WantingACardTwice_PutsItBack()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            session.Want(Card.Expand);
            session.Want(Card.Rotate90);
            Assert.That(session.Wants, Is.EqualTo(Card.Rotate90));
            session.Want(Card.Rotate90);
            Assert.That(session.Wants, Is.EqualTo(Card.None));
            session.Click(At(0, 2, 2, 0));
            Assert.That(Last(session), Is.EqualTo("0 2 2 0"), "played at once");
        }

        [Test]
        public void WantingACardWhilePreviewing_ChangesThePreview()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            session.Click(At(0, 0, 2, 0));
            session.Want(Card.Expand);
            Assert.That(session.Pending!.Move.Card, Is.EqualTo(Card.Expand));
            session.Want(Card.Rotate90);
            session.ChooseCard(Card.FlipVertical);
            session.Want(Card.Rotate90);
            Assert.That(session.Pending!.Move.Card, Is.EqualTo(Card.None), "a flip is a rotation card, so it goes back");
            Assert.That(session.Wants, Is.EqualTo(Card.None));
        }

        [Test]
        public void WantedRotation_IsOneThatIsAllowed()
        {
            // Two of the rotations put the stones of X in a row here.
            var state = Enumerable.Range(0, 200).Select(RandomPositionWhereRotate90IsLocked).First(s => s != null)!;
            var move = state.LegalMoves().First(m => m.Card.IsRotation() && state.TryApply(new Move(m.Timeline, m.Board, m.Cell, Card.Rotate90)).Error == MoveError.RotationMakesLine);
            var session = new Session(state);
            session.Want(Card.Rotate90);
            session.Click(new Spot(move.Timeline, move.Board, move.Cell));
            Assert.That(session.Pending!.Move.Card.IsRotation());
            Assert.That(session.Pending.Move.Card, Is.Not.EqualTo(Card.Rotate90));
        }

        static GameState? RandomPositionWhereRotate90IsLocked(int seed)
        {
            var random = new Random(seed);
            var state = GameState.Start(TestGame.OneTimeline);
            while (state.Result == GameResult.InProgress)
            {
                if (state.LegalMoves().Any(m => m.Card.IsRotation() && state.TryApply(new Move(m.Timeline, m.Board, m.Cell, Card.Rotate90)).Error == MoveError.RotationMakesLine))
                    return state;
                state = state.TryApply(RandomPlayTests.Pick(state, random)).State;
            }
            return null;
        }

        [Test]
        public void WantedRotation_ThatIsLocked_SaysWhy()
        {
            // O has two boards to play, and a rotation must be the last move of a turn.
            var session = After("0 0 0 0, 0 1 0 1, 0 2 1 0, 0 3 1 1, 0 2 -2 0, 1 3 2 0, 1 4 -1 0, 0 4 2 0");
            Assert.That(session.State.PlayableTimelines, Has.Count.EqualTo(2));
            session.Want(Card.Rotate90);
            session.Click(At(0, 5, 2, 2));
            Assert.That(session.Pending, Is.Null);
            Assert.That(session.Message, Is.EqualTo("Play the other boards first."));
            Assert.That(session.Wants, Is.EqualTo(Card.Rotate90));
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
            Assert.That(session.Pending!.Move.ToString(), Is.EqualTo("0 2 -1 0 expand"), "with the card that was chosen");
        }

        [Test]
        public void BadClickWhilePreviewing_KeepsThePreview()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            session.Click(At(0, 0, 2, 0));
            var pending = session.Pending;
            session.Click(At(0, 2, 0, 0));
            Assert.That(session.Pending, Is.SameAs(pending));
            Assert.That(session.Message, Is.EqualTo("This cell is taken."));
        }

        [Test]
        public void ClickOnThePreviewedBoard_SaysThatItIsNotThereYet()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            session.Click(At(0, 0, 2, 0));
            var pending = session.Pending;
            session.Click(At(1, 1, 3, 3));
            Assert.That(session.Pending, Is.SameAs(pending));
            Assert.That(session.Message, Is.EqualTo(Texts.OnlyPreviewed));
        }

        [Test]
        public void ChooseCard_ShowsTheBoardWithTheCard()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            session.Want(Card.Expand);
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
            Assert.That(session.Message, Is.EqualTo("No card left."));
        }

        [Test]
        public void Confirm_PlaysOnce()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            session.Want(Card.Expand);
            session.Click(At(0, 0, 2, 0));
            session.ChooseCard(Card.FlipVertical);
            var after = session.Pending!.After;

            for (var time = 1; time <= 2; time++)
            {
                session.Confirm();
                Assert.That(session.State, Is.SameAs(after), $"confirmed {time} times");
                Assert.That(session.Pending, Is.Null);
                Assert.That(session.Wants, Is.EqualTo(Card.None));
            }
            Assert.That(Last(session), Is.EqualTo("0 0 2 0 flipv"));
        }

        [Test]
        public void Cancel_GoesBack()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            var state = session.State;
            session.Want(Card.Expand);
            session.Click(At(0, 0, 2, 0));
            session.Cancel();
            Assert.That(session.State, Is.SameAs(state));
            Assert.That(session.Shown, Is.SameAs(state));
            Assert.That(session.Pending, Is.Null);
            Assert.That(session.Wants, Is.EqualTo(Card.None));
        }

        [Test]
        public void Undo_TakesTheLastStoneBack_UntilTheOpponentPlays()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            Assert.That(session.CanUndo, Is.False, "a game that was opened has nothing to take back");
            var before = session.State;
            session.Click(At(0, 2, 2, 0));
            Assert.That(session.CanUndo);
            session.Undo();
            Assert.That(session.State, Is.SameAs(before));
            Assert.That(session.CanUndo, Is.False);

            session.Click(At(0, 2, 1, 0));
            session.Click(At(0, 3, 3, 3));
            session.Undo();
            Assert.That(Last(session), Is.EqualTo("0 2 1 0"), "O takes the own stone back");
            session.Undo();
            Assert.That(Last(session), Is.EqualTo("0 2 1 0"), "but not the one of X");
        }

        [Test]
        public void Undo_GoesThroughAllStonesOfATurn_AndGivesJumpsAndCardsBack()
        {
            var session = new Session(TestGame.Play(GameState.Start(TestGame.TwoTimelines), "0 0 0 0", "1 0 0 0", "0 1 1 1", "1 1 1 1"));
            var before = session.State;
            session.Click(At(0, 2, 3, -3));
            session.Want(Card.Expand);
            session.Click(At(0, 0, -1, -1));
            session.Confirm();
            Assert.That((session.State.JumpsLeft(Side.X), session.State.ExpandCards(Side.X)), Is.Not.EqualTo((before.JumpsLeft(Side.X), before.ExpandCards(Side.X))));
            session.Undo();
            Assert.That(Last(session), Is.EqualTo("0 2 3 -3"));
            session.Undo();
            Assert.That(session.State, Is.SameAs(before));
        }

        [Test]
        public void Undo_IsNotForPreviewsAndNotForTheEnd()
        {
            var session = After("0 0 0 0, 0 1 1 1");
            session.Click(At(0, 2, 2, 0));
            session.Click(At(0, 1, 3, 3));
            Assert.That(session.Pending, Is.Not.Null);
            Assert.That(session.CanUndo, Is.False, "Cancel closes a preview");

            var won = After(TestGame.Missed);
            won.Click(At(0, 8, 3, 0));
            won.Confirm();
            Assert.That(won.State.Result, Is.EqualTo(GameResult.XWins));
            Assert.That(won.CanUndo, Is.False);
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
            Assert.That(session.Message, Is.EqualTo("The row over timelines 0 and +1 does not win: O blocks it on timeline +1."));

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

                var session = new Session(state);
                session.Want(Card.Rotate90);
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
            Assert.That(session.Message, Is.EqualTo("The game is over."));
        }

        [Test]
        public void Choices_AreWhatTheRulesSay()
        {
            int previews = 0, locked = 0;
            Parallel.For(0, 40, seed =>
            {
                var random = new Random(seed);
                var state = GameState.Start(TestGame.OneTimeline);
                while (state.Result == GameResult.InProgress)
                {
                    var move = RandomPlayTests.Pick(state, random);
                    var session = new Session(state);
                    session.Want(state.ExpandCards(GameState.MoverOf(move.Board)) > 0 ? Card.Expand : Card.None);
                    session.Click(new Spot(move.Timeline, move.Board, move.Cell));
                    foreach (var (card, error) in session.Pending?.Choices ?? Array.Empty<(Card, MoveError)>())
                    {
                        var expected = state.TryApply(new Move(move.Timeline, move.Board, move.Cell, card));
                        if (error != expected.Error) Assert.Fail($"{move} with {card}: {error}, not {expected.Error}\n{GameRecord.Write(state)}");
                        if (error == MoveError.RotationMakesLine || error == MoveError.RotationKeepsTurn) Interlocked.Increment(ref locked);
                    }
                    if (session.Pending != null) Interlocked.Increment(ref previews);
                    state = state.TryApply(move).State;
                }
            });
            Assert.That(previews, Is.GreaterThan(1000));
            Assert.That(locked, Is.GreaterThan(100));
        }
    }
}
